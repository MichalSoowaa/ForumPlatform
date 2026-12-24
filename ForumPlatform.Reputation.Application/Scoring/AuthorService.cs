using ForumPlatform.Forum.Infrastructure.Persistance;
using ForumPlatform.Users.Infrastructure.Persistance;
using Microsoft.EntityFrameworkCore;

namespace ForumPlatform.Reputation.Application.Scoring
{
	/// <summary>
	/// Applies the effects of voting/scoring to an author's standing:
	///  - TotalReputation: cumulative sum of signed vote weights (can go negative).
	///  - QualityIndicator: average FinalScore of the author's last N posts.
	///
	/// The QualityIndicator is only recomputed when one of the author's posts is
	/// scored or voted on, so it stays frozen while the author is inactive. 
	/// </summary>
	public class AuthorService
	{
		private const int QualityWindow = 20;

		private readonly UserDbContext _userDb;
		private readonly ForumDbContext _forumDb;

		public AuthorService(UserDbContext userDb, ForumDbContext forumDb)
		{
			_userDb = userDb;
			_forumDb = forumDb;
		}

		/// <summary>
		/// The database adds the change to the current value, so simultaneous votes on the same
		/// author's posts are all counted.
		/// </summary>
		public Task ApplyReputationDelta(Guid authorId, decimal delta, CancellationToken cancellationToken)
			=> _userDb.Users
				.Where(u => u.Id == authorId)
				.ExecuteUpdateAsync(update => update
					.SetProperty(u => u.TotalReputation, u => u.TotalReputation + delta)
					.SetProperty(u => u.UpdatedAt, DateTime.UtcNow), cancellationToken);

		public async Task RefreshQualityIndicator(Guid authorId, CancellationToken cancellationToken)
		{
			await using var transaction = await _forumDb.Database.BeginTransactionAsync(cancellationToken);
			await _forumDb.WaitForTurnAsync(authorId, cancellationToken);

			var threadScores = await _forumDb.Threads
				.Where(t => t.AuthorId == authorId)
				.OrderByDescending(t => t.CreatedAt)
				.Take(QualityWindow)
				.Select(t => new { t.CreatedAt, t.FinalScore })
				.ToListAsync(cancellationToken);

			var commentScores = await _forumDb.Comments
				.Where(c => c.AuthorId == authorId)
				.OrderByDescending(c => c.CreatedAt)
				.Take(QualityWindow)
				.Select(c => new { c.CreatedAt, c.FinalScore })
				.ToListAsync(cancellationToken);

			var recent = threadScores.Concat(commentScores)
				.OrderByDescending(x => x.CreatedAt)
				.Take(QualityWindow)
				.ToList();

			if (recent.Count == 0)
				return;

			var average = Math.Round(recent.Average(x => x.FinalScore), 4);

			await _userDb.Users
				.Where(u => u.Id == authorId)
				.ExecuteUpdateAsync(update => update
					.SetProperty(u => u.QualityIndicator, average)
					.SetProperty(u => u.UpdatedAt, DateTime.UtcNow), cancellationToken);

			await transaction.CommitAsync(cancellationToken);
		}
	}
}
