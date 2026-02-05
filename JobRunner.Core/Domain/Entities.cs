using System.ComponentModel.DataAnnotations;

namespace JobRunner.Core.Domain;

public sealed class Queue
{
    public Guid Id { get; set; } = Guid.NewGuid();
    [MaxLength(128)] public string Name { get; set; } = default!;
    public bool IsPaused { get; set; }
    public int MaxConcurrency { get; set; } = 5;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class RetryPolicy
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int BaseDelaySeconds { get; set; } = 10;
    public int MaxDelaySeconds { get; set; } = 600;
    public double JitterPercent { get; set; } = 0.15; // 15%
}

public sealed class Job
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid QueueId { get; set; }
    public Queue Queue { get; set; } = default!;

    [MaxLength(128)] public string Handler { get; set; } = default!;
    public string PayloadJson { get; set; } = "{}";

    [MaxLength(128)] public string? IdempotencyKey { get; set; }

    public JobState State { get; set; } = JobState.Queued;

    public int Priority { get; set; } = 0;

    public DateTimeOffset ScheduledAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset NextRunAt { get; set; } = DateTimeOffset.UtcNow;

    public int Attempt { get; set; } = 0;
    public int MaxAttempts { get; set; } = 5;

    public Guid? RetryPolicyId { get; set; }
    public RetryPolicy? RetryPolicy { get; set; }

    [MaxLength(64)] public string CorrelationId { get; set; } = Guid.NewGuid().ToString("N");

    // Lease fields (locking)
    [MaxLength(128)] public string? LeaseOwner { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }

    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class JobRun
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public Job Job { get; set; } = default!;

    public int AttemptNumber { get; set; }

    [MaxLength(128)] public string WorkerId { get; set; } = default!;
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? FinishedAt { get; set; }
    public RunStatus? Status { get; set; }

    [MaxLength(256)] public string? ErrorType { get; set; }
    [MaxLength(2000)] public string? ErrorMessage { get; set; }
    public string? StackTrace { get; set; }
    public int? DurationMs { get; set; }
}

public sealed class DeadLetterItem
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid JobId { get; set; }
    public Job Job { get; set; } = default!;

    public DateTimeOffset DeadLetteredAt { get; set; } = DateTimeOffset.UtcNow;
    [MaxLength(512)] public string Reason { get; set; } = default!;

    [MaxLength(256)] public string? LastErrorType { get; set; }
    [MaxLength(2000)] public string? LastErrorMessage { get; set; }

    public string SnapshotJson { get; set; } = "{}";
}