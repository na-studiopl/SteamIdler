using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace SteamIdler;

public partial class MainWindow : Window
{
    private const int MaxGames = 32;

    private static readonly string DataFolder = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SteamIdler");
    // The games that ran last, offered again by "resume".
    private static readonly string LastSetFile = Path.Combine(DataFolder, "selected.txt");
    private static readonly string AddedFile = Path.Combine(DataFolder, "added.txt");
    private static readonly string SettingsFile = Path.Combine(DataFolder, "settings.json");

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _noticeTimer = new() { Interval = TimeSpan.FromSeconds(5) };
    private readonly IdleSessions _sessions = new();
    private readonly HashSet<uint> _lastSet = LoadIds(LastSetFile);
    private readonly HashSet<uint> _added = LoadIds(AddedFile);
    // Games that stopped by themselves, and why. The reason is built when shown, so it follows the language.
    private readonly Dictionary<uint, (Func<string> Text, bool IsError)> _ended = [];
    private readonly ObservableCollection<GameItem> _games = [];
    private readonly ObservableCollection<GameItem> _chips = [];
    private readonly ICollectionView _view;
    private readonly TrayIcon _tray;
    private Settings _settings = Settings.Load(SettingsFile);
    private GameArt? _art;
    private uint _accountId;
    private uint _featuredId;
    private uint _goalAppId;
    private uint? _backdropId;
    private string _loadError = "";
    private bool _exiting;
    private bool _explainedTray;

    public MainWindow()
    {
        // Before anything shows a text.
        Loc.Current.Use(_settings.Language);
        InitializeComponent();
        ShowLanguageChoices();
        _view = CollectionViewSource.GetDefaultView(_games);
        _view.Filter = item => Matches((GameItem)item);
        GameList.ItemsSource = _view;
        Chips.ItemsSource = _chips;
        KeepAwakeSwitch.IsChecked = _settings.KeepAwake;
        TraySwitch.IsChecked = _settings.CloseToTray;
        _tray = new TrayIcon(Open, () => StopGames(_sessions.AppIds), Exit);
        // Windows is shutting down: closing must not turn into hiding.
        Application.Current.SessionEnding += (_, _) => _exiting = true;

        _timer.Tick += (_, _) => Tick();
        _noticeTimer.Tick += (_, _) =>
        {
            _noticeTimer.Stop();
            NoticeBox.Visibility = Visibility.Collapsed;
        };
        Loaded += (_, _) =>
        {
            Reload();
            AnimateBars();
            _timer.Start();
        };
        Closing += OnWindowClosing;
        // A maximised window with custom chrome reaches past the screen by the width of its frame.
        StateChanged += (_, _) => Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
    }

    // Also used when the app is started again while this one runs.
    public void Open()
    {
        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        _tray.Visible = false;
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (!_exiting && _settings.CloseToTray && _sessions.Count > 0)
        {
            e.Cancel = true;
            // A window cannot hide itself while it is closing.
            Dispatcher.BeginInvoke(HideToTray);
            return;
        }

        _timer.Stop();
        RememberRunning();
        _sessions.StopAll();
        SleepBlocker.Set(false);
        _tray.Dispose();
    }

    private void HideToTray()
    {
        SettingsPopup.IsOpen = false;
        GoalPopup.IsOpen = false;
        Hide();
        _tray.Visible = true;
        if (!_explainedTray)
        {
            _explainedTray = true;
            _tray.Notify(Loc.T("trayRunningTitle"), Loc.T("trayRunningText"));
        }
    }

    private void Exit()
    {
        _exiting = true;
        Close();
    }

    // Shows a message in the window, or as a Windows notification while the window is hidden.
    private void Announce(string title, string text)
    {
        if (IsVisible)
        {
            Notify(Loc.T("announcement", title, text));
        }
        else
        {
            _tray.Notify(title, text);
        }
    }

