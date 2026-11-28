using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace SteamIdler;

// One game as the window shows it.
public sealed class GameItem : INotifyPropertyChanged
{
    private readonly Game _game;
    private readonly GameArt _art;
    private Brush? _thumbnail;
    private Brush? _cover;
    private bool _isRunning;
    private string? _ending;
    private bool _endedWithError;
    private string _status = "";

    internal GameItem(Game game, bool isAdded, GameArt art)
    {
        _game = game;
        _art = art;
        IsAdded = isAdded;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public uint AppId => _game.AppId;
    public string Name => _game.Name;
    public int Minutes => _game.PlaytimeMinutes;
    public bool IsOwned => _game.Owned;
    public bool IsInstalled => _game.Installed;
    public bool IsAdded { get; }
    public bool HasArt => _art.HasCover(AppId);
    public bool LacksArt => !HasArt;
    // The window builds new items after a language change, so these texts need no notifications.
    public string Hours => Loc.T("hours", Loc.Number(_game.PlaytimeMinutes / 60.0));
    public string HoursOnAccount => Loc.T("hoursOnAccount", Loc.Number(_game.PlaytimeMinutes / 60.0));
    public string RemoveName => Loc.T("removeAddedName", Name);
    public Brush Thumbnail => _thumbnail ??= _art.CoverBrush(AppId, 120);
    public Brush Cover => _cover ??= _art.CoverBrush(AppId, 300);

    public bool IsRunning
    {
        get => _isRunning;
        set
        {
            if (Set(ref _isRunning, value))
            {
                Raise(nameof(ActionName));
            }
        }
    }

    // Why the game stopped by itself (an error or a reached goal), or null.
    public void SetEnding(string? text, bool isError)
    {
        if (_ending == text && _endedWithError == isError)
        {
            return;
        }

        _ending = text;
        _endedWithError = isError;
        Raise(nameof(HasEnded));
        Raise(nameof(HasFailed));
        Raise(nameof(IsDone));
        Raise(nameof(Subtitle));
        Raise(nameof(IsWarning));
    }

    // The line on the game's chip: how long it has run, or why it stopped.
    public string Status
    {
        get => _status;
        set => Set(ref _status, value);
    }

    public bool HasEnded => _ending is not null;
    public bool HasFailed => HasEnded && _endedWithError;
    public bool IsDone => HasEnded && !_endedWithError;
    public bool IsWarning => HasFailed || !IsOwned;
    public string Subtitle => _ending ?? (IsOwned ? Hours : Loc.T("notOnAccount"));
    public string ActionName => Loc.T(IsRunning ? "stopName" : "play", Name);

    private bool Set<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        Raise(property);
        return true;
    }

    private void Raise(string property) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
