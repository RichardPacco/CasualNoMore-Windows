using System.Buffers.Binary;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Threading;
using NVorbis;

namespace CasualNoMore;

/// <summary>O som que a pessoa escolheu para quando sai uma conquista. File vazio = o do Windows.</summary>
public sealed class SoundOptions
{
    public const int DefaultVolume = 80, LeastVolume = 5;
    /// <summary>A cópia, na pasta de dados do app.</summary>
    public string File { get; set; } = "";
    /// <summary>O nome do arquivo original, só para mostrar.</summary>
    public string Name { get; set; } = "";
    public int Volume { get; set; } = DefaultVolume;
}

/// <summary>Toca um arquivo neste computador. Os testes usam outro, para não fazer barulho.</summary>
public interface ISoundPlayer
{
    /// <summary>O som acabou sozinho. Falso = o Windows não conseguiu tocar.</summary>
    event Action<bool>? Ended;
    /// <param name="volume">De 0 a 100.</param>
    void Play(string file, int volume);
    void SetVolume(int volume);
    void Stop();
}

/// <summary>
/// O som da conquista. O arquivo escolhido é copiado para a pasta de dados, para continuar tocando se o original for movido ou apagado.
/// O tocador do Windows não conhece OGG: a cópia dele é um WAV.
/// </summary>
public sealed partial class UnlockSound(Settings settings, ISoundPlayer player)
{
    public const long MostBytes = 50 * 1024 * 1024;
    /// <summary>Uma música inteira não toca por cima do jogo: baixa no fim e para.</summary>
    public static readonly TimeSpan Longest = TimeSpan.FromSeconds(30), Fade = TimeSpan.FromSeconds(2);
    /// <summary>Os formatos que dá para escolher.</summary>
    public static readonly string[] Types = ["wav", "mp3", "ogg"];

    [GeneratedRegex(@"^conquista-[0-9a-f]{12}\.(wav|mp3)$")]
    private static partial Regex Stored();

    SoundOptions Data => settings.Data.UnlockSound;
    string Folder => FolderIn(settings.Folder);
    Task _sweeping = Task.CompletedTask;
    static string FolderIn(string data) => Path.Combine(data, "desktop_sounds");

    /// <summary>Começou, parou, mudou o arquivo ou deu errado.</summary>
    public event Action? Changed;
    /// <summary>Saiu uma conquista, e o som dela não tocou.</summary>
    public event Action? Failed;

    public bool Has => Data.File != "";
    public string Name => Data.Name;
    /// <summary>A chave do texto do último problema, ou vazio.</summary>
    public string Problem { get; private set; } = "";
    public bool Playing { get; private set; }
    /// <summary>O que está tocando é só para a pessoa ouvir.</summary>
    public bool Trying { get; private set; }

    public int Volume
    {
        get => Data.Volume;
        set
        {
            Data.Volume = Math.Clamp(value, SoundOptions.LeastVolume, 100);
            if (Playing) player.SetVolume(Data.Volume);
            settings.Save();
        }
    }

    /// <summary>Um arquivo editado à mão, ou a cópia que sumiu: vale o som do Windows, em vez de tentar tocar outra coisa.</summary>
    internal static SoundOptions Fix(SoundOptions? data, string folder)
    {
        data ??= new();
        if (!Stored().IsMatch(data.File ?? "") || !File.Exists(Path.Combine(FolderIn(folder), data.File!))) (data.File, data.Name) = ("", "");
        data.Name ??= "";
        data.Volume = Math.Clamp(data.Volume, SoundOptions.LeastVolume, 100);
        return data;
    }

