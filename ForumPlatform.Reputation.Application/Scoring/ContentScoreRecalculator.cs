using ForumPlatform.Forum.Infrastructure.Persistance;
using ForumPlatform.Reputation.Domain.Entities;
using ForumPlatform.Reputation.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using ForumPlatform.Reputation.Domain.Scoring;

namespace ForumPlatform.Reputation.Application.Scoring
{
	/// <summary>
	/// Recomputes and persists a piece of content's displayed FinalScore
	/// - combining its QualityAssessment with its weighted votes via FinalScoreCalculator.
	/// 
	/// Called from two places: CastVoteCommandHandler (vote tally changed) and ContentScoringJob (quality assessment just completed)
	/// - both situations where the inputs to FinalScore have changed, so the cached value needs recomputing.
	/// TODO(reputation-module-extraction)
	/// </summary>
	public class ContentScoreRecalculator
	{
		private readonly ReputationDbContext _reputationDb;
		private readonly ForumDbContext _forumDb;
		private readonly AuthorService _authorService;

		public ContentScoreRecalculator(
			ReputationDbContext reputationDb, ForumDbContext forumDb, AuthorService authorService)
		{
			_reputationDb = reputationDb;
			_forumDb = forumDb;
			_authorService = authorService;
		}

		public async Task Recalculate(Guid contentId, ContentType contentType, CancellationToken cancellationToken)
		{
			var authorId = await UpdateFinalScore(contentId, contentType, cancellationToken);

			if (authorId is not null)
				await _authorService.RefreshQualityIndicator(authorId.Value, cancellationToken);
		}

		/// <returns>The author of the content, or null when the content does not exist.</returns>
		private async Task<Guid?> UpdateFinalScore(Guid contentId, ContentType contentType, CancellationToken cancellationToken)
		{
			// Votes are saved before this runs, so whoever gets the last turn sees all of them.
			await using var transaction = await _forumDb.Database.BeginTransactionAsync(cancellationToken);
			await _forumDb.WaitForTurnAsync(contentId, cancellationToken);

			var votes = await _reputationDb.Votes
				.Where(v => v.ContentId == contentId && v.ContentType == contentType)
				.Select(v => new { v.Value, v.WeightAtCast })
				.ToListAsync(cancellationToken);

			var weightedUpvotes = votes.Where(v => v.Value == VoteValue.Upvote).Sum(v => v.WeightAtCast);
			var weightedDownvotes = votes.Where(v => v.Value == VoteValue.Downvote).Sum(v => v.WeightAtCast);

			// Heuristic-only for now — FinalScore on QualityAssessment already
			// falls back to HeuristicScore when no LLM verdict exists (see its
			// definition), so no branching needed here even once LLM escalation
			// is wired in later.
			var qualityScore = await _reputationDb.QualityAssessments.Where(q => q.ContentId == contentId && q.ContentType == contentType)
				.Select(q => (decimal?)q.FinalScore)
				.FirstOrDefaultAsync(cancellationToken) ?? 0.5m;

			var finalScore = FinalScoreCalculator.Calculate(qualityScore, weightedUpvotes, weightedDownvotes);

			var now = DateTime.UtcNow;
			Guid? authorId;

			switch (contentType)
			{
				case ContentType.Thread:
					{
						var thread = _forumDb.Threads.Where(t => t.Id == contentId);

						await thread.ExecuteUpdateAsync(update => update
							.SetProperty(t => t.FinalScore, finalScore)
							.SetProperty(t => t.UpdatedAt, now), cancellationToken);
						authorId = await thread.Select(t => (Guid?)t.AuthorId).FirstOrDefaultAsync(cancellationToken);
						break;
					}

				case ContentType.Comment:
					{
						var comment = _forumDb.Comments.Where(c => c.Id == contentId);

						await comment.ExecuteUpdateAsync(update => update
							.SetProperty(c => c.FinalScore, finalScore)
							.SetProperty(c => c.UpdatedAt, now), cancellationToken);
						authorId = await comment.Select(c => (Guid?)c.AuthorId).FirstOrDefaultAsync(cancellationToken);
						break;
					}

				default:
					throw new ArgumentOutOfRangeException(nameof(contentType), $"Unsupported content type: {contentType}");
			}

			await transaction.CommitAsync(cancellationToken);

			return authorId;
		}
	}
}
