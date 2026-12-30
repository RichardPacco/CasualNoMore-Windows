# O site dentro do app

Estudo de 29/12/2026, no branch `site-no-app`. Nada foi implementado.
Mocks: [CasualNoMore: o site no app](https://claude.ai/artifact/CTASDYmK9YqwZbDDZo4DPL) (só abre para quem é dono). Eles mostram a aba com o site à vista e são anteriores à autorização.

## A resposta curta

**Dá para usar o site por baixo dos panos, com login e telas nossas, gastando cerca de 65 MB só durante a ação e nada no resto do tempo.**

- **Autorização:** em 29/12/2026 o dono do projeto informou que o RAdmin liberou a integração direta e o uso por baixo dos panos. Falta colar aqui o texto da resposta.
- **Recomendado:** um navegador escondido que **abre só quando há algo a fazer e fecha logo depois**. Ele não desenha o site: faz só o pedido.
- **À vista só quando precisa:** no login, na verificação do Cloudflare e nas partes do site que não tiverem tela nossa.
- A primeira versão deste estudo recomendava o site sempre à vista e falava em 700 MB. A autorização mudou a recomendação, e o número estava errado (veja Memória).

## Memória

Medida em 29/12/2026 num protótipo, sem conta, neste computador (Windows 10, 16 GB). É a memória em uso só pelo navegador, somando todos os processos dele.

| Situação | Memória em uso |
|---|---|
| Navegador fechado | **0 MB** |
| **Escondido, numa página leve do site, parado** | **63 MB** |
| **Escondido, logo depois de buscar a página de um jogo** | **60 a 65 MB** |
| Escondido e pausado | 65 MB: pausar não ajuda |
| À vista, página de um jogo | 193 MB |
| À vista, página inicial | 233 MB |
| À vista, depois de esconder e pausar por 30 segundos | 82 MB |

- **Do navegador fechado até a resposta do site: 0,8 segundo.** Por isso não vale a pena deixá-lo aberto.
- **Fechar devolve tudo** em cerca de 0,2 segundo.
- **Por que é leve:** o navegador abre uma página só de texto do site e, dela, pede os dados. As imagens, o visual e os programas das páginas nunca carregam.
- **O erro anterior:** os 700 MB foram medidos na tela de verificação do Cloudflare, e contavam memória reservada, não em uso. Quando a verificação aparecer, o gasto sobe por alguns segundos. Esse pico em uso não foi medido.

### Regras para o app
1. Fechado por padrão. Abre quando a pessoa pede algo, atende o que estiver na fila e fecha depois de 1 minuto parado.
2. Um navegador só, nunca dois.
3. Nada aberto enquanto a pessoa joga, a não ser que ela mesma peça algo.
4. Partes do site à vista fecham ao sair delas, sem pausar.
5. **Meta: até 100 MB durante a ação e 0 MB depois.** Um teste mede isso com uma página local.

### Dá para chegar a zero?
Sim, sem navegador nenhum, com pedidos diretos do app. Hoje o Cloudflare barra isso, e não vamos tentar contornar. Só funciona se a equipe do site liberar o app do lado dela ou der uma chave de escrita. Vale perguntar.

## O que o site diz em público

A autorização vale mais que estas regras para este app. Elas ficam aqui porque mostram o que a resposta do RAdmin precisa cobrir.

O [llms.txt](https://github.com/RetroAchievements/RAWeb/blob/master/public/llms.txt), no código oficial do site, fala com quem cria ferramentas:

| Texto | O que significa aqui |
|---|---|
| "Third-party apps, websites, bots, and tools must use the public Web API" | Ler páginas e enviar ações por fora da API é o que eles não querem |
| A Connect API é "exclusively for emulators and licensed client integrations" | A API dos emuladores está fora. Ela também não tem as funções sociais |
| "All API requests must be made per-user with that user's own credentials" | Já é assim: cada pessoa usa a própria chave |
| "ask before building anything that might conflict with the terms" | O caminho é perguntar antes |

- Os termos de uso e o código de conduta não falam de navegador embutido, nem para permitir nem para proibir. O que vale aqui é a autorização.
- A proteção do Cloudflare está ativa e barra programas. Um navegador de verdade passa por ela sozinho.

## O que a API oficial cobre

**Ela só lê. Não existe nenhuma ação de escrita**, nem na versão 1 nem na 2.

- A versão 1, que o app usa, está congelada: não ganha nada novo, e o site promete não quebrá-la.
- A versão 2 está em testes. Ela prevê **OAuth**, em que a pessoa autoriza o app numa página do site, sem copiar chave. As três permissões que existem são só de leitura. No código, isso vem desligado, e não sabemos se já está ligado no site.
- Se um dia houver escrita na API, ela é o melhor caminho para comentar ou mudar a lista Quero jogar com telas nossas.

## As opções

| | Cobre tudo? | Regras | Risco para a conta | Manutenção |
|---|---|---|---|---|
| 1. Aba com o site à vista | Sim | Autorizado, segundo o RAdmin | Baixo | Baixa |
| **2. Navegador escondido, telas nossas** | Quase | Autorizado, segundo o RAdmin | Baixo, com a autorização por escrito | Alta |
| 3. Pedidos diretos, sem navegador | Quase | Autorizado, segundo o RAdmin | Baixo, com a autorização por escrito | Alta. O Cloudflare barra hoje |
| **4. API oficial** | Só leitura | Permitido | Nenhum conhecido | Baixa |
| **5. Abrir no navegador comum** | Sim, fora do app | Permitido | Nenhum | Nenhuma |

**A proposta junta a 4, a 2 e a 1:** a API continua alimentando as nossas telas, o navegador escondido faz as ações, e o site aparece à vista no login e no que não tiver tela nossa.

**O custo que sobra é a manutenção.** As ações usam endereços internos do site (`internal-api`), que podem mudar sem aviso. Por isso, cada ação fica isolada, falha com uma mensagem clara e oferece abrir a página do site.

## O que a pessoa poderia fazer

| Função | Ler nas nossas telas (API) | Fazer pelo site |
|---|---|---|
| Jogos, conquistas e progresso | Já temos | Zerar o próprio progresso |
| Quero jogar | Já temos | Pôr e tirar jogos |
| Comentários de jogo e conquista | Já temos os de conquista | Escrever e apagar |
| Seguir pessoas | A API tem | Seguir, deixar de seguir, bloquear |
| Problemas em conquistas (tickets) | A API tem | Abrir, responder e fechar |
| Placares (leaderboards) | A API tem | Comentar |
| Pedidos de conquistas para um jogo | A API tem | Pedir e retirar |
| Mensagens | Não | Ler, escrever e apagar |
| Fórum | Não | Ler, postar e editar |
| Avisos e assinaturas | Não | Ver e escolher |
| Perfil, foto, senha e preferências | Não | Tudo |
| Ordem dos prêmios | Só ler | Mudar |
| Sugestões de jogos e busca geral | Não | Usar |

O site exige e-mail verificado para algumas ações, como comentar e postar no fórum, e limita contas novas.

## Requisitos

### O que tem de fazer
1. **Entrar no site** uma vez, na página de login do próprio site, à vista. O app continua conectado depois de fechar.
2. Ações nas telas que já existem. Primeiro: comentar, relatar problema e pôr ou tirar de Quero jogar. Depois: mensagens, seguir pessoas e fórum.
3. Mostrar que está enviando, se deu certo ou o motivo da falha. O texto digitado nunca se perde.
4. Se a sessão vencer ou o Cloudflare pedir a verificação, mostrar a janela do site e depois retomar.
5. O que não tiver tela nossa abre no site à vista, dentro da janela principal.
6. Uma opção para desligar tudo. Desligado, os botões abrem o navegador comum.
7. **Sair do site** separado de **Sair da conta**. **Limpar o app** apaga também a sessão do site.
8. Português e inglês nos nossos textos.

### O que tem de respeitar
1. **O app nunca lê nem guarda a senha.** A sessão fica na pasta do navegador, só no computador da pessoa.
2. **Nada é enviado sem um clique da pessoa.** Um clique, um envio, sem repetir sozinho.
3. As regras de memória acima.
4. Conferir se a conta do site é a mesma acompanhada no app antes de enviar.
5. **Jogando** continua sem tirar o foco do emulador.
6. Nada de sessão ou texto digitado em registros de erro.
7. O `.exe` continua um arquivo só, sem instalar nada.

## Viabilidade técnica

### O que foi medido
Num protótipo fora do projeto, neste computador (Windows 10), sem conta e com pasta temporária.

| Pergunta | Resultado |
|---|---|
| O site abre no navegador embutido? | Sim. O Cloudflare pediu a verificação, e ela passou sozinha depois de alguns segundos |
| Serve numa janela estreita? | Sim. Com 480 pixels de largura, o site usa o formato de celular, sem sobrar para o lado |
| Quanto o `.exe` da release cresce? | 0,5 MB: de 63,8 para 64,4 MB |
| Funciona num `.exe` único? | Sim, com uma página local |
| Tempo para ficar pronto | Meio segundo |
| Abrir tira o foco de quem está jogando? | Não. Clicar não foi testado |
| Buscar uma página do site por trás funciona? | Sim, com o navegador escondido, e os dados do jogo vêm junto |
| Memória | Veja a seção Memória |
| **Limpar o app** consegue apagar a sessão? | Sim, com o app aberto |
| Um painel nosso aparece por cima do site? | **Não.** O navegador cobre tudo o que é desenhado no mesmo lugar |
| Dá para testar sem internet? | Sim, com páginas locais e respostas inventadas |

### O que muda no desenho por causa disso
- **Nada por cima do site.** Hoje isso não atrapalha: os painéis que cobrem a tela pertencem às outras abas. Existe outro controle que aceita painéis por cima, mas ele tem defeitos abertos na Microsoft, justamente ao ser ampliado, e puxa mais 23 MB de bibliotecas.
- **O navegador fecha, e não só pausa.** Pausar o escondido não economizou nada, e abrir de novo é rápido.
- **O tamanho do site** usa o zoom do próprio navegador.

### O que falta saber
- [ ] O login e as ações com uma conta de verdade. Não usei a sua.
- [ ] Clicar no site com o emulador aberto, nos dois monitores. Os relatos na internet se contradizem.
- [ ] A memória com a conta conectada, com um emulador rodando e durante a verificação do Cloudflare.
- [ ] De quanto em quanto tempo o Cloudflare pede a verificação de novo.
- [ ] Se o Windows de quem baixar tem o componente. O Windows 11 sempre tem. O 10 quase sempre.
- [ ] Se o OAuth está ligado no site: em **Settings > Applications**, veja se aparece a opção de criar um aplicativo.

## Riscos

| Risco | O que fazer |
|---|---|
| A autorização não cobrir algo | Guardar o texto da resposta aqui e perguntar de novo antes de cada tipo novo de ação |
| O site mudar um endereço interno | Cada ação isolada, erro claro e a página do site à mão |
| Outro programa no computador roubar a sessão do site | A sessão fica na pasta do usuário, como em qualquer navegador. O app não a copia, e **Limpar o app** a apaga |
| O Cloudflare passar a barrar navegadores embutidos | **Abrir no navegador** sempre à mão. Não tentar burlar |
| Memória e desempenho do jogo | Fechado por padrão, com a meta de 100 MB testada |
| Confundir a conta do site com o usuário acompanhado | O app pode estar mostrando outra pessoa. O perfil e a aba dizem quem é quem |
| Uma dependência nova, da Microsoft | É a oficial, com atualização de segurança pelo próprio Windows |

**Um risco que já existe hoje:** o .NET 9, que o app usa, [deixou de receber correções em 10/11/2026](https://dotnet.microsoft.com/en-us/platform/support/policy/dotnet-core). Com um navegador dentro do app, passar para o .NET 10 deixa de ser só uma ideia. É melhor fazer isso antes.

## Plano

| Etapa | O que entrega |
|---|---|
| **0. Autorização** | Feita. Falta guardar aqui o texto da resposta |
| **1. .NET 10** | O app numa versão com suporte, antes de pôr um navegador dentro dele |
| **2. Prova com a conta** | Programa de teste: login, pôr e tirar um jogo de Quero jogar, e a memória com o emulador aberto |
| **3. Base** | Navegador escondido, fila, login, sair, limpar, erros e o teste de memória |
| **4. Primeiras ações** | Comentar, relatar problema e Quero jogar, nas telas que já existem |
| **5. O resto** | Mensagens, seguir, fórum, e o site à vista para o que sobrar |

**Parar na etapa 2 se:** passar de 100 MB por trás com a conta conectada, o login não ficar salvo ou o Cloudflare pedir a verificação toda hora.

## Decisões que são suas
1. **Começar pelo .NET 10 e pela prova com a conta?** Na prova, é você quem entra na sua conta.
2. **Perguntar ao RAdmin** se dá para liberar o app sem navegador. É o que levaria a memória a zero.

## Fontes
- Código do site, versão de 27/12/2026: [RAWeb](https://github.com/RetroAchievements/RAWeb), em especial `public/llms.txt`, `app/Enums/OAuthScope.php`, `config/feature.php` e `public/API/CODE_FREEZE.md`.
- [Documentação da API](https://api-docs.retroachievements.org/) e [discussão sobre a versão 2](https://github.com/RetroAchievements/RAWeb/discussions/2081).
- Microsoft: [distribuição](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/distribution), [segurança](https://learn.microsoft.com/en-us/microsoft-edge/webview2/concepts/security) e [defeito do controle que aceita painéis por cima](https://github.com/MicrosoftEdge/WebView2Feedback/issues/5400).
- A página de termos no ar recusou a leitura automática. O texto foi lido no código do site.
