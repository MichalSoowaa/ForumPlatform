namespace ForumPlatform.Reputation.Domain.Scoring
{
	/// <summary>
	/// Combines the automatic quality score with the community's votes.
	///
	/// The automatic score counts as a fixed amount of votes cast before anyone else, and real
	/// votes are added to it. With no votes the result is the automatic score. As votes
	/// accumulate, the community gradually takes over.
	///
	/// Every upvote pulls the score towards 1 and every downvote towards 0, so an upvote can
	/// never lower a score and a downvote can never raise it.
	/// </summary>
	public static class FinalScoreCalculator
	{
		/// <summary>
		/// How much vote weight the automatic score is worth. Higher means that early votes move
		/// the score less.
		/// </summary>
		private const decimal AutomaticScoreWeight = 10m;

		/// <param name="automaticScore">Quality assessment result, from 0 to 1.</param>
		/// <param name="weightedUpvotes">Sum of the weights of all upvotes.</param>
		/// <param name="weightedDownvotes">Sum of the weights of all downvotes.</param>
		public static decimal Calculate(decimal automaticScore, decimal weightedUpvotes, decimal weightedDownvotes)
		{
			return (AutomaticScoreWeight * automaticScore + weightedUpvotes)
				/ (AutomaticScoreWeight + weightedUpvotes + weightedDownvotes);
		}
	}
}
