using JobRunner.Core.Data;
using JobRunner.Core.Domain;
using JobRunner.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobRunner.Web.Controllers;

public sealed class JobsController : Controller
{
    private readonly JobRunnerDbContext _db;
    public JobsController(JobRunnerDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(string? queue, JobState? state)
    {
        var q = _db.Jobs.AsNoTracking().Include(j => j.Queue).AsQueryable();

        if (!string.IsNullOrWhiteSpace(queue))
            q = q.Where(j => j.Queue.Name == queue);

        if (state is not null)
            q = q.Where(j => j.State == state);

        var rows = await q.OrderByDescending(j => j.CreatedAt)
            .Take(200)
            .Select(j => new JobRowVm
            {
                Id = j.Id,
                QueueName = j.Queue.Name,
                State = j.State,
                Handler = j.Handler,
                Attempt = j.Attempt,
                MaxAttempts = j.MaxAttempts,
                NextRunAt = j.NextRunAt,
                CorrelationId = j.CorrelationId
            })
            .ToListAsync();

        ViewBag.Queue = queue;
        ViewBag.State = state?.ToString();

        return View(rows);
    }

    [HttpGet]
    public async Task<IActionResult> Details(Guid id)
    {
        var job = await _db.Jobs.AsNoTracking()
            .Include(j => j.Queue)
            .FirstOrDefaultAsync(j => j.Id == id);

        if (job is null) return NotFound();

        var runs = await _db.JobRuns.AsNoTracking()
            .Where(r => r.JobId == id)
            .OrderByDescending(r => r.AttemptNumber)
            .Select(r => new JobRunVm
            {
                AttemptNumber = r.AttemptNumber,
                WorkerId = r.WorkerId,
                StartedAt = r.StartedAt,
                FinishedAt = r.FinishedAt,
                Status = r.Status,
                DurationMs = r.DurationMs,
                ErrorType = r.ErrorType,
                ErrorMessage = r.ErrorMessage
            })
            .ToListAsync();

        return View(new JobDetailsVm
        {
            Id = job.Id,
            QueueName = job.Queue.Name,
            State = job.State,
            Handler = job.Handler,
            PayloadJson = job.PayloadJson,
            Priority = job.Priority,
            Attempt = job.Attempt,
            MaxAttempts = job.MaxAttempts,
            ScheduledAt = job.ScheduledAt,
            NextRunAt = job.NextRunAt,
            CorrelationId = job.CorrelationId,
            LeaseOwner = job.LeaseOwner,
            LeaseUntil = job.LeaseUntil,
            Runs = runs
        });
    }

    // Admin action: cancel queued/retrying
    [HttpPost]
    public async Task<IActionResult> Cancel(Guid id)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == id);
        if (job is null) return NotFound();

        if (job.State is JobState.Queued or JobState.Retrying)
        {
            job.State = JobState.Canceled;
            job.LeaseOwner = null;
            job.LeaseUntil = null;
            job.UpdatedAt = DateTimeOffset.UtcNow;
            await _db.SaveChangesAsync();
        }

        return RedirectToAction("Details", new { id });
    }
}