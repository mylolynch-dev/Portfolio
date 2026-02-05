using JobRunner.Core.Domain;

namespace JobRunner.Web.ViewModels;

public sealed class JobDetailsVm
{
    public Guid Id { get; init; }
    public string QueueName { get; init; } = "";
    public JobState State { get; init; }
    public string Handler { get; init; } = "";
    public string PayloadJson { get; init; } = "";
    public int Priority { get; init; }
    public int Attempt { get; init; }
    public int MaxAttempts { get; init; }
    public DateTimeOffset ScheduledAt { get; init; }
    public DateTimeOffset NextRunAt { get; init; }
    public string CorrelationId { get; init; } = "";
    public string? LeaseOwner { get; init; }
    public DateTimeOffset? LeaseUntil { get; init; }

    public List<JobRunVm> Runs { get; init; } = new();
}

public sealed class JobRunVm
{
    public int AttemptNumber { get; init; }
    public string WorkerId { get; init; } = "";
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? FinishedAt { get; init; }
    public RunStatus? Status { get; init; }
    public int? DurationMs { get; init; }
    public string? ErrorType { get; init; }
    public string? ErrorMessage { get; init; }
}