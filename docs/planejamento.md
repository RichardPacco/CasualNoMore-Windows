# Planejamento do CasualNoMore para Windows

O que foi feito, por que foi feito assim e o que falta. Situação em 27/12/2026, versão **0.8.0**.

Como usar o programa está no [README](../README.md). A descrição da última versão está em [novidades.md](novidades.md).

## Situação

| Item | Estado |
|---|---|
| Programa | Pronto |
| Modo streamer | Saiu: virou o [CasualNoMore StreamerMode](https://github.com/RichardPacco/CasualNoMore-StreamerMode) |
| Segunda tela (aba Jogando) | Pronta na 0.8.0. **Falta** conferir com uma conta e emuladores de verdade |
| Perfil, ao clicar no avatar | Pronto na 0.8.0. **Falta** conferir com uma conta de verdade |
| Releases 0.4.0 a 0.8.0 | Tags enviadas. **Falta confirmar** no GitHub se foram publicadas |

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

## Decisões e motivos

| Decisão | Motivo |
|---|---|
| Consultar só o site | Funciona com qualquer emulador |
| Só hardcore conta | Mesma regra do app mobile |
| Três frequências de consulta (conquistas, jogo atual e lista completa) | Conquistas precisam ser rápidas; o resto muda pouco, e o site limita as consultas |
| .NET 9, fixado no `global.json` | Era o SDK já instalado |
| `.exe` da release leva o .NET junto | A pessoa não precisa instalar nada |
| Chave cifrada pelo Windows | Nunca fica legível no arquivo de configurações |
| Comemorar só na hora em que se completa o set | Abrir um jogo já masterizado não é novidade |
| Coroa, e não medalha, no set masterizado | É o símbolo de masterização do RetroAchievements |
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
                         └──────> ProfileViewModel ──> perfil
```

- **Watcher:** decide o que consultar e quando, e avisa os desbloqueios e o set masterizado.
- **MainViewModel:** o que a janela mostra: listas, filtro, fixadas e avisos.
- **PlayViewModel:** o que a tela Jogando mostra: a conquista em foco, a fila, os avisos e a sessão.
- **Settings:** o que fica salvo, com a chave cifrada.

## Testes

- `dotnet test` roda **141 testes**, com um site falso: sem internet e sem os dados do usuário.
- Um deles abre as telas reais fora da área visível e confere textos cortados e áreas sobrepostas em 720p, 1080p e na janela mínima.
- Com `CNM_SHOTS=<pasta>`, esse teste também salva capturas das telas.
- Com `CNM_PARTE=lista` ou `CNM_PARTE=jogando`, ele roda só uma metade, e as duas podem rodar ao mesmo tempo. Sem isso, roda tudo.

## Segunda tela: a aba Jogando

Situação: **pronta na 0.8.0**. Falta conferir com uma conta e emuladores de verdade.
Mocks: [CasualNoMore: companheiro na segunda tela](https://claude.ai/artifact/KWrJxZagciXDjjxX5Y9Y7A) (só abre para quem é dono).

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
- **O tamanho:** P, M, G, GG e XG ampliam as medidas em 0,5, 0,65, 0,8, 1 e 1,3, em qualquer janela. O que sobra vira linhas na fila (`ColumnsPanel`) e, se ainda faltar conquista, mais colunas, até perto de metade da largura. Se o tamanho não couber, tudo diminui. Numa janela alta, a sessão vai para baixo da conquista, e a fila fica com a altura toda.
- **O que ocupa a tela toda** (a conquista que acabou de sair e o resumo da sessão) acompanha a janela, e não o tamanho escolhido: ali não há mais nada para mostrar.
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
| Tamanhos fixos, e não uma letra que cresce com a janela | Em tela cheia apareciam menos conquistas do que numa janela menor em pé |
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
Três caminhos foram desenhados: **A. Página**, **B. Painel ao lado** e **C. Coleção** (todos os jogos, com filtros). Ficou o **A**. O botão "Todos os jogos", que levaria ao C, não entrou.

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

## O que falta

### Conferir
- [ ] Releases 0.4.0 a 0.8.0 publicadas, com o `.exe` anexado.

### Ideias, ainda sem decisão
- Coleção: todos os jogos do perfil, com filtros por situação e por console. Está nos mocks do perfil.
- Roteiro: a linha do jogo inteira, com "você está aqui", como mais uma visão de Jogando.
- Passar para o .NET 10. Foi cogitado e adiado, porque o SDK instalado é o 9.
- Remover as tags antigas que não tiverem release (v0.2.0, v0.3.0 e v0.3.1 são as prováveis).
