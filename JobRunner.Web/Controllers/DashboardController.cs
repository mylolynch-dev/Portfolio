using JobRunner.Core.Data;
using JobRunner.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobRunner.Web.Controllers;

public sealed class DashboardController : Controller
{
    private readonly JobRunnerDbContext _db;
    public DashboardController(JobRunnerDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var queues = await _db.Queues.OrderBy(q => q.Name).ToListAsync();

        var jobs = await _db.Jobs.AsNoTracking()
            .Include(j => j.Queue)
            .OrderByDescending(j => j.CreatedAt)
            .Take(50)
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

        var dlq = await _db.DeadLetters.AsNoTracking()
            .OrderByDescending(d => d.DeadLetteredAt)
            .Take(50)
            .Select(d => new DeadLetterRowVm
            {
                JobId = d.JobId,
                Reason = d.Reason,
                DeadLetteredAt = d.DeadLetteredAt
            })
            .ToListAsync();

        return View(new DashboardVm
        {
            Queues = queues,
            Jobs = jobs,
            DeadLetters = dlq
        });
    }
}