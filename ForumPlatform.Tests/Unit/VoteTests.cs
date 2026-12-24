using ForumPlatform.Reputation.Domain.Entities;
using ForumPlatform.Reputation.Domain.Scoring;

namespace ForumPlatform.Tests.Unit
{
	public class VoteTests
	{
		[Theory]
		[InlineData(-50)]
		[InlineData(0)]
		public void Voter_without_reputation_has_the_base_weight(int reputation)
			=> Assert.Equal(1.0m, VoteWeightCalculator.CalculateWeight(reputation));

		[Fact]
		public void Weight_grows_with_reputation_but_never_passes_the_cap()
		{
			Assert.True(VoteWeightCalculator.CalculateWeight(100) > VoteWeightCalculator.CalculateWeight(10));
			Assert.Equal(5.0m, VoteWeightCalculator.CalculateWeight(1_000_000));
		}

		[Fact]
		public void Changing_a_vote_flips_its_contribution_and_takes_the_new_weight()
		{
			var vote = Vote.Cast(Guid.NewGuid(), Guid.NewGuid(), ContentType.Thread, VoteValue.Upvote, 1.5m);

			vote.ChangeVote(VoteValue.Downvote, 2m);

			Assert.Equal(-2m, vote.SignedWeight);
		}
	}
}
