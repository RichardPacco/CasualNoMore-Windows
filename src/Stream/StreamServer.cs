using System.Collections.Concurrent;
using System.Net;
using System.Text;
using System.Threading.Channels;

namespace CasualNoMore;

/// <summary>
/// Página da moldura para o "Navegador" do OBS. Só atende este computador (localhost) e só mostra: não aceita comandos.
/// As novidades vão por Server-Sent Events, sem a página precisar perguntar.
/// </summary>
public sealed class StreamServer(Func<string, Task<byte[]?>> image, Func<string, byte[]?> font) : IDisposable
{
    static readonly TimeSpan KeepAlive = TimeSpan.FromSeconds(15);
    readonly ConcurrentDictionary<Channel<string>, byte> _clients = [];
    HttpListener? _listener;
    CancellationTokenSource _stop = new();
    string _state = "null";
    int _connections;

    public bool IsRunning => _listener != null;
    public int Clients => _clients.Count;
    /// <summary>Quantas páginas já conectaram, incluindo as que fecharam.</summary>
    internal int Connections => _connections;
    public static string Address(int port) => $"http://localhost:{port}/";

    /// <summary>Falso se a porta já estiver em uso.</summary>
    public bool Start(int port)
    {
        Stop();
        var listener = new HttpListener();
        listener.Prefixes.Add(Address(port));
        try { listener.Start(); }
        catch (HttpListenerException) { return false; }
        _listener = listener;
        _stop = new();
        _ = AcceptAsync(listener, _stop.Token);
        return true;
    }

    public void Stop()
    {
        if (_listener == null) return;
        _stop.Cancel();
        _listener.Close();
        _listener = null;
        _clients.Clear();
    }

    public void Dispose() => Stop();

    /// <summary>Novo conteúdo da moldura (JSON). Quem abrir depois já recebe este.</summary>
    public void Publish(string state)
    {
        if (Interlocked.Exchange(ref _state, state) != state) Send("state", state);
    }

    /// <summary>Conquista desbloqueada (JSON). Só para quem está com a página aberta agora.</summary>
    public void Alert(string achievement) => Send("unlock", achievement);

    void Send(string name, string json)
    {
        foreach (var client in _clients.Keys) client.Writer.TryWrite($"event: {name}\ndata: {json}\n\n");
    }

    async Task AcceptAsync(HttpListener listener, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            HttpListenerContext context;
            try { context = await listener.GetContextAsync().ConfigureAwait(false); }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException) { return; }
            _ = Task.Run(() => HandleAsync(context, stop), CancellationToken.None);
        }
    }

    async Task HandleAsync(HttpListenerContext context, CancellationToken stop)
    {
        var response = context.Response;
        try
        {
            response.Headers["X-Content-Type-Options"] = "nosniff";
            var path = context.Request.Url?.AbsolutePath ?? "/";
            if (context.Request.HttpMethod != "GET") response.StatusCode = 405;
            else if (path == "/") await WriteAsync(response, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(Page()), "no-store");
            else if (path == "/events") await StreamAsync(response, stop);
            else if (path.StartsWith("/font/")) await WriteAsync(response, "font/ttf", font(path[6..]), "max-age=86400");
            else if (path.StartsWith("/img/")) await WriteAsync(response, "image/png", await image(path[4..]), "max-age=3600");
            else response.StatusCode = 404;
        }
        catch (Exception e) when (e is HttpListenerException or IOException or ObjectDisposedException or OperationCanceledException
                                      or InvalidOperationException) { /* a página fechou ou o modo foi desligado */ }
        finally
        {
            try { response.Close(); }
            catch (Exception e) when (e is HttpListenerException or ObjectDisposedException or InvalidOperationException) { }
        }
    }

    static async Task WriteAsync(HttpListenerResponse response, string type, byte[]? body, string cache)
    {
        if (body == null) { response.StatusCode = 404; return; }
        response.ContentType = type;
        response.Headers["Cache-Control"] = cache;
        response.ContentLength64 = body.Length;
        await response.OutputStream.WriteAsync(body);
    }

    async Task StreamAsync(HttpListenerResponse response, CancellationToken stop)
    {
        response.ContentType = "text/event-stream";
        response.Headers["Cache-Control"] = "no-store";
        response.SendChunked = true;
        var client = Channel.CreateUnbounded<string>();
        client.Writer.TryWrite($"event: state\ndata: {Volatile.Read(ref _state)}\n\n");
        _clients[client] = 0;
        Interlocked.Increment(ref _connections);
        try
        {
            while (!stop.IsCancellationRequested)
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop);
                timeout.CancelAfter(KeepAlive);
                string text;
                try { text = await client.Reader.ReadAsync(timeout.Token); }
                catch (OperationCanceledException) when (!stop.IsCancellationRequested) { text = ": ainda aqui\n\n"; } // descobre quem fechou
                await response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(text), stop);
                await response.OutputStream.FlushAsync(stop);
            }
        }
        finally { _clients.TryRemove(client, out _); }
    }

    static readonly Lazy<string> Html = new(() =>
    {
        using var stream = typeof(StreamServer).Assembly.GetManifestResourceStream("overlay.html")!;
        return new StreamReader(stream).ReadToEnd();
    });

    // O JSON sai do System.Text.Json com < e & escapados, então não consegue fechar a tag <script>.
    string Page() => Html.Value.Replace("/*STATE*/null", Volatile.Read(ref _state));
}
