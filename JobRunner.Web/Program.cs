using JobRunner.Core.Data;
using JobRunner.Core.Domain;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

builder.Services.AddDbContext<JobRunnerDbContext>(opt =>
{
    opt.UseSqlServer(builder.Configuration.GetConnectionString("JobRunnerDb"));
});

var app = builder.Build();

app.UseStaticFiles();
app.UseRouting();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Dashboard}/{action=Index}/{id?}"
);

// --- Keep your minimal API endpoints (enqueue, replay, pause/resume) ---

app.MapPost("/api/jobs/enqueue", async (JobRunnerDbContext db, EnqueueRequest req) =>
{
    var queue = await db.Queues.FirstOrDefaultAsync(q => q.Name == req.Queue)
        ?? new Queue { Name = req.Queue };

    if (db.Entry(queue).State == EntityState.Detached)
        db.Queues.Add(queue);

    if (!string.IsNullOrWhiteSpace(req.IdempotencyKey))
    {
        var existing = await db.Jobs.FirstOrDefaultAsync(j => j.IdempotencyKey == req.IdempotencyKey);
        if (existing is not null)
            return Results.Ok(new { jobId = existing.Id, deduped = true });
    }

    var now = DateTimeOffset.UtcNow;
    var scheduled = req.ScheduledAt ?? now;

    var job = new Job
    {
        Queue = queue,
        Handler = req.Handler,
        PayloadJson = req.PayloadJson ?? "{}",
        IdempotencyKey = string.IsNullOrWhiteSpace(req.IdempotencyKey) ? null : req.IdempotencyKey,
        Priority = req.Priority,
        ScheduledAt = scheduled,
        NextRunAt = scheduled > now ? scheduled : now,
        MaxAttempts = req.MaxAttempts <= 0 ? 5 : req.MaxAttempts,
        CorrelationId = string.IsNullOrWhiteSpace(req.CorrelationId) ? Guid.NewGuid().ToString("N") : req.CorrelationId,
        State = JobState.Queued,
        UpdatedAt = now,
        CreatedAt = now
    };

    db.Jobs.Add(job);
    await db.SaveChangesAsync();

    return Results.Ok(new { jobId = job.Id, deduped = false });
});

app.MapPost("/api/dlq/{jobId:guid}/replay", async (JobRunnerDbContext db, Guid jobId) =>
{
    var job = await db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId);
    if (job is null) return Results.NotFound();

    if (job.State != JobState.DeadLettered)
        return Results.BadRequest(new { error = "Job is not dead-lettered." });

    job.State = JobState.Queued;
    job.Attempt = 0;
    job.LeaseOwner = null;
    job.LeaseUntil = null;
    job.NextRunAt = DateTimeOffset.UtcNow;
    job.UpdatedAt = DateTimeOffset.UtcNow;

    var dlq = await db.DeadLetters.FirstOrDefaultAsync(d => d.JobId == jobId);
    if (dlq is not null) db.DeadLetters.Remove(dlq);

    await db.SaveChangesAsync();
    return Results.Ok(new { replayed = true });
});

app.MapPost("/api/queues/{queueName}/pause", async (JobRunnerDbContext db, string queueName) =>
{
    var q = await db.Queues.FirstOrDefaultAsync(x => x.Name == queueName);
    if (q is null) return Results.NotFound();
    q.IsPaused = true;
    await db.SaveChangesAsync();
    return Results.Ok();
});

app.MapPost("/api/queues/{queueName}/resume", async (JobRunnerDbContext db, string queueName) =>
{
    var q = await db.Queues.FirstOrDefaultAsync(x => x.Name == queueName);
    if (q is null) return Results.NotFound();
    q.IsPaused = false;
    await db.SaveChangesAsync();
    return Results.Ok();
});

app.Run();

record EnqueueRequest(
    string Handler,
    string Queue,
    string? PayloadJson,
    int Priority,
    int MaxAttempts,
    string? IdempotencyKey,
    string? CorrelationId,
    DateTimeOffset? ScheduledAt
);