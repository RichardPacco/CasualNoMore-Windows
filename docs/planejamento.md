# Planejamento do CasualNoMore para Windows

O que foi feito, por que foi feito assim e o que falta. Situação em 01/01/2027, versão **1.0.0**.

Como usar o programa está no [README](../README.md) e no [guia](guia.md). A descrição da última versão está em [novidades.md](novidades.md).

## Situação

| Item | Estado |
|---|---|
| Programa | Pronto |
| Modo streamer | Saiu: virou o [CasualNoMore StreamerMode](https://github.com/RichardPacco/CasualNoMore-StreamerMode) |
| Segunda tela (aba Jogando) | Pronta na 0.8.0. **Falta** conferir com uma conta e emuladores de verdade |
| Perfil, ao clicar no avatar | Pronto na 0.8.0. **Falta** conferir com uma conta de verdade |
| Coleção, todos os jogos da pessoa | Pronta na 0.12.0. **Falta** conferir com uma conta de verdade |
| Quero jogar, a lista do site com tempos e dificuldade | Pronto na 0.9.0. **Falta** terminar de conferir com uma conta de verdade |
| Mural, as conquistas de quem a pessoa segue | Pronto na 0.10.0. **Falta** conferir com uma conta de verdade |
| Tema RetroAchievements, parecido com o site | Pronto na 1.0.0. **Falta** conferir com uma conta de verdade |
| O site por baixo dos panos | **Guardado para depois.** Estudo pronto em [site-no-app.md](site-no-app.md) |
| Releases 0.4.0 a 1.0.0 | Tags enviadas. **Falta confirmar** no GitHub se foram publicadas |

## De onde veio

1. **Dolphin:** a ideia começou na tela de conquistas do Dolphin, que mostra progresso e desafios ativos em tempo real.
2. **Outros emuladores:** o plano era levar algo parecido ao DuckStation e ao PCSX2. Virou uma janela separada, que consulta o RetroAchievements e serve para qualquer emulador.
3. **Python, depois C#:** a primeira base foi em Python. Foi abandonada por um programa de Windows em C# e WPF, com layout horizontal escolhido em mocks.
4. **CasualNoMore:** o projeto virou a versão para Windows do app mobile de mesmo nome, com o mesmo visual e as mesmas regras.
5. **Dois programas:** o modo streamer nasceu aqui na 0.4.0, cresceu até ser maior que o resto e virou um programa à parte.

**Limite conhecido:** desafios ativos e progresso parcial (como 7/10) não aparecem, porque o emulador não envia esses dados ao site.

## O que foi feito

### 0.2.0: base
- Login com usuário e Web API Key, escolha do jogo e opção de seguir o jogo atual.
- Listas de bloqueadas e desbloqueadas, com área de perdíveis e de fixadas (Limpar e Desfazer).
- Aviso de desbloqueio com faixa, som e destaque na barra de tarefas.
- Temas e destaque do app mobile; o fundo padrão segue o claro ou escuro do Windows.
- Português e inglês.
- Licença MIT, .NET 9 e release automática pelo GitHub Actions.

### 0.3.0 a 0.3.2: uso diário
- Comentários: clicar numa conquista abre o que os jogadores escreveram.
- Larguras ajustáveis e telas de 720p e 1080p.
- Conquistas consultadas a cada 1 a 30 segundos, com contagem regressiva no rodapé.
- **Atualizar** consulta tudo de uma vez, com animação.
- Pastas simplificadas: só `src` e `tests` para o código.
- 0.3.1 e 0.3.2 corrigiram testes que falhavam no monitor menor do GitHub Actions.

### 0.4.0 a 0.6.0: modo streamer
Uma moldura para a live, no OBS. Saiu deste app; a história e as decisões dele estão no repositório do StreamerMode. Dessas versões, ficou o que é do próprio app:

- **Set masterizado (0.5.0):** ao obter todas as conquistas em hardcore, uma faixa dourada mostra em quantos dias você terminou e qual foi a mais rara, e o ícone do jogo ganha um contorno dourado.
- **Tela de entrada (0.5.0):** a explicação da Web API Key fica atrás de um botão, e o campo do usuário não tem mais o X de limpar.
- **Dicas atrás do "?" (0.6.0):** as explicações não ocupam mais a tela.
- **"Taxa de desbloqueio" (0.6.0)** nas porcentagens dos cartões.

### 0.7.0: cada programa com o seu propósito
- Sai o modo streamer: a tela, a moldura, a mira nos cartões, o servidor local e a fonte Jersey 20.

### 0.8.0: a segunda tela
- Aba **Jogando**, para ver de longe: uma conquista por vez, fila pelo tempo de jogo, Pular, aviso de perdível, comentários, resumo da sessão e tela cheia.
- **Perfil**, ao clicar no avatar: perto de terminar, masterizados, atividade e trocar usuário.
- A mesma barra e o mesmo rodapé nas duas abas.
- **Limpar o app**, nas Configurações.

### 0.9.0: o que jogar depois
- Aba **Quero jogar**, com a lista *Want to Play* e os dados de cada jogo.
- A conquista acende no próprio quadro, com uma linha dourada, e a tela do set masterizado mostra os ícones de todas.
- **Som da conquista**, com um arquivo da pessoa.
- Barra de tamanho no lugar de P, M, G, GG e XG, e a descrição em Por vir.

### 0.10.0: o que os amigos conquistaram
- Aba **Mural**, com as conquistas de quem a pessoa segue.
- **Atualizar** dentro do Mural e do perfil, com a hora dos dados e o motivo quando não dá.
- A taxa de desbloqueio sempre à vista em Por vir, embaixo do ícone.
- Correção: o perfil não dizia que uma atualização tinha falhado.

### 0.11.0: ficar quieto quando ninguém está jogando
- Opção de **minimizar para a bandeja**, com um aviso do Windows quando sai uma conquista.
- Conquistas desbloqueadas só são conferidas a cada poucos segundos com Jogando aberta.
- O Mural não consulta com a janela minimizada.

### 0.12.0: tudo o que a pessoa já jogou
- Aba **Coleção**, entre Lista e Quero jogar, com três jeitos de ver: lista, estante e linha do tempo.
- Ordem e filtros para os jogos, e uma ordem das conquistas que vale para todos eles.
- Os jogos vêm da mesma consulta do perfil.

### 1.0.0: o visual do site
- **Tema RetroAchievements**, opcional. O do app continua sendo o padrão, e igual ao que era.
- Correção: as dicas seguem o tamanho escolhido em cada aba. Elas abrem numa janela própria, e ficavam sempre em 100%.
- README novo, com imagens de cada parte, e o [guia](guia.md) à parte.

### Próxima versão
- **Hashes em Quero jogar:** a ficha mostra os arquivos que o set aceita. Vêm de `GetGameHashes`, uma consulta por jogo aberto, guardada em `desktop_hashes.json` até o jogo ser atualizado. **Atualizar todos** não os busca de uma vez, o que dobraria as consultas: cada jogo pede os seus quando for aberto, e até lá ficam os que já havia. A ficha espera meio segundo num jogo antes de perguntar: passar por vários não gasta uma em cada um.

## Decisões e motivos

| Decisão | Motivo |
|---|---|
| Consultar só o site | Funciona com qualquer emulador |
| Só hardcore conta | Mesma regra do app mobile |
| Três frequências de consulta (conquistas, jogo atual e lista completa) | Conquistas precisam ser rápidas; o resto muda pouco, e o site limita as consultas |
| Conquistas desbloqueadas só são conferidas a cada poucos segundos com Jogando aberta | Quem olha as outras abas não está jogando, e essa consulta é a maior parte de todas. Lá, elas chegam com a lista completa |
| Minimizar para a bandeja é opcional, e o X continua fechando | O app sumir da barra de tarefas sem a pessoa pedir pareceria que ele fechou |
| O ícone da bandeja é feito direto com o Windows (`TrayIcon`) | O jeito pronto do .NET traria o Windows Forms inteiro para o `.exe` |
| .NET 9, fixado no `global.json` | Era o SDK já instalado |
| `.exe` da release leva o .NET junto | A pessoa não precisa instalar nada |
| Chave cifrada pelo Windows | Nunca fica legível no arquivo de configurações |
| Comemorar só na hora em que se completa o set | Abrir um jogo já masterizado não é novidade |
| Coroa, e não medalha, no set masterizado | É o símbolo de masterização do RetroAchievements |
| O som da conquista fica nas Configurações, e **Som**, no rodapé, continua mandando | Um lugar para escolher, outro para calar. Se o arquivo não tocar, vale o som do Windows |
| OGG vira WAV ao ser escolhido, com a biblioteca NVorbis | É a única dependência do app. A licença (MIT) está em [licencas.md](licencas.md). OGG do tipo Opus não é aceito |
| Dicas atrás do "?" (`HelpTip`) | Textos de ajuda poluíam a tela. À vista fica só o que é estado ou erro |
| Modo streamer em outro programa | Quem só acompanha conquistas não precisa de OBS, e quem faz live abre direto no que usa |

### Como o modo streamer saiu
- **O código voltou para a v0.3.2,** a última versão sem ele, e recebeu de novo só as melhorias listadas acima. Assim não sobra resto. As tags e o histórico não mudaram.
- **A moldura que a pessoa montou não se perde.** O app guarda como estavam as opções que não conhece mais (`SettingsData.Unused`), em vez de apagá-las ao salvar.
- **A coroa ficou com um desenho só,** o clássico. A escolha entre quatro era da live.
- **O namespace `CasualNoMore` é o mesmo nos dois repositórios,** para uma correção servir em ambos.

## Como funciona

```
RetroAchievements ──> Watcher ──> MainViewModel ──> Lista
                         ├──────> PlayViewModel ──> Jogando
                         ├──────> ProfileViewModel ──> perfil
                         ├──────> WantViewModel ──> Quero jogar
                         │             └── StatsFetcher ──> GameStatsStore
                         └──────> FeedViewModel ──> Mural
                                       └── FeedPlan, FeedStore
```

- **Watcher:** decide o que consultar e quando, e avisa os desbloqueios e o set masterizado.
- **MainViewModel:** o que a janela mostra: listas, filtro, fixadas e avisos.
- **PlayViewModel:** o que a tela Jogando mostra: a conquista em foco, a fila, os avisos e a sessão.
- **WantViewModel:** a lista Quero jogar, com os filtros, a ordem e o que falta buscar.
- **StatsFetcher:** busca os dados de cada jogo, um por vez, e sabe esperar o site e o jogo da pessoa. **GameStatsStore** os guarda em `desktop_stats.json`.
- **FeedViewModel:** o Mural: quem aparece, a fila de consultas e as linhas. **FeedPlan** decide de quem buscar e de que período. **FeedStore** guarda o que veio em `desktop_feed.json`.
- **UnlockSound:** o som que a pessoa escolheu para a conquista. Guarda uma cópia, e a de um OGG é um WAV, porque o tocador do Windows não conhece OGG.
- **Settings:** o que fica salvo, com a chave cifrada.

## Testes

- `dotnet test` roda **227 testes**, com um site falso: sem internet e sem os dados do usuário.
- Um deles abre as telas reais fora da área visível e confere textos cortados e áreas sobrepostas em 720p, 1080p e na janela mínima.
- Com `CNM_SHOTS=<pasta>`, esse teste também salva capturas das telas.
- Com `CNM_PARTE=lista`, `quero`, `set` ou `jogando`, ele roda só uma parte, e todas podem rodar ao mesmo tempo. `jogando1`, `jogando2` e `jogando3` dividem a mais demorada. Sem isso, roda tudo.
- Em cada aba, ele troca para o tema do site com a tela aberta, nas três versões, confere que nada é cortado e volta: tudo tem que ficar no lugar de antes. Com `CNM_TEMA=site`, ele roda inteiro no tema do site. Vale fazer isso antes de uma release.

## Publicar uma versão

1. Suba a `<Version>` em `src/CasualNoMore.csproj`, escreva em `docs/novidades.md` o que mudou (vira a descrição da release), faça commit e push.
2. Crie e envie a tag, que precisa bater com a versão. Por exemplo, para a 1.1.0:

       git tag v1.1.0
       git push origin v1.1.0

3. Acompanhe em **Actions > Build Windows**. Ao terminar, a release está publicada com o `.exe`.

Para testar o build sem criar release: **Actions > Build Windows > Run workflow**.

Se alguma tela mudou, refaça as imagens do README. São as telas de verdade, com jogos, pessoas e desenhos inventados em `tests/Vitrine.cs`:

    $env:CNM_VITRINE = "$PWD\docs\img"; dotnet test --filter Telas_funcionam; $env:CNM_VITRINE = ""

## Segunda tela: a aba Jogando

Situação: **pronta na 0.8.0**. Falta conferir com uma conta e emuladores de verdade.
Mocks: [CasualNoMore: companheiro na segunda tela](https://claude.ai/artifact/KWrJxZagciXDjjxX5Y9Y7A) (só abre para quem é dono).
Mock do aviso de conquista (ficou a opção A): [CasualNoMore: aviso de conquista](https://claude.ai/artifact/Xpjn14qzNV3zmPoMZahEFu) (só abre para quem é dono).

### Por que
A tela de lista é boa para **planejar**. Durante o jogo, a janela fica a um metro de distância e é vista de relance, com o controle na mão. Aí o texto era pequeno, tudo tinha o mesmo peso e qualquer clique tirava o foco do emulador.

### O que foi escolhido
Três caminhos foram desenhados: **Foco** (uma conquista grande), **Roteiro** (a linha do jogo) e **Painel** (várias coisas ao mesmo tempo). Ficou o **Foco com a fila na ordem do Roteiro**. O Roteiro como uma visão a mais ficou para depois.

### Como funciona
- **A ordem:** a consulta `GetGameProgression` diz com quanto tempo de jogo cada conquista costuma sair (mediana, em hardcore). `PlayOrder` põe primeiro as fixadas, depois as que estão à frente do tempo de jogo da pessoa, as sem tempo confiável (menos de 5 jogadores) e, por último, as que já costumam ter saído.
- **Perto:** 20 minutos ou 8% do tempo típico, o que for maior, para antes ou para depois.
- **Está jogando?** O app não vê o emulador. Conclui pela data da atividade, pelo texto da atividade que mudou, pelo tempo de jogo que cresceu ou por uma conquista nova. Sem sinal por 12 minutos, parou. Uma pausa de até 45 minutos continua a mesma sessão.
- **O tempo de jogo** vem do site de vez em quando. Entre uma resposta e outra, `PlayClock` conta sozinho, só enquanto a pessoa joga.
- **Pular:** a conquista em foco é sempre a primeira da ordem. Pular a tira, fica salvo por jogo, e ganhar ou fixar uma pulada a tira da conta. Desfazer volta um passo por vez, até 20 segundos depois do último, e **Puladas** traz todas de uma vez.
- **O tamanho:** uma barra de 60% a 200%, a mesma em qualquer janela (`SizeSlider`). Em 100%, as medidas são ampliadas em 0,8. O que sobra vira linhas na fila (`ColumnsPanel`) e, se ainda faltar conquista, mais colunas, até perto de metade da largura. Se o tamanho não couber, tudo diminui. Numa janela alta, a sessão vai para baixo da conquista, e a fila fica com a altura toda.
- **A conquista que acabou de sair** acende no próprio quadro: uma linha dourada percorre a borda, e o título vira "Conquista desbloqueada". Depois de 3,6 segundos ela sai pela esquerda, a próxima entra pela direita e a fila sobe. Várias juntas passam dentro da mesma linha, 2,6 segundos cada, com a que estava em foco primeiro. Se saiu uma que não era a da vez, ela aparece e a da vez volta. Um clique no quadro adianta. Os comentários de uma que não estava em foco não são buscados só para esses segundos.
- **O set masterizado** (`MasteryScene`) ocupa o meio da janela por 20 segundos ou até um clique: o ícone do jogo no centro e os de todas as conquistas chegando em anéis, como na tela cheia do StreamerMode. Depois, a mesma tela fica parada no lugar da conquista, com os dias e a mais rara.
- **Com as animações do Windows desligadas** (`Motion`), nada se move: a borda já aparece inteira, e a troca é direta.
- **O que ocupa a tela toda** (o set masterizado e o resumo da sessão) acompanha a janela, e não o tamanho escolhido: ali não há mais nada para mostrar.
- **Nada é cortado:** o texto que não cabe no quadro diminui.
- **Comentários:** ficam numa área própria, embaixo da conquista, que encolhe para lhes dar lugar. Aparecem tantos quantos couberem, do mais novo para trás, sem os automáticos do site. Só o último pode terminar em "…".
- **Consultas a mais:** os tempos típicos, uma por jogo e por semana, e os comentários, uma por conquista que aparece. Nenhuma é feita com a Lista aberta ou com a opção desligada. Quem pula várias seguidas só gasta a da última, porque o app espera 0,7 segundo antes de pedir. O tempo de jogo da pessoa vem com a lista do jogo e não custa nada.

### Decisões e motivos

| Decisão | Motivo |
|---|---|
| O app abre em Jogando | É para isso que ele fica aberto. Depois, abre na aba usada por último |
| Quem está na Lista vai para Jogando ao começar a jogar, menos se estiver usando a janela | Não tirar da frente o que a pessoa está lendo |
| Os tempos são ditos como estimativa ("costuma sair com") | O app não sabe em que ponto do jogo a pessoa está |
| **Pular** no lugar de escolher uma conquista na fila | Com o controle na mão, um gesto só é mais fácil. É a mesma ideia que já existia no modo streamer |
| Para tentar uma em especial, fixá-la na Lista | A fixada já vinha primeiro. Assim não há duas formas de escolher |
| Em Por vir, a taxa de desbloqueio fica embaixo do ícone | Ela dividia a linha com o tempo em que a conquista costuma sair, e um tirava o outro |
| A descrição em Por vir é opcional, e vem desligada | Com ela, cabem menos conquistas. Se uma descrição não couber nem sozinha, a fila mostra só os nomes |
| Uma barra no lugar de P, M, G, GG e XG | Numa tela de 1440p, faltava tamanho entre um e outro e além do maior. O que estava escolhido antes vira a porcentagem mais próxima |
| A conquista que sai não cobre mais a tela | Tomava a tela toda por 8 segundos. No quadro dela, a fila e os comentários continuam à vista |
| Com **Tentando agora** desligado, o quadro aparece só enquanto comemora | É o que já acontecia com o aviso de perdível |
| O tamanho é escolhido, e não uma letra que cresce com a janela | Em tela cheia apareciam menos conquistas do que numa janela menor em pé |
| O aviso de perdível toma a frente até de uma fixada, mas **Agora não** o cala até o app fechar | A perdível é a única que não dá para deixar para depois |
| Cada jogo tem a sua sessão | Olhar outro jogo não mistura as contas nem perde a de antes |
| Nenhum clique em Jogando pede o teclado (`LeavesFocus`) | Muitos emuladores pausam ou ignoram o controle sem o foco |
| A tela só fica acesa enquanto a pessoa joga | Não gastar energia à toa |
| O resumo é escuro também no tema claro | A ideia é a tela sumir do canto do olho |
| A barra do alto e o rodapé são os mesmos nas duas abas, e só o meio muda | São abas da mesma janela. O nome da conta aparece em Jogando por causa disso |
| **O que aparece** fica apagado na Lista, e **Ocultar desbloqueadas**, em Jogando | Cada um só vale numa aba, e sumir com ele tiraria os outros do lugar |
| Numa janela pequena, a barra e o rodapé somem e fica a conquista | Eles ocupariam quase toda uma janela de 420×240 |
| Trocar de usuário sem trocar a chave, na mesma janela | A chave só diz quem pergunta. A janela não fecha, e a tela cheia continua |
| **Limpar o app** pergunta antes, na própria janela, e só apaga arquivos com nomes que o app usa | Não dá para desfazer, e com `--dados` a pasta pode ter coisas da pessoa |
| O app só guarda o usuário atual, sem histórico | Não faz falta, e são nomes de outras pessoas |

### A conferir com dados de verdade
- [ ] Em quantos jogos o site tem os tempos típicos, e se eles contam o mesmo tempo que o de jogo da pessoa.
- [ ] De quanto em quanto tempo o site atualiza o tempo de jogo e a atividade: disso dependem os 12 minutos.
- [ ] O clique sem tirar o foco, no DuckStation, no PCSX2, no Dolphin e no RetroArch.
- [ ] Tela cheia e tela acesa no segundo monitor. Os testes não mexem na tela da pessoa e trocam essa parte por uma imitação.

## Perfil

Situação: **pronto na 0.8.0**. Falta conferir com uma conta de verdade.
Mocks: [CasualNoMore: perfil](https://claude.ai/artifact/J2WEoJMrgpzoniRpKETwA2) (só abre para quem é dono).

### Por que
O site já tem uma página de perfil. Aqui, ele responde outra pergunta: **o que eu jogo agora?** Por isso a parte principal é **Perto de terminar**, com um botão que põe o jogo nas outras abas.

### O que foi escolhido
Três caminhos foram desenhados: **A. Página**, **B. Painel ao lado** e **C. Coleção** (todos os jogos, com filtros). Ficou o **A**. O C virou, depois, a aba [Coleção](#coleção).

### De onde vem cada coisa

| O que aparece | Consulta | Custo |
|---|---|---|
| Pontos, posição, lema e desde quando está no site | `GetUserSummary` | Nenhum: o app já a faz a cada minuto |
| Perto de terminar, masterizados e zerados | `GetUserCompletionProgress` | Uma ao abrir, a cada 500 jogos |
| Atividade e últimas conquistas | `GetAchievementsEarnedBetween` | Uma ao abrir, a cada 500 conquistas |

A documentação não diz, mas o código do site mostra que a terceira devolve **no máximo 500, das mais antigas para as mais novas**. Sem continuar de onde ela parou, as mais recentes ficariam de fora. Os nomes das situações (`mastered`, `completed`, `beaten-hardcore`, `beaten-softcore`) também vieram de lá, assim como a posição vazia de quem está fora da classificação.

### Decisões e motivos

| Decisão | Motivo |
|---|---|
| Abre no lugar da aba, com a mesma barra e o mesmo rodapé | É mais um conteúdo da janela. Fechar volta à aba de antes |
| Os que passaram da metade vêm antes em Perto de terminar | Um jogo recém-começado com quatro conquistas não está perto do fim |
| Masterizado continua masterizado se o set ganhar conquistas | É como o site conta. O jogo também volta a aparecer em Perto de terminar |
| A resposta fica 10 minutos na memória, e nada vai para o disco | Abrir e fechar não gasta consultas |
| Uma parte desligada só economiza se nenhuma outra usa a mesma consulta | São duas consultas para quatro partes. A dica de cada uma diz qual |
| As opções empurram a página, em vez de cobri-la | Dá para ver o que cada uma muda |
| **Trocar usuário** saiu das Configurações | Para não existir em dois lugares |
| Só trocar de usuário pede o teclado | Durante o jogo, o resto do perfil não tira o foco do emulador |

### A conferir com dados de verdade
- [ ] As duas consultas com uma conta de verdade, e se os números batem com os do site.

## Coleção

Situação: **pronta na 0.12.0**. Falta conferir com uma conta de verdade.
Mocks: [CasualNoMore: todos os jogos](https://claude.ai/artifact/61e8v7JMBS3x3Km6SwxQLc) (só abre para quem é dono).

### Por que
É o que a página *Completion Progress* do site mostra. Três caminhos foram desenhados, lista, estante e linha do tempo, e ficaram **os três**: a pessoa troca quando quiser.

### De onde vem cada coisa
| O que aparece | Consulta | Custo |
|---|---|---|
| Os jogos, o progresso, a situação, as datas, os marcos e os totais | `GetUserCompletionProgress` | A mesma do perfil (`GameLibrary`): uma a cada 500 jogos, guardada por 10 minutos |
| As conquistas de um jogo, o tempo de jogo, os dias e a mais rara | `GetGameInfoAndUserProgress` | Uma ao abrir o jogo. O que o app já acompanha não custa nada |

### Decisões e motivos
| Decisão | Motivo |
|---|---|
| Aba própria, e não um botão no perfil | Pedido do dono do projeto |
| As três visões têm os mesmos filtros, e o jogo aberto continua aberto ao trocar | São jeitos de ver a mesma coisa |
| Na estante, passar o mouse mostra o jogo embaixo, num espaço de altura fixa | Se a altura mudasse, os ícones andariam embaixo do mouse |
| Com as conquistas abertas, passar o mouse em outro jogo não troca | A página mudaria de tamanho embaixo do mouse |
| Numa janela baixa, o jogo escolhido fica no lugar dos outros | Os dois não cabem |
| A ordem das conquistas fica no alto, com os filtros, e não dentro do jogo aberto | Vale para todos os jogos |
| Jogos só em softcore ficam de fora | Só hardcore conta, como no resto do app |
| Com mais de 400 imagens, sair da aba as tira da memória | Com 2.000 jogos vistos um a um, ela cai de 263 para 148 MB |

### Limites
- O tempo até masterizar, que o site mostra, não sai em nenhum endpoint encontrado. Aparece o tempo total no jogo.
- Os jogos de evento não vêm na consulta.
- O site não conta subsets como inacabados. Aqui eles contam, com uma etiqueta, e dá para escondê-los.

### A conferir com dados de verdade
- [ ] Se os totais batem com os da página do site, descontados os subsets e os eventos.
- [ ] As datas e os marcos.

## Quero jogar

Situação: **pronto na 0.9.0**. Falta terminar de conferir com uma conta de verdade.
Mocks: [CasualNoMore: quero jogar](https://claude.ai/artifact/7SmcNUEx8Prn9yfquiCw4j) (só abre para quem é dono).

### Por que
É a tela "Want to Play" do app mobile. Jogando e Lista cuidam do jogo de agora. Esta responde à pergunta seguinte: **o que eu começo depois?** A consulta da lista traz só nome, console, pontos e número de conquistas. Aqui, cada jogo ganha tempo, dificuldade e risco de perder conquistas, e a lista pode ser ordenada por eles.

### O que foi escolhido
- **A tabela com a ficha ao lado**, e não os cartões: compara muitos jogos de uma vez.
- **A busca dos dados começa sozinha** ao abrir a aba, só para os jogos que ainda não os têm. Em **O que aparece**, dá para deixar só a pedido.
- **Atualizar um jogo ou todos**, como no mobile: **Atualizar este jogo**, na ficha, e **Atualizar todos**, no alto.

### O que veio do mobile e o que mudou
| No mobile | Aqui |
|---|---|
| Uma linha por jogo, com um dado só: o da ordem escolhida | Tabela com os dados lado a lado. Numa janela estreita, fica como no mobile |
| 11 ordens num menu | Clicar no título da coluna ordena, e clicar de novo inverte. Perdíveis também vira ordem |
| Uma seta abre os detalhes na própria linha | Uma ficha ao lado. Sem lugar para ela, abre embaixo do jogo |
| Segurar um jogo atualiza os dados dele | Um botão na ficha |
| Régua para o tempo de mastery | Botões: qualquer, até 5, 10, 20 ou 50 horas |
| Medalha de quem já zerou ou masterizou | Não veio: é um caso raro nesta lista e custaria mais uma consulta |

O resto é igual: os filtros, **Me surpreenda**, "poucos dados" com menos de 5 jogadores, os jogos sem o dado sempre no fim e as contas (pontos por hora = pontos ÷ tempo de mastery; multiplicador = RetroPoints ÷ pontos; mais rara = quem a tem ÷ jogadores).

### De onde vem cada coisa
| O quê | Consulta | Quantas |
|---|---|---|
| Nome, console, pontos e número de conquistas | `API_GetUserWantToPlayList` | 1 a cada 500 jogos, ao abrir a aba, no máximo a cada 10 minutos |
| Tempos, RetroPoints, jogadores, perdíveis e mais rara | `API_GetGameProgression` | 1 por jogo, guardada no computador |

### Decisões e motivos
| Decisão | Motivo |
|---|---|
| Um jogo por segundo, um de cada vez (o mobile faz uns 2,5) | O limite de consultas do site é um só, e o aviso de desbloqueio vem primeiro |
| A busca espera enquanto a pessoa joga, com **Buscar agora** para insistir | Mesmo motivo. Atualizar todos, pedido durante o jogo, não espera |
| Atualizar todos começa pelos que faltam e segue do mais antigo para o mais novo | Se parar no meio, a próxima vez continua de onde estava |
| Se o site pede para esperar, a busca espera e tenta o mesmo jogo | Nenhum jogo fica para trás por causa do limite |
| A lista mostra o que chegou a cada 5 segundos | Ordenada pelo dado que está chegando, ela não pararia de trocar de lugar |
| A consulta que Jogando faz para um jogo também serve aqui | É a mesma resposta |
| Um traço quando o site não tem o dado, e "..." enquanto ele não chega | Zero seria mentira |
| As colunas que não cabem somem da direita para a esquerda, e **O que aparece** diz quais | Todas estão na ficha |
| O tamanho da aba é uma barra de 80% a 200%, só dela | Em 1440p, a tabela ficava pequena e com um vão entre o nome e os números. As opções não crescem junto: a barra fugiria do mouse |
| Se o tamanho não cabe na janela, vale o maior que cabe, e a opção diz qual | Arrastar sem nada mudar pareceria defeito |
| Sem escolher um jogo, a ficha mostra o primeiro da lista | Mudar a ordem já mostra o melhor por ela |
| **Acompanhar** desliga **Seguir o jogo atual** | Senão, a próxima atualização voltaria ao jogo de antes |
| Um clique aqui pega o teclado, como na Lista | Há uma busca para digitar, e quem escolhe o próximo jogo não costuma estar no meio de um |
| A lista de outra pessoa pode ser particular | O site só a mostra se os dois se seguirem. Ele responde 401, o mesmo erro de chave inválida, e por isso esta tela não encerra a sessão |

### A conferir com dados de verdade
- [x] Uma lista de 734 jogos chegou inteira, com os dados de cada um.
- [ ] Se 1 consulta por segundo fica dentro do limite do site, sem ele pedir para esperar.
- [ ] Em quantos jogos da lista o site tem os tempos medianos.
- [ ] Se os números batem com os do app mobile.
- [ ] A lista de alguém que a pessoa segue e que a segue de volta.

## Mural

Situação: **pronto na 0.10.0**. Falta conferir com uma conta de verdade.

### Por que
É a tela "Mural" do app mobile (*Feed*, em inglês). O site não tem um mural de quem a pessoa segue, então o app o monta: uma consulta por pessoa e período.

### O que veio do mobile e o que mudou
| No mobile | Aqui |
|---|---|
| Uma aba dentro de Amigos | Uma aba própria. A tela de amigos não veio |
| As pessoas num painel que sobe | Ao lado do mural. Numa janela estreita, um botão as mostra no lugar dele |
| Tocar abre o jogo | Um clique abre dois botões: acompanhar o jogo e ver a conquista no site |
| Escondida, a pessoa continua sendo consultada | Não gasta consulta. Ao voltar, completa o que faltou |
| Cada busca volta 14 dias | 30 dias: o preço é por consulta, e não por dia |
| A própria conta é sempre consultada | Só se os pontos dela mudaram, porque o app já os sabe |
| Atualiza ao abrir e ao puxar | Também a cada 5 minutos com a aba aberta. Dá para desligar |
| "Você" | O nome: o usuário acompanhado pode ser outra pessoa |

O resto é igual: a ordem, os dias, a pessoa uma vez por sequência, a etiqueta de softcore, consultar só quem teve os pontos mudados, nunca deixar um buraco no período e apagar quem a pessoa deixou de seguir.

### Decisões e motivos
| Decisão | Motivo |
|---|---|
| Uma pessoa por segundo, e nada com a aba fechada | O limite de consultas do site é um só, e o aviso de desbloqueio vem primeiro |
| Guarda 60 dias no computador, sem nomes e sem o usuário acompanhado | Abrir de novo só consulta quem mudou, e o app não guarda quem já foi acompanhado |
| Mostra só desde quando está completo para todos | Antes disso faltaria alguém, sem aviso |
| O que chega em cima não move a lista de quem desceu | Senão, a pessoa perderia o lugar. No alto, o novo aparece |
| Clicar não tira o foco do emulador | Não há nada para digitar aqui |

### Limites
- Uma conquista de 0 pontos, ou feita sem internet e enviada mais de um dia depois, pode não aparecer. É o mesmo limite do mobile.
- Seguir muita gente deixa a primeira busca lenta: 100 pessoas levam cerca de 2 minutos.

### A conferir com dados de verdade
- [ ] A primeira busca, sem o site pedir para esperar.
- [ ] Se as conquistas batem com as do mural do mobile.
- [ ] Acompanhar outro usuário com o mural aberto.

## Tema RetroAchievements

Situação: **pronto na 1.0.0**. Falta conferir com uma conta de verdade.
Mocks: [CasualNoMore: tema RetroAchievements](https://claude.ai/artifact/R3SqDAyYTcZuHeYjW62x3r) (só abre para quem é dono).

### Como funciona
As telas não sabem qual é o tema: pedem cada cor, letra, canto e borda pelo **papel**, como "título", "botão" ou "linha par". `Palette` dá as cores de cada papel, e `Skin`, o resto. O que só o site tem, como a barra da taxa e a bolinha da situação, só é montado quando o tema dele está ligado.

### Decisões e motivos
| Decisão | Motivo |
|---|---|
| Muda o visual, e não o lugar das coisas | Dois leiautes seriam dois apps para manter |
| As cores e as medidas vieram de prints e do CSS público do site, e o código foi escrito do zero | O site usa a licença GPL, e este app, a MIT |
| Sem o logo nem os ícones de console do site | O logo precisaria do ok do RAdmin |
| Sem cor por raridade | O site não usa. No lugar, a barra com hardcore e softcore |
| Verdana a 90% | Ela é mais larga que a Inter: assim, ocupa quase o mesmo lugar |
| No claro, o dourado dos textos é mais escuro que o do site | No branco, o do site é difícil de ler |
| Numa janela estreita, o console volta a ser uma linha | A etiqueta tiraria o lugar do texto ao lado |

### A conferir
- [ ] As cores ao lado do site, num monitor de verdade.
- [ ] As molduras com as imagens de verdade das conquistas.

## Guardado para depois: o site por baixo dos panos

O estudo está pronto em [site-no-app.md](site-no-app.md), e nada foi programado. Em resumo:

- O RAdmin liberou a integração direta, segundo o dono do projeto. Falta guardar o texto da resposta.
- A ideia é um navegador escondido que só abre para fazer algo no site. Medido sem conta: cerca de 65 MB durante a ação e 0 MB depois.
- Para retomar: passar para o .NET 10, fazer um programa de teste com login e perguntar ao RAdmin se dá para dispensar o navegador.

## O que falta

### Conferir
- [ ] Releases 0.4.0 a 1.0.0 publicadas, com o `.exe` anexado.
- [ ] Na bandeja, com uma conta de verdade: o menu do botão direito e o aviso do Windows quando sai uma conquista.

### Ideias, ainda sem decisão
- Roteiro: a linha do jogo inteira, com "você está aqui", como mais uma visão de Jogando.
- Passar para o .NET 10. Foi cogitado e adiado, porque o SDK instalado é o 9. Ficou mais importante: o 9 deixou de receber correções em 10/11/2026.
- Remover as tags antigas que não tiverem release (v0.2.0, v0.3.0 e v0.3.1 são as prováveis).
