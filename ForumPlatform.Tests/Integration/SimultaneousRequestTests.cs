using System.Net;
using System.Net.Http.Json;
using ForumPlatform.Forum.Infrastructure.Persistance;
using ForumPlatform.Reputation.Domain.Scoring;
using ForumPlatform.Reputation.Infrastructure.Persistence;
using ForumPlatform.Users.Infrastructure.Persistance;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ForumPlatform.Tests.Integration
{
	/// <summary>
	/// Many people act on the same thread at the same moment. Nothing may be lost or fail.
	/// </summary>
	[Collection("app")]
	public class SimultaneousRequestTests(ForumApp app)
	{
		private const int People = 12;

		[Fact]
		public async Task All_comments_are_saved_and_counted()
		{
			var (_, threadId) = await NewThreadAsync();
			var users = await NewUsersAsync();

			var responses = await Task.WhenAll(users.Select(u =>
				u.Client.PostAsJsonAsync("/comments", new { body = "A comment", threadId })));

			Assert.All(responses, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));

			await using var scope = app.Services.CreateAsyncScope();
			var db = scope.ServiceProvider.GetRequiredService<ForumDbContext>();
			Assert.Equal(People, await db.Comments.CountAsync(c => c.ThreadId == threadId));
			Assert.Equal(People, (await db.Threads.SingleAsync(t => t.Id == threadId)).CommentCount);
		}

		[Fact]
		public async Task All_votes_count_towards_the_score_and_the_author()
		{
			var (author, threadId) = await NewThreadAsync();
			var automaticScore = await WaitForAutomaticScoreAsync(threadId);
			var voters = await NewUsersAsync();

			var responses = await Task.WhenAll(voters.Select(v => VoteAsync(v, threadId, "Upvote")));

			Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode, r.StatusCode.ToString()));

			// New users have no reputation, so each of their votes weighs exactly 1.
			var expected = FinalScoreCalculator.Calculate(automaticScore, People, 0);

			await using var scope = app.Services.CreateAsyncScope();
			var thread = await scope.ServiceProvider.GetRequiredService<ForumDbContext>()
				.Threads.SingleAsync(t => t.Id == threadId);
			var user = await scope.ServiceProvider.GetRequiredService<UserDbContext>()
				.Users.SingleAsync(u => u.Id == author.Id);

			Assert.Equal(expected, thread.FinalScore, 3);
			Assert.Equal(People, user.TotalReputation);
			Assert.Equal(thread.FinalScore, user.QualityIndicator, 3); // the author's only post
		}

		[Fact]
		public async Task A_double_click_counts_as_one_vote()
		{
			var (author, threadId) = await NewThreadAsync();
			var voter = await app.NewUserAsync();

			var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => VoteAsync(voter, threadId, "Upvote")));

			Assert.Single(responses, r => r.IsSuccessStatusCode);
			Assert.DoesNotContain(responses, r => r.StatusCode == HttpStatusCode.InternalServerError);

			await using var scope = app.Services.CreateAsyncScope();
			var user = await scope.ServiceProvider.GetRequiredService<UserDbContext>()
				.Users.SingleAsync(u => u.Id == author.Id);
			Assert.Equal(1m, user.TotalReputation);
		}

		[Fact]
		public async Task Opening_a_thread_twice_at_once_records_one_visit()
		{
			var (reader, threadId) = await NewThreadAsync();

			var responses = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ =>
				reader.Client.PostAsync($"/threads/{threadId}/visit", null)));

			Assert.All(responses, r => Assert.True(r.IsSuccessStatusCode, r.StatusCode.ToString()));

			await using var scope = app.Services.CreateAsyncScope();
			var db = scope.ServiceProvider.GetRequiredService<ForumDbContext>();
			Assert.Equal(1, await db.ThreadVisits.CountAsync(v => v.ThreadId == threadId));
		}

		private async Task<(TestUser Author, Guid ThreadId)> NewThreadAsync()
		{
			var author = await app.NewUserAsync();
			return (author, await app.NewThreadAsync(author, await app.NewSubforumAsync(author)));
		}

		private Task<TestUser[]> NewUsersAsync()
			=> Task.WhenAll(Enumerable.Range(0, People).Select(_ => app.NewUserAsync()));

		private static Task<HttpResponseMessage> VoteAsync(TestUser voter, Guid threadId, string value)
			=> voter.Client.PostAsJsonAsync("/votes", new { contentId = threadId, contentType = "Thread", value });

		/// <summary>The automatic score is calculated by a background job shortly after posting.</summary>
		private async Task<decimal> WaitForAutomaticScoreAsync(Guid threadId)
		{
			for (var i = 0; i < 150; i++)
			{
				await using var scope = app.Services.CreateAsyncScope();
				var assessment = await scope.ServiceProvider.GetRequiredService<ReputationDbContext>()
					.QualityAssessments.FirstOrDefaultAsync(q => q.ContentId == threadId);

				if (assessment?.HeuristicScore is { } score)
					return score;

				await Task.Delay(200);
			}

			throw new TimeoutException("The background job did not score the thread within 30 seconds.");
		}
	}
}