    private void Reload()
    {
        _accountId = SteamData.ActiveAccountId();
        _loadError = "";
        List<Game> games = [];
        var account = "";
        if (_accountId != 0)
        {
            try
            {
                _art = new GameArt(SteamData.SteamPath);
                games = SteamData.Games(_accountId, _added);
                account = SteamData.PersonaName(_accountId);
            }
            catch (Exception e) when (e is SteamException or IOException or UnauthorizedAccessException)
            {
                _loadError = e.Message;
            }
        }

        AccountText.Text = account;
        _games.Clear();
        foreach (var game in games)
        {
            _games.Add(new GameItem(game, _added.Contains(game.AppId), _art!));
        }

        TabAll.Content = Loc.T("tabAll", _games.Count);
        TabInstalled.Content = Loc.T("tabInstalled", _games.Count(g => g.IsInstalled));
        TabAdded.Content = Loc.T("tabAdded", _games.Count(g => g.IsAdded));
        _backdropId = null;
        ShowState();
    }

    // Brings every part of the window in line with what is running.
    private void ShowState()
    {
        var items = _games.ToDictionary(g => g.AppId);
        foreach (var item in _games)
        {
            item.IsRunning = _sessions.IsRunning(item.AppId);
            if (_ended.TryGetValue(item.AppId, out var ending))
            {
                var reason = ending.Text();
                item.SetEnding(reason, ending.IsError);
                item.Status = reason;
            }
            else
            {
                item.SetEnding(null, false);
            }
        }

        var running = _sessions.AppIds.Where(items.ContainsKey).ToList();
        if (!running.Contains(_featuredId))
        {
            _featuredId = running.FirstOrDefault();
        }

        if (_featuredId != _goalAppId)
        {
            GoalPopup.IsOpen = false;
        }

        var featured = running.Count > 0 ? items[_featuredId] : null;
        Featured.DataContext = featured;
        Featured.Visibility = Show(featured is not null);
        NowHeader.Visibility = Show(featured is not null);
        EmptyState.Visibility = Show(featured is null);
        NextFeatured.Visibility = Show(running.Count > 1);
        HeaderText.Text = Loc.T("nowIdling", running.Count);

        var chips = running.Where(id => id != _featuredId)
            .Concat(_ended.Keys.Where(items.ContainsKey))
            .Select(id => items[id])
            .ToList();
        if (!chips.SequenceEqual(_chips))
        {
            _chips.Clear();
            chips.ForEach(_chips.Add);
        }

        var keepAwake = _settings.KeepAwake && _sessions.Count > 0;
        SleepBlocker.Set(keepAwake);
        CountText.Text = Loc.T(keepAwake ? "countAwake" : "count", _sessions.Count, MaxGames);
        StopAllButton.Visibility = Show(_sessions.Count > 0);
        _tray.Tooltip = _sessions.Count > 0 ? Loc.T("trayTooltipCount", _sessions.Count) : Loc.T("appName");
        ShowEmptyState();
        ShowTimes();
        // With nothing running, the most played game sets the mood.
        ShowBackdrop(featured?.AppId ?? _games.Where(g => g.HasArt).MaxBy(g => g.Minutes)?.AppId ?? 0);
    }

    private void ShowEmptyState()
    {
        (EmptyTitle.Text, EmptyHint.Text) = (_accountId, _loadError) switch
        {
            (0, _) => (Loc.T("emptySteamTitle"), Loc.T("emptySteamHint")),
            (_, { Length: > 0 }) => (Loc.T("loadErrorTitle"), _loadError),
            _ => (Loc.T("emptyTitle"), Loc.T("emptyHint")),
        };
        var resumable = Resumable().Count;
        ResumeButton.Content = Loc.T("resume", resumable);
        ResumeButton.Visibility = Show(resumable > 0);
    }

    private List<uint> Resumable() =>
        _games.Where(g => g.IsOwned && _lastSet.Contains(g.AppId)).Select(g => g.AppId).ToList();

