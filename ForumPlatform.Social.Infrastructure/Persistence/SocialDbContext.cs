using ForumPlatform.Social.Domain;
using ForumPlatform.Social.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Text;

namespace ForumPlatform.Social.Infrastructure.Persistence
{
	public class SocialDbContext : DbContext
	{
		public DbSet<Notification> Notifications { get; set; } = null!;
		public DbSet<Follow> Follows { get; set; } = null!;

		public SocialDbContext(DbContextOptions<SocialDbContext> options)
			: base(options) { }

		protected override void OnModelCreating(ModelBuilder modelBuilder)
		{
			base.OnModelCreating(modelBuilder);

			modelBuilder.ApplyConfiguration(new FollowConfiguration());
			modelBuilder.ApplyConfiguration(new NotificationConfiguration());

			foreach (var entity in modelBuilder.Model.GetEntityTypes())
			{
				if (entity.GetSchema() is null)
					entity.SetSchema("social");
			}
		}
	}
}
