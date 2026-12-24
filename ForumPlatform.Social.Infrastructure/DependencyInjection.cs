using ForumPlatform.Social.Infrastructure.Persistence;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace ForumPlatform.Social.Infrastructure
{
	public static class DependencyInjection
	{
		public static IServiceCollection AddSocialInfrastructure(
			this IServiceCollection services, IConfiguration configuration)
		{
			var connectionString = configuration.GetConnectionString("Postgres")
				?? throw new InvalidOperationException("Missing ConnectionStrings:Postgres.");

			services.AddDbContext<SocialDbContext>(options => options.UseNpgsql(connectionString));

			return services;
		}
	}
}
