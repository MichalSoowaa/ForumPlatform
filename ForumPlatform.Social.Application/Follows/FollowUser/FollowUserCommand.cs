using MediatR;
using System;
using System.Collections.Generic;
using System.Text;

namespace ForumPlatform.Social.Application.Follows.FollowUser
{
	public record FollowUserCommand(Guid FollowerId, Guid FolloweeId) : IRequest<FollowUserResult>;

	/// <param name="Created">False when the user was already following (the call is idempotent).</param>
	public record FollowUserResult(bool Created);
}
