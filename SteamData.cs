using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace SteamIdler;

sealed record Game(uint AppId, string Name, int PlaytimeMinutes, bool Installed, bool Owned);

sealed class SteamException(string message) : Exception(message);

static class SteamData
{
    private const string SteamKey = @"HKEY_CURRENT_USER\Software\Valve\Steam";
    private const ulong SteamIdBase = 76561197960265728;

    public static string SteamPath =>
        Registry.GetValue(SteamKey, "SteamPath", null) is string path
            ? Path.GetFullPath(path)
            : throw new SteamException(Loc.T("errNoSteam"));

    // 0 when Steam is closed or nobody is logged in.
    public static uint ActiveAccountId()
    {
        const string key = SteamKey + @"\ActiveProcess";
        if (Registry.GetValue(key, "ActiveUser", 0) is not int user || user == 0
            || Registry.GetValue(key, "pid", 0) is not int pid || pid == 0)
        {
            return 0;
        }

        // The registry keeps the old values if Steam crashes.
        try
        {
            using var process = Process.GetProcessById(pid);
            return process.ProcessName.Equals("steam", StringComparison.OrdinalIgnoreCase) ? unchecked((uint)user) : 0;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            return 0;
        }
    }

    public static string PersonaName(uint accountId) =>
        Vdf.Load(Path.Combine(SteamPath, "config", "loginusers.vdf"))
            .Node("users", (SteamIdBase + accountId).ToString())
            ?.Text("PersonaName") ?? Loc.T("unknownName");

    // A bare number, or a link containing /app/<id>, such as https://steamdb.info/app/730/charts/
    public static bool TryParseAppId(string input, out uint appId)
    {
        var match = Regex.Match(input.Trim(), @"^(?<id>\d+)$|/app/(?<id>\d+)\b");
        appId = 0;
        return match.Success && uint.TryParse(match.Groups["id"].Value, out appId) && appId != 0;
    }

    // Minutes played per app, as Steam last saved them.
    public static Dictionary<uint, int> Playtime(uint accountId) => PlaytimeMinutes(SteamPath, accountId);

    // The account's games and programs, plus every id added by hand, whether or not the account has it.
    public static List<Game> Games(uint accountId, IReadOnlySet<uint> added)
    {
        var root = SteamPath;
        var installed = InstalledAppIds(root);
        var playtime = PlaytimeMinutes(root, accountId);

        using var steam = SteamConnection.Open();
        Game ToGame(uint appId, string name) =>
            new(appId, name, playtime.GetValueOrDefault(appId), installed.Contains(appId), steam.OwnsApp(appId));

        var games = AppInfo.Read(Path.Combine(root, "appcache", "appinfo.vdf"), id => added.Contains(id) || steam.OwnsApp(id))
            .Where(app => added.Contains(app.AppId) || app.Type is "game" or "application" or "mod")
            .Select(app => ToGame(app.AppId, app.Name))
            .ToList();

        // An added app can be missing from Steam's local cache; it is then listed by number.
        var uncached = added.Except(games.Select(g => g.AppId)).ToList();
        games.AddRange(uncached.Select(id => ToGame(id, $"AppID {id}")));

        return games.OrderBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private static HashSet<uint> InstalledAppIds(string root)
    {
        var libraries = Vdf.Load(Path.Combine(root, "steamapps", "libraryfolders.vdf")).Node("libraryfolders");
        var ids = new HashSet<uint>();
        foreach (var library in libraries?.Values.OfType<VdfNode>() ?? [])
        {
            var folder = Path.Combine(library.Text("path") ?? root, "steamapps");
            if (!Directory.Exists(folder))
            {
                continue;
            }

            foreach (var manifest in Directory.EnumerateFiles(folder, "appmanifest_*.acf"))
            {
                if (uint.TryParse(Path.GetFileNameWithoutExtension(manifest).Split('_')[1], out var id))
                {
                    ids.Add(id);
                }
            }
        }

        return ids;
    }

    private static Dictionary<uint, int> PlaytimeMinutes(string root, uint accountId)
    {
        var file = Path.Combine(root, "userdata", accountId.ToString(), "config", "localconfig.vdf");
        var apps = Vdf.Load(file).Node("UserLocalConfigStore", "Software", "Valve", "Steam", "apps") ?? new VdfNode();
        var result = new Dictionary<uint, int>();
        foreach (var (key, value) in apps)
        {
            if (uint.TryParse(key, out var id) && value is VdfNode app && int.TryParse(app.Text("Playtime"), out var minutes))
            {
                result[id] = minutes;
            }
        }

        return result;
    }
}
