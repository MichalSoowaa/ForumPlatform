using MediatR;
using System;
using System.Collections.Generic;
using System.Text;

namespace ForumPlatform.Social.Application.Follows.GetFollowStats
{
	public record GetFollowStatsQuery(Guid UserId, Guid? ViewerId) : IRequest<FollowStats>;

	public record FollowStats(int FollowerCount, int FollowingCount, bool IsFollowing);
}
