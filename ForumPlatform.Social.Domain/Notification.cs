using ForumPlatform.Shared;
using System;
using System.Collections.Generic;
using System.Text;

namespace ForumPlatform.Social.Domain
{
	public enum NotificationType
	{
		NewFollower,
		FollowedUserPostedThread,
		CommentOnYourThread,
		ReplyToYourComment,
	}

	/// <summary>
	/// One inbox item. Not an aggregate root: per-user derived data that is never shared or
	/// contested, so it needs neither soft delete nor concurrency control.
	/// ActorUsername and ThreadTitle are snapshots taken at creation, so listing the inbox
	/// never needs to query other modules.
	/// </summary>
	public class Notification : Entity<Guid>
	{
		public Guid RecipientId { get; private set; }
		public NotificationType Type { get; private set; }
		public Guid ActorId { get; private set; }
		public string ActorUsername { get; private set; } = null!;
		public Guid? ThreadId { get; private set; }
		public string? ThreadTitle { get; private set; }
		public Guid? CommentId { get; private set; }
		public DateTime? ReadAt { get; private set; }

		private Notification() { }

		public static Notification NewFollower(Guid recipientId, Guid actorId, string actorUsername)
			=> Build(NotificationType.NewFollower, recipientId, actorId, actorUsername,
				threadId: null, threadTitle: null, commentId: null);

		public static Notification FollowedUserPostedThread(
			Guid recipientId, Guid actorId, string actorUsername, Guid threadId, string threadTitle)
				=> Build(NotificationType.FollowedUserPostedThread, recipientId, actorId, actorUsername, threadId, threadTitle, null);

		public static Notification CommentOnYourThread(
			Guid recipientId, Guid actorId, string actorUsername, Guid threadId, string threadTitle, Guid commentId)
				=> Build(NotificationType.CommentOnYourThread, recipientId, actorId, actorUsername, threadId, threadTitle, commentId);

		public static Notification ReplyToYourComment(
			Guid recipientId, Guid actorId, string actorUsername, Guid threadId, string threadTitle, Guid commentId)
				=> Build(NotificationType.ReplyToYourComment, recipientId, actorId, actorUsername, threadId, threadTitle, commentId);

		public void MarkRead(DateTime now) => ReadAt ??= now;

		public static Notification Build(
			NotificationType type, Guid recipientId, Guid actorId, string actorUsername,
			Guid? threadId, string? threadTitle, Guid? commentId)
		{
			if (recipientId == actorId)
				throw new ArgumentException(
					"A user is never notified about their own actions.", nameof(recipientId));

			return new Notification
			{
				Id = Guid.NewGuid(),
				RecipientId = recipientId,
				Type = type,
				ActorId = actorId,
				ActorUsername = actorUsername,
				ThreadId = threadId,
				ThreadTitle = threadTitle,
				CommentId = commentId,
			};
		}
	}
}