    /// <summary>Passa a usar este arquivo. Falso = não deu, e o de antes continua.</summary>
    public async Task<bool> UseAsync(string path)
    {
        Stop();
        await _sweeping; // pode estar apagando este mesmo arquivo, que a pessoa tirou e quer de volta
        try
        {
            byte[] bytes;
            await using (var source = File.OpenRead(path))
            {
                if (source.Length > MostBytes) return Fail("soundTooBig");
                bytes = new byte[source.Length];
                await source.ReadExactlyAsync(bytes);
            }
            if (TypeOf(bytes) is not { } type) return Fail("soundBadType");
            var name = Convert.ToHexString(SHA256.HashData(bytes))[..12].ToLowerInvariant();
            if (type == "ogg")
            {
                if (await Task.Run(() => ToWave(bytes)) is not { } wave) return Fail("soundBadOgg");
                (bytes, type) = (wave, "wav");
            }
            var file = $"conquista-{name}.{type}";
            Directory.CreateDirectory(Folder);
            // inteiro ou nada: o nome é o do conteúdo, e o mesmo arquivo escolhido de novo já está lá, talvez em uso
            var copy = new FileInfo(Path.Combine(Folder, file));
            if (!copy.Exists || copy.Length != bytes.Length)
            {
                await File.WriteAllBytesAsync(copy.FullName + ".tmp", bytes);
                File.Move(copy.FullName + ".tmp", copy.FullName, true);
            }
            (Data.File, Data.Name, Problem) = (file, Path.GetFileName(path), "");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException) { return Fail("soundUnread"); }
        await KeepAsync();
        return true;
    }

    /// <summary>Volta para o som do Windows.</summary>
    public Task ClearAsync()
    {
        Stop();
        (Data.File, Data.Name, Problem) = ("", "", "");
        return KeepAsync();
    }

    bool Fail(string problem)
    {
        Problem = problem;
        Changed?.Invoke();
        return false;
    }

    Task KeepAsync()
    {
        settings.Save();
        Changed?.Invoke();
        return SweepAsync();
    }

    /// <summary>
    /// Apaga as cópias que não servem mais, e só as do app. Uma ainda em uso sai na próxima vez, ou quando o app abrir de novo.
    /// Em segundo plano: o tocador do Windows demora a soltar o arquivo, e a janela congelaria.
    /// </summary>
    public Task SweepAsync()
    {
        var keep = Data.File;
        return _sweeping = Task.Run(() => Sweep(keep));
    }

