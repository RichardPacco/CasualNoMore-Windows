<p align="center"><img src="docs/img/icone.png" width="104" alt="Ícone do CasualNoMore"></p>

<h1 align="center">CasualNoMore para Windows</h1>

<p align="center">Suas conquistas do <a href="https://retroachievements.org">RetroAchievements</a> ao lado do jogo, em qualquer emulador.</p>

<p align="center">
  <a href="https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest"><b>Baixar</b></a> ·
  <a href="#recursos">Recursos</a> ·
  <a href="#como-começar">Como começar</a> ·
  <a href="#privacidade">Privacidade</a> ·
  <a href="docs/guia.md">Guia de uso</a>
</p>

![A aba Jogando, com a próxima conquista em destaque, os comentários dela e a fila das que vêm depois](docs/img/jogando.png)

O CasualNoMore mostra, numa janela ao lado do emulador ou no segundo monitor, o que tentar agora, o que falta e o que você não pode perder. Ele consulta o RetroAchievements, e não o emulador. Por isso, funciona com qualquer um que esteja conectado à sua conta.

- **Um arquivo só:** um `.exe` para Windows 10 e 11 de 64 bits, sem instalação.
- **Sem telemetria:** os seus dados ficam no seu computador. [Veja o que o app acessa](#privacidade).
- **Não atrapalha o jogo:** clicar em Jogando ou no Mural não tira o foco do emulador.
- **Em português e em inglês.**

## Recursos

### Jogando

Uma conquista por vez, em letras grandes, para ler de longe. Ao lado, as próximas, na ordem em que costumam sair pelo tempo de jogo de quem já as ganhou.

- **Perdíveis:** um aviso aparece quando você chega perto da hora em que uma delas costuma sair.
- **Comentários:** as dicas mais novas dos jogadores, embaixo da conquista.
- **Do seu jeito:** a letra vai de 60% a 200%, e cada parte da tela liga e desliga.
- **Qualquer janela:** deitada, em pé, em tela cheia ou pequena, no canto do jogo.

| Ao completar o set | Numa janela pequena |
|:---:|:---:|
| ![A tela de set masterizado, com os ícones de todas as conquistas em volta do jogo](docs/img/masterizado.png) | ![A mesma aba numa janela pequena, só com a conquista de agora](docs/img/jogando-pequena.png) |

### Lista

O jogo inteiro, para planejar. Fixe as conquistas que você está tentando, veja as perdíveis separadas das outras e clique em qualquer uma para ler os comentários.

![A aba Lista, com as conquistas fixadas no alto, as perdíveis e as que faltam](docs/img/lista.png)

### Coleção

Todos os jogos que você já começou, zerou ou masterizou, com ordem, filtros, marcos e o total por ano. Abra um deles para ver as conquistas, o tempo de jogo e a sua mais rara.

![A aba Coleção em lista, com um jogo masterizado aberto](docs/img/colecao.png)

| Estante | Linha do tempo |
|:---:|:---:|
| ![A Coleção em estante, com os ícones dos jogos separados por console](docs/img/colecao-estante.png) | ![A Coleção em linha do tempo, com os jogos separados por mês](docs/img/colecao-tempo.png) |

### Quero jogar

A sua lista *Want to Play* com o que ajuda a escolher: tempo para zerar e para masterizar, pontos por hora, perdíveis, a conquista mais rara e quantas pessoas jogaram. Na dúvida, **Me surpreenda** sorteia um.

![A aba Quero jogar, com a tabela de jogos e a ficha do escolhido](docs/img/quero-jogar.png)

### Mural

O que você e quem você segue conquistaram, da mais nova para a mais antiga. De lá, dá para começar a acompanhar o jogo de um amigo.

![A aba Mural, com as conquistas do dia e a lista de pessoas](docs/img/mural.png)

### Perfil

O que está mais perto de terminar, os jogos masterizados e a sua atividade nas últimas 14 semanas. Clique no avatar, no alto da janela, para abrir.

![O perfil, com os jogos perto de terminar, os masterizados e o mapa de atividade](docs/img/perfil.png)

### Dois temas

O tema do app tem 8 fundos e qualquer cor de destaque. O tema RetroAchievements segue o visual do site, em três fundos. Os dois acompanham o modo claro ou escuro do Windows, se você quiser.

| RetroAchievements, escuro | RetroAchievements, claro |
|:---:|:---:|
| ![A Coleção no tema RetroAchievements escuro](docs/img/tema-site.png) | ![A Coleção no tema RetroAchievements claro](docs/img/tema-site-claro.png) |

### E mais

- **Som e aviso** quando sai uma conquista, com um arquivo seu, se preferir.
- **Minimizar para a bandeja:** a janela vai para o lado do relógio, e os avisos continuam chegando.
- **Tempo de atualização** à sua escolha, com poucas consultas ao site.

<p align="center"><img src="docs/img/configuracoes.png" width="720" alt="As Configurações, com os temas, as cores, o idioma, o tempo de atualização e o som"></p>

O [guia de uso](docs/guia.md) explica cada parte em detalhe.

## Como começar

1. Baixe o `.exe` da [última versão](https://github.com/RichardPacco/CasualNoMore-Windows/releases/latest) e abra. O programa não é assinado, e o Windows pode mostrar um aviso na primeira vez.
2. Entre com o seu usuário do RetroAchievements e a **Web API Key**, que fica em [Settings](https://retroachievements.org/settings) > Applications > API Access. Não é a sua senha.
3. Deixe **Seguir o jogo atual** marcado, no rodapé, e comece a jogar. A janela troca de jogo sozinha.

O emulador precisa estar conectado à sua conta do RetroAchievements.

## Privacidade

**O CasualNoMore não tem telemetria.** Não há estatísticas de uso, relatórios de erro, anúncios nem servidor próprio. O autor não recebe nenhuma informação sobre você ou sobre o que você faz no app.

**Tudo fica salvo no seu computador,** em `%APPDATA%\CasualNoMore`: as configurações, as fixadas, as imagens e os dados das telas. Esses arquivos nunca são enviados a nenhum servidor.

**O app só se conecta ao RetroAchievements, e só para ler.** Estas são todas as conexões que ele faz:

| Endereço | Para quê | O que vai na consulta |
|---|---|---|
| `retroachievements.org` | Buscar jogos, conquistas, comentários e perfis | A sua Web API Key, o nome de usuário consultado, o que está sendo pedido e a versão do app |
| `media.retroachievements.org` | Baixar as imagens | O nome da imagem e a versão do app |

- **A sua senha nunca é pedida.** A Web API Key fica cifrada pelo Windows e só pode ser lida no seu usuário.
- **Sair da conta** apaga a chave. **Limpar o app**, em Configurações, apaga tudo o que foi salvo.
- **Dá para conferir no código:** tudo o que o app acessa na internet está em [`src/Api`](src/Api). Os links, como **Ver no site**, abrem no seu navegador.

## Perguntas frequentes

**Conquistas em softcore contam?**
Não. Elas aparecem como "não conta", e só o hardcore entra no progresso.

**Os tempos são exatos?**
São uma estimativa, pelo tempo de quem já ganhou cada conquista. O app não sabe em que ponto do jogo você está. Se preferir, use a ordem do site.

**Por que não aparecem os desafios ativos e o progresso parcial, como 7/10?**
O emulador não envia esses dados ao RetroAchievements.

**Dá para ver as conquistas de outra pessoa?**
Sim, em **Trocar usuário**, no perfil. As conquistas são públicas no site.

**Existe para celular?**
Sim: o [CasualNoMore](https://github.com/RichardPacco/CasualNoMore), com as mesmas regras.

## Desenvolvimento

Feito em C# com WPF, no .NET 9. Precisa do SDK 9.0.300 ou mais novo, fixado no `global.json`.

```powershell
dotnet test        # testes com um site falso, sem internet e sem os seus dados
.\publicar.ps1     # testa e gera dist\CasualNoMore.exe
```

```
src/
  Api/          acesso ao site: consultas e imagens
  Models/       jogo, conquista, perfil
  Services/     o que consultar e quando, a sessão, as ordens e o que fica salvo
  ViewModels/   o que as telas mostram
  Views/        as janelas e as abas
  Controls/     as peças das telas
  Appearance/   temas, cores e textos em português e inglês
tests/          testes, e as imagens deste README
docs/           guia de uso, planejamento e licenças
```

As decisões do projeto e os motivos de cada uma estão no [planejamento](docs/planejamento.md).

## Licença

Distribuído sob a licença [MIT](LICENSE). As fontes Inter e Space Grotesk usam a SIL Open Font License, e a biblioteca NVorbis, a licença MIT ([textos](docs/licencas.md)).

Projeto independente, sem vínculo com o RetroAchievements. Os jogos e as pessoas das imagens são inventados.
