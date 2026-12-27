# Planejamento do CasualNoMore para Windows

O que foi feito, por que foi feito assim e o que falta. Situação em 27/12/2026, versão **0.6.0**.

Como usar o programa está no [README](../README.md). A descrição da última versão está em [novidades.md](novidades.md).

## Situação

| Item | Estado |
|---|---|
| Programa principal | Pronto |
| Modo streamer | Pronto, conferido no Edge, que usa a mesma base do navegador do OBS |
| Teste no OBS de verdade | **Falta** |
| Releases 0.4.0 a 0.6.0 | Tags enviadas. **Falta confirmar** no GitHub se foram publicadas |

## De onde veio

1. **Dolphin:** a ideia começou na tela de conquistas do Dolphin, que mostra progresso e desafios ativos em tempo real.
2. **Outros emuladores:** o plano era levar algo parecido ao DuckStation e ao PCSX2. Virou uma janela separada, que consulta o RetroAchievements e serve para qualquer emulador.
3. **Python, depois C#:** a primeira base foi em Python. Foi abandonada por um programa de Windows em C# e WPF, com layout horizontal escolhido em mocks.
4. **CasualNoMore:** o projeto virou a versão para Windows do app mobile de mesmo nome, com o mesmo visual e as mesmas regras.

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

### 0.4.0: modo streamer
Uma moldura para a live, usada no OBS como fonte Navegador em `http://localhost:1337/`.

- **Painel:** começou como janela separada e passou para dentro da principal, à direita, no lugar dos comentários.
- **Layout:** jogo 16:9 ou 4:3, com espaço opcional para webcam e chat.
- **Tamanho livre:** as áreas são movidas e esticadas na prévia, com alinhamento automático e ajuste fino pelo teclado.
- **Conquistas, uma por vez:** próxima, perdível, caçando agora e última obtida, trocando a cada 3, 5 ou 10 segundos.
- **Estilo por card:** seis formatos para as conquistas, quatro para o progresso, três tipos de fundo, contorno no texto e oito combinações de cores, além de cores livres.
- **Cards opcionais:** grade de ícones e desbloqueios da live.
- **Cantos:** quadrados, arredondados ou mais redondos, iguais em todas as áreas.
- **Aviso:** segue o estilo do card de conquistas, com entrada e saída animadas. Sozinho dura 5 segundos; com fila, 3 segundos cada e um contador.
- **Testes na live:** "Testar aviso" e "Testar 3 juntas".

