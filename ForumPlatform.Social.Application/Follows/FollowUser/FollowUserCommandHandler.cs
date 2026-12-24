using ForumPlatform.Social.Domain;
using ForumPlatform.Social.Infrastructure.Persistence;
using ForumPlatform.Users.Infrastructure.Persistance;
using Microsoft.EntityFrameworkCore;
using MediatR;

namespace ForumPlatform.Social.Application.Follows.FollowUser
{
	public class FollowUserCommandHandler : IRequestHandler<FollowUserCommand, FollowUserResult>
	{
		private readonly SocialDbContext _socialDb;
		private readonly UserDbContext _userDb;

		public FollowUserCommandHandler(SocialDbContext socialDb, UserDbContext userDb)
		{
			_socialDb = socialDb;
			_userDb = userDb;
		}

		public async Task<FollowUserResult> Handle(FollowUserCommand request, CancellationToken ct)
		{
			var follow = Follow.Create(request.FollowerId, request.FolloweeId); // rejects following yourself

			// TODO(module-boundaries): direct read of the Users schema, a known coupling shortcut.
			var usernames = await _userDb.Users
				.Where(u => u.Id == request.FollowerId || u.Id == request.FolloweeId)
				.ToDictionaryAsync(u => u.Id, u => u.UserName ?? "unknown", ct);

			if (!usernames.ContainsKey(request.FolloweeId))
				throw new InvalidOperationException("That user does not exist.");

			if (await FollowExistsAsync(request, ct))
				return new FollowUserResult(false);

			_socialDb.Follows.Add(follow);

			// Notify only the first time this person ever follows, so cycling follow/unfollow
			// cannot be used to spam someone.
			var alreadyNotified = await _socialDb.Notifications.AnyAsync(
				n => n.RecipientId == request.FolloweeId
				  && n.ActorId == request.FollowerId
				  && n.Type == NotificationType.NewFollower, ct);

			if (!alreadyNotified)
				_socialDb.Notifications.Add(Notification.NewFollower(
					request.FolloweeId, request.FollowerId,
					usernames.GetValueOrDefault(request.FollowerId, "unknown")));

			try
			{
				// The follow and its notification are saved in one transaction.
				await _socialDb.SaveChangesAsync(ct);
				return new FollowUserResult(true);
			}
			catch (DbUpdateException)
			{
				// A simultaneous request created the same follow (unique index): same outcome.
				_socialDb.ChangeTracker.Clear();

				if (await FollowExistsAsync(request, ct))
					return new FollowUserResult(false);

				throw;
			}
		}

		private Task<bool> FollowExistsAsync(FollowUserCommand request, CancellationToken ct)
			=> _socialDb.Follows.AnyAsync(
				f => f.FollowerId == request.FollowerId && f.FolloweeId == request.FolloweeId, ct);
	}
}
