using System.Text.Json;

namespace AiShop.Services;

/// <summary>
/// Finds the pictures of a product by the name of its picture file.
/// 1. A real photo, cut out so the product stands on the card in the dark and in the light look
///    (wwwroot/images/photos/cut/NAME.webp). photos.json says what it shows and whose photo it is.
/// 2. Products without a photo show an illustration with a transparent background (wwwroot/images/products/cut/NAME.webp).
/// 3. A product an admin has just added simply shows the picture that was uploaded.
/// </summary>
public class ProductImages
{
    private const string Folder = "/images/products/";
    private readonly Dictionary<string, string> _cutouts = new(StringComparer.OrdinalIgnoreCase);   // name -> url
    private readonly Dictionary<string, PhotoInfo> _photos = new(StringComparer.OrdinalIgnoreCase);  // name -> what the photo shows
    private readonly HashSet<string> _photoCuts = new(StringComparer.OrdinalIgnoreCase);             // names whose photo is cut out

    /// <summary>What a photo shows, and whose photo it is.</summary>
    public record PhotoInfo(string Shows = "", string Author = "");

    /// <summary>All real photos, for the page with the photo credits.</summary>
    public IEnumerable<KeyValuePair<string, PhotoInfo>> Photos => _photos.OrderBy(p => p.Value.Shows);

    public ProductImages(IWebHostEnvironment env)
    {
        var dir = Path.Combine(env.WebRootPath, "images", "products", "cut");
        if (Directory.Exists(dir))
            foreach (var file in Directory.EnumerateFiles(dir, "*.webp"))
                _cutouts[Path.GetFileNameWithoutExtension(file)] = $"{Folder}cut/{Path.GetFileName(file)}";
        var cuts = Path.Combine(env.WebRootPath, "images", "photos", "cut");
        if (Directory.Exists(cuts))
            foreach (var file in Directory.EnumerateFiles(cuts, "*.webp"))
                _photoCuts.Add(Path.GetFileNameWithoutExtension(file));
        var photos = Path.Combine(env.WebRootPath, "images", "photos", "photos.json");
        if (File.Exists(photos))
            foreach (var (name, info) in JsonSerializer.Deserialize<Dictionary<string, PhotoInfo>>(File.ReadAllText(photos), new JsonSerializerOptions(JsonSerializerDefaults.Web))!)
                _photos[name] = info;
    }

    public string? Cutout(string? imageUrl) =>
        Name(imageUrl) is { } name && _cutouts.TryGetValue(name, out var url) ? url : null;

    /// <summary>The real photo of a product. A picture that an admin uploaded counts as one. Null: there is only an illustration.</summary>
    public string? Photo(string? imageUrl, bool wide = false) =>
        Name(imageUrl) is not { } name ? imageUrl
        : !_photos.ContainsKey(name) ? null
        : _photoCuts.Contains(name) ? $"/images/photos/cut/{name}.webp" : $"/images/photos/{(wide ? "wide/" : "")}{name}.jpg";

    public bool HasPhoto(string? imageUrl) => Photo(imageUrl) != null;

    /// <summary>True for a picture without background: it stands on its box. A normal photo fills its box.</summary>
    public static bool IsCut(string? url) => url != null && url.Contains("/cut/");

    public PhotoInfo Info(string? imageUrl) =>
        Name(imageUrl) is { } name && _photos.TryGetValue(name, out var info) ? info : new PhotoInfo();

    private static string? Name(string? imageUrl) =>
        imageUrl != null && (imageUrl.StartsWith(Folder, StringComparison.OrdinalIgnoreCase) || imageUrl.StartsWith("/images/photos/", StringComparison.OrdinalIgnoreCase))
            ? Path.GetFileNameWithoutExtension(imageUrl)
            : null;
}
