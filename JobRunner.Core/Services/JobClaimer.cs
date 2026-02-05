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
    ORDER BY j.Priority DESC, j.NextRunAt ASC, j.CreatedAt ASC
)
UPDATE Jobs
SET State = @running,
    LeaseOwner = @workerId,
    LeaseUntil = @leaseUntil,
    UpdatedAt = @now
OUTPUT INSERTED.Id
WHERE Id IN (SELECT Id FROM cte);
";

        // 1) Claim via EF connection, but use ADO to read scalar (safe + no composition)
        var conn = (SqlConnection)_db.Database.GetDbConnection();
        if (conn.State != System.Data.ConnectionState.Open)
            await conn.OpenAsync(ct);

        await using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.CommandType = System.Data.CommandType.Text;

        // IMPORTANT: add parameters directly to THIS SqlCommand (consistent provider types)
        cmd.Parameters.Add(new SqlParameter("@queued", System.Data.SqlDbType.Int) { Value = (int)JobState.Queued });
        cmd.Parameters.Add(new SqlParameter("@retrying", System.Data.SqlDbType.Int) { Value = (int)JobState.Retrying });
        cmd.Parameters.Add(new SqlParameter("@running", System.Data.SqlDbType.Int) { Value = (int)JobState.Running });
        cmd.Parameters.Add(new SqlParameter("@canceled", System.Data.SqlDbType.Int) { Value = (int)JobState.Canceled });

        cmd.Parameters.Add(new SqlParameter("@now", System.Data.SqlDbType.DateTimeOffset) { Value = now });
        cmd.Parameters.Add(new SqlParameter("@leaseUntil", System.Data.SqlDbType.DateTimeOffset) { Value = leaseUntil });
        cmd.Parameters.Add(new SqlParameter("@workerId", System.Data.SqlDbType.NVarChar, 200) { Value = workerId });

        var result = await cmd.ExecuteScalarAsync(ct);
        if (result is null || result is DBNull) return null;

        var jobId = (Guid)result;

        // 2) Load the job normally (Include is fine here)
        return await _db.Set<Job>()
            .AsNoTracking()
            .Include(j => j.Queue)
            .FirstOrDefaultAsync(j => j.Id == jobId, ct);
    }
}