### 0.5.0: modo streamer em tela inteira e set masterizado
A tela nova do modo streamer está descrita [mais abaixo](#modo-streamer-em-tela-inteira). Também entraram a borda de cada área e a explicação da Web API Key atrás de um botão, na tela de entrada.

Set masterizado: comemoração ao obter todas as conquistas em hardcore.

- **Na live:** moldura dourada como padrão (8 segundos, sem cobrir o jogo) e tela cheia como opção (7 segundos), cobrindo tudo ou só o jogo.
- **Depois:** coroa no progresso e resumo no lugar das conquistas, até trocar de jogo.
- **No programa:** faixa dourada, dias até terminar e a conquista mais rara.
- **Coroa:** Clássica, Pixel, Facetada ou Moeda. Substituiu a medalha, porque é o símbolo de masterização do RetroAchievements.
- **Teste:** botão **Masterização**, em Testar.

### 0.6.0: moldura modular e aba Ao vivo
- **Áreas independentes:** tudo liga e desliga, cada área tem a própria posição e a lista funciona como camadas.
- **Prévia:** alças novas, e um clique não move mais nada.
- **Aba Ao vivo:** "No card agora" no lugar da prévia, perdíveis marcadas e **Pular**, com formas de voltar uma, algumas ou todas.
- **"Próxima"** segue a ordem da lista, com as perdíveis.
- **Dicas** atrás do "?", em todas as telas.

As decisões estão em [Modo streamer em tela inteira](#modo-streamer-em-tela-inteira).

## Decisões e motivos

### Programa
| Decisão | Motivo |
|---|---|
| Consultar só o site | Funciona com qualquer emulador |
| Só hardcore conta | Mesma regra do app mobile |
| Três frequências de consulta (conquistas, jogo atual e lista completa) | Conquistas precisam ser rápidas; o resto muda pouco, e o site limita as consultas |
| .NET 9, fixado no `global.json` | Era o SDK já instalado |
| `.exe` da release leva o .NET junto | A pessoa não precisa instalar nada |
| Chave cifrada pelo Windows | Nunca fica legível no arquivo de configurações |

### Modo streamer
| Decisão | Motivo |
|---|---|
| Página local em vez de capturar a janela | Transparência real no OBS, sem fundo colorido para recortar |
| Só acessível no próprio computador, sem mostrar o usuário | Privacidade durante a live |
| Porta 1337 | Escolha do projeto; a 4747, usada antes, é trocada sozinha |
| Uma conquista por vez | Mais de uma ao mesmo tempo não funcionou no card |
| Mesmo cálculo de posições na prévia e no OBS | O que se vê no app é o que aparece na live |
| Sem opções de posição da webcam, lado da coluna e resolução | Tudo se move na prévia, e a página se ajusta ao tamanho da fonte |
| Uma posição por área, e nada mais | Antes era uma por combinação de opções, e ligar uma área ou mudar uma proporção mexia nas outras |
| Mesmo canto em todas as áreas | O jogo tinha canto reto ao lado de cards arredondados |
| Texto usa todas as linhas que couberem | O card cortava o nome mesmo com espaço sobrando |
| Dourado fixo na masterização, qualquer que seja o estilo dos cards | Para ser sempre reconhecida |
| Comemorar só na hora em que se completa | Abrir um jogo já masterizado não é novidade |
| Fonte Jersey 20 no formato Arcade | Na primeira opção, o "C" parecia um "O" |

As ideias de contorno no texto, cor por texto, pontos sobre o ícone e grade vieram do [retroachievements-layout-manager](https://github.com/colossus-gaming/retroachievements-layout-manager). Ele não tem licença declarada, então nenhum código foi copiado.

## Como funciona

```
RetroAchievements ──> Watcher ──> MainViewModel ──> janela principal
                         │              │
                         └──────┬───────┘
                                v
                        StreamController ──> StreamServer ──> página no OBS
```

- **Watcher:** decide o que consultar e quando, e avisa os desbloqueios.
- **StreamController:** monta o que a moldura mostra, a partir do que o app já sabe. Não faz consulta de dados; só baixa os ícones que ainda não estão guardados.
- **StreamLayout:** calcula a posição de cada área.
- **CardStyle:** formatos, cores e fundo de cada card.
- **overlay.html:** desenha a página e ajusta o texto ao espaço.
- **StreamView:** a tela do modo streamer, com as três abas.
- **LayoutPreview** e **CardPainter:** a prévia, que desenha a mesma moldura dentro do app.

## Testes

- `dotnet test` roda **162 testes**, com um site falso: sem internet e sem os dados do usuário.
- Um deles abre as telas reais fora da área visível e confere textos cortados e áreas sobrepostas em 720p, 1080p e na janela mínima.
- Com `CNM_SHOTS=<pasta>`, esse teste também salva capturas das telas.
- Com `CNM_PARTE=janela`, `estudio_pt`, `estudio_en` ou `moldura`, ele roda só um grupo, para dividir em processos ao mesmo tempo.
- Com `CNM_OBS=0/7` junto de `CNM_SHOTS` (parte 1 de 7), ele captura a página do OBS no Edge, em todos os formatos, e a prévia do app no mesmo estado.

## Modo streamer em tela inteira

Saiu na 0.5.0 e ficou modular na 0.6.0. Dos três caminhos dos mocks (Estúdio, Passo a passo e Painéis flutuantes), ficou o **Estúdio**.

### Por que mudar
O painel lateral tinha mais de dez grupos de opções numa coluna só: a prévia sumia ao rolar, e montar o layout e usar durante a live dividiam a mesma tela.

### Como ficou
| Aba | Para quê | O que tem |
|---|---|---|
| **Montar** | Antes da live | Lista do que está na moldura, prévia grande no centro e só as opções do item escolhido |
| **Ao vivo** | Durante a live | O que está no card agora, escolha da conquista "caçando agora" com filtro, desbloqueios e testes |
| **OBS** | Na primeira vez | Passo a passo, endereço, medidas em 1080p e 1440p e fontes conectadas |

### Decisões
- **Prévia desenhada pelo app** (`CardPainter`), com o conteúdo real, em vez da página do OBS dentro do programa, que exigiria o WebView2. As regras de tamanho e corte de texto são as mesmas de `overlay.html`: **mudou uma, muda a outra**. Os testes com captura geram as duas lado a lado.
- **Contorno do texto:** o WPF não tem; `OutlinedText` desenha as letras com traço. Sombra ficava ilegível no tamanho da prévia.
- **A prévia não alterna as conquistas:** mostra a caçada, se houver, ou a primeira.
- **Modelos** mudam áreas, formatos e fundos. Cores são da pessoa e ficam, menos no Retrô, que usa as do Placar.
- **Nenhum modelo apaga o layout:** o que havia antes fica salvo, até depois de fechar o app, e **Voltar ao anterior** troca um pelo outro. Passar por vários modelos sem mexer em nada mantém o layout original guardado.
- **A "Próxima" segue a ordem da lista do site, com as perdíveis.** Antes ela as pulava, contando com o espaço "Perdível": num jogo com sete perdíveis antes da primeira de progressão, quem seguisse o card perdia as sete. Priorizar a progressão teria o mesmo defeito.
- **Pular:** o app não tem como saber se a pessoa já passou do ponto de uma perdível, então é ela quem diz. Fica salvo por jogo, e caçar uma pulada a traz de volta. Voltar várias não pode cansar: **Desfazer** segue a ordem em que foram puladas, a aba **Puladas** põe a seguinte no mesmo lugar do clique, e **Trazer todas** tem Desfazer.
- **Sem prévia na aba Ao vivo:** ela não mostrava os avisos nem alternava, e o OBS já mostra a moldura de verdade. No lugar dela fica a lista do que o card está alternando.
- **Escolher uma caçada na aba Ao vivo** já faz ela aparecer no card. A mira nos cartões da tela de conquistas continua.
- **Borda por área:** liga e desliga, espessura e cor, no mesmo controle (`BorderEditor`) para cards, jogo, webcam e chat. O jogo começa sem borda. Os **cantos** continuam iguais em todas as áreas, por decisão anterior.
- **O aviso** usa a borda do card de conquistas. Sem cor escolhida, fica dourada.
- **Tudo tem interruptor:** as sete áreas e os dois avisos. Ligar ou desligar nunca mexe nas outras. A que aparece pela primeira vez usa o espaço livre mais perto do lugar original dela.
- **Proporção de cada uma no lugar dela:** a do jogo fica nas opções do Jogo e a da webcam, nas da Webcam. As duas à vista ao mesmo tempo confundiam.
- **Alças da prévia:** oito, do mesmo tamanho na tela em qualquer zoom, centradas na borda. A que está sob o ponteiro cresce, e o alcance do clique é o desenho dela.
- **Organizar tudo** é o único comando que rearranja, além dos modelos: refaz as posições originais com o que está ligado, sem sobrepor. **Voltar ao anterior** desfaz.
- **Camadas:** a lista mostra a ordem, com a de cima na frente. Jogo, webcam e chat são buracos: quando ficam por cima de um card, a página e a prévia recortam o card ali.
- **Posições antigas** são juntadas ao abrir (`StreamLayout.Migrate`): o que está na tela não muda, e o que estava desligado vem da combinação mais parecida.
- **Aviso sem nenhum card:** no 16:9 usa a faixa embaixo do jogo. No 4:3 com chat não há lugar livre, e ele aparece no alto do chat, o único caso em que cobre um espaço.
- **Dicas atrás do "?"** (`HelpTip`): explicações e tutoriais não ficam mais na tela. Aparecem com o mouse em cima, e um clique as mantém abertas, inclusive com o OBS na frente. Fica visível só o que é estado ou erro: porta ocupada, lista vazia, falha de login e pouco contraste.
- **Os avisos do programa** (desbloqueio e masterização) aparecem na tela que estiver aberta.
- **Nada mudou no OBS:** mesma página, mesmo endereço, mesmas configurações salvas.

## O que falta

### Conferir
- [ ] Releases 0.4.0 a 0.6.0 publicadas, com o `.exe` anexado.
- [ ] Modo streamer no OBS: fontes conectadas, posições, cantos do jogo e da webcam, webcam por cima de um card, card transparente e aviso.

### Ideias, ainda sem decisão
- Passar para o .NET 10. Foi cogitado e adiado, porque o SDK instalado é o 9.
- Remover as tags antigas que não tiverem release (v0.2.0, v0.3.0 e v0.3.1 são as prováveis).
