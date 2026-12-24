using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ForumPlatform.Forum.Infrastructure.Persistance;
using ForumPlatform.Reputation.Infrastructure.Persistence;
using ForumPlatform.Users.Infrastructure.Persistance;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace ForumPlatform.Tests.Integration
{
	/// <summary>
	/// The real API running in memory against a real, empty PostgreSQL database.
	///
	/// By default the database is a throwaway Docker container, so Docker must be running.
	/// Set TEST_POSTGRES to a connection string to use an existing server instead: each run
	/// creates its own database there and drops it afterwards.
	/// </summary>
	public class ForumApp : WebApplicationFactory<Program>, IAsyncLifetime
	{
		private PostgreSqlContainer? _container;
		private string? _serverConnection;
		private string _connection = "";

		public async Task InitializeAsync()
		{
			_serverConnection = Environment.GetEnvironmentVariable("TEST_POSTGRES");

			if (string.IsNullOrEmpty(_serverConnection))
			{
				_container = new PostgreSqlBuilder("pgvector/pgvector:pg16").Build();
				await _container.StartAsync();
				_connection = _container.GetConnectionString();
			}
			else
			{
				var database = $"forum_test_{Guid.NewGuid():N}";
				await ExecuteOnServerAsync($"CREATE DATABASE {database}");
				_connection = new NpgsqlConnectionStringBuilder(_serverConnection) { Database = database }.ConnectionString;
			}

			// Migrate before the app starts: Program.cs seeds roles on startup.
			await using (var users = new UserDbContext(
				new DbContextOptionsBuilder<UserDbContext>().UseNpgsql(_connection).Options))
				await users.Database.MigrateAsync();

			await using (var forum = new ForumDbContext(
				new DbContextOptionsBuilder<ForumDbContext>().UseNpgsql(_connection, o => o.UseVector()).Options))
				await forum.Database.MigrateAsync();

			await using (var reputation = new ReputationDbContext(
				new DbContextOptionsBuilder<ReputationDbContext>().UseNpgsql(_connection).Options))
				await reputation.Database.MigrateAsync();
		}

		protected override void ConfigureWebHost(IWebHostBuilder builder)
		{
			builder.UseSetting("ConnectionStrings:Postgres", _connection);
			builder.UseSetting("Jwt:SigningKey", "test-signing-key-that-is-long-enough-1234567890");
			builder.UseSetting("Jwt:Issuer", "tests");
			builder.UseSetting("Jwt:Audience", "tests");
			builder.UseSetting("Voyage:ApiKey", ""); // never call the embedding service from tests
		}

		/// <summary>Registers a new user and returns a client that is signed in as them.</summary>
		public async Task<TestUser> NewUserAsync()
		{
			var name = "u" + Guid.NewGuid().ToString("N")[..12];
			var client = CreateClient();

			var response = await client.PostAsJsonAsync("/auth/register", new
			{
				email = $"{name}@example.com",
				username = name,
				password = "password-123",
				passwordConfirm = "password-123",
			});
			response.EnsureSuccessStatusCode();

			var body = await response.Content.ReadFromJsonAsync<JsonElement>();
			client.DefaultRequestHeaders.Authorization =
				new AuthenticationHeaderValue("Bearer", body.GetProperty("token").GetString());

			return new TestUser(body.GetProperty("userId").GetGuid(), name, client);
		}

		/// <summary>Creates a subforum that is already approved, and returns its id.</summary>
		public async Task<Guid> NewSubforumAsync(TestUser owner)
		{
			var response = await owner.Client.PostAsJsonAsync("/subforums", new
			{
				name = "Subforum " + Guid.NewGuid().ToString("N")[..8],
				description = "A subforum used by the tests",
			});
			response.EnsureSuccessStatusCode();
			var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("subforumId").GetGuid();

			await using var scope = Services.CreateAsyncScope();
			var db = scope.ServiceProvider.GetRequiredService<ForumDbContext>();
			var subforum = await db.Subforums.SingleAsync(s => s.Id == id);
			subforum.Approve(owner.Id, ["test"]);
			await db.SaveChangesAsync();

			return id;
		}

		public async Task<Guid> NewThreadAsync(TestUser author, Guid subforumId, string body = "A plain test post.")
		{
			var response = await author.Client.PostAsJsonAsync("/threads",
				new { title = "A test thread", body, subforumId });
			response.EnsureSuccessStatusCode();
			return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("threadId").GetGuid();
		}

		async Task IAsyncLifetime.DisposeAsync()
		{
			await base.DisposeAsync(); // stops the app, including its background job workers

			if (_container is not null)
				await _container.DisposeAsync();
			else if (!string.IsNullOrEmpty(_serverConnection))
			{
				var database = new NpgsqlConnectionStringBuilder(_connection).Database;
				await ExecuteOnServerAsync($"DROP DATABASE IF EXISTS {database} WITH (FORCE)");
			}
		}

		private async Task ExecuteOnServerAsync(string sql)
		{
			await using var connection = new NpgsqlConnection(_serverConnection);
			await connection.OpenAsync();
			await using var command = new NpgsqlCommand(sql, connection);
			await command.ExecuteNonQueryAsync();
		}
	}

	public record TestUser(Guid Id, string Name, HttpClient Client);

	/// <summary>All integration tests share one app and one database, so each test creates its own data.</summary>
	[CollectionDefinition("app")]
	public class AppCollection : ICollectionFixture<ForumApp>;
}
