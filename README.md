# CasualNoMore para Windows

Acompanha as conquistas de um jogo do [RetroAchievements](https://retroachievements.org) enquanto você joga, numa janela ao lado do emulador ou no segundo monitor. Funciona com qualquer emulador conectado à sua conta, porque consulta apenas o site.

É a versão para Windows do [CasualNoMore](https://github.com/RichardPacco/CasualNoMore), com o mesmo visual e as mesmas regras. Projeto pessoal, sem vínculo com o RetroAchievements.

Para mostrar as conquistas numa live, no OBS, existe outro programa: o [CasualNoMore StreamerMode](https://github.com/RichardPacco/CasualNoMore-StreamerMode). Até a versão 0.6.0, ele fazia parte deste.

Versão atual: **0.7.0** · [Baixar](https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest)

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

Se você usou o modo streamer numa versão anterior, a moldura que montou continua guardada nessa pasta, sem uso por este app.

## Desenvolvimento

Precisa do SDK do .NET 9 (9.0.300 ou mais novo, fixado no `global.json`). Abra `CasualNoMore.slnx` no Visual Studio ou use o terminal:

    dotnet test
    .\publicar.ps1        # testa e gera dist/CasualNoMore.exe (usa o .NET instalado)

```
src/
  Api/          acesso ao site: consultas e imagens
  Models/       jogo, conquista, perfil
  Services/     o que consultar e quando (Watcher) e o que fica salvo (Settings)
  ViewModels/   o que as telas mostram
  Views/        janelas
  Controls/     cartão de conquista, comentários, faixa de set masterizado e dicas
  Appearance/   cores (Palette, Theme) e textos em português e inglês (Lang)
  Assets/       ícone, fontes e bandeiras
tests/          testes com um site falso, sem internet e sem os seus dados
docs/           planejamento, descrição da próxima release e a imagem deste README
dist/           programa pronto (gerado)
```

### Publicar uma versão

1. Suba a `<Version>` em `src/CasualNoMore.csproj` e a "Versão atual" deste README, escreva em `docs/novidades.md` o que mudou (vira a descrição da release), faça commit e push.
2. Crie e envie a tag, que precisa bater com a versão:

       git tag v0.7.0
       git push origin v0.7.0

3. Acompanhe em **Actions > Build Windows**. Ao terminar, a release está publicada com o `.exe`.

Para testar o build sem criar release: **Actions > Build Windows > Run workflow**.

As fontes Inter e Space Grotesk são distribuídas sob a SIL Open Font License (textos em `src/Assets/Fonts`).

## Licença

[MIT](LICENSE), a mesma do app mobile.
