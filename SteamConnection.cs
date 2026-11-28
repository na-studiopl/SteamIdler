using System.Runtime.InteropServices;

namespace SteamIdler;

// Talks to the running Steam client through its own steamclient64.dll. Methods are reached by their
// position in Valve's versioned C++ interfaces, so each index is only valid for the version string used here.
sealed unsafe class SteamConnection : IDisposable
{
    private readonly nint _client;
    private nint _apps;
    private int _pipe;
    private int _user;

    private SteamConnection(nint client) => _client = client;

    public static SteamConnection Open()
    {
        if (!NativeLibrary.TryLoad(Path.Combine(SteamData.SteamPath, "steamclient64.dll"), out var library))
        {
            throw new SteamException(Loc.T("errLoadClient"));
        }

        var createInterface = (delegate* unmanaged<byte*, int*, nint>)NativeLibrary.GetExport(library, "CreateInterface");
        nint client;
        fixed (byte* version = "SteamClient018"u8)
        {
            client = createInterface(version, null);
        }

        if (client == 0)
        {
            throw new SteamException(Loc.T("errNoInterface", "SteamClient018"));
        }

        var connection = new SteamConnection(client);
        try
        {
            connection.Connect();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    private void Connect()
    {
        // ISteamClient::CreateSteamPipe
        _pipe = ((delegate* unmanaged<nint, int>)Method(_client, 0))(_client);
        if (_pipe == 0)
        {
            throw new SteamException(Loc.T("errNotResponding"));
        }

        // ISteamClient::ConnectToGlobalUser
        _user = ((delegate* unmanaged<nint, int, int>)Method(_client, 2))(_client, _pipe);
        if (_user == 0)
        {
            // Also Steam's answer when SteamAppId names an app the account does not have.
            throw new SteamException(Loc.T("errRefused"));
        }

        // ISteamClient::GetISteamApps
        fixed (byte* version = "STEAMAPPS_INTERFACE_VERSION008"u8)
        {
            _apps = ((delegate* unmanaged<nint, int, int, byte*, nint>)Method(_client, 15))(_client, _user, _pipe, version);
        }

        if (_apps == 0)
        {
            throw new SteamException(Loc.T("errNoApps"));
        }
    }

    // ISteamApps::BIsSubscribedApp
    public bool OwnsApp(uint appId) => ((delegate* unmanaged<nint, uint, byte>)Method(_apps, 6))(_apps, appId) != 0;

    public void Dispose()
    {
        if (_user != 0)
        {
            // ISteamClient::ReleaseUser
            ((delegate* unmanaged<nint, int, int, void>)Method(_client, 4))(_client, _pipe, _user);
        }

        if (_pipe != 0)
        {
            // ISteamClient::BReleaseSteamPipe
            ((delegate* unmanaged<nint, int, byte>)Method(_client, 1))(_client, _pipe);
        }

        _user = 0;
        _pipe = 0;
    }

    private static nint Method(nint instance, int index) => (*(nint**)instance)[index];
}
