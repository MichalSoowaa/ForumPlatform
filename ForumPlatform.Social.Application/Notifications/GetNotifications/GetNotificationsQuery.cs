using MediatR;

namespace ForumPlatform.Social.Application.Notifications.GetNotifications
{
	public record GetNotificationsQuery(Guid RecipientId, bool UnreadOnly, int Limit) : IRequest<List<NotificationItem>>;

	public record NotificationItem(
		Guid Id, string Type, string ActorUsername,
		Guid? ThreadId, string? ThreadTitle, Guid? CommentId,
		DateTime CreatedAt, bool IsRead);
}
