# CasualNoMore para Windows

Acompanha as conquistas de um jogo do [RetroAchievements](https://retroachievements.org) enquanto você joga, numa janela ao lado do emulador ou no segundo monitor. Funciona com qualquer emulador conectado à sua conta, porque consulta apenas o site.

É a versão para Windows do [CasualNoMore](https://github.com/RichardPacco/CasualNoMore), com o mesmo visual e as mesmas regras. Projeto pessoal, sem vínculo com o RetroAchievements.

Para mostrar as conquistas numa live, no OBS, existe outro programa: o [CasualNoMore StreamerMode](https://github.com/RichardPacco/CasualNoMore-StreamerMode). Até a versão 0.6.0, ele fazia parte deste.

Versão atual: **0.8.0** · [Baixar](https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest)

![A tela Jogando, com dados de exemplo](docs/jogando.png)

![A tela Lista, com dados de exemplo](docs/janela.png)

## Como usar

Precisa de Windows 10 ou 11 de 64 bits. Não é preciso instalar nada.

1. Baixe o `.exe` em [Releases](https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest) e abra. Como o programa não é assinado, o Windows pode mostrar um aviso na primeira vez.
2. Entre com seu usuário e a **Web API Key**: [configurações do site](https://retroachievements.org/settings) > Applications > API Access. Não é a sua senha. Na tela de entrada, **Como encontro minha Web API Key?** explica o mesmo caminho.
3. No rodapé, marque **Seguir o jogo atual**, para a janela trocar sozinha, ou clique em **Escolher jogo**.
4. Deixe a janela na segunda tela, em **Jogando**. F11 entra e sai da tela cheia.

As duas abas, **Jogando** e **Lista**, têm a mesma barra no alto, com o jogo, o progresso e o usuário, e o mesmo rodapé, com o tempo de jogo e as opções. Só muda o que está no meio. O que vale para uma aba só fica apagado na outra.

## Jogando: para ver de longe

Uma conquista por vez, em letras grandes. Funciona deitada, em pé e numa janelinha no canto, onde a barra e o rodapé dão lugar à conquista: passe o mouse para ver os botões.

- **A conquista de agora:** é sempre a próxima da fila. **Pular** a tira e passa para a seguinte. **Desfazer** volta um passo, e **Puladas** traz todas de volta com um clique.
- **Por vir:** as que faltam, na ordem em que costumam sair, pelo tempo de jogo de quem já as ganhou. As fixadas vêm primeiro: para tentar uma em especial, fixe-a na Lista. Também dá para usar a ordem do site ou as mais comuns.
- **Comentários:** os mais novos da conquista de agora, sempre à vista embaixo dela. **Ver todos** abre o resto na Lista.
- **Perdível por perto:** uma faixa vermelha avisa quando o seu tempo de jogo chega perto do tempo em que ela costuma sair. **Vou tentar agora** a deixa na frente, **Agora não** fecha o aviso e **Pular** a tira da fila.
- **Desbloqueou:** a conquista ocupa a tela por alguns segundos e dá lugar à seguinte.
- **Parou de jogar:** depois de uns 12 minutos, aparece o resumo da sessão, mais escuro. Volta sozinho.
- **Não atrapalha o jogo:** clicar nesta tela não tira o foco do emulador.
- **Tamanho:** P, M, G, GG ou XG, o mesmo em qualquer janela. Uma janela maior mostra mais conquistas em Por vir, em até três colunas ao lado da conquista de agora.

Em **O que aparece**, no rodapé, cada parte liga e desliga: a fila, a sessão, os comentários, o seu tempo de jogo, o tempo em que cada conquista costuma sair, a imagem do jogo, os avisos, escurecer, manter a tela acesa e abrir em tela cheia.

**Os tempos são uma estimativa.** O app não sabe em que ponto do jogo você está. Se você já jogou este jogo antes, use a ordem do site ou pule as que já passaram. Se o RetroAchievements não tiver os tempos do jogo, essa ordem vale sozinha.

## Lista: para planejar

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

## Perfil: o que jogar agora

Clique no seu avatar, na barra do alto. O perfil abre no lugar da aba, e outro clique, Esc ou uma aba volta para onde você estava.

- **Perto de terminar:** os jogos em andamento, do que falta menos para o que falta mais. Os que passaram da metade vêm primeiro. **Acompanhar** põe o jogo nas outras abas.
- **Masterizados:** passe o mouse para ver o nome e a data. Um clique também acompanha o jogo.
- **Atividade:** quantas conquistas por dia, nas últimas 14 semanas, e as mais novas.
- **Números:** pontos, posição no site, masterizados e zerados.

Só hardcore conta. Em **O que aparece**, no rodapé, cada parte liga e desliga.

**Trocar usuário**, no perfil, mostra as conquistas de qualquer usuário. A Web API Key continua a mesma: ela diz quem está perguntando, e as conquistas são públicas no site. O app só guarda o usuário atual. As fixadas e as puladas de cada jogo continuam as mesmas.

## Cores

Em **Configurações**, que abre da Lista e de Jogando, com as mesmas opções do app mobile: 8 fundos e qualquer cor de destaque. O fundo **Windows**, que é o padrão, acompanha o sistema, inclusive com o app aberto: Preto no modo escuro e Claro no modo claro.

## Tempo de atualização

Em **Configurações**. O rodapé mostra quanto falta para a próxima.

| O que atualiza | Opções | Padrão |
|---|---|---|
| Conquistas desbloqueadas | 1 a 30 segundos | 5 segundos |
| Jogo atual e atividade | 15 segundos a 5 minutos | 1 minuto |
| Lista completa do jogo | 1 a 30 minutos | 5 minutos |

Só com **Jogando** aberta, há mais duas, e cada uma pode ser desligada nas opções dessa tela:

| A mais em Jogando | Quantas |
|---|---|
| Tempo em que cada conquista costuma sair | Uma por jogo, guardada por uma semana |
| Comentários | Uma por conquista que aparece |

O perfil faz duas ao abrir, guardadas por 10 minutos: uma com os jogos e outra com a atividade. Quem tem mais de 500 jogos, ou mais de 500 conquistas em 14 semanas, gasta uma a mais a cada 500. Uma conquista nova com o perfil aberto as refaz.

O seu tempo de jogo vem junto com a lista completa, então desligá-lo não economiza nada. A maior parte das consultas vem das conquistas desbloqueadas: a cada 5 segundos, são 720 por hora; a cada 30, são 120.

É pela atividade que Jogando sabe se você está jogando, então um intervalo maior em "Jogo atual e atividade" faz a tela demorar mais para perceber.

**Atualizar** consulta as três primeiras na hora e, com o perfil aberto, as duas dele. O site limita a frequência de consultas; se o limite for atingido, o app espera e tenta de novo sozinho.

## Dados salvos

Ficam em `%APPDATA%\CasualNoMore` (ou na pasta indicada com `--dados <pasta>`). A chave é cifrada pelo Windows para o seu usuário, e **Sair da conta** a apaga.

**Limpar o app**, em Configurações, apaga tudo de uma vez: a conta, a chave, as fixadas, as imagens e as configurações. Depois de confirmar, o app volta à tela de entrada, como na primeira vez. Não dá para desfazer. No RetroAchievements, nada muda.

Se você usou o modo streamer numa versão anterior, a moldura que montou continua guardada nessa pasta, sem uso por este app. **Limpar o app** a apaga também. O CasualNoMore StreamerMode usa outra pasta e não é afetado.

## Desenvolvimento

Precisa do SDK do .NET 9 (9.0.300 ou mais novo, fixado no `global.json`). Abra `CasualNoMore.slnx` no Visual Studio ou use o terminal:

    dotnet test
    .\publicar.ps1        # testa e gera dist/CasualNoMore.exe (usa o .NET instalado)

```
src/
  Api/          acesso ao site: consultas e imagens
  Models/       jogo, conquista, perfil
  Services/     o que consultar e quando (Watcher), a sessão, a ordem da fila e o que fica salvo (Settings)
  ViewModels/   o que as telas mostram
  Views/        janelas e a tela Jogando
  Controls/     cartão de conquista, comentários, faixa de set masterizado e dicas
  Appearance/   cores (Palette, Theme) e textos em português e inglês (Lang)
  Assets/       ícone, fontes e bandeiras
tests/          testes com um site falso, sem internet e sem os seus dados
docs/           planejamento, descrição da próxima release e as imagens deste README
dist/           programa pronto (gerado)
```

### Publicar uma versão

1. Suba a `<Version>` em `src/CasualNoMore.csproj` e a "Versão atual" deste README, escreva em `docs/novidades.md` o que mudou (vira a descrição da release), faça commit e push.
2. Crie e envie a tag, que precisa bater com a versão:

       git tag v0.8.0
       git push origin v0.8.0

3. Acompanhe em **Actions > Build Windows**. Ao terminar, a release está publicada com o `.exe`.

Para testar o build sem criar release: **Actions > Build Windows > Run workflow**.

As fontes Inter e Space Grotesk são distribuídas sob a SIL Open Font License (textos em `src/Assets/Fonts`).

## Licença

[MIT](LICENSE), a mesma do app mobile.