    private void ShowTimes()
    {
        foreach (var item in _games.Where(g => g.IsRunning))
        {
            var elapsed = _sessions.Elapsed(item.AppId);
            // "Idling" would promise hours, which is only expected for games on the account.
            var status = Loc.T(item.IsOwned ? "idlingTime" : "runningTime", Clock(elapsed));
            if (_sessions.GoalOf(item.AppId) is { } goal)
            {
                status += "\n" + Loc.T("stopIn", Countdown(goal.Left(elapsed)));
            }

            item.Status = status;
        }

        FeaturedTimer.Text = Clock(_sessions.Elapsed(_featuredId));
        ShowFeaturedGoal();
    }

    private void ShowFeaturedGoal()
    {
        var goal = _sessions.GoalOf(_featuredId);
        GoalSummary.Visibility = Show(goal is not null);
        GoalTrack.Visibility = Show(goal is not null);
        GoalButton.Content = Loc.T(goal is null ? "setGoal" : "changeGoal");
        if (goal is null)
        {
            return;
        }

        var elapsed = _sessions.Elapsed(_featuredId);
        var left = Countdown(goal.Left(elapsed));
        GoalSummary.Text = goal.TargetHours is { } hours
            ? Loc.T("stopInAtHours", left, Loc.Number(hours, "#,0.#"))
            : Loc.T("stopIn", left);
        GoalFill.Width = GoalTrack.Width * goal.Progress(elapsed);
    }

    private void ShowBackdrop(uint appId)
    {
        if (appId == _backdropId)
        {
            return;
        }

        _backdropId = appId;
        Backdrop.Source = _art?.Backdrop(appId);
        if (SystemParameters.ClientAreaAnimation)
        {
            Backdrop.BeginAnimation(OpacityProperty, new DoubleAnimation(0.2, 1, TimeSpan.FromMilliseconds(600)));
        }
    }

    private void AnimateBars()
    {
        if (!SystemParameters.ClientAreaAnimation)
        {
            return;
        }

        var delay = 0.0;
        foreach (var bar in new[] { Bar1, Bar2, Bar3 })
        {
            var bounce = new DoubleAnimation(0.35, 1, TimeSpan.FromSeconds(0.45))
            {
                AutoReverse = true,
                RepeatBehavior = RepeatBehavior.Forever,
                BeginTime = TimeSpan.FromSeconds(delay),
            };
            bar.RenderTransform.BeginAnimation(ScaleTransform.ScaleYProperty, bounce);
            delay += 0.2;
        }
    }

    private void Tick()
    {
        // Covers Steam being closed, started, or switched to another account.
        if (SteamData.ActiveAccountId() != _accountId)
        {
            var wasRunning = _sessions.Count > 0;
            _sessions.StopAll();
            _ended.Clear();
            Reload();
            if (wasRunning)
            {
                Announce(Loc.T("idlingStopped"), Loc.T("steamGone"));
            }

            return;
        }

        var exited = _sessions.CollectExited();
        foreach (var (appId, exitCode) in exited)
        {
            var owned = _games.FirstOrDefault(g => g.AppId == appId)?.IsOwned ?? true;
            _ended[appId] = (() => IdleWorker.DescribeExit(exitCode, owned), true);
            // Resuming a game Steam refuses would only fail again.
            if (!owned && _lastSet.Remove(appId))
            {
                SaveIds(LastSetFile, _lastSet);
            }

            if (!IsVisible)
            {
                _tray.Notify(NameOf(appId), IdleWorker.DescribeExit(exitCode, owned));
            }
        }

        var reached = _sessions.StopReachedGoals();
        foreach (var appId in reached)
        {
            _ended[appId] = (() => Loc.T("goalDone"), false);
        }

        if (exited.Count == 0 && reached.Count == 0)
        {
            ShowTimes();
            return;
        }

        ShowState();
        if (reached.Count > 0)
        {
            var names = string.Join(", ", reached.Select(NameOf));
            Announce(Loc.T("goalReached"), _sessions.Count > 0 ? names : Loc.T("nothingLeft", names));
        }
    }

