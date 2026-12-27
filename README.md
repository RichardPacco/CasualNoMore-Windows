# CasualNoMore para Windows

Acompanha as conquistas de um jogo do [RetroAchievements](https://retroachievements.org) enquanto você joga, numa janela ao lado do emulador ou no segundo monitor. Funciona com qualquer emulador conectado à sua conta, porque consulta apenas o site.

É a versão para Windows do [CasualNoMore](https://github.com/RichardPacco/CasualNoMore), com o mesmo visual e as mesmas regras. Projeto pessoal, sem vínculo com o RetroAchievements.

Versão atual: **0.6.0** · [Baixar](https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest)

![Janela principal, com dados de exemplo](docs/janela.png)

## Como usar

Precisa de Windows 10 ou 11 de 64 bits. Não é preciso instalar nada.

1. Baixe o `.exe` em [Releases](https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest) e abra. Como o programa não é assinado, o Windows pode mostrar um aviso na primeira vez.
2. Entre com seu usuário e a **Web API Key**: [configurações do site](https://retroachievements.org/settings) > Applications > API Access. Não é a sua senha. Na tela de entrada, **Como encontro minha Web API Key?** explica o mesmo caminho.
3. Marque **Seguir o jogo atual**, para a janela trocar sozinha, ou clique em **Escolher jogo**.

## O que ele faz

- **Aviso de desbloqueio:** faixa, som e destaque na barra de tarefas quando você desbloqueia uma conquista.
- **Set masterizado:** quando sai a última que faltava, uma faixa dourada comemora e mostra em quantos dias você terminou e qual foi a mais rara.
- **Fixadas:** as que você está tentando, sempre no topo. **Limpar** desfixa todas as do jogo atual, e **Desfazer** as traz de volta.
- **Perdíveis:** as marcadas como *missable* no site e ainda não obtidas. Uma perdível fixada aparece nos dois lugares.
- **Comentários:** clique numa conquista para ler o que os jogadores escreveram no RetroAchievements. Esc fecha.
- **Largura ajustável:** arraste as divisórias entre as listas e os comentários. Clique duplo volta ao padrão, e a escolha fica salva.
- **Sempre visível:** opção para manter a janela por cima do jogo.
- **Português e inglês:** em **Configurações** ou na tela de entrada. Títulos e descrições das conquistas aparecem como estão no site.

**Só hardcore conta**, como no app mobile: as obtidas só em softcore aparecem como "não conta". Nas porcentagens, a de cima é de todos os jogadores, na cor da raridade, e a de baixo, em dourado, só de hardcore.

Desafios ativos e progresso parcial (ex.: 7/10) não aparecem, porque o emulador não envia esses dados ao site.

## Modo streamer

Uma moldura para a live, com o seu progresso, as conquistas do momento e um aviso grande a cada desbloqueio. Funciona no OBS, para jogos **16:9** e **4:3**, com ou sem espaço para webcam e chat, e se ajusta sozinha ao tamanho da sua tela, como **1080p** ou **1440p**.

![Modo streamer, com dados de exemplo](docs/streamer.png)

1. Clique em **Modo streamer**, monte a moldura ou escolha um modelo, e ligue.
2. No OBS, adicione uma fonte **Navegador** com o endereço mostrado (`http://localhost:1337/`), com a largura e a altura da sua tela no OBS, e deixe-a no topo da lista.
3. Embaixo dela, coloque a captura do jogo, a webcam e o chat da sua plataforma nas medidas que a aba **OBS** mostra.

A moldura não mostra seu nome de usuário, só é acessível neste computador e não faz consultas a mais ao site.

### As três abas

- **Montar:** a prévia, com as suas conquistas como vão aparecer no OBS, e as opções da área em que você clicar.
- **Ao vivo:** escolha a conquista que está caçando, veja quais o card está mostrando e o que já ganhou na live, e teste os avisos.
- **OBS:** o passo a passo, as medidas de cada fonte e quantas estão conectadas.

**Conquistas** ou Esc volta para as listas, sem desligar a moldura.

### Áreas

- **Modelos:** Clássico, Tela cheia, Retrô 4:3 e Essencial, para não começar do zero. **Voltar ao anterior** traz de volta o que você tinha antes de escolher um deles ou de organizar tudo.
- **Tamanho livre:** clique em uma área e arraste as alças em volta dela para esticar ou diminuir, ou o meio para mover. O texto acompanha o tamanho, e o jogo e a webcam mantêm a proporção. Cada área guarda a própria posição: ligar ou desligar uma não mexe nas outras. **Organizar tudo** volta às posições originais, sem sobrepor.
- **Camadas:** a lista funciona como a de fontes do OBS. Quem está mais acima fica por cima, e as setas de **Camada** mudam a ordem.
- **Tudo liga e desliga:** jogo, webcam, chat, progresso, conquistas, **grade de ícones** (todas as conquistas do jogo, com as suas acesas) e **desbloqueios** (os últimos desde que você ligou o modo streamer). Os avisos de desbloqueio e de masterização também.
- **Proporção:** 16:9 ou 4:3, uma para o jogo e outra para a webcam. Mudar uma não mexe em mais nada.
- **Cantos:** retos, normais ou redondos, iguais em todas as áreas.

### Visual

Cada card tem o próprio estilo, e **Usar em todos** o copia para os outros.

- **Formato:** seis para as conquistas (Painel, Faixa, Selo, Pôster, Placa e Arcade) e quatro para o progresso (Barra, Blocos, Anel e Placar).
- **Fundo:** opaco, translúcido ou transparente. O contorno no texto liga junto, para dar leitura sobre o jogo.
- **Cores:** oito combinações prontas, e dá para trocar uma a uma a cor do nome, da descrição, do destaque e do fundo. A combinação **Do app** acompanha as cores do app.
- **Borda:** com ou sem, de 1 a 24 pixels, em qualquer cor. Vale também para o jogo, a webcam e o chat, e **Usar em todas as áreas** copia a mesma para a moldura inteira.

### Conquistas e avisos

O card de conquistas mostra uma por vez, alternando a cada 3, 5 ou 10 segundos entre as que você escolher: a **próxima** da lista do jogo, seja de que tipo for; a **perdível** seguinte, com quantas ainda faltam; a que você está **caçando agora**; e a **última obtida**. As perdíveis levam sempre a marca ⚠. A caçada se escolhe na aba **Ao vivo** ou na mira que aparece nos cartões das listas.

Se você já passou do ponto de uma perdível, ou não quer mostrar alguma, use **Pular** na aba **Ao vivo**: ela sai do card e dá lugar à seguinte. **Desfazer** volta a última pulada, a aba **Puladas** traz as que você quiser, e **Trazer todas**, todas de uma vez.

O **aviso de desbloqueio** segue o estilo desse card e fica 5 segundos na tela. Se vierem várias juntas, são 3 segundos cada, com um contador.

Ao **masterizar** um jogo (todas as conquistas em hardcore), uma **moldura dourada** acende em volta de todas as áreas, sem cobrir o jogo. Se preferir, a comemoração pode ser em **tela cheia**, cobrindo tudo ou só o jogo. Depois, o progresso ganha uma coroa, em quatro desenhos à escolha, e o card de conquistas vira um resumo.

Os botões de **Testar** mostram tudo isso no OBS antes da live.

## Cores

Em **Configurações**, com as mesmas opções do app mobile: 8 fundos e qualquer cor de destaque. O fundo **Windows**, que é o padrão, acompanha o sistema, inclusive com o app aberto: Preto no modo escuro e Claro no modo claro.

## Tempo de atualização

Em **Configurações**. O rodapé mostra quanto falta para a próxima.

| O que atualiza | Opções | Padrão |
|---|---|---|
| Conquistas desbloqueadas | 1 a 30 segundos | 5 segundos |
| Jogo atual e atividade | 15 segundos a 5 minutos | 1 minuto |
| Lista completa do jogo | 1 a 30 minutos | 5 minutos |

**Atualizar** consulta os três na hora. O site limita a frequência de consultas; se o limite for atingido, o app espera e tenta de novo sozinho.

## Dados salvos

Ficam em `%APPDATA%\CasualNoMore` (ou na pasta indicada com `--dados <pasta>`). A chave é cifrada pelo Windows para o seu usuário, e **Sair da conta** a apaga.

## Desenvolvimento

Precisa do SDK do .NET 9 (9.0.300 ou mais novo, fixado no `global.json`). Abra `CasualNoMore.slnx` no Visual Studio ou use o terminal:

    dotnet test
    .\publicar.ps1        # testa e gera dist/CasualNoMore.exe (usa o .NET instalado)

```
src/
  Api/          acesso ao site: consultas e imagens
  Models/       jogo, conquista, perfil
  Stream/       moldura do OBS: posições, servidor local e página
  Services/     o que consultar e quando (Watcher) e o que fica salvo (Settings)
  ViewModels/   o que as telas mostram
  Views/        janelas e a tela do modo streamer
  Controls/     cartão de conquista, prévia da moldura e editores de estilo
  Appearance/   cores (Palette, Theme) e textos em português e inglês (Lang)
  Assets/       ícone, fontes e bandeiras
tests/          testes com um site falso, sem internet e sem os seus dados
docs/           planejamento, descrição da próxima release e imagens deste README
dist/           programa pronto (gerado)
```

### Publicar uma versão

1. Suba a `<Version>` em `src/CasualNoMore.csproj` e a "Versão atual" deste README, escreva em `docs/novidades.md` o que mudou (vira a descrição da release), faça commit e push.
2. Crie e envie a tag, que precisa bater com a versão:

       git tag v0.6.0
       git push origin v0.6.0

3. Acompanhe em **Actions > Build Windows**. Ao terminar, a release está publicada com o `.exe`.

Para testar o build sem criar release: **Actions > Build Windows > Run workflow**.

As fontes Inter, Space Grotesk e Jersey 20 são distribuídas sob a SIL Open Font License (textos em `src/Assets/Fonts`).

## Licença

[MIT](LICENSE), a mesma do app mobile.
