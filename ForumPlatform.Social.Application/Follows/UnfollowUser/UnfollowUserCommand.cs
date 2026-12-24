using MediatR;
using System;
using System.Collections.Generic;
using System.Text;

namespace ForumPlatform.Social.Application.Follows.UnfollowUser
{
	public record UnfollowUserCommand(Guid FollowerId, Guid FolloweeId) : IRequest<bool>;
}
