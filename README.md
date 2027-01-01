# CasualNoMore para Windows

Acompanha as conquistas de um jogo do [RetroAchievements](https://retroachievements.org) enquanto você joga, numa janela ao lado do emulador ou no segundo monitor. Funciona com qualquer emulador conectado à sua conta, porque consulta apenas o site.

É a versão para Windows do [CasualNoMore](https://github.com/RichardPacco/CasualNoMore), com o mesmo visual e as mesmas regras. Projeto pessoal, sem vínculo com o RetroAchievements.

Para mostrar as conquistas numa live, no OBS, existe outro programa: o [CasualNoMore StreamerMode](https://github.com/RichardPacco/CasualNoMore-StreamerMode). Até a versão 0.6.0, ele fazia parte deste.

Versão atual: **0.12.0** · [Baixar](https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest)

![A tela Jogando, com dados de exemplo](docs/jogando.png)

![A tela Lista, com dados de exemplo](docs/janela.png)

![A tela Mural, com dados de exemplo](docs/mural.png)

## Como usar

Precisa de Windows 10 ou 11 de 64 bits. Não é preciso instalar nada.

1. Baixe o `.exe` em [Releases](https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest) e abra. Como o programa não é assinado, o Windows pode mostrar um aviso na primeira vez.
2. Entre com seu usuário e a **Web API Key**: [configurações do site](https://retroachievements.org/settings) > Applications > API Access. Não é a sua senha. Na tela de entrada, **Como encontro minha Web API Key?** explica o mesmo caminho.
3. No rodapé, marque **Seguir o jogo atual**, para a janela trocar sozinha, ou clique em **Escolher jogo**.
4. Deixe a janela na segunda tela, em **Jogando**. F11 entra e sai da tela cheia.

As cinco abas, **Jogando**, **Lista**, **Coleção**, **Quero jogar** e **Mural**, têm a mesma barra no alto, com o jogo, o progresso e o usuário, e o mesmo rodapé, com o tempo de jogo e as opções. Só muda o que está no meio. O que vale para uma aba só fica apagado nas outras.

## Jogando: para ver de longe

Uma conquista por vez, em letras grandes. Funciona deitada, em pé e numa janelinha no canto, onde a barra e o rodapé dão lugar à conquista: passe o mouse para ver os botões.

- **A conquista de agora:** é sempre a próxima da fila. **Pular** a tira e passa para a seguinte. **Desfazer** volta um passo, e **Puladas** traz todas de volta com um clique.
- **Por vir:** as que faltam, na ordem em que costumam sair, pelo tempo de jogo de quem já as ganhou. As fixadas vêm primeiro: para tentar uma em especial, fixe-a na Lista. A taxa de desbloqueio fica sempre embaixo do ícone de cada uma. Também dá para usar a ordem do site ou as mais comuns.
- **Comentários:** os mais novos da conquista de agora, sempre à vista embaixo dela. **Ver todos** abre o resto na Lista.
- **Perdível por perto:** uma faixa vermelha avisa quando o seu tempo de jogo chega perto do tempo em que ela costuma sair. **Vou tentar agora** a deixa na frente, **Agora não** fecha o aviso e **Pular** a tira da fila.
- **Desbloqueou:** uma linha dourada percorre a borda da conquista e, alguns segundos depois, a próxima entra no lugar dela. Várias juntas passam uma de cada vez. Um clique adianta.
- **Masterizou:** o ícone do jogo no meio, com os de todas as conquistas em volta. Fica por 20 segundos ou até um clique e depois ocupa o lugar da conquista.
- **Parou de jogar:** depois de uns 12 minutos, aparece o resumo da sessão, mais escuro. Volta sozinho.
- **Não atrapalha o jogo:** clicar nesta tela não tira o foco do emulador.
- **Tamanho:** uma barra de 60% a 200%, a mesma em qualquer janela. Uma janela maior mostra mais conquistas em Por vir, em mais colunas se precisar.

Em **O que aparece**, no rodapé, cada parte liga e desliga: a fila, a descrição das conquistas na fila, a sessão, os comentários, o seu tempo de jogo, o tempo em que cada conquista costuma sair, a imagem do jogo, os avisos, escurecer, manter a tela acesa e abrir em tela cheia.

**Os tempos são uma estimativa.** O app não sabe em que ponto do jogo você está. Se você já jogou este jogo antes, use a ordem do site ou pule as que já passaram. Se o RetroAchievements não tiver os tempos do jogo, essa ordem vale sozinha.

## Lista: para planejar

- **Aviso de desbloqueio:** faixa, [som](#som-da-conquista) e destaque na barra de tarefas quando você desbloqueia uma conquista. Fora de Jogando, ele chega com a lista completa, a cada 5 minutos, ou no **Atualizar**.
- **Set masterizado:** quando sai a última que faltava, uma faixa dourada comemora e mostra em quantos dias você terminou e qual foi a mais rara.
- **Fixadas:** as que você está tentando, sempre no topo. **Limpar** desfixa todas as do jogo atual, e **Desfazer** as traz de volta.
- **Perdíveis:** as marcadas como *missable* no site e ainda não obtidas. Uma perdível fixada aparece nos dois lugares.
- **Comentários:** clique numa conquista para ler o que os jogadores escreveram no RetroAchievements. Esc fecha.
- **Largura ajustável:** arraste as divisórias entre as listas e os comentários. Clique duplo volta ao padrão, e a escolha fica salva.
- **Sempre visível:** opção para manter a janela por cima do jogo.
- **Português e inglês:** em **Configurações** ou na tela de entrada. Títulos e descrições das conquistas aparecem como estão no site.

**Só hardcore conta**, como no app mobile: as obtidas só em softcore aparecem como "não conta". Nas porcentagens, a de cima é de todos os jogadores, na cor da raridade, e a de baixo, em dourado, só de hardcore.

Desafios ativos e progresso parcial (ex.: 7/10) não aparecem, porque o emulador não envia esses dados ao site.

## Coleção: tudo o que você já jogou

Todos os jogos em que você ganhou alguma conquista em hardcore, com três jeitos de ver:

- **Lista:** um jogo por linha, com o progresso, a situação e a data. Numa janela larga, aparecem ao lado os **marcos** (o 1º, o 10º, o 25º e o 50º masterizado e, depois, um a cada 50) e quantos você masterizou por ano.
- **Estante:** só os ícones, com a borda dourada nos masterizados e cinza nos zerados. As prateleiras são por console, por ano ou uma só. Passe o mouse para ver qual é o jogo.
- **Linha do tempo:** mês a mês, com os em andamento no alto. Clique num ano para pular até ele.

**Ordenar e filtrar:** pela última conquista, progresso, quanto falta, nome, console ou número de conquistas, e a seta inverte. Dá para filtrar por situação, console e nome, tudo junto.

**Abrir um jogo** mostra as conquistas dele, o seu tempo de jogo, em quantos dias você o terminou e a sua conquista mais rara. No alto da aba, você escolhe a ordem das conquistas em todos os jogos: **ordem de desbloqueio**, da última que você ganhou à primeira, **ordem de exibição** do site ou **desbloqueadas primeiro**. Dali dá para **Acompanhar** ou **Ver no site**.

Em **O que aparece**: o tamanho, os marcos, os masterizados por ano e os subsets.

O tempo até masterizar, que aparece no site, não é enviado aos apps. Por isso, aqui você vê o tempo total no jogo.

## Quero jogar: o que começar depois

A sua lista *Want to Play* do RetroAchievements, com o que ajuda a escolher: tempo para masterizar e para zerar, pontos, pontos por hora, RetroPoints, perdíveis, a conquista mais rara e quantas pessoas jogaram.

- **Ordenar:** clique no título de uma coluna. Clicar de novo inverte.
- **Filtrar:** pelo nome, pelo tempo para masterizar, por console ou só os jogos sem perdíveis. **Me surpreenda** sorteia um dos que sobraram.
- **Ficha ao lado:** todos os dados do jogo. **Acompanhar** o põe nas outras abas.
- **Busca automática:** os dados chegam sozinhos, um jogo por segundo, e ficam guardados no computador. A busca espera enquanto você joga. **Atualizar este jogo** e **Atualizar todos** os pedem de novo.
- **Tamanho e colunas:** em **O que aparece**. As colunas que não cabem na janela continuam na ficha.

Os tempos são a mediana de quem já terminou o jogo em hardcore. Com menos de 5 jogadores, aparece "poucos dados". Num usuário que você acompanha, a lista só abre se vocês dois se seguirem no site.

## Mural: o que seus amigos conquistaram

As conquistas do usuário que você acompanha e de quem a sua conta segue no RetroAchievements, da mais nova para a mais antiga, separadas por dia e por pessoa.

- **Clique numa conquista** para **Acompanhar o jogo** ou **Ver no site**.
- **Pessoas:** ligue e desligue quem aparece. Quem está desligado não gasta consulta. Numa janela estreita, a lista abre num botão.
- **Role até o fim** para buscar as mais antigas, um mês por vez. O que chega em cima não tira você do lugar.
- **Atualiza sozinho** a cada 5 minutos, enquanto está aberto. **Atualizar**, no alto do mural, pede na hora.
- **Softcore aparece,** com uma etiqueta. Dá para desligar.
- **Não atrapalha o jogo:** clicar aqui não tira o foco do emulador.

Em **O que aparece**: o tamanho, a descrição das conquistas, as de softcore e a atualização automática.

## Perfil: o que jogar agora

Clique no seu avatar, na barra do alto. O perfil abre no lugar da aba, e outro clique, Esc ou uma aba volta para onde você estava.

- **Perto de terminar:** os jogos em andamento, do que falta menos para o que falta mais. Os que passaram da metade vêm primeiro. **Acompanhar** põe o jogo nas outras abas.
- **Masterizados:** passe o mouse para ver o nome e a data. Um clique também acompanha o jogo.
- **Atividade:** quantas conquistas por dia, nas últimas 14 semanas, e as mais novas.
- **Números:** pontos, posição no site, masterizados e zerados.
- **Atualizar:** ao lado do botão aparece de quando são os dados ou por que não deu para atualizar.

Só hardcore conta. Em **O que aparece**, no rodapé, cada parte liga e desliga.

**Trocar usuário**, no perfil, mostra as conquistas de qualquer usuário. A Web API Key continua a mesma: ela diz quem está perguntando, e as conquistas são públicas no site. O app só guarda o usuário atual. As fixadas e as puladas de cada jogo continuam as mesmas.

## Som da conquista

Em **Configurações**, escolha um arquivo WAV, MP3 ou OGG para tocar quando sair uma conquista, com o volume que quiser. **Ouvir** testa, e **Tirar** volta para o som do Windows.

O som toca por até 30 segundos. O app guarda uma cópia, então dá para mover ou apagar o arquivo original. **Som**, no rodapé, liga e desliga. OGG do tipo Opus não funciona.

## Tema e cores

Em **Configurações**, que abre de qualquer aba, há dois temas. A troca vale na hora, e as abas e o que cada uma mostra são os mesmos nos dois.

- **CasualNoMore:** o padrão, com as mesmas opções do app mobile: 8 fundos e qualquer cor de destaque.
- **RetroAchievements:** inspirado no site, com títulos azuis, links dourados, a letra Verdana, moldura dourada nas conquistas desbloqueadas e a barra com a taxa em hardcore e em softcore. Tem três fundos, **Escuro**, **Preto** e **Claro**. Não usa a cor de destaque nem as cores por raridade.

Cada tema lembra o seu fundo. O fundo **Windows**, que é o padrão nos dois, acompanha o sistema, inclusive com o app aberto.

## Minimizar para a bandeja

Em **Configurações**, desligado de fábrica. Ligado, minimizar tira o app da barra de tarefas e deixa só o ícone ao lado do relógio. O Windows pode guardar esse ícone atrás da setinha.

- **Clique no ícone** para abrir, do jeito que a janela estava. Com o botão direito, dá para **Sair**. O X da janela continua fechando o app.
- **As conquistas continuam sendo conferidas** como na aba que ficou aberta: com Jogando, a cada poucos segundos. O som toca, e um aviso do Windows mostra qual foi.
- O Mural não se atualiza enquanto a janela está minimizada.

## Tempo de atualização

Em **Configurações**. O rodapé mostra quanto falta para a próxima.

| O que atualiza | Opções | Padrão |
|---|---|---|
| Conquistas desbloqueadas, só com **Jogando** aberta | 1 a 30 segundos | 5 segundos |
| Jogo atual e atividade | 15 segundos a 5 minutos | 1 minuto |
| Lista completa do jogo | 1 a 30 minutos | 5 minutos |

Só com **Jogando** aberta, há mais duas, e cada uma pode ser desligada nas opções dessa tela:

| A mais em Jogando | Quantas |
|---|---|
| Tempo em que cada conquista costuma sair | Uma por jogo, guardada por uma semana |
| Comentários | Uma por conquista que aparece |

Quero jogar faz uma consulta a cada 500 jogos ao abrir, no máximo a cada 10 minutos, e uma por jogo para buscar os dados dele, que ficam guardados.

O Mural só consulta enquanto está aberto. Ele faz uma consulta para saber os pontos de quem você segue e mais uma para cada pessoa que ganhou algo desde a última vez. Na primeira vez, é uma por pessoa, uma por segundo. Buscar um mês mais antigo também custa uma por pessoa.

A Coleção faz uma consulta a cada 500 jogos ao abrir, guardada por 10 minutos, e é a mesma do perfil: abrir um depois do outro não gasta nada. Trocar de visão, ordenar e filtrar também não. Abrir um jogo custa uma.

O perfil faz duas ao abrir, guardadas por 10 minutos: uma com os jogos e outra com a atividade. Quem tem mais de 500 jogos, ou mais de 500 conquistas em 14 semanas, gasta uma a mais a cada 500. Uma conquista nova com o perfil aberto as refaz.

O seu tempo de jogo vem junto com a lista completa, então desligá-lo não economiza nada. A maior parte das consultas vem das conquistas desbloqueadas: a cada 5 segundos, são 720 por hora; a cada 30, são 120. Por isso ela só acontece com **Jogando** aberta. Nas outras abas e no perfil, os desbloqueios chegam com a lista completa ou no **Atualizar**.

É pela atividade que Jogando sabe se você está jogando, então um intervalo maior em "Jogo atual e atividade" faz a tela demorar mais para perceber.

**Atualizar** consulta as três primeiras na hora e, com o perfil aberto, as duas dele. O site limita a frequência de consultas; se o limite for atingido, o app espera e tenta de novo sozinho.

## Dados salvos

Ficam em `%APPDATA%\CasualNoMore` (ou na pasta indicada com `--dados <pasta>`). A chave é cifrada pelo Windows para o seu usuário, e **Sair da conta** a apaga.

O Mural guarda os últimos 60 dias de conquistas de quem você segue, sem os nomes. Quem você deixa de seguir sai de lá.

**Limpar o app**, em Configurações, apaga tudo de uma vez: a conta, a chave, as fixadas, as imagens, o som, os dados de Quero jogar e do Mural e as configurações. Depois de confirmar, o app volta à tela de entrada, como na primeira vez. Não dá para desfazer. No RetroAchievements, nada muda.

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
  Views/        janelas e as telas Jogando, Coleção, Quero jogar, Mural e perfil
  Controls/     cartão de conquista, comentários, set masterizado, barra de tamanho e dicas
  Appearance/   cores (Palette), letra, cantos e bordas de cada tema (Skin), a troca (Theme) e textos em português e inglês (Lang)
  Assets/       ícone, fontes e bandeiras
tests/          testes com um site falso, sem internet e sem os seus dados
docs/           planejamento, descrição da próxima release, licenças de terceiros e as imagens deste README
dist/           programa pronto (gerado)
```

### Publicar uma versão

1. Suba a `<Version>` em `src/CasualNoMore.csproj` e a "Versão atual" deste README, escreva em `docs/novidades.md` o que mudou (vira a descrição da release), faça commit e push.
2. Crie e envie a tag, que precisa bater com a versão:

       git tag v0.12.0
       git push origin v0.12.0

3. Acompanhe em **Actions > Build Windows**. Ao terminar, a release está publicada com o `.exe`.

Para testar o build sem criar release: **Actions > Build Windows > Run workflow**.

As fontes Inter e Space Grotesk são distribuídas sob a SIL Open Font License (textos em `src/Assets/Fonts`). Os arquivos OGG são lidos com a biblioteca NVorbis, de licença MIT ([texto](docs/licencas.md)).

## Licença

[MIT](LICENSE), a mesma do app mobile.
