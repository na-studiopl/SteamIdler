using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Windows.Data;
using System.Windows.Markup;

namespace SteamIdler;

// The app's texts. Each language is one JSON file in lang/ that is built into the exe,
// so adding a language only takes a new file.
public sealed class Loc : INotifyPropertyChanged
{
    private const string Fallback = "en";
    private const string Folder = "lang/";

    private readonly Dictionary<string, Dictionary<string, string>> _languages = Load();
    private Dictionary<string, string> _texts;

    private Loc()
    {
        _texts = _languages[Fallback];
        Code = Fallback;
        Culture = CultureInfo.GetCultureInfo(_texts["_culture"]);
    }

    public static Loc Current { get; } = new();

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Code { get; private set; }

    public CultureInfo Culture { get; private set; }

    // Every language with its own name: English first, then the rest by name.
    public IEnumerable<(string Code, string Name)> Languages =>
        _languages.Select(language => (Code: language.Key, Name: language.Value["_name"]))
            .OrderBy(language => language.Code != Fallback)
            .ThenBy(language => language.Name, StringComparer.InvariantCulture);

    public IReadOnlyDictionary<string, Dictionary<string, string>> All => _languages;

    public string this[string key] =>
        _texts.TryGetValue(key, out var text) ? text : _languages[Fallback].GetValueOrDefault(key, key);

    public static string T(string key) => Current[key];

    public static string T(string key, params object[] values) => string.Format(Current.Culture, Current[key], values);

    public static string Number(double value, string format = "#,0.0") => value.ToString(format, Current.Culture);

    // A null code means the Windows display language. Unknown languages fall back to English.
    public void Use(string? code)
    {
        var wanted = code ?? CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        Code = _languages.ContainsKey(wanted) ? wanted : Fallback;
        _texts = _languages[Code];
        Culture = CultureInfo.GetCultureInfo(_texts["_culture"]);
        // Refreshes every XAML binding made by {l:T ...}.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(Binding.IndexerName));
    }

    private static Dictionary<string, Dictionary<string, string>> Load()
    {
        var assembly = typeof(Loc).Assembly;
        return assembly.GetManifestResourceNames()
            .Where(name => name.StartsWith(Folder, StringComparison.Ordinal))
            .ToDictionary(
                name => Path.GetFileNameWithoutExtension(name),
                name =>
                {
                    using var stream = assembly.GetManifestResourceStream(name)!;
                    return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
                });
    }
}

// In XAML, {l:T stop} shows the text named "stop" and follows language changes.
[MarkupExtensionReturnType(typeof(object))]
public sealed class TExtension(string key) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{key}]") { Source = Loc.Current, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}
