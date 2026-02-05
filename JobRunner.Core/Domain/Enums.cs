namespace JobRunner.Core.Domain;

public enum JobState
{
    Queued = 0,
    Running = 1,
    Succeeded = 2,
    Failed = 3,
    Retrying = 4,
    DeadLettered = 5,
    Canceled = 6
}

public enum RunStatus
{
    Succeeded = 0,
    Failed = 1
}