using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using ForumPlatform.Forum.Infrastructure.Persistance;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ForumPlatform.Tests.Integration
{
	/// <summary>One test for each bug that was found by hand and fixed.</summary>
	[Collection("app")]
	public class KnownBugTests(ForumApp app)
	{
		[Fact]
		public async Task A_reply_must_belong_to_the_same_thread_as_its_parent()
		{
			var user = await app.NewUserAsync();
			var subforumId = await app.NewSubforumAsync(user);
			var firstThread = await app.NewThreadAsync(user, subforumId);
			var secondThread = await app.NewThreadAsync(user, subforumId);
			var parentCommentId = await NewCommentAsync(user, firstThread);

			var inOtherThread = await user.Client.PostAsJsonAsync("/comments",
				new { body = "A reply", threadId = secondThread, parentCommentId });
			var inSameThread = await user.Client.PostAsJsonAsync("/comments",
				new { body = "A reply", threadId = firstThread, parentCommentId });

			Assert.Equal(HttpStatusCode.BadRequest, inOtherThread.StatusCode);
			Assert.Equal(HttpStatusCode.Created, inSameThread.StatusCode);
		}

		[Fact]
		public async Task A_new_comment_is_queued_for_search_under_its_own_id()
		{
			var user = await app.NewUserAsync();
			var threadId = await app.NewThreadAsync(user, await app.NewSubforumAsync(user));
			var commentId = await NewCommentAsync(user, threadId);

			await using var scope = app.Services.CreateAsyncScope();
			var db = scope.ServiceProvider.GetRequiredService<ForumDbContext>();
			var jobs = await db.Database.SqlQuery<int>(
				$"""
				SELECT count(*)::int AS "Value" FROM hangfire.job
				WHERE invocationdata::text LIKE '%EmbedContentJob%' AND arguments::text LIKE {"%" + commentId + "%"}
				""").SingleAsync();

			Assert.Equal(1, jobs);
		}

		[Theory]
		[InlineData(true, false)]
		[InlineData(false, true)]
		public async Task Registering_a_taken_email_or_username_is_a_normal_error(bool sameEmail, bool sameName)
		{
			var existing = await app.NewUserAsync();
			var other = "u" + Guid.NewGuid().ToString("N")[..12];

			var response = await app.CreateClient().PostAsJsonAsync("/auth/register", new
			{
				email = $"{(sameEmail ? existing.Name : other)}@example.com",
				username = sameName ? existing.Name : other,
				password = "password-123",
				passwordConfirm = "password-123",
			});

			Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
		}

		private static async Task<Guid> NewCommentAsync(TestUser user, Guid threadId)
		{
			var response = await user.Client.PostAsJsonAsync("/comments", new { body = "A comment", threadId });
			response.EnsureSuccessStatusCode();
			return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("commentId").GetGuid();
		}
	}
}
