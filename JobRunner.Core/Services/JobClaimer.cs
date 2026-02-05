using JobRunner.Core.Domain;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace JobRunner.Core.Services;

public sealed class JobClaimer
{
    private readonly DbContext _db;

    public JobClaimer(DbContext db) => _db = db;

    public async Task<Job?> ClaimNextAsync(string workerId, TimeSpan leaseDuration, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var leaseUntil = now.Add(leaseDuration);

        // We claim 1 job: Queued or Retrying, due now, queue not paused, lease empty/expired.
        // Using READPAST to skip locked rows so multiple workers don't block each other.
        // UPDLOCK ensures we lock the selected row for update.
        var sql = @"
;WITH cte AS (
    SELECT TOP (1) j.Id
    FROM Jobs j WITH (ROWLOCK, READPAST, UPDLOCK)
    INNER JOIN Queues q ON q.Id = j.QueueId
    WHERE q.IsPaused = 0
      AND j.State IN (@queued, @retrying)
      AND j.NextRunAt <= @now
      AND (j.LeaseUntil IS NULL OR j.LeaseUntil < @now)
      AND j.State <> @canceled
    ORDER BY j.Priority DESC, j.NextRunAt ASC
)
UPDATE Jobs
SET State = @running,
    LeaseOwner = @workerId,
    LeaseUntil = @leaseUntil,
    UpdatedAt = @now
OUTPUT INSERTED.*
WHERE Id IN (SELECT Id FROM cte);
";

        var p = new[]
        {
            new SqlParameter("@queued", (int)JobState.Queued),
            new SqlParameter("@retrying", (int)JobState.Retrying),
            new SqlParameter("@running", (int)JobState.Running),
            new SqlParameter("@canceled", (int)JobState.Canceled),
            new SqlParameter("@now", now),
            new SqlParameter("@leaseUntil", leaseUntil),
            new SqlParameter("@workerId", workerId),
        };

        // We want the OUTPUT row mapped back to Job
        return await _db.Set<Job>()
            .FromSqlRaw(sql, p)
            .AsNoTracking()
            .FirstOrDefaultAsync(ct);
    }
}