    void Sweep(string keep)
    {
        try
        {
            if (!Directory.Exists(Folder)) return;
            foreach (var old in Directory.GetFiles(Folder).Where(f => Stored().IsMatch(Path.GetFileName(f).Replace(".tmp", "")) && Path.GetFileName(f) != keep))
                try { File.Delete(old); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    /// <summary>Toca o arquivo escolhido. Outra conquista no meio começa o som de novo.</summary>
    /// <param name="trying">A pessoa só quer ouvir. Falso = saiu uma conquista.</param>
    public void Play(bool trying)
    {
        if (!Has) return;
        player.Ended -= OnEnded;
        player.Ended += OnEnded;
        (Playing, Trying, Problem) = (true, trying, "");
        try { player.Play(Path.Combine(Folder, Data.File), Data.Volume); }
        catch (Exception e) when (e is InvalidWmpVersionException or COMException or InvalidOperationException or NotSupportedException or IOException or UriFormatException)
        {
            OnEnded(false); // há Windows sem o tocador; o aviso não pode cair junto
            return;
        }
        Changed?.Invoke();
    }

    public void Stop()
    {
        if (!Playing) return;
        Playing = false;
        player.Stop();
        Changed?.Invoke();
    }

    void OnEnded(bool whole)
    {
        Playing = false;
        if (!whole) Problem = "soundUnplayed";
        Changed?.Invoke();
        if (!whole && !Trying) Failed?.Invoke();
    }

    /// <summary>O formato, pelo conteúdo: um arquivo com a extensão trocada não tocaria.</summary>
    internal static string? TypeOf(ReadOnlySpan<byte> bytes)
    {
        static bool Is(ReadOnlySpan<byte> bytes, int at, string text) => bytes.Length >= at + text.Length && bytes.Slice(at, text.Length).SequenceEqual(Encoding.ASCII.GetBytes(text));
        if (Is(bytes, 0, "OggS")) return "ogg";
        if (Is(bytes, 0, "RIFF") && Is(bytes, 8, "WAVE")) return "wav";
        if (Is(bytes, 0, "ID3")) return "mp3";
        // sem a etiqueta, um MP3 começa num quadro de áudio, às vezes depois de alguns zeros
        var start = bytes.IndexOfAnyExcept((byte)0);
        return start >= 0 && bytes.Length > start + 3 && bytes[start] == 0xFF && (bytes[start + 1] & 0xE6) == 0xE2 && (bytes[start + 1] & 0x18) != 0x08
            && (bytes[start + 2] & 0xF0) is not 0 and not 0xF0 && (bytes[start + 2] & 0x0C) != 0x0C ? "mp3" : null;
    }

    /// <summary>Um OGG (Vorbis) como WAV de 16 bits, só o tanto que toca. null = estragado, ou é Opus.</summary>
    internal static byte[]? ToWave(byte[] ogg)
    {
        try
        {
            using var reader = new VorbisReader(new MemoryStream(ogg), true);
            var (from, to, most) = (reader.Channels, Math.Min(reader.Channels, 2), (long)(Longest.TotalSeconds * reader.SampleRate));
            using var file = new MemoryStream();
            file.SetLength(file.Position = 44);
            var (block, one, frames) = (new float[from * 4096], new byte[2], 0L);
            while (frames < most && reader.ReadSamples(block, 0, block.Length) is > 0 and var read)
                for (var at = 0; at + from <= read && frames < most; at += from, frames++)
                    for (var channel = 0; channel < to; channel++)
                    {
                        // mais de dois canais viram um só, repetido: nenhum se perde
                        var value = from <= 2 ? block[at + channel] : block.AsSpan(at, from).ToArray().Average();
                        BinaryPrimitives.WriteInt16LittleEndian(one, (short)(Math.Clamp(value, -1, 1) * short.MaxValue));
                        file.Write(one);
                    }
            if (frames == 0) return null;
            var size = (int)(file.Length - 44);
            file.Position = 0;
            using var head = new BinaryWriter(file, Encoding.ASCII, true);
            void Text(string text) => head.Write(Encoding.ASCII.GetBytes(text));
            Text("RIFF"); head.Write(36 + size); Text("WAVEfmt "); head.Write(16); head.Write((short)1); head.Write((short)to); head.Write(reader.SampleRate);
            head.Write(reader.SampleRate * to * 2); head.Write((short)(to * 2)); head.Write((short)16); Text("data"); head.Write(size);
            head.Flush();
            return file.ToArray();
        }
        catch (Exception e) when (e is not OutOfMemoryException) { return null; } // um arquivo estragado faz a biblioteca falhar de várias formas
    }
}

/// <summary>O tocador do Windows.</summary>
sealed class WindowsPlayer : ISoundPlayer
{
    readonly DispatcherTimer _clock = new() { Interval = TimeSpan.FromMilliseconds(80) };
    MediaPlayer? _player;
    double _volume;

    public event Action<bool>? Ended;

    internal TimeSpan Position => _player?.Position ?? default;

    public WindowsPlayer() => _clock.Tick += (_, _) => Watch();

    public void Play(string file, int volume)
    {
        Stop();
        var player = _player = new();
        player.MediaEnded += (_, _) => End(player, true);
        player.MediaFailed += (_, _) => End(player, false);
        SetVolume(volume);
        player.Open(new(file));
        player.Play();
        _clock.Start();
    }

    public void SetVolume(int volume)
    {
        _volume = volume / 100.0;
        Watch();
    }

    /// <summary>Baixa o volume no fim dos 30 segundos.</summary>
    void Watch()
    {
        if (_player is not { } player) return;
        var left = UnlockSound.Longest - player.Position;
        if (left <= TimeSpan.Zero) End(player, true);
        else player.Volume = _volume * Math.Min(1, left / UnlockSound.Fade);
    }

    void End(MediaPlayer player, bool whole)
    {
        if (player != _player) return; // de um som que já foi trocado
        Stop();
        Ended?.Invoke(whole);
    }

    public void Stop()
    {
        _clock.Stop();
        _player?.Close();
        _player = null;
    }
}
