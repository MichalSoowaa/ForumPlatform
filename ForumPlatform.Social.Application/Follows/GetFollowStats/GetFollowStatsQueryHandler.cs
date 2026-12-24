using ForumPlatform.Social.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ForumPlatform.Social.Application.Follows.GetFollowStats
{
	public class GetFollowStatsQueryHandler : IRequestHandler<GetFollowStatsQuery, FollowStats>
	{
		private readonly SocialDbContext _db;

		public GetFollowStatsQueryHandler(SocialDbContext db) => _db = db;

		public async Task<FollowStats> Handle(GetFollowStatsQuery request, CancellationToken ct)
		{
			var followers = await _db.Follows.CountAsync(f => f.FolloweeId == request.UserId, ct);
			var following = await _db.Follows.CountAsync(f => f.FollowerId == request.UserId, ct);

			var isFollowing = request.ViewerId is { } viewerId
				&& await _db.Follows.AnyAsync(f => f.FollowerId == viewerId && f.FolloweeId == request.UserId, ct);

			return new FollowStats(followers, following, isFollowing);
		}
	}
}
