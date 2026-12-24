using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace ForumPlatform.Tests.Integration
{
	[Collection("app")]
	public class BasicFlowTests(ForumApp app)
	{
		[Fact]
		public async Task A_user_can_post_a_thread_and_a_comment_and_read_them_back()
		{
			var user = await app.NewUserAsync();
			var subforumId = await app.NewSubforumAsync(user);
			var threadId = await app.NewThreadAsync(user, subforumId);

			var comment = await user.Client.PostAsJsonAsync("/comments", new { body = "First comment", threadId });
			Assert.Equal(HttpStatusCode.Created, comment.StatusCode);

			// Reading does not require an account.
			var thread = await app.CreateClient().GetFromJsonAsync<JsonElement>($"/threads/{threadId}");

			Assert.Equal(user.Name, thread.GetProperty("author").GetString());
			Assert.Equal("First comment", Assert.Single(thread.GetProperty("comments").EnumerateArray().ToList())
				.GetProperty("content").GetString());
		}

		[Fact]
		public async Task Posting_requires_an_account()
		{
			var response = await app.CreateClient().PostAsJsonAsync("/threads",
				new { title = "A test thread", body = "text", subforumId = Guid.NewGuid() });

			Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
		}
	}
}
