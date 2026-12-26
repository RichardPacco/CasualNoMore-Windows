using System.Windows.Media;

namespace CasualNoMore;

/// <summary>Imagem carregada só quando a tela pede.</summary>
public sealed class LazyImage(ImageCache cache) : Observable
{
    string _path = "", _requested = "";
    ImageSource? _source;

    public ImageSource? Source
    {
        get
        {
            if (_requested != _path) _ = LoadAsync(_requested = _path);
            return _source;
        }
    }

    public void SetPath(string path)
    {
        if (_path == path) return;
        _path = path;
        Raise(nameof(Source)); // mantém a imagem anterior até a nova chegar
    }

    async Task LoadAsync(string path)
    {
        var image = await cache.GetAsync(path);
        if (path != _path) return;
        _source = image;
        Raise(nameof(Source));
    }
}