    private string NameOf(uint appId) => _games.FirstOrDefault(g => g.AppId == appId)?.Name ?? $"AppID {appId}";

    private void StartGames(IEnumerable<uint> appIds)
    {
        var playtime = ReadPlaytime();
        foreach (var appId in appIds.Where(id => !_sessions.IsRunning(id)))
        {
            if (_sessions.Count >= MaxGames)
            {
                Notify(Loc.T("limit", MaxGames));
                break;
            }

            _ended.Remove(appId);
            var minutes = playtime.GetValueOrDefault(appId, _games.FirstOrDefault(g => g.AppId == appId)?.Minutes ?? 0);
            _sessions.Start(appId, minutes);
        }

        RememberRunning();
        ShowState();
    }

    // Read at each start, so an hour goal counts from what Steam has saved by then.
    private Dictionary<uint, int> ReadPlaytime()
    {
        try
        {
            return SteamData.Playtime(_accountId);
        }
        catch (Exception e) when (e is SteamException or IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private void StopGames(IEnumerable<uint> appIds)
    {
        _sessions.Stop(appIds);
        ShowState();
    }

    // An empty set is never saved, so "resume" still offers the last games after stopping them.
    private void RememberRunning()
    {
        if (_sessions.Count == 0)
        {
            return;
        }

        _lastSet.Clear();
        _lastSet.UnionWith(_sessions.AppIds);
        SaveIds(LastSetFile, _lastSet);
    }

    private void OnToggleClick(object sender, RoutedEventArgs e)
    {
        var item = ItemOf(sender);
        if (item.IsRunning)
        {
            StopGames([item.AppId]);
        }
        else
        {
            StartGames([item.AppId]);
        }
    }

    private void OnChipClick(object sender, RoutedEventArgs e)
    {
        var item = ItemOf(sender);
        if (item.HasEnded)
        {
            _ended.Remove(item.AppId);
            ShowState();
        }
        else
        {
            StopGames([item.AppId]);
        }
    }

    // Pressing a running game's chip shows it large.
    private void OnChipPressed(object sender, MouseButtonEventArgs e) => Feature(ItemOf(sender).AppId);

    private void Feature(uint appId)
    {
        if (_sessions.IsRunning(appId))
        {
            _featuredId = appId;
            ShowState();
        }
    }

    private void OnStopFeaturedClick(object sender, RoutedEventArgs e) => StopGames([_featuredId]);

    private void OnStopAllClick(object sender, RoutedEventArgs e) => StopGames(_sessions.AppIds);

    private void OnResumeClick(object sender, RoutedEventArgs e) => StartGames(Resumable());

    private void OnNextClick(object sender, RoutedEventArgs e)
    {
        var running = _sessions.AppIds;
        if (running.Count > 1)
        {
            Feature(running[(running.IndexOf(_featuredId) + 1) % running.Count]);
        }
    }

    private void OnGoalClick(object sender, RoutedEventArgs e)
    {
        _goalAppId = _featuredId;
        GoalInput.Clear();
        ShowGoalChoices();
        GoalPopup.IsOpen = true;
    }

    // Also raised while the window is still being built.
    private void OnGoalKindChecked(object sender, RoutedEventArgs e)
    {
        if (GoalInfo is not null)
        {
            ShowGoalChoices();
        }
    }

    private void ShowGoalChoices()
    {
        var byHours = GoalByHours.IsChecked == true;
        int[] amounts = byHours ? [10, 50, 100] : [1, 4, 8];
        Button[] presets = [Preset1, Preset2, Preset3];
        for (var i = 0; i < presets.Length; i++)
        {
            presets[i].Content = Loc.T(byHours ? "presetPlus" : "presetHours", amounts[i]);
            presets[i].CommandParameter = amounts[i];
        }

        GoalInfo.Text = byHours ? Loc.T("goalHoursNow", Loc.Number(HoursNow(_goalAppId))) : Loc.T("goalFromNow");
        GoalHint.Text = Loc.T(byHours ? "goalHintHours" : "goalHintTime");
        GoalMessage.Visibility = Visibility.Collapsed;
        RemoveGoalButton.Visibility = Show(_sessions.GoalOf(_goalAppId) is not null);
    }

    private double HoursNow(uint appId) => (_sessions.MinutesAtStart(appId) + _sessions.Elapsed(appId).TotalMinutes) / 60;

    private void OnPresetClick(object sender, RoutedEventArgs e)
    {
        var amount = (int)((Button)sender).CommandParameter;
        SetGoal(GoalByHours.IsChecked == true ? Math.Ceiling(HoursNow(_goalAppId)) + amount : amount);
    }

    private void OnSetGoalClick(object sender, RoutedEventArgs e)
    {
        if (TryParseHours(GoalInput.Text, out var hours))
        {
            SetGoal(hours);
        }
        else
        {
            ShowGoalMessage(Loc.T("goalBadInput"));
        }
    }

    private void OnGoalInputKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            OnSetGoalClick(sender, e);
        }
    }

