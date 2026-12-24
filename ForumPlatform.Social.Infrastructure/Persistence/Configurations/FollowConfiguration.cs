using ForumPlatform.Social.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ForumPlatform.Social.Infrastructure.Persistence.Configurations
{
	public class FollowConfiguration : IEntityTypeConfiguration<Follow>
	{
		public void Configure(EntityTypeBuilder<Follow> builder)
		{
			builder.HasKey(f => f.Id);

			builder.Property(f => f.FollowerId).IsRequired();
			builder.Property(f => f.FolloweeId).IsRequired();
			builder.Property(f => f.CreatedAt).IsRequired();

			builder.HasIndex(f => new { f.FollowerId, f.FolloweeId }).IsUnique();
			builder.HasIndex(f => f.FolloweeId); // "who follows X": notification fan-out and counts

			builder.ToTable("Follows");
		}
	}
}
