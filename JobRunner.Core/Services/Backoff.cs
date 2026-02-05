namespace JobRunner.Core.Services;

public static class Backoff
{
    public static TimeSpan ExponentialWithJitter(int attemptNumber, int baseSeconds, int maxSeconds, double jitterPercent, Random rng)
    {
        // attemptNumber is 1-based for the next attempt delay
        double raw = baseSeconds * Math.Pow(2, Math.Max(0, attemptNumber - 1));
        raw = Math.Min(raw, maxSeconds);

        var jitter = 1.0 + (rng.NextDouble() * 2.0 - 1.0) * jitterPercent;
        var seconds = Math.Max(0.0, raw * jitter);

        return TimeSpan.FromSeconds(seconds);
    }
}