    // Accepts "4", "2,5", "2.5" and thousands written the language's own way, such as "2 400" or "2,400" in English.
    internal static bool TryParseHours(string text, out double hours)
    {
        var digits = string.Concat(text.Where(c => !char.IsWhiteSpace(c)));
        var group = Loc.Current.Culture.NumberFormat.NumberGroupSeparator;
        if (group is "," or ".")
        {
            var point = group == "," ? "." : ",";
            if (Regex.IsMatch(digits, $@"^[1-9]\d{{0,2}}({Regex.Escape(group)}\d{{3}})+({Regex.Escape(point)}\d+)?$"))
            {
                digits = digits.Replace(group, "");
            }
        }

        return double.TryParse(digits.Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out hours)
            && hours is > 0 and <= 100_000;
    }

    private void SetGoal(double hours)
    {
        if (!_sessions.IsRunning(_goalAppId))
        {
            return;
        }

        var elapsed = _sessions.Elapsed(_goalAppId);
        var goal = GoalByHours.IsChecked == true
            ? Goal.AtHours(elapsed, _sessions.MinutesAtStart(_goalAppId), hours)
            : Goal.After(elapsed, TimeSpan.FromHours(hours));
        if (goal is null)
        {
            ShowGoalMessage(Loc.T("goalPassed", Loc.Number(HoursNow(_goalAppId))));
            return;
        }

        _sessions.SetGoal(_goalAppId, goal);
        GoalPopup.IsOpen = false;
        ShowState();
    }

    private void OnRemoveGoalClick(object sender, RoutedEventArgs e)
    {
        _sessions.SetGoal(_goalAppId, null);
        GoalPopup.IsOpen = false;
        ShowState();
    }

