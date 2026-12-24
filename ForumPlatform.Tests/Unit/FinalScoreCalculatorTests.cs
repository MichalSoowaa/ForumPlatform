using ForumPlatform.Reputation.Domain.Scoring;

namespace ForumPlatform.Tests.Unit
{
	public class FinalScoreCalculatorTests
	{
		[Fact]
		public void Without_votes_the_result_is_the_automatic_score()
			=> Assert.Equal(0.287m, FinalScoreCalculator.Calculate(0.287m, 0, 0));

		// The old formula raised a 0.287 post to 0.310 after three downvotes.
		[Theory]
		[InlineData(0.1)]
		[InlineData(0.287)]
		[InlineData(0.5)]
		[InlineData(0.9)]
		public void Every_upvote_raises_the_score_and_every_downvote_lowers_it(double automaticScore)
		{
			for (var up = 0; up <= 20; up++)
			for (var down = 0; down <= 20; down++)
			{
				var current = FinalScoreCalculator.Calculate((decimal)automaticScore, up, down);

				Assert.True(FinalScoreCalculator.Calculate((decimal)automaticScore, up + 1, down) > current);
				Assert.True(FinalScoreCalculator.Calculate((decimal)automaticScore, up, down + 1) < current);
			}
		}

		[Fact]
		public void Many_votes_outweigh_the_automatic_score()
			=> Assert.True(FinalScoreCalculator.Calculate(0.1m, 200, 0) > 0.95m);

		[Theory]
		[InlineData(0, 0, 1000)]
		[InlineData(1, 1000, 0)]
		public void Result_stays_between_0_and_1(int automaticScore, int up, int down)
			=> Assert.InRange(FinalScoreCalculator.Calculate(automaticScore, up, down), 0m, 1m);
	}
}
