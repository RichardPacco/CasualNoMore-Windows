using System.Windows.Threading;
using CasualNoMore;
using OggVorbisEncoder;

namespace CasualNoMore.Tests;

/// <summary>O arquivo do som da conquista: o que entra, onde fica e como toca.</summary>
[Collection("Idioma")]
public sealed class SoundTests : IDisposable
{
    readonly TempFolder _folder = new();
    readonly FakePlayer _player = new();
    readonly Settings _settings;
    readonly UnlockSound _sound;
    int _failed;
    string Copies => Path.Combine(_folder.Path, "desktop_sounds");
    string Copy => Path.Combine(Copies, _settings.Data.UnlockSound.File);

    public SoundTests()
    {
        _settings = new(_folder.Path);
        _sound = new(_settings, _player);
        _sound.Failed += () => _failed++;
    }

    public void Dispose() => _folder.Dispose();

    string Put(string name, byte[] bytes)
    {
        var path = Path.Combine(Directory.CreateDirectory(Path.Combine(_folder.Path, "da pessoa")).FullName, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    static byte[] Bytes(string start, int length = 64) => [.. start.Select(c => (byte)c), .. new byte[length]];

    /// <summary>Um OGG de verdade, com um tom em cada canal.</summary>
    static byte[] Ogg(double seconds, int channels = 2, int rate = 44100)
    {
        var info = VorbisInfo.InitVariableBitRate(channels, rate, 0.5f);
        var stream = new OggStream(7);
        using var file = new MemoryStream();
        void Pages(bool force) { while (stream.PageOut(out var page, force)) { file.Write(page.Header); file.Write(page.Body); } }
        stream.PacketIn(HeaderPacketBuilder.BuildInfoPacket(info));
        stream.PacketIn(HeaderPacketBuilder.BuildCommentsPacket(new Comments()));
        stream.PacketIn(HeaderPacketBuilder.BuildBooksPacket(info));
        Pages(true);
        var state = ProcessingState.Create(info);
        void Packets() { while (!stream.Finished && state.PacketOut(out var packet)) { stream.PacketIn(packet); Pages(false); } }
        var left = (int)(seconds * rate);
        for (var at = 0; left > 0; at += 1024, left -= 1024)
        {
            var size = Math.Min(1024, left);
            state.WriteData(Enumerable.Range(0, channels).Select(c => Enumerable.Range(at, size).Select(i => (float)(0.4 * Math.Sin(i * (c + 1) * 0.1))).ToArray()).ToArray(), size);
            Packets();
        }
        state.WriteEndOfStream();
        Packets();
        Pages(true);
        return file.ToArray();
    }

    [Fact]
    public void O_formato_vem_do_conteudo_e_nao_da_extensao()
    {
        var known = new (byte[] Bytes, string? Type)[]
        {
            (Bytes("OggS"), "ogg"), (Bytes("RIFF\x10\0\0\0WAVEfmt "), "wav"), (Bytes("ID3\x04"), "mp3"),
            (Bytes("\u00FF\u00FB\u0090\0"), "mp3"), (Bytes("\0\0\0\0\u00FF\u00FB\u0090\0"), "mp3"), (Bytes("\u00FF\u00F3\u0040\0"), "mp3"),
            (Bytes("\u00FF\u00F1\u0050\0"), null), // AAC solto
            (Bytes("\u00FF\u00FEa\0b\0"), null), // texto em UTF-16
            (Bytes("fLaC"), null), (Bytes("\u00FF\u00D8\u00FF\u00E0"), null), (Bytes("RIFF\x10\0\0\0AVI "), null), (Bytes("MZ\u0090"), null), ([], null), ([0xFF], null), (new byte[100], null),
        };
        foreach (var (bytes, type) in known) Assert.Equal(type, UnlockSound.TypeOf(bytes));
        Assert.Equal(("wav", "ogg"), (UnlockSound.TypeOf(FakePlayer.Wave(0.1)), UnlockSound.TypeOf(Ogg(0.2))));
    }

    [Theory]
    [InlineData(1, 1, 1)]
    [InlineData(2, 1.5, 1.5)]
    [InlineData(2, 40, 30)] // só o tanto que toca
    public void Um_ogg_vira_wav(int channels, double seconds, double kept)
    {
        var wave = UnlockSound.ToWave(Ogg(seconds, channels))!;
        Assert.Equal("wav", UnlockSound.TypeOf(wave));
        int At(int place) => BitConverter.ToInt32(wave, place);
        Assert.Equal((channels, 44100, 16, wave.Length - 8, wave.Length - 44), (BitConverter.ToInt16(wave, 22), At(24), BitConverter.ToInt16(wave, 34), At(4), At(40)));
        Assert.InRange(At(40) / (44100.0 * channels * 2), kept - 0.05, kept + 0.05);
        // é o mesmo tom, e não ruído nem silêncio
        var samples = Enumerable.Range(4000, 2000).Select(i => BitConverter.ToInt16(wave, 44 + i * channels * 2) / 32767.0).ToList();
        Assert.InRange(samples.Max(), 0.3, 0.5);
        // a codificação pode atrasar o começo: compara com o tom na fase em que ele estiver
        var (sin, cos) = (samples.Select((s, i) => s * Math.Sin(i * 0.1)).Average() * 2, samples.Select((s, i) => s * Math.Cos(i * 0.1)).Average() * 2);
        Assert.True(samples.Select((s, i) => Math.Abs(s - sin * Math.Sin(i * 0.1) - cos * Math.Cos(i * 0.1))).Average() < 0.03, "o som saiu diferente");
    }

    [Fact]
    public async Task Guarda_uma_copia_so_e_continua_sem_o_original()
    {
        Assert.False(_sound.Has);
        var music = Put("vitória.wav", FakePlayer.Wave(0.2));
        Assert.True(await _sound.UseAsync(music));
        File.Delete(music);
        var saved = new Settings(_folder.Path).Data.UnlockSound;
        Assert.Equal(("vitória.wav", 80, true), (saved.Name, saved.Volume, saved.File != ""));
        Assert.Equal(FakePlayer.Wave(0.2), File.ReadAllBytes(Copy));
        Assert.DoesNotContain("da pessoa", File.ReadAllText(Path.Combine(_folder.Path, "desktop.json"))); // a pasta dela não fica guardada

        // o que não serve não tira o que já havia
        var huge = Path.Combine(_folder.Path, "enorme.mp3");
        using (var file = File.Create(huge)) file.SetLength(UnlockSound.MostBytes + 1);
        foreach (var (path, problem) in new[]
                 {
                     (Put("foto.mp3", Bytes("\u00FF\u00D8")), "soundBadType"), (Put("vazio.wav", []), "soundBadType"), (huge, "soundTooBig"), (Path.Combine(_folder.Path, "sumiu.mp3"), "soundUnread"),
                     (Put("estragado.ogg", Bytes("OggS")), "soundBadOgg"), (Put("cortado.ogg", Ogg(1)[..200]), "soundBadOgg"), (Put("opus.ogg", Bytes("OggS\0\x02\0\0\0\0\0\0\0\0\x01\0\0\0\0\0\0\0\0\0\0\0\x01\x13OpusHead")), "soundBadOgg"),
                 })
        {
            Assert.False(await _sound.UseAsync(path));
            Assert.Equal((problem, saved.File), (_sound.Problem, _settings.Data.UnlockSound.File));
            Assert.True(Lang.Texts.ContainsKey(problem));
        }

        // o mesmo de novo não regrava a cópia, que pode estar tocando
        using (File.Open(Copy, FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.True(await _sound.UseAsync(Put("outro nome.wav", FakePlayer.Wave(0.2))));
        Assert.Equal(("outro nome.wav", saved.File, ""), (_sound.Name, _settings.Data.UnlockSound.File, _sound.Problem));

        // outro no lugar: a cópia antiga sai, e o que não é do app fica
        File.WriteAllText(Path.Combine(Copies, "anotação.txt"), "da pessoa");
        Assert.True(await _sound.UseAsync(Put("fim.ogg", Ogg(0.5))));
        Assert.Equal(("fim.ogg", ".wav"), (_sound.Name, Path.GetExtension(_settings.Data.UnlockSound.File)));
        Assert.Equal(["anotação.txt", _settings.Data.UnlockSound.File], Directory.GetFiles(Copies).Select(Path.GetFileName).Order());
        await _sound.ClearAsync();
        Assert.False(_sound.Has || new Settings(_folder.Path).Data.UnlockSound.File != "");
        Assert.Single(Directory.GetFiles(Copies));

        // uma cópia que estava em uso na hora de apagar sai quando o app abre de novo
        await _sound.UseAsync(Put("vitória.wav", FakePlayer.Wave(0.2)));
        using (File.Open(Copy, FileMode.Open, FileAccess.Read, FileShare.Read)) await _sound.ClearAsync();
        Assert.Equal(2, Directory.GetFiles(Copies).Length);
        await new UnlockSound(new Settings(_folder.Path), _player).SweepAsync();
        Assert.Equal(["anotação.txt"], Directory.GetFiles(Copies).Select(Path.GetFileName));

        // tirar e escolher o mesmo logo em seguida: a cópia não some
        for (var i = 0; i < 20; i++)
        {
            await _sound.UseAsync(Put("vitória.wav", FakePlayer.Wave(0.2)));
            _ = _sound.ClearAsync();
            Assert.True(await _sound.UseAsync(Put("vitória.wav", FakePlayer.Wave(0.2))) && File.Exists(Copy));
        }

        // limpar o app leva a cópia junto
        await _sound.UseAsync(Put("vitória.wav", FakePlayer.Wave(0.2)));
        Assert.True(await _settings.EraseAsync() && !Directory.Exists(Copies));
    }

    [Theory]
    [InlineData("""{"File":"../desktop.json","Name":"x","Volume":900}""", 100)]
    [InlineData("""{"File":"conquista-0123456789ab.mp3","Name":"sumiu.mp3","Volume":-1}""", 5)]
    [InlineData("""{"File":null,"Name":null}""", 80)]
    [InlineData("null", 80)]
    public void Configuracao_quebrada_ou_sem_a_copia_volta_ao_som_do_Windows(string saved, int volume)
    {
        File.WriteAllText(Path.Combine(_folder.Path, "desktop.json"), $$"""{"UnlockSound":{{saved}}}""");
        var data = new Settings(_folder.Path).Data.UnlockSound;
        Assert.Equal(("", "", volume), (data.File, data.Name, data.Volume));
    }

    [Fact]
    public async Task Ouvir_parar_volume_e_o_que_o_Windows_nao_toca()
    {
        _sound.Play(trying: false); // sem arquivo, nada
        Assert.Empty(_player.Log);
        await _sound.UseAsync(Put("a.wav", FakePlayer.Wave(0.2)));
        _sound.Volume = 40;
        Assert.Equal(40, new Settings(_folder.Path).Data.UnlockSound.Volume);
        _sound.Play(trying: true);
        Assert.True(_sound.Playing && _sound.Trying);
        _sound.Volume = 120; // na hora, enquanto toca
        Assert.Equal(["toca .wav 40", "volume 100"], _player.Log);
        _player.End();
        Assert.Equal((false, "", 0), (_sound.Playing, _sound.Problem, _failed));
        // não deu: ouvindo, só diz; numa conquista, quem mostra a janela toca o do Windows
        _sound.Play(trying: true);
        _player.End(whole: false);
        Assert.Equal((false, "soundUnplayed", 0), (_sound.Playing, _sound.Problem, _failed));
        _sound.Play(trying: false);
        _player.End(whole: false);
        Assert.Equal(1, _failed);
        _player.Broken = true; // um Windows sem o tocador
        _sound.Play(trying: false);
        Assert.Equal((false, 2), (_sound.Playing, _failed));
        _player.Broken = false;
        // trocar no meio para o de antes
        _sound.Play(trying: true);
        await _sound.UseAsync(Put("b.wav", FakePlayer.Wave(0.3)));
        Assert.Equal((false, null), (_sound.Playing, _player.File));
    }

    /// <summary>O tocador de verdade, com o volume em zero. Só com CNM_SONS (arquivos separados por |), porque o GitHub não tem placa de som.</summary>
    [Fact]
    public void Tocador_do_Windows() => OnUi(async () =>
    {
        if (Environment.GetEnvironmentVariable("CNM_SONS")?.Split('|') is not { } files) return;
        var player = new WindowsPlayer();
        var ended = new List<bool>();
        player.Ended += ended.Add;
        async Task Until(Func<bool> done) { for (var i = 0; i < 100 && !done(); i++) await Task.Delay(50); Assert.True(done()); }
        player.Play(Put("curto.wav", FakePlayer.Wave(0.5)), 0);
        await Until(() => ended.Count == 1);
        player.Play(Put("ruim.mp3", Bytes("nada de som", 2000)), 0);
        await Until(() => ended.Count == 2);
        Assert.Equal([true, false], ended);
        foreach (var file in files.Append(Put("tom.ogg", Ogg(3))))
        {
            player.Stop(); // como no app, antes de trocar
            Assert.True(await _sound.UseAsync(file), file + " " + _sound.Problem);
            player.Play(Copy, 0); // o de antes para e não avisa
            await Until(() => player.Position > TimeSpan.FromMilliseconds(200) || ended.Count > 2);
            Assert.True(ended.Count == 2, $"{file}: {string.Join(" ", ended)}, em {player.Position}");
        }
        player.Stop();
    });

    static void OnUi(Func<Task> test)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var frame = new DispatcherFrame();
            async Task Go() { try { await test(); } catch (Exception e) { error = e; } finally { frame.Continue = false; } }
            _ = Go();
            Dispatcher.PushFrame(frame);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null) throw new Exception(error.ToString());
    }
}
