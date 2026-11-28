using System.Diagnostics;

namespace SteamIdler;

// The running workers, one per game.
sealed class IdleSessions
{
    private sealed class Session(Process process, int minutesAtStart)
    {
        public Process Process { get; } = process;
        public int MinutesAtStart { get; } = minutesAtStart;
        public Stopwatch Elapsed { get; } = Stopwatch.StartNew();
        public Goal? Goal { get; set; }
    }

    private readonly Dictionary<uint, Session> _running = [];

    public int Count => _running.Count;

    // Longest running first.
    public List<uint> AppIds =>
        _running.OrderByDescending(pair => pair.Value.Elapsed.Elapsed).Select(pair => pair.Key).ToList();

    public bool IsRunning(uint appId) => _running.ContainsKey(appId);

    public TimeSpan Elapsed(uint appId) =>
        _running.TryGetValue(appId, out var session) ? session.Elapsed.Elapsed : TimeSpan.Zero;

    // The playtime Steam had saved when the session began.
    public int MinutesAtStart(uint appId) => _running.GetValueOrDefault(appId)?.MinutesAtStart ?? 0;

    public Goal? GoalOf(uint appId) => _running.GetValueOrDefault(appId)?.Goal;

    public void SetGoal(uint appId, Goal? goal)
    {
        if (_running.TryGetValue(appId, out var session))
        {
            session.Goal = goal;
        }
    }

    public void Start(uint appId, int minutesAtStart)
    {
        if (!IsRunning(appId))
        {
            _running[appId] = new Session(IdleWorker.Start(appId), minutesAtStart);
        }
    }

    public void Stop(IEnumerable<uint> appIds)
    {
        var ids = appIds.Where(IsRunning).ToList();
        var processes = ids.Select(id => _running[id].Process).ToList();
        // Ask every worker to disconnect before waiting, so they shut down in parallel.
        foreach (var process in processes)
        {
            process.StandardInput.Close();
        }

        foreach (var process in processes)
        {
            if (!process.WaitForExit(2000))
            {
                process.Kill();
            }

            process.Dispose();
        }

        ids.ForEach(id => _running.Remove(id));
    }

    public void StopAll() => Stop(_running.Keys.ToList());

    // Stops the games whose goal has been met and returns them.
    public List<uint> StopReachedGoals()
    {
        var reached = _running.Where(pair => pair.Value.Goal?.IsReached(pair.Value.Elapsed.Elapsed) == true)
            .Select(pair => pair.Key)
            .ToList();
        Stop(reached);
        return reached;
    }

    // Removes workers that ended on their own and reports their exit codes.
    public List<(uint AppId, int ExitCode)> CollectExited()
    {
        var exited = new List<(uint, int)>();
        foreach (var (appId, session) in _running.ToList())
        {
            if (session.Process.HasExited)
            {
                exited.Add((appId, session.Process.ExitCode));
                session.Process.Dispose();
                _running.Remove(appId);
            }
        }

        return exited;
    }
}
