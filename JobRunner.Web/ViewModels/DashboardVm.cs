using JobRunner.Core.Domain;

namespace JobRunner.Web.ViewModels;

public sealed class DashboardVm
{
    public List<Queue> Queues { get; init; } = new();
    public List<JobRowVm> Jobs { get; init; } = new();
    public List<DeadLetterRowVm> DeadLetters { get; init; } = new();
}

public sealed class JobRowVm
{
    public Guid Id { get; init; }
    public string QueueName { get; init; } = "";
    public JobState State { get; init; }
    public string Handler { get; init; } = "";
    public int Attempt { get; init; }
    public int MaxAttempts { get; init; }
    public DateTimeOffset NextRunAt { get; init; }
    public string CorrelationId { get; init; } = "";
}

public sealed class DeadLetterRowVm
{
    public Guid JobId { get; init; }
    public string Reason { get; init; } = "";
    public DateTimeOffset DeadLetteredAt { get; init; }
}