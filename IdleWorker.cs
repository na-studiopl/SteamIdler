using System.Diagnostics;

namespace SteamIdler;

static class IdleWorker
{
    public const string Argument = "--idle";
    private const int Stopped = 0;
    private const int NoConnection = 2;

    public static Process Start(uint appId)
    {
        var info = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            ArgumentList = { Argument, appId.ToString() },
        };
        // Set before launch so that native code sees them no matter how it reads the environment.
        info.Environment["SteamAppId"] = appId.ToString();
        info.Environment["SteamGameId"] = appId.ToString();
        return Process.Start(info)!;
    }

    public static int Run()
    {
        try
        {
            using var steam = SteamConnection.Open();

            // Returns once the pipe closes: on Stop, or because the window process died.
            Console.OpenStandardInput().CopyTo(Stream.Null);
            return Stopped;
        }
        catch (SteamException)
        {
            return NoConnection;
        }
    }

    // For an app the account lacks, Steam refuses the connection itself, so the worker ends with NoConnection.
    public static string DescribeExit(int exitCode, bool owned) => exitCode switch
    {
        NoConnection => Loc.T(owned ? "exitNoConnection" : "exitRefused"),
        _ => Loc.T("exitCode", exitCode),
    };
}
