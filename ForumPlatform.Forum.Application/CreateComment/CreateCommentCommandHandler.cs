using ForumPlatform.Forum.Infrastructure.Persistance;
using MediatR;
using Microsoft.EntityFrameworkCore;
using ForumPlatform.Forum.Domain.Entities;
using Hangfire;
using ForumPlatform.Reputation.Application.Scoring;
using ForumPlatform.Reputation.Domain.Entities;
using ForumPlatform.Forum.Application.Search;
using ForumPlatform.Forum.Infrastructure.Search;

namespace ForumPlatform.Forum.Application.CreateComment
{
	public class CreateCommentCommandHandler : IRequestHandler<CreateCommentCommand, CreateCommandResponse>
	{
		private readonly ForumDbContext _context;
		private readonly IBackgroundJobClient _backgroundJobClient;

		public CreateCommentCommandHandler(ForumDbContext context, IBackgroundJobClient backgroundJobClient)
		{
			_context = context;
			_backgroundJobClient = backgroundJobClient;
		}

		public async Task<CreateCommandResponse> Handle(CreateCommentCommand request, CancellationToken token)
		{
			if (!await _context.Threads.AnyAsync(t => t.Id == request.ThreadId, token))
				throw new InvalidOperationException($"Thread {request.ThreadId} does not exist.");

			Comment comment;

			if (request.ParentCommentId is null)
				comment = Comment.CreateTopLevel(request.Body, request.ThreadId, request.AuthorId);
			else
			{
				// Load only the parent's Depth, not the whole comment or thread tree
				var parentDepth = await _context.Comments
					.Where(c => c.Id == request.ParentCommentId && c.ThreadId == request.ThreadId)
					.Select(c => (int?)c.Depth)
					.FirstOrDefaultAsync(token);

				if (parentDepth is null)
					throw new InvalidOperationException(
						$"Parent comment {request.ParentCommentId} does not exist in this thread.");

				comment = Comment.CreateReply(
					request.Body, request.ThreadId, request.AuthorId,
					request.ParentCommentId.Value, parentDepth.Value);
			}

			_context.Comments.Add(comment);

			// The comment and the thread's counter are saved together or not at all.
			await using (var transaction = await _context.Database.BeginTransactionAsync(token))
			{
				await _context.SaveChangesAsync(token);

				// The database adds one to the current value. Loading the thread, adding one here and
				// saving it would fail whenever two people comment at the same moment.
				var now = DateTime.UtcNow;
				await _context.Threads
					.Where(t => t.Id == request.ThreadId)
					.ExecuteUpdateAsync(update => update
						.SetProperty(t => t.CommentCount, t => t.CommentCount + 1)
						.SetProperty(t => t.LastActivityAt, now)
						.SetProperty(t => t.UpdatedAt, now), token);

				await transaction.CommitAsync(token);
			}

			_backgroundJobClient.Enqueue<ContentScoringJob>(job =>
				job.Handle(comment.Id, ContentType.Comment, comment.Body));

			_backgroundJobClient.Enqueue<EmbedContentJob>(job =>
				job.Handle(comment.Id, EmbeddingContentType.Comment));

			return new CreateCommandResponse(comment.Id, comment.ThreadId, comment.ParentCommentId, comment.Depth);
		}
	}
}
