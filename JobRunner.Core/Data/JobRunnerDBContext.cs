using JobRunner.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace JobRunner.Core.Data;

public sealed class JobRunnerDbContext : DbContext
{
    public JobRunnerDbContext(DbContextOptions<JobRunnerDbContext> options) : base(options) { }

    public DbSet<Job> Jobs => Set<Job>();
    public DbSet<JobRun> JobRuns => Set<JobRun>();
    public DbSet<Queue> Queues => Set<Queue>();
    public DbSet<RetryPolicy> RetryPolicies => Set<RetryPolicy>();
    public DbSet<DeadLetterItem> DeadLetters => Set<DeadLetterItem>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Queue>()
            .HasIndex(q => q.Name)
            .IsUnique();

        mb.Entity<Job>()
            .HasIndex(j => new { j.State, j.QueueId, j.NextRunAt });

        mb.Entity<Job>()
            .HasIndex(j => j.IdempotencyKey)
            .IsUnique()
            .HasFilter("[IdempotencyKey] IS NOT NULL");

        mb.Entity<JobRun>()
            .HasIndex(r => new { r.JobId, r.AttemptNumber });

        mb.Entity<Job>()
            .Property(j => j.UpdatedAt)
            .IsConcurrencyToken();

        base.OnModelCreating(mb);
    }
}