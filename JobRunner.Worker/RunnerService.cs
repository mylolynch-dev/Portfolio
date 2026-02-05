using System.Diagnostics;
using JobRunner.Core.Data;
using JobRunner.Core.Domain;
using JobRunner.Core.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace JobRunner.Worker;

public sealed class RunnerService : BackgroundService
{
    private readonly IServiceProvider _sp;
    private readonly IConfiguration _cfg;
    private readonly Random _rng = new();

    public RunnerService(IServiceProvider sp, IConfiguration cfg)
    {
        _sp = sp;
        _cfg = cfg;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var workerId = _cfg["Worker:WorkerId"] ?? "worker-1";
        var pollMs = int.TryParse(_cfg["Worker:PollMs"], out var pm) ? pm : 500;
        var leaseSeconds = int.TryParse(_cfg["Worker:LeaseSeconds"], out var ls) ? ls : 120;
        var maxParallel = int.TryParse(_cfg["Worker:MaxParallel"], out var mp) ? mp : 5;

        using var sem = new SemaphoreSlim(maxParallel);

        while (!stoppingToken.IsCancellationRequested)
        {
            await sem.WaitAsync(stoppingToken);

            _ = Task.Run(async () =>
            {
                try
                {
                    using var scope = _sp.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<JobRunnerDbContext>();

                    var claimer = new JobClaimer(db);
                    var job = await claimer.ClaimNextAsync(workerId, TimeSpan.FromSeconds(leaseSeconds), stoppingToken);

                    Console.WriteLine(job is null ? "[poll] no job" : $"[claim] {job.Id}");


                    if (job is null)
                    {
                        await Task.Delay(pollMs, stoppingToken);
                        return;
                    }

                    await ProcessJobAsync(db, job, workerId, stoppingToken);
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    Console.WriteLine($"[worker] loop error: {ex}");
                    await Task.Delay(500, stoppingToken);
                }
                finally
                {
                    sem.Release();
                }
            }, stoppingToken);
        }
    }

    private async Task ProcessJobAsync(JobRunnerDbContext db, Job claimed, string workerId, CancellationToken ct)
    {
        // Reload tracked entity for updates (claimer returned AsNoTracking row)
        var job = await db.Jobs.FirstAsync(j => j.Id == claimed.Id, ct);

        var run = new JobRun
        {
            JobId = job.Id,
            AttemptNumber = job.Attempt + 1,
            WorkerId = workerId,
            StartedAt = DateTimeOffset.UtcNow
        };
        db.JobRuns.Add(run);
        await db.SaveChangesAsync(ct);

        var sw = Stopwatch.StartNew();
        try
        {
            // Execute handler (MVP: demo handlers)
            await ExecuteHandlerAsync(job, ct);

            sw.Stop();
            run.FinishedAt = DateTimeOffset.UtcNow;
            run.Status = RunStatus.Succeeded;
            run.DurationMs = (int)sw.ElapsedMilliseconds;

            job.State = JobState.Succeeded;
            job.LeaseOwner = null;
            job.LeaseUntil = null;
            job.UpdatedAt = DateTimeOffset.UtcNow;

            await db.SaveChangesAsync(ct);
            Console.WriteLine($"[ok] job={job.Id} handler={job.Handler} corr={job.CorrelationId}");
        }
        catch (Exception ex)
        {
            sw.Stop();

            run.FinishedAt = DateTimeOffset.UtcNow;
            run.Status = RunStatus.Failed;
            run.DurationMs = (int)sw.ElapsedMilliseconds;
            run.ErrorType = ex.GetType().Name;
            run.ErrorMessage = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
            run.StackTrace = ex.ToString();

            job.Attempt += 1;
            job.LeaseOwner = null;
            job.LeaseUntil = null;
            job.UpdatedAt = DateTimeOffset.UtcNow;

            if (job.Attempt < job.MaxAttempts)
            {
                job.State = JobState.Retrying;

                // Backoff
                var policy = job.RetryPolicyId is null
                    ? null
                    : await db.RetryPolicies.FirstOrDefaultAsync(r => r.Id == job.RetryPolicyId, ct);

                var baseSec = policy?.BaseDelaySeconds ?? 10;
                var maxSec = policy?.MaxDelaySeconds ?? 600;
                var jitter = policy?.JitterPercent ?? 0.15;

                var delay = Backoff.ExponentialWithJitter(job.Attempt, baseSec, maxSec, jitter, _rng);
                job.NextRunAt = DateTimeOffset.UtcNow.Add(delay);

                await db.SaveChangesAsync(ct);
                Console.WriteLine($"[retry] job={job.Id} attempt={job.Attempt}/{job.MaxAttempts} next={job.NextRunAt:o}");
            }
            else
            {
                job.State = JobState.DeadLettered;

                db.DeadLetters.Add(new DeadLetterItem
                {
                    JobId = job.Id,
                    Reason = "MaxAttemptsExceeded",
                    LastErrorType = run.ErrorType,
                    LastErrorMessage = run.ErrorMessage,
                    SnapshotJson = job.PayloadJson
                });

                await db.SaveChangesAsync(ct);
                Console.WriteLine($"[dlq] job={job.Id} attempts={job.Attempt}/{job.MaxAttempts}");
            }
        }
    }

    private static async Task ExecuteHandlerAsync(Job job, CancellationToken ct)
    {
        // MVP demo:
        // - "echo": succeed
        // - "fail": always fail
        // - "sleep": sleep N ms from payload {"ms": 1000}
        if (job.Handler.Equals("echo", StringComparison.OrdinalIgnoreCase))
        {
            await Task.CompletedTask;
            return;
        }

        if (job.Handler.Equals("fail", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Intentional failure for testing.");
        }

        if (job.Handler.Equals("sleep", StringComparison.OrdinalIgnoreCase))
        {
            var ms = 500;
            try
            {
                var doc = System.Text.Json.JsonDocument.Parse(job.PayloadJson);
                if (doc.RootElement.TryGetProperty("ms", out var el) && el.TryGetInt32(out var parsed))
                    ms = parsed;
            }
            catch { /* ignore */ }

            await Task.Delay(ms, ct);
            return;
        }

        throw new NotSupportedException($"Unknown handler: {job.Handler}");
    }
}