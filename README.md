![X3PLAYERBOX · Controles de PlayStation no PC. Cruz vira A, círculo vira B, quadrado vira X e triângulo vira Y.](docs/x3playerbox.svg)

**Versão 0.6.5** · Windows 10 e 11 de 64 bits · Português do Brasil · [Código sob licença MIT](LICENSE)

O **X3PLAYERBOX** permite usar controles de PS3 e PS2 em jogos de PC que aceitam um Xbox 360. Conecte o controle, escolha a saída e ative a emulação. O programa guarda o mapeamento de cada controle para você trocar de jogo sem repetir a configuração.

**[Baixar para Windows x64](https://github.com/nexosvrr-boop/X3PLAYERBOX/releases/download/v0.6.5/X3PLAYERBOX-0.6.5-win-x64.zip)** · [Pacote para pendrive](https://github.com/nexosvrr-boop/X3PLAYERBOX/releases/download/v0.6.5/X3PLAYERBOX-0.6.5-pendrive-win-x64.zip) · [Notas da versão, código-fonte e SHA-256](https://github.com/nexosvrr-boop/X3PLAYERBOX/releases/tag/v0.6.5)

Para a maioria dos PCs, escolha o primeiro download. O pacote para pendrive inclui também os instaladores do ViGEmBus e do HidHide. Extraia o ZIP inteiro antes de abrir **X3PLAYERBOX.exe**. Se você recebeu uma cópia de teste da 0.6.5, confira as [orientações de segurança](SECURITY.md).

[Primeiros passos](#primeiros-passos) · [Botões](#botões) · [Modo Console](#modo-console) · [Manual completo](GUIA.md) · [Novidades](CHANGELOG.md) · [Licenças](licenses/COMPONENTES.md)

## X3PLAYERBOX em 1 minuto

https://github.com/user-attachments/assets/bdb0711f-922f-4d4c-a881-2d5712e3d987

*Ative o som para ouvir a trilha original. O vídeo mostra o mapeamento dos botões, o controle pelo celular e o Modo Console com controles simulados e jogos de demonstração.*

## Controles

[![Aba Controles do X3PLAYERBOX com os dispositivos de origem e opções de emulação.](docs/controles.png)](docs/controles.png)

*Na aba Controles, cada jogador pode testar, mapear e calibrar seu dispositivo. Captura de uma sessão de teste com dois controles simulados.*

## Novidades da versão 0.6.5

- **Jogos → Buscar em pastas** encontra executáveis em várias pastas e subpastas. Confira os ícones e caminhos e marque os jogos para adicionar. A [busca automática](GUIA.md#encontrar-jogos-em-várias-pastas) complementa a seleção manual.
- A nova [marca X3](docs/icone.png) aparece no ícone, no cabeçalho e na abertura.
- **Opções → Personalizar interface** permite combinar os cinco temas com cores e fundos próprios. Confira a [tela de abertura](docs/abertura.png) e escolha se deseja ver a abertura e as animações.
- **Primeiros passos** mostra os componentes encontrados e leva você ao teste de controle.
- **Opções → Diagnóstico dos controles** compara a entrada com a resposta do Windows durante dez segundos. Você escolhe se deseja salvar o relatório local.
- **Opções → Central de configurações** reúne os ajustes do jogador, os temas, a biblioteca e as demais ferramentas.

[![Painel de aparência com prévia do fundo Ondas](docs/aparencia.png)](docs/aparencia.png)

[![Central de configurações da versão 0.6.5](docs/central.png)](docs/central.png)

## Primeiros passos

### O que instalar

| Quando | Componente |
| --- | --- |
| Para abrir o aplicativo | .NET Framework 4.8 ou 4.8.1 (Runtime) |
| Para criar uma saída Xbox 360 ou DualShock 4 | ViGEmBus 1.22.0 |
| Se o jogo mostrar o controle físico e o virtual ao mesmo tempo | HidHide, opcional |
| Para alguns DualShock 3 e conexões Bluetooth | DsHidMini e BthPS3, conforme o dispositivo e a conexão |

Um controle já reconhecido como Xbox pelo Windows pode funcionar diretamente. Veja os [modos de conexão e os drivers opcionais](GUIA.md) antes de instalar componentes extras.

### Como começar a jogar

1. Extraia o ZIP do aplicativo inteiro em uma pasta com permissão de gravação. Abra **X3PLAYERBOX.exe** nessa pasta. O ZIP do código-fonte é destinado a quem vai compilar o projeto.
2. Com o jogo fechado, a emulação desativada e o celular desconectado do aplicativo, abra **Drivers → Verificar drivers**. Instale o ViGEmBus se estiver ausente. Reinicie o Windows se solicitado.
3. Conecte o PS3 com um cabo USB de dados. Para um PS2, use um adaptador USB compatível e ligue o modo **Analog** se houver esse botão.
4. Em **Controles**, selecione **Xbox 360** e clique em **Ativar emulação**. Selecione seu controle e abra **Testar controle → Ao vivo**.
5. Pressione **Cruz (✕)**. Com o mapeamento padrão, o **A** deve acender com um **OK** verde. Solte o botão e veja se o indicador apaga. Abra o jogo e mantenha o X3PLAYERBOX aberto.

**Vai atualizar da 0.6.4?** Exporte o perfil em **Backup** e guarde a pasta anterior. Importe e restaure o perfil na nova pasta antes de conferir os controles.

**Vai jogar com amigos?** Repita o teste em cada controle. O XInput tem até quatro vagas no PC, incluindo as que já estiverem ocupadas por controles Xbox.

## Botões

| No PlayStation | No Xbox 360 |
| --- | --- |
| Cruz (✕) | A |
| Círculo (○) | B |
| Quadrado (□) | X |
| Triângulo (△) | Y |
| L1 e R1 | LB e RB |
| L2 e R2 | LT e RT |
| Select e Start | Back e Start |

Se um adaptador genérico aparecer como **Pendente**, selecione **Configurar botões** para criar o mapeamento. Se um jogo reconhecer o mesmo controle duas vezes, consulte a seção sobre **HidHide** no [manual](GUIA.md).

## Modo Console

Escolha um dos sete visuais em **Jogos → Personalizar jogos** e pressione **F11**. A biblioteca em tela cheia acompanha sua escolha. Use o direcional para navegar, **A** para jogar e **B** para voltar. No teclado, use as setas, **Enter** e **Esc**.

[![Modo Console com visual Catálogo, barra lateral de filtros e grade de jogos de demonstração.](docs/catalogo.png)](docs/catalogo.png)

*Visual Catálogo com jogos de demonstração. O carrossel original continua disponível em Y → Visual do console.*

## Outros recursos

- **Celular como controle** — conecte pelo QR Code na rede local e autorize a conexão no PC.
- **Steam Remote Play e Parsec** — use a saída de Xbox 360 para jogar à distância.
- **Backup** — exporte a biblioteca, as capas, os mapeamentos, as calibrações e as preferências.
- **Runna** — consulte a assistente em português brasileiro. As 41 falas usam voz sintética gerada por IA e têm legendas.

As saídas **Xbox One e Xbox Series X|S** estão em avaliação. Para o primeiro teste, escolha **Xbox 360**.

## Como colaborar

Para informar um problema, descreva o modelo de controle, a conexão, a versão do Windows e os passos para reproduzir. Confira o conteúdo antes de compartilhar qualquer relatório. Consulte [como contribuir](CONTRIBUTING.md) e [segurança e privacidade](SECURITY.md).

## Para quem desenvolve

Na pasta do código-fonte, execute `.\build.ps1 -Teste` no PowerShell para compilar e rodar as verificações. O [manual completo](GUIA.md) explica os testes com drivers e a criação dos pacotes.

## Licenças e créditos

O [código do X3PLAYERBOX](LICENSE) usa a licença MIT. Bibliotecas, drivers, o programa auxiliar VIIPER e os recursos de imagem e voz têm avisos próprios. O [inventário de componentes](licenses/COMPONENTES.md) identifica as versões usadas e os arquivos que acompanham cada pacote.

Projeto independente, sem vínculo oficial com os fabricantes dos controles ou com as plataformas mencionadas.
