using ForumPlatform.Shared;
using System;
using System.Collections.Generic;
using System.Text;

namespace ForumPlatform.Social.Domain
{
	public class Follow : Entity<Guid>
	{
		public Guid FollowerId { get; private set; }
		public Guid FolloweeId { get; private set; }

		private Follow() { }

		public static Follow Create(Guid followerId, Guid followeeId)
		{
			if (followerId == followeeId)
				throw new InvalidOperationException("You cannot follow yourself.");

			return new Follow { Id = Guid.NewGuid(), FollowerId = followerId, FolloweeId = followeeId };
		}
	}
}
