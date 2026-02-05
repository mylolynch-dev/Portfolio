using JobRunner.Core.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JobRunner.Web.Controllers;

public sealed class QueuesController : Controller
{
    private readonly JobRunnerDbContext _db;
    public QueuesController(JobRunnerDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var queues = await _db.Queues.AsNoTracking().OrderBy(q => q.Name).ToListAsync();
        return View(queues);
    }

    [HttpPost]
    public async Task<IActionResult> Pause(Guid id)
    {
        var q = await _db.Queues.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return NotFound();
        q.IsPaused = true;
        await _db.SaveChangesAsync();
        return RedirectToAction("Index");
    }

    [HttpPost]
    public async Task<IActionResult> Resume(Guid id)
    {
        var q = await _db.Queues.FirstOrDefaultAsync(x => x.Id == id);
        if (q is null) return NotFound();
        q.IsPaused = false;
        await _db.SaveChangesAsync();
        return RedirectToAction("Index");
    }
}