using ForumPlatform.Social.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ForumPlatform.Social.Application.Follows.UnfollowUser
{
	public class UnfollowUserCommandHandler : IRequestHandler<UnfollowUserCommand, bool>
	{
		private readonly SocialDbContext _db;

		public UnfollowUserCommandHandler(SocialDbContext db) => _db = db;

		public async Task<bool> Handle(UnfollowUserCommand request, CancellationToken ct)
		{
			// Idempotent: unfollowing someone you don't follow is not an error.
			var removed = await _db.Follows
				.Where(f => f.FollowerId == request.FollowerId && f.FolloweeId == request.FolloweeId)
				.ExecuteDeleteAsync(ct);

			return removed > 0;
		}
	}
}
