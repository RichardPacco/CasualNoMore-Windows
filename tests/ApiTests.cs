using System.Net;
using System.Text.Json;
using CasualNoMore;

namespace CasualNoMore.Tests;

public class ApiTests
{
    /// <summary>Responde sempre o mesmo e guarda o endereço pedido.</summary>
    sealed class Canned(HttpStatusCode status, byte[] body) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        public HttpStatusCode Status { get; set; } = status;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request.RequestUri!);
            Assert.NotEmpty(request.Headers.UserAgent);
            return Task.FromResult(new HttpResponseMessage(Status) { Content = new ByteArrayContent(body) });
        }
    }

    static Canned Json(string body, HttpStatusCode status = HttpStatusCode.OK) => new(status, System.Text.Encoding.UTF8.GetBytes(body));

    [Fact]
    public async Task Endereco_escapa_usuario_e_chave()
    {
        var http = Json("{}");
        await new ApiClient("a&b=c d", "k+/&", http).ProfileAsync();
        Assert.Equal("https://retroachievements.org/API/API_GetUserProfile.php?u=a%26b%3Dc%20d&y=k%2B%2F%26", http.Requests[0].AbsoluteUri);
    }

    [Theory]
    [InlineData(401, ApiErrorKind.Auth)]
    [InlineData(403, ApiErrorKind.Auth)]
    [InlineData(404, ApiErrorKind.NotFound)]
    [InlineData(429, ApiErrorKind.RateLimit)]
    [InlineData(500, ApiErrorKind.Server)]
    [InlineData(503, ApiErrorKind.Server)]
    public async Task Erros_http_viram_erros_do_app_sem_a_chave(int status, ApiErrorKind kind)
    {
        var api = new ApiClient("jogador", "segredo", Json("", (HttpStatusCode)status));
        var error = await Assert.ThrowsAsync<ApiException>(api.ProfileAsync);
        Assert.Equal(kind, error.Kind);
        Assert.DoesNotContain("segredo", error.ToString());
    }

    [Theory]
    [InlineData("<html>manutenção</html>")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("null")]
    public async Task Resposta_estranha_no_jogo_vira_erro_tratado(string body)
    {
        var api = new ApiClient("jogador", "segredo", Json(body));
        Assert.Equal(ApiErrorKind.Server, (await Assert.ThrowsAsync<ApiException>(() => api.GameAsync(1))).Kind);
    }

    [Fact]
    public void Jogo_aceita_numeros_como_texto_e_campos_faltando()
    {
        var game = Game.Parse(JsonDocument.Parse("""
            {"ID":"5","Title":"Jogo","NumDistinctPlayers":"200","Achievements":{
              "1":{"ID":"1","Points":"10","type":"Win-Condition","DateEarned":"2024-05-01 12:30:00","DateEarnedHardcore":""},
              "2":{"ID":2,"Type":"missable","DateEarnedHardcore":"data ruim"},
              "3":{"ID":3,"type":null}}}
            """).RootElement);
        Assert.Equal((5, 200, 3), (game.Id, game.Players, game.Achievements.Count));
        var first = game.Achievements[1];
        Assert.Equal((10, AchievementType.WinCondition, UnlockState.Softcore), (first.Points, first.Type, first.State));
        Assert.Equal(new DateTime(2024, 5, 1, 12, 30, 0, DateTimeKind.Utc), first.Earned);
        Assert.Equal((AchievementType.Missable, UnlockState.Locked), (game.Achievements[2].Type, game.Achievements[2].State));
        Assert.Equal(AchievementType.None, game.Achievements[3].Type);
        Assert.Equal((0, 0, 10), (game.NumUnlocked, game.PointsUnlocked, game.PointsTotal));
    }

    [Fact]
    public void Icone_apagado_ate_desbloquear_em_hardcore()
    {
        var a = new Achievement { Id = 1, Badge = "123", Earned = DateTime.UtcNow };
        Assert.Equal("/Badge/123_lock.png", a.BadgePath);
        a.EarnedHardcore = DateTime.UtcNow;
        Assert.Equal("/Badge/123.png", a.BadgePath);
    }

    static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    [Fact]
    public async Task Imagem_e_baixada_uma_vez_e_fica_no_disco()
    {
        using var folder = new TempFolder();
        var http = new Canned(HttpStatusCode.OK, Png);
        var cache = new ImageCache(folder.Path, http);
        Assert.NotNull(await cache.GetAsync("/Badge/1.png"));
        Assert.NotNull(await cache.GetAsync("/Badge/1.png"));
        Assert.NotNull(await new ImageCache(folder.Path, http).GetAsync("/Badge/1.png"));
        Assert.Single(http.Requests);
        Assert.Equal("https://media.retroachievements.org/Badge/1.png", http.Requests[0].AbsoluteUri);
    }

    [Fact]
    public async Task Imagem_que_falhou_ou_estragou_no_disco_e_baixada_de_novo()
    {
        using var folder = new TempFolder();
        var http = new Canned(HttpStatusCode.NotFound, Png);
        var cache = new ImageCache(folder.Path, http);
        Assert.Null(await cache.GetAsync("/Badge/1.png"));
        http.Status = HttpStatusCode.OK;
        Assert.NotNull(await cache.GetAsync("/Badge/1.png"));
        File.WriteAllText(Path.Combine(folder.Path, "Badge_1.png"), "estragado");
        Assert.NotNull(await new ImageCache(folder.Path, http).GetAsync("/Badge/1.png"));
        Assert.Equal(3, http.Requests.Count);
    }

    [Theory]
    [InlineData("")]
    [InlineData("/Badge/../../x.png")]
    [InlineData("//outro.site/x.png")]
    [InlineData("/Outra/x.png")]
    [InlineData("/Badge/a/b.png")]
    public async Task Endereco_de_imagem_suspeito_nao_e_buscado(string path)
    {
        using var folder = new TempFolder();
        var http = new Canned(HttpStatusCode.OK, Png);
        Assert.Null(await new ImageCache(folder.Path, http).GetAsync(path));
        Assert.Empty(http.Requests);
    }
}
