using ForumPlatform.Social.Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace ForumPlatform.Social.Application.Notifications.GetNotifications
{
	public class GetNotificationsQueryHandler : IRequestHandler<GetNotificationsQuery, List<NotificationItem>>
	{
		private readonly SocialDbContext _db;

		public GetNotificationsQueryHandler(SocialDbContext db) => _db = db;

		public async Task<List<NotificationItem>> Handle(GetNotificationsQuery request, CancellationToken ct)
		{
			var query = _db.Notifications.Where(n => n.RecipientId == request.RecipientId);

			if (request.UnreadOnly)
				query = query.Where(n => n.ReadAt == null);

			var rows = await query
				.OrderByDescending(n => n.CreatedAt)
				.ThenBy(n => n.Id)
				.Take(request.Limit)
				.ToListAsync(ct);

			return rows
				.Select(n => new NotificationItem(
					n.Id, n.Type.ToString(), n.ActorUsername,
					n.ThreadId, n.ThreadTitle, n.CommentId,
					n.CreatedAt, n.ReadAt != null))
				.ToList();
		}
	}
}
