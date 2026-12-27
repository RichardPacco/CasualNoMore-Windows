# Planejamento do CasualNoMore para Windows

O que foi feito, por que foi feito assim e o que falta. Situação em 27/12/2026, versão **0.6.0**, com a separação do modo streamer ainda sem release.

Como usar o programa está no [README](../README.md). A descrição da próxima versão está em [novidades.md](novidades.md).

## Situação

| Item | Estado |
|---|---|
| Programa | Pronto |
| Modo streamer | Saiu: virou o [CasualNoMore StreamerMode](https://github.com/RichardPacco/CasualNoMore-StreamerMode) |
| Releases 0.4.0 a 0.6.0 | Tags enviadas. **Falta confirmar** no GitHub se foram publicadas |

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

### Próxima: cada programa com o seu propósito
- Sai o modo streamer: a tela, a moldura, a mira nos cartões, o servidor local e a fonte Jersey 20.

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
RetroAchievements ──> Watcher ──> MainViewModel ──> janela principal
```

- **Watcher:** decide o que consultar e quando, e avisa os desbloqueios e o set masterizado.
- **MainViewModel:** o que a janela mostra: listas, filtro, fixadas e avisos.
- **Settings:** o que fica salvo, com a chave cifrada.

## Testes

- `dotnet test` roda **87 testes**, com um site falso: sem internet e sem os dados do usuário.
- Um deles abre as telas reais fora da área visível e confere textos cortados e áreas sobrepostas em 720p, 1080p e na janela mínima.
- Com `CNM_SHOTS=<pasta>`, esse teste também salva capturas das telas.

## O que falta

### Conferir
- [ ] Releases 0.4.0 a 0.6.0 publicadas, com o `.exe` anexado.

### Ideias, ainda sem decisão
- Passar para o .NET 10. Foi cogitado e adiado, porque o SDK instalado é o 9.
- Remover as tags antigas que não tiverem release (v0.2.0, v0.3.0 e v0.3.1 são as prováveis).
