# Componentes e créditos do X3PLAYERBOX 0.6.5

A licença MIT do projeto cobre o código próprio. O texto original mantém o crédito a **Play para Xbox contributors**, nome usado no início do projeto. Os componentes abaixo conservam seus próprios avisos e condições.

## O que acompanha cada pacote

- **Código-fonte** inclui o código do aplicativo, testes, scripts, documentação, imagens e áudios. O script de compilação usa versões e hashes definidos em `build.ps1`.
- **Aplicativo para Windows x64** inclui as bibliotecas a seguir, os recursos incorporados, os avisos em `licencas` e o programa auxiliar em `VIIPER`.
- **Pendrive** acrescenta os instaladores oficiais do ViGEmBus e do HidHide à pasta `Instaladores`. A instalação depende da escolha do usuário.

## Bibliotecas do aplicativo

| Componente | Uso | Licença e aviso |
| --- | --- | --- |
| [SDL 3.4.22](https://github.com/libsdl-org/SDL) | Leitura dos controles | zlib · [SDL3.txt](SDL3.txt) |
| [Nefarius.ViGEm.Client 1.21.256](https://www.nuget.org/packages/Nefarius.ViGEm.Client/1.21.256) | Comunicação com o ViGEmBus | MIT · [ViGEm.NET.txt](ViGEm.NET.txt) e [ViGEmClient.txt](ViGEmClient.txt) |
| [QRCoder 1.7.0](https://www.nuget.org/packages/QRCoder/1.7.0) | Código de pareamento do celular | MIT · [QRCoder.txt](QRCoder.txt) |

O .NET Framework é um requisito do Windows. O projeto não inclui o instalador da Microsoft.

## Drivers

| Componente | Versão de referência | Distribuição |
| --- | --- | --- |
| [ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0) | 1.22.0 | Instalador na edição pendrive · [BSD de 3 cláusulas](ViGEmBus.txt) |
| [HidHide](https://github.com/nefarius/HidHide/releases/tag/v1.5.230.0) | 1.5.230 | Instalador na edição pendrive · [MIT](HidHide.txt) |
| [DsHidMini](https://github.com/nefarius/DsHidMini) | 3.28.0 | Download opcional para controles compatíveis |
| [BthPS3](https://github.com/nefarius/BthPS3) | 3.2.1 | Download opcional para Bluetooth |
| [usbip-win2](https://github.com/vadimgrn/usbip-win2) | 0.9.8.0 | Download opcional para a saída experimental |

A Central de Drivers consulta as fontes oficiais. As condições de cada instalador e dos componentes incluídos nele devem ser verificadas na versão escolhida. Ao alterar um instalador da edição pendrive, revise também os avisos que acompanham aquela distribuição.

## VIIPER e a saída experimental

O aplicativo inicia o [VIIPER 0.7.3](https://github.com/JuanJSAR93/VIIPER/releases/tag/0.7.3) como processo separado. O aviso do VIIPER identifica a GNU GPL versão 3 ou posterior. A pasta `VIIPER` do pacote Windows reúne estes arquivos.

| Arquivos | Conteúdo |
| --- | --- |
| `viiper.exe` e `BUILD-INFO.json` | Binário e identificação da compilação |
| `LICENSE.txt` e `licenses.txt` | GPLv3, créditos e licenças das dependências |
| `VIIPER-0.7.3-source.zip` | [Código-fonte da revisão b98b8d9](https://github.com/JuanJSAR93/VIIPER/tree/b98b8d91b2034eafbd321ce278ae785bb4182aff) |
| `VIIPER-SYSTRAY-LICENSE.txt` e `VIIPER-SYSTRAY-NOTICE.md` | Apache 2.0 e alterações no componente de bandeja |
| `VIIPER-WDL-NOTICE.txt` | Aviso da biblioteca de áudio WDL |

A revisão registrada em `BUILD-INFO.json` corresponde à do arquivo de fontes verificado para a 0.6.5. Em cada atualização, confira o hash do binário, os avisos e a correspondência do código-fonte. Mantenha esses arquivos juntos na distribuição.

## Imagens, assistente e voz

- **Controle Xbox 360**. Fotografia de Evan-Amos, projeto Vanamo Media, disponibilizada em domínio público. Consulte [Xbox360-foto.txt](Xbox360-foto.txt).
- **Runna**. O autor forneceu as folhas originais de poses. Uma folha adicional foi gerada com IA a partir dessas referências. A descrição fica em `assets/runna/ARTE.md` no código-fonte.
- **Falas da Runna**. São 41 arquivos WAV com a voz sintética Marin em português brasileiro. O manual registra [OpenAI.fm](https://www.openai.fm/) e [TTSOpen](https://ttsopen.ai/terms/) como serviços de geração. O roteiro fica em `assets/runna/roteiro.tsv`. A reprodução é local.
- **Letícia-F123**. O modelo alternativo do RHVoice usa CC BY-SA 4.0. O script legado de síntese é opcional. O modelo não é incluído no aplicativo. O [crédito da Letícia](RHVoice-Leticia.txt) se refere apenas a essa alternativa.
- **Ícone e capturas**. O ícone atual em `assets/x3playerbox.ico` usa o monograma desenhado em `src/BrandArt.cs`. O arquivo anterior, `assets/playparaxbox.ico`, foi fornecido pelo autor e não é usado na compilação atual. As capturas do README mostram uma sessão de demonstração. As marcas citadas pertencem aos seus respectivos titulares.
- **Capas de jogos**. O usuário pode escolher imagens locais ou consultar o [SteamGridDB](https://www.steamgriddb.com/). A biblioteca, as capas particulares e a chave de API ficam fora do repositório.

## Antes de distribuir publicamente

Documente a origem e a permissão para redistribuir o ícone, as imagens de referência da Runna e os áudios nos dois formatos, como arquivos avulsos e incorporados no aplicativo. O roteiro não identifica o serviço usado em cada gravação. Confira os termos aplicáveis e guarde as autorizações. Este inventário não concede licenças sobre esses recursos.