    private void ShowGoalMessage(string message)
    {
        GoalMessage.Text = message;
        GoalMessage.Visibility = Visibility.Visible;
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => SettingsPopup.IsOpen = true;

    private void OnSettingClick(object sender, RoutedEventArgs e)
    {
        _settings = _settings with { KeepAwake = KeepAwakeSwitch.IsChecked == true, CloseToTray = TraySwitch.IsChecked == true };
        _settings.Save(SettingsFile);
        ShowState();
    }

    private void ShowLanguageChoices()
    {
        foreach (var (code, name) in Loc.Current.Languages)
        {
            var choice = new RadioButton
            {
                Content = name,
                Tag = code,
                GroupName = "Language",
                Style = (Style)FindResource("TabPill"),
                Margin = new Thickness(0, 0, 6, 6),
                IsChecked = code == Loc.Current.Code,
            };
            // Attached afterwards, so marking the current language does not count as choosing it.
            choice.Checked += OnLanguageChecked;
            LanguageChoices.Children.Add(choice);
        }
    }

    private void OnLanguageChecked(object sender, RoutedEventArgs e)
    {
        var code = (string)((FrameworkElement)sender).Tag;
        _settings = _settings with { Language = code };
        _settings.Save(SettingsFile);
        Loc.Current.Use(code);
        _tray.Localize();
        AddMessage.Visibility = Visibility.Collapsed;
        NoticeBox.Visibility = Visibility.Collapsed;
        // Rebuilds every text that is set from code.
        Reload();
    }

    private void OnRemoveClick(object sender, RoutedEventArgs e)
    {
        var appId = ItemOf(sender).AppId;
        _sessions.Stop([appId]);
        _ended.Remove(appId);
        _added.Remove(appId);
        SaveIds(AddedFile, _added);
        if (_lastSet.Remove(appId))
        {
            SaveIds(LastSetFile, _lastSet);
        }

        Reload();
    }

    private void OnAddClick(object sender, RoutedEventArgs e) => AddGame();

    private void OnAppIdKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            e.Handled = true;
            AddGame();
        }
    }

    private void AddGame()
    {
        AddMessage.Visibility = Visibility.Collapsed;
        if (!SteamData.TryParseAppId(AppIdBox.Text, out var appId))
        {
            ShowAddMessage(Loc.T("enterAppId"));
            return;
        }

        if (_games.All(g => g.AppId != appId))
        {
            if (_accountId == 0)
            {
                ShowAddMessage(Loc.T("startSteamFirst"));
                return;
            }

            _added.Add(appId);
            SaveIds(AddedFile, _added);
            Reload();
        }

        if (_games.FirstOrDefault(g => g.AppId == appId) is { } item)
        {
            AppIdBox.Clear();
            SearchBox.Clear();
            TabAll.IsChecked = true;
            GameList.SelectedItem = item;
            GameList.ScrollIntoView(item);
        }
    }

    private void ShowAddMessage(string message)
    {
        AddMessage.Text = message;
        AddMessage.Visibility = Visibility.Visible;
    }

    private void Notify(string message)
    {
        NoticeText.Text = message;
        NoticeBox.Visibility = Visibility.Visible;
        _noticeTimer.Stop();
        _noticeTimer.Start();
    }

    private bool Matches(GameItem item) =>
        item.Name.Contains(SearchBox.Text.Trim(), StringComparison.CurrentCultureIgnoreCase)
        && (TabInstalled.IsChecked != true || item.IsInstalled)
        && (TabAdded.IsChecked != true || item.IsAdded);

    private void OnSearchChanged(object sender, TextChangedEventArgs e) => _view?.Refresh();

    // Also raised while the window is still being built, before the view exists.
    private void OnTabChecked(object sender, RoutedEventArgs e) => _view?.Refresh();

    private void OnRefreshClick(object sender, RoutedEventArgs e) => Reload();

    private void OnMinimizeClick(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximizeClick(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private static GameItem ItemOf(object sender) => (GameItem)((FrameworkElement)sender).DataContext;

    private static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;

    private static string Clock(TimeSpan time) => $"{(int)time.TotalHours}:{time:mm\\:ss}";

    // Rounded up, so the countdown reaches 0:00:00 only when the game stops.
    private static string Countdown(TimeSpan left) => Clock(TimeSpan.FromSeconds(Math.Ceiling(left.TotalSeconds)));

    private static HashSet<uint> LoadIds(string file) =>
        File.Exists(file)
            ? File.ReadAllLines(file).Select(line => uint.TryParse(line, out var id) ? id : 0).Where(id => id != 0).ToHashSet()
            : [];

    private static void SaveIds(string file, IEnumerable<uint> ids)
    {
        Directory.CreateDirectory(DataFolder);
        File.WriteAllLines(file, ids.Select(id => id.ToString()));
    }
}
