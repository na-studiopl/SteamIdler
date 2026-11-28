using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SteamIdler;

// Artwork the Steam client has already saved in appcache\librarycache\<appid>.
sealed class GameArt(string steamPath)
{
    private const string PolishCover = "library_600x900_polish.jpg";
    private static readonly string[] Covers = ["library_600x900.jpg", "library_capsule.jpg"];
    private static readonly string[] Headers = ["header.jpg", "library_header.jpg"];

    // Used for games Steam has no pictures of.
    private static readonly (string From, string To)[] Placeholders =
    [
        ("#3F5BA9", "#151C38"), ("#8A4A7D", "#22122A"), ("#2F7D74", "#0D2427"),
        ("#A5603A", "#2A1710"), ("#5E6B86", "#171B26"), ("#7A3D4C", "#210F16"),
    ];

    private readonly string _cache = Path.Combine(steamPath, "appcache", "librarycache");
    private readonly Dictionary<uint, Dictionary<string, FileInfo>> _files = [];

    public bool HasCover(uint appId) => CoverPath(appId) is not null;

    // The portrait cover, or the wide header cropped to fit, or a coloured placeholder.
    public Brush CoverBrush(uint appId, int pixelWidth)
    {
        Brush brush = Load(CoverPath(appId), pixelWidth) is { } image
            ? new ImageBrush(image) { Stretch = Stretch.UniformToFill }
            : Placeholder(appId);
        brush.Freeze();
        return brush;
    }

    // A very small picture; stretched over the whole window it reads as a soft blur.
    public ImageSource? Backdrop(uint appId) =>
        Load(Find(appId, "library_hero_blur.jpg") ?? Find(appId, "library_hero.jpg"), 192)
        ?? Load(CoverPath(appId), 48);

    private string? CoverPath(uint appId) =>
        Find(appId, PolishCover) ?? Find(appId, Covers) ?? Find(appId, Headers);

    // The newest file with one of the names: Steam puts updated art in subfolders named by hash.
    private string? Find(uint appId, params string[] names)
    {
        if (!_files.TryGetValue(appId, out var files))
        {
            var folder = new DirectoryInfo(Path.Combine(_cache, appId.ToString()));
            files = !folder.Exists
                ? []
                : folder.EnumerateFiles("*.jpg", SearchOption.AllDirectories)
                    .GroupBy(file => file.Name, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(group => group.Key, group => group.MaxBy(file => file.LastWriteTimeUtc)!, StringComparer.OrdinalIgnoreCase);
            _files[appId] = files;
        }

        return names.Select(name => files.GetValueOrDefault(name))
            .OfType<FileInfo>()
            .MaxBy(file => file.LastWriteTimeUtc)
            ?.FullName;
    }

    private static BitmapImage? Load(string? path, int pixelWidth)
    {
        if (path is null)
        {
            return null;
        }

        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = pixelWidth;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException)
        {
            return null;
        }
    }

    private static LinearGradientBrush Placeholder(uint appId)
    {
        var (from, to) = Placeholders[appId % (uint)Placeholders.Length];
        return new LinearGradientBrush(
            (Color)ColorConverter.ConvertFromString(from), (Color)ColorConverter.ConvertFromString(to), 70);
    }
}
