# Planejamento do CasualNoMore para Windows

O que foi feito, por que foi feito assim e o que falta. Situação em 26/12/2026, versão **0.4.0**.

Como usar o programa está no [README](../README.md). A descrição da última versão está em [novidades.md](novidades.md).

## Situação

| Item | Estado |
|---|---|
| Programa principal | Pronto |
| Modo streamer | Pronto, conferido no Edge, que usa a mesma base do navegador do OBS |
| Teste no OBS de verdade | **Falta** |
| Release 0.4.0 | Tag enviada. **Falta confirmar** no GitHub se foi publicada |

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

### Em andamento: set masterizado (branch `master-effect`)
Comemoração ao obter todas as conquistas em hardcore.

- **Na live:** moldura dourada como padrão (8 segundos, sem cobrir o jogo) e tela cheia como opção (7 segundos), cobrindo tudo ou só o jogo.
- **Depois:** coroa no progresso e resumo no lugar das conquistas, até trocar de jogo.
- **No programa:** faixa dourada, dias até terminar e a conquista mais rara.
- **Coroa:** Clássica, Pixel, Facetada ou Moeda. Substituiu a medalha, porque é o símbolo de masterização do RetroAchievements.
- **Teste:** botão "Testar masterização".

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
| Posições salvas por combinação de opções | Tirar o chat ou a webcam não apaga o arranjo anterior |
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

## Testes

- `dotnet test` roda **141 testes**, com um site falso: sem internet e sem os dados do usuário.
- Um deles abre as telas reais fora da área visível e confere textos cortados e áreas sobrepostas em 720p, 1080p e na janela mínima.
- Com `CNM_SHOTS=<pasta>`, esse teste também salva capturas das telas.
- Com `CNM_OBS=0/7` junto (parte 1 de 7, para rodar em paralelo), ele captura a página do OBS no Edge, em todos os formatos.

## O que falta

### Conferir
- [ ] Release 0.4.0 publicada, com o `.exe` anexado.
- [ ] Modo streamer no OBS: posições, cantos do jogo e da webcam, card transparente e aviso.

### Ideias, ainda sem decisão
- Manter a prévia à vista ao editar cores em telas de 720p; hoje ela some ao rolar o painel.
- Mostrar o modo streamer na imagem do README.
- Passar para o .NET 10. Foi cogitado e adiado, porque o SDK instalado é o 9.
- Remover as tags antigas que não tiverem release (v0.2.0, v0.3.0 e v0.3.1 são as prováveis).
