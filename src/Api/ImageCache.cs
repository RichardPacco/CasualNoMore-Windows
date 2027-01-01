using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace CasualNoMore;

/// <summary>Imagens do site, com cache em memória e em disco.</summary>
public sealed partial class ImageCache(string folder, HttpMessageHandler? handler = null)
{
    readonly HttpClient _http = new(handler ?? new SocketsHttpHandler())
    {
        Timeout = TimeSpan.FromSeconds(20),
        DefaultRequestHeaders = { { "User-Agent", ApiClient.UserAgent } },
    };
    readonly SemaphoreSlim _slots = new(6);
    readonly Dictionary<string, Task<ImageSource?>> _images = [];
    bool _closed;

    /// <summary>Não grava mais nada: a pasta vai ser apagada, e uma imagem a caminho a criaria de novo.</summary>
    public void Close() => _closed = true;

    [GeneratedRegex(@"^/(Badge|Images|UserPic)/[\w.\-]+$")]
    private static partial Regex ValidPath();

    public async Task<ImageSource?> GetAsync(string path)
    {
        if (!ValidPath().IsMatch(path)) return null;
        if (!_images.TryGetValue(path, out var task)) _images[path] = task = LoadAsync(path);
        var image = await task;
        if (image == null) _images.Remove(path); // permite tentar de novo depois
        return image;
    }

    /// <summary>Tira da memória. Quem as tem na tela continua com elas, e as próximas vêm do disco.</summary>
    public void Forget(IEnumerable<string> paths)
    {
        foreach (var path in paths) if (_images.GetValueOrDefault(path) is { IsCompleted: true }) _images.Remove(path);
    }

    async Task<ImageSource?> LoadAsync(string path)
    {
        await _slots.WaitAsync();
        try
        {
            var file = Path.Combine(folder, path[1..].Replace('/', '_'));
            // O avatar pode mudar mantendo o mesmo endereço.
            var valid = File.Exists(file) && (!path.StartsWith("/UserPic/")
                || DateTime.UtcNow - File.GetLastWriteTimeUtc(file) < TimeSpan.FromDays(1));
            if (valid && Decode(await File.ReadAllBytesAsync(file)) is { } cached) return cached;
            var bytes = await _http.GetByteArrayAsync("https://media.retroachievements.org" + path);
            var image = Decode(bytes);
            if (image != null && !_closed)
            {
                Directory.CreateDirectory(folder);
                await File.WriteAllBytesAsync(file, bytes);
            }
            return image;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or IOException
                                      or UnauthorizedAccessException) { return null; }
        finally { _slots.Release(); }
    }

    static ImageSource? Decode(byte[] bytes)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.StreamSource = new MemoryStream(bytes);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (Exception e) when (e is NotSupportedException or FileFormatException or ArgumentException
                                      or InvalidOperationException) { return null; }
    }
}
