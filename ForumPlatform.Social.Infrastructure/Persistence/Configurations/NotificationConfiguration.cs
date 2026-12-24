using ForumPlatform.Social.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForumPlatform.Social.Infrastructure.Persistence.Configurations
{
	public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
	{
		public void Configure(EntityTypeBuilder<Notification> builder)
		{
			builder.HasKey(n => n.Id);

			builder.Property(n => n.RecipientId).IsRequired();
			builder.Property(n => n.Type).IsRequired().HasConversion<string>().HasMaxLength(40);
			builder.Property(n => n.ActorId).IsRequired();
			builder.Property(n => n.ActorUsername).IsRequired().HasMaxLength(256);
			builder.Property(n => n.ThreadTitle).HasMaxLength(300);
			builder.Property(n => n.CreatedAt).IsRequired();

			// The inbox: one recipient's items, newest first.
			builder.HasIndex(n => new { n.RecipientId, n.CreatedAt })
				.IsDescending(false, true)
				.HasDatabaseName("IX_Notification_Inbox");

			// The badge is polled constantly and only ever counts unread rows.
			builder.HasIndex(n => n.RecipientId)
				.HasFilter("\"ReadAt\" IS NULL")
				.HasDatabaseName("IX_Notifications_Unread");

			builder.ToTable("Notifications");
		}
	}
}