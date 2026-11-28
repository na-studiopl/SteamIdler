namespace SteamIdler;

// When a running game should stop by itself, measured in its session time.
sealed record Goal(TimeSpan SetAt, TimeSpan StopAt, double? TargetHours)
{
    public static Goal After(TimeSpan elapsed, TimeSpan duration) => new(elapsed, elapsed + duration, null);

    // Null when the account already has that many hours.
    public static Goal? AtHours(TimeSpan elapsed, int minutesAtStart, double hours)
    {
        var stopAt = TimeSpan.FromHours(hours) - TimeSpan.FromMinutes(minutesAtStart);
        return stopAt > elapsed ? new Goal(elapsed, stopAt, hours) : null;
    }

    public bool IsReached(TimeSpan elapsed) => elapsed >= StopAt;

    public TimeSpan Left(TimeSpan elapsed) => StopAt > elapsed ? StopAt - elapsed : TimeSpan.Zero;

    public double Progress(TimeSpan elapsed) => Math.Clamp((elapsed - SetAt) / (StopAt - SetAt), 0, 1);
}
