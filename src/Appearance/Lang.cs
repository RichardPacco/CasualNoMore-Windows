using System.Globalization;
using System.Windows;

namespace CasualNoMore;

/// <summary>Textos em português e inglês. Nas telas: {DynamicResource T_chave}; no código: Lang.T("chave").</summary>
public static class Lang
{
    static ResourceDictionary? _resources;

    /// <summary>Sem escolha salva, usa o idioma do Windows.</summary>
    public static string Current { get; private set; } = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pt" ? "pt" : "en";
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Current == "pt" ? "pt-BR" : "en-US");
    public static event Action? Changed;

    public static string T(string key, params object[] args)
    {
        var text = Current == "pt" ? Texts[key].Pt : Texts[key].En;
        return args.Length == 0 ? text : string.Format(Culture, text, args);
    }

    public static void Use(string? language)
    {
        if (language is "pt" or "en") Current = language;
        if (Application.Current is { } app)
        {
            var resources = new ResourceDictionary();
            foreach (var key in Texts.Keys) resources["T_" + key] = T(key);
            app.Resources.MergedDictionaries.Add(resources);
            if (_resources != null) app.Resources.MergedDictionaries.Remove(_resources);
            _resources = resources;
        }
        Changed?.Invoke();
    }

    internal static readonly Dictionary<string, (string Pt, string En)> Texts = new()
    {
        // janela principal
        ["refresh"] = ("Atualizar", "Refresh"),
        ["refreshing"] = ("Atualizando...", "Refreshing..."),
        ["chooseGame"] = ("Escolher jogo", "Choose game"),
        ["settings"] = ("Configurações", "Settings"),
        ["follow"] = ("Seguir o jogo atual", "Follow current game"),
        ["followTip"] = ("Troca sozinho para o último jogo registrado na sua conta", "Switches to the last game recorded on your account"),
        ["topmost"] = ("Sempre visível", "Always on top"),
        ["sound"] = ("Som", "Sound"),
        ["hideUnlocked"] = ("Ocultar desbloqueadas", "Hide unlocked"),
        ["pinned"] = ("Fixadas", "Pinned"),
        ["clear"] = ("Limpar", "Clear"),
        ["clearTip"] = ("Desfixar todas as conquistas deste jogo", "Unpin every achievement in this game"),
        ["undo"] = ("Desfazer", "Undo"),
        ["undoTip"] = ("Fixar de novo as que o Limpar tirou", "Pin again what Clear removed"),
        ["noPins"] = ("Nenhuma fixada. Use o alfinete de uma conquista para acompanhá-la aqui.", "Nothing pinned. Use an achievement's pin to track it here."),
        ["missables"] = ("Perdíveis", "Missable"),
        ["canMiss"] = ("que você ainda pode perder", "you can still miss"),
        ["lockedTab"] = ("Bloqueadas", "Locked"),
        ["unlockedTab"] = ("Desbloqueadas", "Unlocked"),
        ["filter"] = ("Filtrar conquistas", "Filter achievements"),
        ["progressA11y"] = ("Conquistas desbloqueadas em hardcore", "Achievements unlocked in hardcore"),
        ["loadingGame"] = ("Carregando jogo...", "Loading game..."),
        ["noGame"] = ("Nenhum jogo selecionado", "No game selected"),
        ["points"] = ("{0:N0} pontos", "{0:N0} points"),
        ["achievements"] = ("{0}/{1} conquistas", "{0}/{1} achievements"),
        ["connecting"] = ("Conectando...", "Connecting..."),
        ["nextIn"] = ("Próxima atualização em {0} s", "Next update in {0} s"),
        ["unlockedOne"] = ("Conquista desbloqueada: {0}", "Achievement unlocked: {0}"),
        ["unlockedMany"] = ("Conquistas desbloqueadas: {0}", "Achievements unlocked: {0}"),
        ["unlockedSoftcore"] = ("Desbloqueio só em softcore (não conta): {0}", "Softcore-only unlock (doesn't count): {0}"),
        ["noMissableMatch"] = ("Nenhuma perdível corresponde ao filtro.", "No missable achievements match the filter."),
        ["missableDone"] = ("Você já garantiu todas as perdíveis deste jogo.", "You already have every missable achievement in this game."),
        ["noMissable"] = ("Este jogo não tem conquistas marcadas como perdíveis no RetroAchievements.", "This game has no achievements marked as missable on RetroAchievements."),
        ["pickGame"] = ("Escolha um jogo ou marque \"Seguir o jogo atual\".", "Choose a game or turn on \"Follow current game\"."),
        ["noAchievements"] = ("Este jogo ainda não tem conquistas.", "This game has no achievements yet."),
        ["noMatch"] = ("Nenhuma conquista corresponde ao filtro.", "No achievements match the filter."),
        ["noneUnlocked"] = ("Nenhuma conquista desbloqueada ainda.", "No achievements unlocked yet."),
        ["noneLocked"] = ("Nada bloqueado por aqui.", "Nothing locked here."),
        ["resizeTip"] = ("Arraste para mudar a largura. Clique duplo volta ao padrão.", "Drag to change the width. Double-click to reset."),
        // conquista
        ["pin"] = ("Fixar {0}", "Pin {0}"),
        ["unpin"] = ("Desafixar {0}", "Unpin {0}"),
        ["unlockedAt"] = ("Desbloqueada em {0:dd/MM/yyyy HH:mm}", "Unlocked on {0:MMM d, yyyy h:mm tt}"),
        ["softcoreOnly"] = ("Só em softcore (não conta)", "Softcore only (doesn't count)"),
        ["locked"] = ("Bloqueada", "Locked"),
        ["progression"] = ("Progressão", "Progression"),
        ["win"] = ("Vitória", "Win condition"),
        ["missable"] = ("Perdível", "Missable"),
        ["rarityTip"] = ("Jogadores que têm esta conquista", "Players who have this achievement"),
        ["hardcoreTip"] = ("Só em hardcore", "Hardcore only"),
        // comentários
        ["comments"] = ("Comentários", "Comments"),
        ["openComments"] = ("Abre os comentários da conquista", "Opens the achievement's comments"),
        ["closeComments"] = ("Fechar comentários (Esc)", "Close comments (Esc)"),
        ["reloadComments"] = ("Buscar comentários novos", "Check for new comments"),
        ["loadingComments"] = ("Carregando comentários...", "Loading comments..."),
        ["commentOne"] = ("1 comentário", "1 comment"),
        ["commentMany"] = ("{0} comentários", "{0} comments"),
        ["noComments"] = ("Nenhum comentário ainda.", "No comments yet."),
        ["tryAgain"] = ("Tentar de novo", "Try again"),
        ["pageOf"] = ("Página {0} de {1}", "Page {0} of {1}"),
        ["previousPage"] = ("Página anterior", "Previous page"),
        ["nextPage"] = ("Próxima página", "Next page"),
        ["dateTime"] = ("{0:dd/MM/yyyy HH:mm}", "{0:MMM d, yyyy h:mm tt}"),
        // entrada
        ["login"] = ("Entrar no RetroAchievements", "Sign in to RetroAchievements"),
        ["user"] = ("Usuário", "Username"),
        ["keyHelp1"] = ("A Web API Key não é a sua senha. Abra as ", "The Web API Key is not your password. Open the "),
        ["keyHelp2"] = ("configurações do RetroAchievements", "RetroAchievements settings"),
        ["keyHelp3"] = (", entre em \"Applications\" e copie a chave em \"API Access\".", ", go to \"Applications\" and copy the key under \"API Access\"."),
        ["remember"] = ("Lembrar neste computador", "Remember on this computer"),
        ["enter"] = ("Entrar", "Sign in"),
        ["cancel"] = ("Cancelar", "Cancel"),
        ["fillBoth"] = ("Preencha o usuário e a Web API Key.", "Enter your username and Web API Key."),
        ["checking"] = ("Verificando...", "Checking..."),
        ["keyRevoked"] = ("O RetroAchievements recusou a chave salva. Entre novamente.", "RetroAchievements rejected the saved key. Sign in again."),
        // escolha do jogo
        ["track"] = ("Acompanhar", "Track"),
        ["source"] = ("Origem", "Source"),
        ["search"] = ("Buscar pelo nome", "Search by name"),
        ["recentGames"] = ("Jogados recentemente", "Recently played"),
        ["loadingGames"] = ("Carregando jogos...", "Loading games..."),
        ["noGames"] = ("Nenhum jogo encontrado.", "No games found."),
        ["selectGame"] = ("Selecione um jogo da lista.", "Select a game from the list."),
        ["total"] = ("{0} conquistas", "{0} achievements"),
        // configurações
        ["appearance"] = ("Aparência", "Appearance"),
        ["accentColor"] = ("Cor de destaque", "Accent color"),
        ["colorBarHint"] = ("Clique ou arraste na barra para escolher qualquer cor", "Click or drag the bar to pick any color"),
        ["accentWhite"] = ("Branco", "White"),
        ["accentBlack"] = ("Preto", "Black"),
        ["accentCustom"] = ("Personalizada", "Custom"),
        ["background"] = ("Fundo", "Background"),
        ["bg_windows"] = ("Windows", "Windows"),
        ["windowsTip"] = ("Claro ou escuro, igual ao Windows", "Light or dark, matching Windows"),
        ["bg_black"] = ("Preto", "Black"),
        ["bg_light"] = ("Claro", "Light"),
        ["bg_night"] = ("Noite", "Night"),
        ["bg_graphite"] = ("Grafite", "Graphite"),
        ["bg_navy"] = ("Marinho", "Navy"),
        ["bg_plum"] = ("Ameixa", "Plum"),
        ["bg_forest"] = ("Floresta", "Forest"),
        ["bg_espresso"] = ("Café", "Espresso"),
        ["restoreColors"] = ("Restaurar cores padrão", "Restore default colors"),
        ["language"] = ("Idioma", "Language"),
        ["updateTime"] = ("Tempo de atualização", "Update interval"),
        ["updateHelp"] = ("Tempos menores mostram as novidades antes, mas fazem mais consultas. Se o limite do site for atingido, o app espera e tenta de novo sozinho.", "Shorter intervals show news sooner but make more requests. If the site's limit is reached, the app waits and retries on its own."),
        ["everyUnlock"] = ("Conquistas desbloqueadas", "Unlocked achievements"),
        ["everyUnlockHelp"] = ("Consulta leve, só os desbloqueios recentes", "Light request, recent unlocks only"),
        ["everyProfile"] = ("Jogo atual e atividade", "Current game and activity"),
        ["everyProfileHelp"] = ("Usado para seguir o jogo que você abriu", "Used to follow the game you opened"),
        ["everyFull"] = ("Lista completa do jogo", "Full achievement list"),
        ["everyFullHelp"] = ("Consulta maior, confere tudo de novo", "Larger request, checks everything again"),
        ["restoreTimes"] = ("Restaurar tempos padrão", "Restore default intervals"),
        ["logout"] = ("Sair da conta", "Log out"),
        ["close"] = ("Fechar", "Close"),
        ["second"] = ("1 segundo", "1 second"),
        ["seconds"] = ("{0} segundos", "{0} seconds"),
        ["minute"] = ("1 minuto", "1 minute"),
        ["minutes"] = ("{0} minutos", "{0} minutes"),
        // modo streamer
        ["stream"] = ("Modo streamer", "Streamer mode"),
        ["turnOn"] = ("Ligar", "Turn on"),
        ["turnOff"] = ("Desligar", "Turn off"),
        ["streamOn"] = ("Ligado. A moldura está pronta para o OBS.", "On. The frame is ready for OBS."),
        ["streamOff"] = ("Desligado. Ligue para usar a moldura no OBS.", "Off. Turn it on to use the frame in OBS."),
        ["streamBusy"] = ("A porta {0} já está em uso. Feche a outra janela do CasualNoMore e ligue de novo.", "Port {0} is already in use. Close the other CasualNoMore window and turn it on again."),
        ["streamFormat"] = ("Formato do jogo", "Game format"),
        ["streamWebcam"] = ("Webcam", "Webcam"),
        ["streamChat"] = ("Espaço para o chat", "Chat space"),
        ["streamSide"] = ("Lado da coluna", "Column side"),
        ["show"] = ("Mostrar", "Show"),
        ["streamNoChat"] = ("Sem chat", "No chat"),
        ["left"] = ("Esquerda", "Left"),
        ["right"] = ("Direita", "Right"),
        ["streamColors"] = ("As cores e o idioma da moldura são os do app: mude em Configurações.", "The frame uses the app's colors and language: change them in Settings."),
        ["streamObs"] = ("No OBS", "In OBS"),
        ["streamSteps"] = ("1. Em Fontes, clique em + e escolha Navegador. Cole o endereço abaixo, com largura {0} e altura {1}.\n2. Deixe essa fonte no topo da lista.\n3. Embaixo dela, coloque a captura do jogo, a webcam e o chat nas posições mostradas na prévia.\nAbra o CasualNoMore antes do OBS. Se a moldura não aparecer, use Atualizar na fonte.", "1. In Sources, click + and choose Browser. Paste the address below, with width {0} and height {1}.\n2. Keep that source at the top of the list.\n3. Below it, place the game capture, webcam and chat at the positions shown in the preview.\nOpen CasualNoMore before OBS. If the frame doesn't show up, use Refresh on the source."),
        ["streamAddress"] = ("Endereço para o OBS", "Address for OBS"),
        ["streamOpen"] = ("Ver no navegador", "View in browser"),
        ["streamTestButton"] = ("Testar aviso", "Test alert"),
        ["copy"] = ("Copiar", "Copy"),
        ["copied"] = ("Copiado", "Copied"),
        ["streamSize"] = ("{0}: {1} × {2}, posição {3}, {4}", "{0}: {1} × {2}, position {3}, {4}"),
        ["area_game"] = ("Jogo", "Game"),
        ["area_webcam"] = ("Webcam", "Webcam"),
        ["area_chat"] = ("Chat", "Chat"),
        ["area_progress"] = ("Progresso", "Progress"),
        ["area_targets"] = ("Conquistas", "Achievements"),
        ["slot_last"] = ("Última obtida", "Latest unlock"),
        ["streamSlots"] = ("Conquistas que aparecem, uma por vez", "Achievements shown, one at a time"),
        ["streamTurn"] = ("Tempo de cada uma", "Time for each"),
        ["streamDrag"] = ("Arraste as bordas para esticar ou diminuir e o meio para mover.", "Drag the edges to stretch or shrink, and the middle to move."),
        ["streamKeys"] = ("Pelo teclado: Tab escolhe a área, as setas movem e Shift + setas esticam.", "On the keyboard: Tab picks the area, arrows move it and Shift + arrows stretch it."),
        ["streamRestore"] = ("Restaurar posições", "Restore positions"),
        ["streamOpacity"] = ("Opacidade do fundo", "Background opacity"),
        ["streamEmpty"] = ("Nenhuma no momento", "Nothing right now"),
        ["streamNoWebcam"] = ("Sem", "None"),
        ["streamCamPlace"] = ("Posição da webcam", "Webcam position"),
        ["top"] = ("Em cima", "Top"),
        ["bottom"] = ("Embaixo", "Bottom"),
        ["slot_next"] = ("Próxima", "Up next"),
        ["slot_missable"] = ("Perdível", "Missable"),
        ["slot_hunting"] = ("Caçando agora", "Hunting now"),
        ["hunt"] = ("Caçando agora: mostrar {0} na live", "Hunting now: show {0} on stream"),
        ["unhunt"] = ("Parar de caçar {0}", "Stop hunting {0}"),
        ["streamHunt"] = ("Para escolher a conquista \"caçando agora\", clique na mira do cartão dela.", "To choose the \"hunting now\" achievement, click the target on its card."),
        ["streamResolution"] = ("Resolução do OBS", "OBS resolution"),
        ["area_recent"] = ("Desbloqueadas nesta live", "Unlocked this stream"),
        ["streamRecent"] = ("Desbloqueadas nesta live", "Unlocked this stream"),
        ["streamNow"] = ("agora", "just now"),
        ["streamNone"] = ("Nenhuma ainda", "None yet"),
        ["streamAllDone"] = ("Todas as conquistas desbloqueadas!", "Every achievement unlocked!"),
        ["streamProgress"] = ("{0} de {1} conquistas", "{0} of {1} achievements"),
        ["streamUnlocked"] = ("Conquista desbloqueada", "Achievement unlocked"),
        ["streamSoftcore"] = ("Desbloqueada em softcore", "Unlocked in softcore"),
        ["streamTest"] = ("Aviso de teste", "Test alert"),
        ["streamRarity"] = ("{0} dos jogadores têm", "{0} of players have it"),
        ["streamSample"] = ("Conquista de exemplo", "Sample achievement"),
        ["streamSampleText"] = ("Assim aparece um desbloqueio na live", "This is how an unlock looks on stream"),
        // erros
        ["errAuth"] = ("Usuário ou Web API Key recusados pelo RetroAchievements.", "RetroAchievements rejected the username or Web API Key."),
        ["errLimit"] = ("Limite de consultas do site atingido.", "The site's request limit was reached."),
        ["errNotFound"] = ("Usuário ou jogo não encontrado.", "User or game not found."),
        ["errNetwork"] = ("Sem conexão com o RetroAchievements.", "Couldn't reach RetroAchievements."),
        ["errServer"] = ("O RetroAchievements respondeu com um erro.", "RetroAchievements returned an error."),
        ["errResponse"] = ("Resposta inesperada do RetroAchievements.", "Unexpected response from RetroAchievements."),
        ["retryIn"] = ("Nova tentativa em {0} s", "Retrying in {0} s"),
        ["errUnexpected"] = ("Ocorreu um erro inesperado ({0}).", "An unexpected error occurred ({0})."),
    };
}
