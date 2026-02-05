using JobRunner.Core.Data;
using JobRunner.Core.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobRunner.Web.Controllers;

public sealed class DeadLettersController : Controller
{
    private readonly JobRunnerDbContext _db;
    public DeadLettersController(JobRunnerDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var items = await _db.DeadLetters.AsNoTracking()
            .OrderByDescending(d => d.DeadLetteredAt)
            .Take(200)
            .ToListAsync();

        return View(items);
    }

    // Replay from MVC (calls same logic as minimal API but inline)
    [HttpPost]
    public async Task<IActionResult> Replay(Guid jobId)
    {
        var job = await _db.Jobs.FirstOrDefaultAsync(j => j.Id == jobId);
        if (job is null) return NotFound();

        if (job.State != JobState.DeadLettered)
            return RedirectToAction("Index");

        job.State = JobState.Queued;
        job.Attempt = 0;
        job.LeaseOwner = null;
        job.LeaseUntil = null;
        job.NextRunAt = DateTimeOffset.UtcNow;
        job.UpdatedAt = DateTimeOffset.UtcNow;

        var dlq = await _db.DeadLetters.FirstOrDefaultAsync(d => d.JobId == jobId);
        if (dlq is not null) _db.DeadLetters.Remove(dlq);

        await _db.SaveChangesAsync();

        return RedirectToAction("Details", "Jobs", new { id = jobId });
    }
}