using Microsoft.EntityFrameworkCore;

namespace ForumPlatform.Reputation.Application.Scoring
{
	public static class DatabaseLock
	{
		/// <summary>
		/// Makes requests that work on the same id take turns. The lock is held until the current
		/// transaction ends, and requests for other ids are not affected.
		///
		/// Needed where a value is calculated from other rows and then stored. Without it, a
		/// request that read older data can store its result last.
		/// </summary>
		public static Task WaitForTurnAsync(this DbContext db, Guid id, CancellationToken cancellationToken)
		{
			if (db.Database.CurrentTransaction is null)
				throw new InvalidOperationException("The lock only lasts as long as a transaction, so start one first.");

			return db.Database.ExecuteSqlAsync(
				$"SELECT pg_advisory_xact_lock(hashtextextended({id.ToString()}, 0))", cancellationToken);
		}
	}
}
