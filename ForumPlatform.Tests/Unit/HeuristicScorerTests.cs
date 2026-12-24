using ForumPlatform.Reputation.Domain.Scoring;

namespace ForumPlatform.Tests.Unit
{
	public class HeuristicScorerTests
	{
		[Theory]
		[InlineData("- one\n- two\n- three")]
		[InlineData("* one\n* two\n* three")]
		[InlineData("1. one\n2. two\n3. three")]
		[InlineData("1) one\n2) two\n3) three")]
		public void Three_list_items_give_the_full_structure_score(string content)
			=> Assert.Equal(1.0m, HeuristicScorer.Score(content).StructureScore);

		[Theory]
		[InlineData("One paragraph - with a dash - and 2 * 3 in it.")]
		[InlineData("-5 degrees outside")]
		[InlineData("2026 was a good year")]
		public void Dashes_and_numbers_in_plain_text_are_not_list_items(string content)
			=> Assert.Equal(0m, HeuristicScorer.Score(content).StructureScore);

		[Fact]
		public void Shouting_lowers_the_score()
		{
			const string text = "this is a normal sentence with several words";

			Assert.True(HeuristicScorer.Score(text.ToUpperInvariant()).CombinedScore
				< HeuristicScorer.Score(text).CombinedScore);
		}
	}
}
