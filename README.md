# CasualNoMore para Windows

Janela para Windows que acompanha as conquistas de um jogo do RetroAchievements enquanto você joga. Funciona com qualquer emulador conectado à sua conta, porque consulta apenas o site. É a versão para Windows do [CasualNoMore](https://github.com/RichardPacco/CasualNoMore), com o mesmo visual e as mesmas regras.

## Como usar

1. Baixe o `.exe` mais recente em [Releases](https://github.com/RichardPacco/CasualNoMore-Windows/releases) e abra. Não precisa instalar nada. Como o programa não é assinado, o Windows pode mostrar um aviso na primeira vez.
2. Entre com seu usuário e a **Web API Key**: [configurações do site](https://retroachievements.org/settings) > Applications > API Access. Não é a sua senha.
3. Deixe **Seguir o jogo atual** marcado ou clique em **Escolher jogo**.

- **Fixadas:** as que você está tentando, sempre no topo. **Limpar** desfixa todas as do jogo atual, e **Desfazer** as traz de volta.
- **Perdíveis:** as marcadas como *missable* no site e ainda não obtidas. Uma perdível fixada aparece nos dois lugares.
- **Comentários:** clique numa conquista para ler, à direita, o que os jogadores escreveram no RetroAchievements. Esc fecha.
- **Só hardcore conta.** As obtidas só em softcore aparecem como "não conta".
- **Porcentagens:** em cima, todos os jogadores (na cor da raridade); embaixo, em dourado, só hardcore.

## Cores

Em **Configurações**, com as mesmas opções do app mobile: 8 fundos e qualquer cor de destaque. O fundo **Windows**, que é o padrão, acompanha o sistema, inclusive com o app aberto: Preto no modo escuro e Claro no modo claro.

## Idioma

Português ou inglês, em **Configurações** ou na tela de entrada. Na primeira vez, usa o idioma do Windows. Títulos e descrições das conquistas aparecem como estão no site.

## Tempo de atualização

Em **Configurações**. Padrão: desbloqueios a cada 15 segundos, jogo atual a cada minuto e lista completa a cada 5 minutos. O site limita a frequência de consultas; se o limite for atingido, o app espera e tenta de novo.

Desafios ativos e progresso parcial (ex.: 7/10) não aparecem, porque o emulador não envia esses dados ao site.

## Dados salvos

Ficam em `%APPDATA%\CasualNoMore` (ou na pasta indicada com `--dados <pasta>`). A chave é cifrada pelo Windows para o seu usuário, e **Sair da conta** a apaga.

## Desenvolvimento

Precisa do SDK do .NET 9 (9.0.300 ou mais novo, fixado no `global.json`). Abra `CasualNoMore.slnx` no Visual Studio ou use o terminal:

    dotnet test
    .\publicar.ps1        # testa e gera dist/CasualNoMore.exe (usa o .NET instalado)

```
src/CasualNoMore/
  Api/          acesso ao site: consultas e imagens
  Models/       jogo, conquista, perfil
  Services/     o que consultar e quando (Watcher) e o que fica salvo (Settings)
  ViewModels/   o que as telas mostram
  Views/        janelas
  Controls/     cartão de conquista e seletor de idioma
  Appearance/   cores (Palette, Theme) e textos em português e inglês (Lang)
  Assets/       ícone, fontes e bandeiras
tests/CasualNoMore.Tests/   testes com um site falso, sem internet e sem os seus dados
dist/                       programa pronto (gerado)
```

### Publicar uma versão

1. Suba a `<Version>` em `src/CasualNoMore/CasualNoMore.csproj`, faça commit e push.
2. Crie e envie a tag, que precisa bater com a versão:

       git tag v0.2.0
       git push origin v0.2.0

3. Acompanhe em **Actions > Build Windows**. Ao terminar, a release está publicada com o `.exe`.

Para testar o build sem criar release: **Actions > Build Windows > Run workflow**.

As fontes Inter e Space Grotesk são distribuídas sob a SIL Open Font License (textos em `src/CasualNoMore/Assets/Fonts`).

## Licença

[MIT](LICENSE), a mesma do app mobile.
