using System.Drawing;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace SteamIdler;

// The icon next to the clock that stands in for the window while it is hidden.
sealed class TrayIcon : IDisposable
{
    private readonly NotifyIcon _icon;
    private readonly (ToolStripItem Item, string Key)[] _menuTexts;

    public TrayIcon(Action open, Action stopAll, Action exit)
    {
        var menu = new ContextMenuStrip();
        var show = menu.Items.Add("", null, (_, _) => open());
        var stop = menu.Items.Add("", null, (_, _) => stopAll());
        menu.Items.Add(new ToolStripSeparator());
        var quit = menu.Items.Add("", null, (_, _) => exit());
        _menuTexts = [(show, "trayShow"), (stop, "stopAll"), (quit, "trayExit")];

        using var picture = Application.GetResourceStream(new Uri("pack://application:,,,/app.ico")).Stream;
        _icon = new NotifyIcon
        {
            Icon = new Icon(picture, SystemInformation.SmallIconSize),
            ContextMenuStrip = menu,
            Text = Loc.T("appName"),
        };
        Localize();
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                open();
            }
        };
        _icon.BalloonTipClicked += (_, _) => open();
    }

    public bool Visible
    {
        get => _icon.Visible;
        set => _icon.Visible = value;
    }

    public string Tooltip
    {
        set => _icon.Text = value;
    }

    // Puts the menu in the current language; the tooltip is set by the window.
    public void Localize()
    {
        foreach (var (item, key) in _menuTexts)
        {
            item.Text = Loc.T(key);
        }
    }

    public void Notify(string title, string text) => _icon.ShowBalloonTip(5000, title, text, ToolTipIcon.None);

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
