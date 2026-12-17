# X3PLAYERBOX

**Versão 0.6.5 em revisão.** Este manual descreve a instalação e o uso de uma compilação validada. A compilação inicial gerou um alerta do Microsoft Defender. Mantenha a proteção ativa e aguarde a validação antes de distribuir os binários.

Use controles de PS3 e controles de PS2 ligados a adaptadores USB em jogos de PC. Os modos **Xbox 360**, **Parsec · Xbox 360** e **Steam Remote · Xbox 360** criam um Xbox 360 virtual para cada controle local selecionado. **DualShock 4 · até 10** atende jogos que aceitam mais controles nesse formato. Seu Xbox físico e os dispositivos que Windows já reconhece como Xbox passam direto.

O mapeamento fica associado ao controle. A mesma saída Xbox é usada pelos jogos compatíveis com XInput. O padrão é **Cruz → A**, **Círculo → B**, **Quadrado → X**, **Triângulo → Y**, **L1/R1 → LB/RB** e **L2/R2 → LT/RT**. Direcional, analógicos, cliques dos analógicos, Select e Start também são convertidos quando o controle os envia.

## Novidades e primeiras escolhas · 0.6.5

A janela tradicional continua sendo a inicial. Para levar suas configurações da 0.6.4, crie e exporte um perfil em **Backup**, feche a versão antiga, extraia todo o ZIP novo em outra pasta e importe e restaure o perfil. Guarde a pasta antiga. Um backup da 0.6.5 pode conter campos incompatíveis com versões anteriores.

### Primeiros passos e configurações

Em uma pasta nova, o guia mostra a versão do .NET Framework, o estado do driver da saída escolhida e o número de controles listados. Conecte seus controles e escolha a área que quer abrir. **Pular** fecha o guia. Nenhum componente é instalado pelo guia. Você pode voltar por **Opções → Primeiros passos**. Se a emulação ou o Modo Console já iniciam automaticamente, a abertura habitual é mantida.

**Opções → Central de configurações** reúne os atalhos para a biblioteca, interface, controles, painel de partida, celular, voz, drivers, backup e atualizações. Use Tab e Shift+Tab para navegar pelos botões, Enter ou Espaço para escolher e Esc para fechar.

### Diagnóstico dos controles

1. Antes de abrir o jogo, conecte os controles. Para comparar com o Windows, escolha Xbox 360 e ative a emulação.
2. Abra **Opções → Diagnóstico dos controles → Iniciar medição**. Durante dez segundos, pressione e solte Cruz e mova o analógico de cada controle, um de cada vez.
3. O relatório indica atividade na entrada mapeada e na respectiva vaga XInput. A presença de atividade não garante que os botões correspondam. Abra **Testar controle → Ao vivo** para conferir o botão exato. Controles XInput diretos têm apenas a leitura do Windows. O modo DualShock 4 não usa XInput para sua saída.
4. Se um eixo ficou no limite, repita com os analógicos soltos. Um eixo mantido de propósito no extremo também pode gerar o aviso. Se a vaga mudar, repita depois da reconexão.
5. Confira o conteúdo antes de escolher **Exportar TXT**. O texto fica no local escolhido por você. A medição não envia comandos, não guarda sequências de botões nem inclui caminhos, identificadores USB, nomes dos jogadores, chaves, QR ou endereços de rede. Depois de alterar drivers, faça nova verificação na aba Drivers. **Atualizar** no diagnóstico exibe o resumo atual e descarta o resultado anterior.

### Encontrar jogos em várias pastas

1. Entre em **Jogos → Buscar em pastas**. Clique em **+ Adicionar pasta** para cada local, inclusive em discos diferentes. Selecione uma linha e use **Remover pasta** para tirá-la da busca. Os jogos e atalhos existentes permanecem onde estão.
2. Se quiser reutilizar a lista, marque **Lembrar pastas nesta instalação**. O programa salva só os caminhos em `pastas-jogos.txt` ao fechar a janela. Desmarque para esquecer os caminhos. A lista fica fora dos backups e dos pacotes de distribuição. Se copiar a sua pasta de uso inteira, esse arquivo poderá ir junto.
3. Clique em **Buscar agora**. A busca percorre as pastas escolhidas e suas subpastas sem executar os arquivos. É possível cancelar. O programa ignora links e junções, continua quando uma pasta está indisponível e filtra nomes comuns de instaladores, desinstaladores e auxiliares.
4. Confira o ícone e o caminho de cada sugestão. Selecione uma linha para conferir o executável e, quando houver **Versões**, escolher outra opção. Por exemplo, um jogo e sua variante x64 podem aparecer juntos. O mesmo nome em duas instalações diferentes pode aparecer em duas linhas.
5. Marque os jogos desejados, ou use **Marcar todos** e desmarque o que não quiser. Clique em **Adicionar** para criar os atalhos. Fechar sem confirmar mantém a biblioteca como estava.

A busca usa nomes e pastas como pistas. Confira os resultados antes de adicionar. Se faltar um jogo, use **Adicionar jogo** para escolher o arquivo manualmente. Se mudou um jogo de pasta e deseja preservar a capa e o nome, use **Localizar executável** no atalho existente. A opção de artes automáticas só se aplica aos jogos adicionados e segue suas preferências do SteamGridDB.

### Modo Console

Use **Opções → Modo Console** ou **F11**. A biblioteca usa os jogos cadastrados na aba Jogos. Antes de entrar, verifique se a emulação necessária está ativa. Ativar a tela cheia não liga a emulação.

Por padrão, o Modo Console usa o visual aplicado em **Jogos → Personalizar jogos**, com a mesma ordem, tamanho de capa, títulos e enquadramento. A quantidade de colunas se adapta à tela. No **Catálogo**, a barra lateral também permite navegar entre jogos **Com capa** e **Sem capa**.

Para usar o carrossel original, pressione **Y** em tela cheia, selecione **Visual do console**, confirme com **A** ou **Enter** e volte com **B** ou **Esc**. Repita para voltar ao visual da aba Jogos. A escolha fica salva e também pode ser alterada em **Personalizar jogos**.

| Comando | No controle | No teclado |
| --- | --- | --- |
| Escolher jogo | Direcional ou analógico esquerdo | Setas, Home e End |
| Trocar de coleção | LB/RB | Page Up / Page Down |
| Abrir ou confirmar | A | Enter |
| Favoritar | X | X |
| Preferências | Y | Y |
| Voltar ou sair | B | Esc |

Em **Opções → Preferências de jogo**, escolha se quer iniciar em tela cheia, usar apenas teclado e mouse para navegar, reduzir animações, ativar o painel ou escolher sons. Com a navegação por controle desligada, o controle continua disponível nos jogos. **Shift** pressionado durante a abertura ignora o início em tela cheia naquela vez. Para desativá-lo definitivamente, desmarque a opção e salve.

### Painel de partida

Depois de habilitá-lo, abra um jogo pelo X3PLAYERBOX. Use **Ctrl + Alt + F10** ou segure **Back + Start** por um segundo. O painel mostra as entradas, a carga informada pelo driver e o tempo da partida. Permite ajustar o volume do Windows, abrir a Runna ou voltar para a biblioteca. O jogo continua aberto. A combinação pode ser recebida pelo jogo. Se houver conflito, desative o painel ou use a navegação exclusiva por teclado e mouse. O painel é uma janela comum do Windows. Jogos em tela cheia exclusiva podem cobri-la e a mudança de foco pode pausar a partida.

### Jogadores e ajustes

Em **Controles**, selecione uma linha e abra **Jogador**. Salve um apelido e uma cor. Identificar envia um pulso breve quando houver suporte. A identidade acompanha a identificação disponível do dispositivo. Em Xbox direto e celular, acompanha a vaga, que pode mudar de ocupante. Controles indistinguíveis ou sem identificador estável podem exigir novo ajuste após reconexão.

Nas origens físicas convertidas pelo programa, marque **Ativar ajustes individuais** para configurar os dois analógicos e gatilhos, a vibração e a inversão de cada eixo. A zona **Auto** usa a calibração existente. A prévia mostra a resposta antes de salvar. Desmarcar a opção preserva os valores para outra partida. **Restaurar padrão** e **Salvar** redefinem só as preferências daquela linha. As entradas já entregues ao jogo pelo Windows dependem dos ajustes do próprio driver.

### Histórico por perfil

Em **Opções → Estatísticas e perfis**, marque **Registrar partidas** se desejar. Para criar ou renomear um perfil, digite o nome no campo ao lado do seletor e clique na ação desejada. Os perfis de jogo separam as partidas registradas. O perfil de backup guarda uma cópia do conjunto inteiro. Consulte os períodos semanal e mensal com **Anterior** e **Próximo**. A medição é do executável aberto pelo programa enquanto o X3PLAYERBOX permanece aberto. Um inicializador que saia cedo pode encurtar o registro e antecipar o retorno à biblioteca. Para esses casos, selecione o executável principal em **Localizar executável**.

### Artes opcionais

Configure uma chave pessoal da API em **Opções → Capas e SteamGridDB**. Em **Jogos → Artes**, ajuste o nome de busca, escolha o título e a categoria, selecione a imagem e clique em **Aplicar**. O nome pesquisado é enviado ao SteamGridDB. Só a consulta e as imagens selecionadas usam a rede. A capa vertical aparece na biblioteca, o ícone identifica o jogo, e o fundo, a arte horizontal e o logotipo compõem o Modo Console. O fundo tem prioridade sobre a arte horizontal. Use **Restaurar esta arte** para remover a personalização daquela categoria. A pesquisa ao adicionar jogos é opcional. A aplicação automática exige um único resultado de nome idêntico e preserva a capa existente. Imagens locais continuam disponíveis em **Editar jogo**.

**experiencia.xml** e as artes são incluídos no backup. A chave de API e a configuração do canal de atualização ficam protegidas na conta local do Windows, fora dos ZIPs e backups. Exclua a chave pela mesma tela para desvincular o serviço.

### Celular

Em Ajustes, escolha entre vibração de toque e vibração do jogo, oculte ou mostre a latência e escolha quanto girar o aparelho para esterçar totalmente na Corrida. As opções ficam no navegador conforme o endereço da sessão. Vibração e inclinação exigem suporte e permissão do aparelho.

### Atualizações e retorno

O canal vem vazio. Só configure o endereço HTTPS direto do manifesto e a chave pública se puder confirmar a procedência de ambos. Em **Opções → Atualizar e voltar de versão**, salve o canal e selecione se quer verificar ao abrir. Um ponto em Opções avisa que há uma versão mais nova. A consulta manual confere a assinatura e mostra as novidades. Feche os jogos, termine os ajustes e desligue emulação e celular antes de autorizar o download. A edição normal é instalada em outra pasta ao lado da atual. O X3 verifica o SHA-256 e a versão do executável, cria um backup e migra as preferências. Feche o aplicativo atual e use o executável da nova pasta. **Versão anterior** abre a pasta antiga para você voltar. Cada versão mantém seus próprios dados.

#### Publicar uma versão como mantenedor

O código-fonte inclui **Publicar.ps1**. No Windows, execute **.\Publicar.ps1 -CriarChave** uma vez na conta do autor. Guarde a chave pública exibida para fornecer aos usuários por um meio confiável. A chave privada fica protegida na conta do Windows em **%LOCALAPPDATA%\X3PLAYERBOX\autor.key**. Não a distribua. Perder a conta ou a chave exige cadastrar outro canal de confiança.

Depois de compilar, assine apenas o ZIP normal com **.\Publicar.ps1 -Zip .\dist\X3PLAYERBOX-0.6.5-win-x64.zip -Url https://exemplo.org/app.zip -Novidades "Descrição da versão" -Saida .\manifesto.txt**. Substitua o endereço de exemplo e o nome do arquivo. Use endereços HTTPS diretos ou os arquivos de um lançamento público em github.com/nexosvrr-boop/X3PLAYERBOX. Para esse projeto, o canal pode ser https://github.com/nexosvrr-boop/X3PLAYERBOX/releases/latest/download/manifesto.txt e o ZIP precisa apontar para o arquivo da tag correspondente. O aplicativo aceita até dois redirecionamentos específicos desse fluxo. Não insira tokens em URLs. O canal começa vazio e a distribuição privada autenticada não é suportada. A versão 0.6.4 exige links diretos. Para migrar dela sem um canal direto, extraia o ZIP e restaure um perfil. O script apenas gera o manifesto local. Canal, assinatura e consentimento são independentes da Central de Drivers.

## Instalação em outro PC · versão 0.6.5

1. No Windows 10 ou 11 x64 com .NET Framework 4.8 ou 4.8.1, extraia todo o ZIP em uma pasta gravável. Use a edição **pendrive** para levar também os instaladores assinados de ViGEmBus 1.22.0 e HidHide 1.5.230. Mantenha **Instaladores** ao lado de **X3PLAYERBOX.exe**. Cada computador precisa dos seus próprios drivers.
2. Feche os jogos. Em **Controles**, desative a emulação, mesmo se não houver saídas prontas. Se a conexão de **Celular** estiver ativa, desligue-a nessa aba. Abra **Drivers** e clique em **Verificar drivers**.
3. Clique em **Instalar** na linha desejada ou em **Instalar necessários**. A Central usa o pacote local com o nome e a versão esperados ou consulta o cache e o download oficial. Para escolher um pacote baixado, selecione o componente e clique em **Usar arquivo…**. Cada instalação exige confirmação. O Windows pode precisar de internet para verificar os certificados. Consulte **Histórico** se houver falha.
4. Reinicie se solicitado, verifique os drivers novamente e ative a emulação para os controles que deseja converter. O DsHidMini continua opcional.

### Onde estão meus controles?

- **Xbox direto** indica uma vaga XInput já fornecida pelo Windows. Ela pode vir de um controle físico, de um driver de PS3 ou de outro programa. Selecione a linha e clique em **Testar controle** para identificar cada jogador. **Ajustes** abre o teste e dá acesso às propriedades do Windows.
- Para alterar os botões, use o aplicativo do driver ou o modo que expõe a origem física, se disponível. Em um PS3 compatível com DsHidMini, consulte **Como conectar** abaixo. Ao aparecer a origem, clique em **Mapear**.
- As saídas virtuais do X3PLAYERBOX aparecem na linha da origem. O celular usa a aba **Celular** para ajustes. Um Xbox direto e um adaptador convertido podem ocupar duas vagas com uma única saída criada pelo aplicativo.

## Celular como controle

Use a tela de um celular como um controle Xbox 360. A imagem e o som do jogo continuam no computador ou na TV. Com o ViGEmBus instalado, o modo local funciona sem conta, sem instalar aplicativo no celular e sem depender de uma página externa. Cada telefone usa uma das quatro vagas XInput do Windows, compartilhadas com os controles físicos e virtuais. A quantidade de jogadores também depende do jogo.

### Primeiro pareamento

1. Extraia o ZIP inteiro em uma pasta gravável. Mantenha **QRCoder.dll** junto do programa. Confira **ViGEmBus** na aba **Drivers**. O celular dispensa HidHide, DsHidMini, BthPS3 e USB/IP.
2. Use uma rede doméstica de confiança. O celular deve estar na mesma sub-rede IPv4 privada do computador. O PC pode usar cabo. Escolha o adaptador em **Celular** e clique em **Ativar Wi-Fi**. O botão controla o servidor do X3PLAYERBOX. Não altera o adaptador de rede do Windows, o roteador nem o modo dos controles físicos.
3. Escaneie o QR com a câmera do celular em até 90 segundos. A página abre no navegador, usando HTTPS. Trate o QR como um convite pessoal. Não o publique nem o envie a terceiros.
4. Confira o endereço e a identidade do PC conforme a seção de certificado. Digite um nome, toque em **Pedir conexão** e confira se os seis números do celular e do PC são iguais. Selecione **Autorizar** somente para a pessoa certa. Você tem 45 segundos para decidir. O QR expira no primeiro pedido válido, mesmo se for recusado. Use **Novo QR Code** para cada jogador.
5. Gire a tela para a horizontal, aguarde o número do jogador e confira em **Controles → Testar no Windows**. Nos jogos, use o controle atribuído à vaga correspondente. Os celulares são gerenciados na aba **Celular**. A emulação dos controles físicos tem sua própria chave.
6. Use **Desconectar** na linha do jogador ou **Desconectar todos** para revogar as sessões e o convite. Use **Desligar Wi-Fi** para encerrar também o servidor. Ele começa desligado sempre que o X3PLAYERBOX é aberto.

### Certificado e privacidade

O modo padrão gera um certificado temporário exclusivo para o IP local a cada ativação. Ele não instala autoridades de certificação. O celular pode exibir um aviso de confiança. Compare o SHA-256 completo do certificado apresentado pelo navegador com **Ver certificado** no X3PLAYERBOX antes de confiar. Se houver divergência ou o navegador não permitir a verificação, cancele. Os seis números confirmam o pedido de pareamento e não substituem a verificação do certificado.

Para redes com DNS local e certificado de servidor já confiável no celular, desligue o serviço e abra **Configurações**. Selecione um certificado HTTPS pessoal do usuário atual do Windows com chave privada. O nome DNS precisa resolver para o IP escolhido também no celular. O programa não envia a chave privada ao telefone. Em caso de aviso nesse modo, interrompa a conexão. Navegadores que recusarem o certificado local ou o WebSocket seguro precisarão de uma configuração de confiança compatível. Não desative as proteções do navegador.

O servidor usa HTTPS e WSS na porta TCP 42836 do adaptador selecionado. Se o Windows pedir autorização, limite o acesso à rede privada confiável. Nunca exponha a porta à internet. Redes de convidados, isolamento entre clientes, VPN ou permissões de rede local do navegador podem impedir o pareamento. O aplicativo não abre portas no roteador nem modifica o firewall.

O QR é gerado no PC. O convite vai no fragmento do endereço e é removido da barra do navegador após a leitura. As credenciais da sessão ficam em memória. O serviço só fornece os arquivos incorporados da página do controle e recebe mensagens do gamepad. O celular não tem comandos para abrir jogos, acessar arquivos ou controlar mouse e teclado. As opções visuais e o nome ficam no armazenamento local do navegador, por endereço, fora do backup do PC. Para apagar esses dados, limpe os dados do site no celular.

### Jogar e personalizar

- Use **Ajustes** no topo do controle para alternar entre Xbox, PlayStation, Corrida, Futebol e Luta. O layout muda o desenho e a posição, preservando a saída Xbox 360. Atalhos como marcha, corrida e freio de mão dependem das configurações de cada jogo.
- Os analógicos respondem à direção e à distância. L3 e R3 têm botões separados. O direcional aceita diagonais. Toque para pressionar LT ou RT até o fim e arraste o dedo para baixo para reduzir a intensidade. O limite de toques simultâneos depende do aparelho.
- Em **Editar botões**, arraste um comando e mude tamanho, cor e opacidade. Dois toques no fundo deslocam a barra de edição. **Pronto** conclui e **Restaurar layout** recupera as posições originais do layout selecionado.
- Em **Corrida**, ative **Usar inclinação como volante**, autorize o sensor se solicitado e toque em **Calibrar centro** com o celular na posição de dirigir. O analógico esquerdo manual tem prioridade. Vibração, tela cheia e sensor dependem do hardware, do navegador e das permissões. Vibração e inclinação são opcionais.
- A latência indica o tempo de ida e volta da comunicação. Até 15 ms é excelente, até 30 ms é boa, até 60 ms é regular, até 100 ms é alta e acima disso é ruim. Esse valor não mede o atraso total do jogo. Evite sinal fraco ou redes congestionadas.
- O app envia comandos neutros ao perder o foco. Sem receber dados por 350 ms, o PC solta os botões e centraliza os eixos. A vaga fica reservada por 15 segundos. Mantenha a mesma página aberta para reconectar. Depois do prazo ou ao recarregar a página, gere outro QR.
- Para Parsec ou Steam Remote Play, conecte os controles ao computador cliente antes da transmissão. O serviço remoto e o jogo precisam encaminhar e aceitar os jogadores. Nunca compartilhe o servidor de celular pela internet.

## Central de Drivers

Na primeira abertura, a aba **Drivers** mostra as versões registradas no Windows. Em **Controles**, escolha a saída e se deseja evitar duplicados. Volte a **Drivers** para ver os componentes necessários, marcados com um ponto. Se os controles já funcionam, mantenha a instalação atual.

- **Verificar drivers** consulta o registro do Windows, os serviços e, quando necessário, os arquivos de instalação. Clique em um componente para ver sua função e possíveis conflitos. O diagnóstico não substitui o teste dos botões em **Testar controle**.
- **Instalar necessários** oferece somente os componentes ausentes para as opções escolhidas. O ViGEmBus atende Xbox 360, Steam Remote, Parsec e DualShock 4. O HidHide entra na lista ao marcar **Evitar controles duplicados**. Entrada direta dispensa esses componentes.
- **Uso PS3 por Bluetooth** sugere o BthPS3 para modelos compatíveis. O **DsHidMini** permanece opcional, mesmo com um PS3 conectado. Ele só pode ser instalado individualmente e fica fora de **Instalar necessários**.
- **Verificar atualizações** consulta os projetos oficiais de HidHide, DsHidMini e BthPS3 no GitHub. A consulta considera lançamentos estáveis da mesma versão principal. ViGEmBus fica na versão final 1.22.0 e USB/IP na versão exigida pelo VIIPER. Se a consulta falhar, a Central informa que está usando a referência local.
- **Verificar ao iniciar** e **Avisar sobre atualizações** vêm ligados. A consulta periódica ocorre uma vez por dia quando possível. **Baixar atualizações automaticamente** vem desligado. Quando ligado, guarda os instaladores em **%LOCALAPPDATA%\X3PLAYERBOX\Instaladores**. Você pode limpar essa pasta com o programa fechado.
- Encerre os jogos e desative a emulação antes de alterar os drivers. O app adia as ações automáticas durante a emulação, jogos iniciados pela biblioteca ou partidas em tela cheia detectadas pelo Windows. Alguns jogos externos e inicializadores podem escapar da detecção.
- Cada instalação exige sua confirmação e usa a elevação do Windows. O app confere assinatura, fabricante, produto e versão do pacote. As versões de referência também têm SHA-256 fixado. A Central confere a instalação novamente após o instalador sair. Se for solicitado, reinicie o Windows e verifique de novo.
- **Reparar** só fica disponível para pacotes registrados com suporte a reparo pelo Windows Installer. **Histórico** mostra as operações recentes. O histórico, o cache de downloads e as opções da Central são locais e ficam fora do backup. O nome do modo de saída é incluído no perfil como antes.
- Use **Perguntar à Runna** para ouvir uma orientação sobre as dependências ou a saída selecionada.

## Xbox One e Xbox Series X|S em avaliação

1. Extraia o pacote inteiro, incluindo a subpasta **VIIPER**. Desative a emulação em **Controles**. Clique em **One / Series** ao lado de **Xbox 360** e escolha o modelo. A escolha é gravada na preferência de saída.
2. Abra **Drivers**. O [VIIPER 0.7.3](https://github.com/JuanJSAR93/VIIPER/tree/0.7.3/device/xboxgip) requer [USB/IP 0.9.8.0 x64](https://github.com/vadimgrn/usbip-win2/releases/tag/v.0.9.8.0). Use o componente cliente e a pasta padrão. O driver cria um controlador USB virtual no sistema. Se outro programa precisa de uma versão diferente, preserve-a e escolha Xbox 360.
3. Na aba **Controles**, ative a emulação. Aguarde a confirmação de uma vaga no Windows e verifique os botões em **Testar controle**. Se a saída não ficar pronta, desative a emulação, confira a Central e volte a **Xbox 360**.
4. O programa usa os mesmos mapeamentos e calibrações para as entradas compatíveis. O VIIPER é executado em processo separado e usa conexões locais em 127.0.0.1. O limite de quatro vagas do XInput permanece. O Windows e cada jogo decidem quais recursos e nomes de modelo reconhecem. A compatibilidade em jogos específicos precisa ser testada.

O pacote inclui o executável independente, as licenças e o código-fonte correspondente do VIIPER em **VIIPER**. Para compilar a partir do pacote de fontes, o script obtém esses arquivos do projeto de origem e verifica os hashes. Os drivers são instalados separadamente.

## Personalizar a interface

Abra **Opções → Personalizar interface**. O painel mostra uma prévia e atualiza a janela principal enquanto você escolhe. A saída, os jogadores, o mapeamento e a calibração ficam como estão. O visual da biblioteca continua independente.

1. Escolha **Padrão**, **Steam**, **Clássico**, **Futurista** ou **Xbox**. Ao trocar de tema, as cores voltam às da nova paleta. O fundo e as opções de abertura continuam selecionados.
2. Escolha uma **cor de destaque** ou use **+** para abrir o seletor de cores. Clique no código ao lado de **Cor de fundo** para ajustar a base. O painel mostra as cores aplicadas e pode ajustar a luminosidade para facilitar a leitura.
3. Em **Fundo**, mantenha **Tema**, experimente **Aurora** ou **Ondas**, escolha **Liso** ou importe uma **Foto**. Arraste **Intensidade** para controlar quanto do fundo aparece. A opção **Liso** usa apenas a cor de base.
4. Clique em **Ver abertura** para experimentar a apresentação. Você pode desmarcar **Mostrar tela de abertura** e **Animar transições** separadamente. A tela acompanha a inicialização e pode ser dispensada com um clique. O programa respeita as preferências de animação de menus e alto contraste do Windows.
5. Use **Aplicar** para salvar ou **Cancelar** ou **Esc** para descartar as mudanças. Para desfazer todas as personalizações, clique em **Restaurar padrão** e depois em **Aplicar**.

**Fotos pessoais e backups.** Use um PNG ou JPEG de até 24 MB, 32 megapixels e 8192 pixels por lado. A imagem é centralizada e as bordas podem ser cortadas para preencher a janela. Ao aplicar, uma cópia em JPEG de até 1920 × 1080 fica em `interface.txt` na pasta do programa. O original pode mudar de pasta. O arquivo também guarda o tema e as opções de abertura. As preferências de versões anteriores continuam válidas.

Os novos backups incluem a cópia da foto se ela estiver em uso. Para compartilhar um perfil sem a foto, escolha outro fundo, clique em **Aplicar** e crie um novo backup. Os backups antigos mantêm o conteúdo original.

O nome do estilo só identifica o visual. Para jogar pelo Steam Remote, escolha a saída em **Controles**. A Runna também responde a “Como mudo o visual do programa?”.

## Manual, assistente e biblioteca

- **Manual**, no canto superior direito, abre os tópicos de configuração e os links oficiais de drivers e de jogo remoto. **Drivers e ajuda** abre a Central, onde o botão **Ajuda** explica as opções.
- **Runna** responde em português brasileiro, com legendas e a voz de IA Marin. As gravações vêm no executável e funcionam offline. Arraste o avatar ou a barra de título para movê-la. Clique na seta para abrir as perguntas e a busca. Use **Ouvir de novo**, **Parar voz** ou **Ler no manual**.
- Em **Runna → seta → Voz e interações**, escolha quando ela aparece. **Saudação ao abrir o programa** escolhe uma das seis falas conforme o horário. **Interações automáticas durante o uso** habilita 14 comentários curtos sobre controles, emulação, biblioteca, visual, Wi-Fi e backup. Desmarque ambas para abrir a assistente só por conta própria. Desmarque **Ativar voz** para manter só as legendas.
- Selecione uma das 20 falas na lista de prévias e clique em **Reproduzir** ou **Ver legenda**. As três opções começam ligadas e ficam em `runna-preferencias.txt`, na pasta do programa. O backup inclui esse arquivo quando ele existe. Uma cópia antiga sem o arquivo preserva a escolha atual.
- Na aba **Jogos**, use **Buscar em pastas** para encontrar vários jogos ou **Adicionar jogo** para selecionar executáveis manualmente. Use a lista lateral ou a grade de capas para escolher o jogo. Você pode buscar por nome, escolher a ordem e ajustar o tamanho das capas. Clique em **Jogar** ou dê um duplo clique no atalho para abrir o jogo.
- Em **Jogos → Personalizar jogos**, escolha **Padrão** (lista e capas verticais), **Panorama** (fundo do jogo e faixa horizontal), **Portátil** (capas largas), **Mosaico** (destaque e blocos), **Estante** (prateleiras de madeira), **Galeria** (capas quadradas grandes) ou **Catálogo** (filtros laterais e grade compacta). Você pode ocultar títulos e mostrar as imagens inteiras. Os ícones sem capa mantêm a identificação nos novos visuais. **Aplicar** guarda a escolha e **Cancelar** desfaz a prévia. O tema geral é independente.
- Use o coração para marcar favoritos. Filtre por **Todos os jogos**, **Favoritos**, **Com capa** ou **Sem capa**. Nos seis novos visuais, clique na biblioteca e use as setas, Home e End para navegar, Espaço para marcar ou desmarcar um favorito e Enter para jogar. No Panorama, também é possível usar a roda do mouse.
- O backup inclui os favoritos em **jogos.xml** e as opções em **biblioteca-preferencias.txt**. Uma biblioteca de versão anterior continua com o visual Padrão e conserva a ordem e o tamanho das capas.
- Em **Editar jogo**, você pode dar um nome ao atalho e escolher uma capa PNG, JPG, JPEG ou BMP. O X3PLAYERBOX guarda uma cópia reduzida na pasta **capas**, preservando a proporção de novas imagens. Para recuperar partes de uma capa já recortada em uma versão anterior, selecione o arquivo original novamente. **Usar ícone do jogo** restaura o ícone do executável. **Remover atalho** tira o item da biblioteca e preserva os arquivos do jogo.
- Em **Testar controle → Ao vivo**, a imagem do Xbox 360 acende cada comando ativo com um **OK** verde. O indicador apaga ao soltar o botão ou centralizar o analógico. Nos modos Xbox 360 com saída disponível, o OK confirma o que o Windows recebeu. Com a emulação desligada, a tela indica que o OK confirma o mapeamento. Use **Teste guiado** para verificar a entrada física, o mapa e a saída um comando por vez.
- Se um jogo mudar de pasta, selecione o atalho em **Jogos → Localizar executável** e escolha o novo .exe. O nome e a capa são mantidos.

## Atualização e backup

Abra **Backup → Criar perfil**, dê um nome e selecione **Exportar ZIP** para guardar uma cópia fora da pasta do programa. O pacote reúne a biblioteca, as capas, os mapeamentos, as calibrações salvas e as preferências, incluindo o visual. Os jogos, os arquivos de progresso e os drivers ficam de fora.

Cada perfil guarda os dados daquele momento. Crie outro para incluir mudanças posteriores. Renomear ou excluir um perfil mantém os dados em uso. No **Manual** ou com a **Runna**, consulte os tópicos sobre backup, perfis e restauração.

Extraia a atualização em uma pasta própria. Na versão nova, selecione **Backup → Importar ZIP…**, escolha o perfil importado e clique em **Restaurar**. O X3PLAYERBOX reabre com os dados do perfil, substituindo a configuração atual. Os atalhos guardam os caminhos dos jogos, que podem ser corrigidos em **Localizar executável**.

A 0.6.5 restaura os perfis das versões 0.5.9, 0.6.0, 0.6.1, 0.6.2, 0.6.3 e 0.6.4. Perfis sem tema usam o visual Padrão. Se você ainda estiver na 0.5.8 ou em uma versão anterior, antes de abrir a 0.6.5 copie para a nova pasta **jogos.xml**, **perfis-controles.xml**, **saida-preferida.txt**, **biblioteca-preferencias.txt** e a pasta **capas**, quando existirem. Depois, crie seu primeiro perfil de backup.

## Começar a jogar

1. Extraia o ZIP para uma pasta sua no Windows 10 ou 11 de 64 bits (x64). Abra **X3PLAYERBOX.exe** dentro dela. O .NET Framework 4.8 ou 4.8.1 precisa estar disponível.
2. Instale uma vez o **ViGEmBus 1.22.0**, pelo instalador assinado da Nefarius. O aplicativo portátil usa esse driver para criar o Xbox 360 virtual. A versão 1.22.0 é a última do projeto. [Download oficial do ViGEmBus](https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0)
3. Conecte primeiro seu Xbox, caso queira que ele ocupe a primeira vaga livre. Depois conecte os controles de PlayStation e confira a lista. Para um dispositivo **Pendente**, selecione-o e clique em **Configurar botões**. Você também pode ajustar um mapeamento automático. Para PS2, ligue o modo **Analog** antes de configurar, se o controle tiver esse botão.
4. Escolha **Xbox 360** para jogar no PC e clique em **Ativar emulação**. Ao selecionar o controle de origem, a linha **Saída Xbox no Windows** mostra os botões, gatilhos e analógicos que o XInput recebe. Abra o jogo com a saída já ativa.
5. Marque **Ativar ao abrir** se quiser que a conversão comece na próxima vez que abrir o programa. Mantenha a janela aberta enquanto joga. **Desativar emulação** ou fechar a janela remove as saídas virtuais. Desmarque **Converter este controle** para desligar somente a saída selecionada.

## Como conectar

- **DualShock 3 / SIXAXIS original por USB**. Use um cabo Mini-USB de dados e teste o controle. Se ele já funciona, mantenha o driver atual. Se o Windows não o reconhecer mesmo após testar outra porta e outro cabo, considere o **DsHidMini v3** opcional. Se optar por ele, selecione **CGP / Common Gamepad** no ControlApp para usar o mapeamento do X3PLAYERBOX e reconecte o controle. Réplicas de PS3 não têm suporte oficial do DsHidMini. [Instalação e modos do DsHidMini v3](https://docs.nefarius.at/projects/DsHidMini/v3/)
- **DualShock 3 por Bluetooth**. Consulte o **BthPS3** para adaptadores compatíveis e conecte o DualShock 3 por USB para o pareamento inicial. Se usar o DsHidMini, mantenha **CGP / Common Gamepad** para usar a conversão deste programa. [Instalação do BthPS3](https://docs.nefarius.at/projects/BthPS3/How-to-Install/)
- **DualShock 2**. Use um adaptador **PS2 para USB** que apareça como controle no Windows. O layout de quatro eixos do ShanWan Twin USB **2563:0555** tem perfil automático. Para um adaptador com layout desconhecido, use **Configurar botões** uma vez e salve o perfil. Se o adaptador expuser uma porta vazia como controle, desmarque a conversão dessa porta.
- **Réplicas**. A compatibilidade depende do dispositivo e do adaptador. Se o Windows detecta apenas um dispositivo USB e nenhum controle, confira primeiro o cabo, o driver e o reconhecimento em **Testar no Windows**.

## Partidas locais e problemas comuns

- Clique em **Mapear** na linha de um controle. Selecione um comando na imagem do Xbox 360, acione o botão ou eixo físico e clique em **Salvar perfil**. As alterações valem para aquele controle quando o Windows fornece uma identificação física. Os comandos que você deixa em **Automático** seguem o layout padrão. **Restaurar automático** aplica o padrão ao controle selecionado.

- O XInput fornece até **quatro vagas no total**. Um Xbox físico mais três PlayStation convertidos cabe nesse limite. Cada jogo determina se oferece multiplayer local e quantos jogadores aceita. [Microsoft Learn sobre XInput](https://learn.microsoft.com/en-us/windows/win32/xinput/getting-started-with-xinput)
- Se o jogo mostrar dois controles para cada PlayStation, marque **Evitar controles duplicados** com o HidHide instalado. A opção fica salva e oculta cada origem física assim que a saída virtual estiver pronta. **Entrada direta**, **Desativar emulação** ou fechar o programa retiram as regras criadas pelo X3PLAYERBOX. No FIFA 18, abra o jogo depois que a janela mostrar os controles físicos ocultos.
- A saída Xbox 360 filtra o botão PS para evitar que o controle convertido abra a Barra de Controles do Windows.
- Na conexão do controle Xbox virtual, cada eixo começa a responder depois que o analógico passa pelo centro. Isso evita enviar uma direção presa na inicialização.
- Selecione um controle e clique em **Calibrar**, com os analógicos em repouso. Em pouco mais de um segundo, o programa mede o centro e a zona morta dos eixos mapeados. A tela indica o eixo que permanece no limite e conserva a calibração anterior dele.
- Se um controle Xbox convertido for desconectado, sua vaga fica neutra por até 3,5 segundos para ele retornar. Depois desse intervalo, o programa usa a preferência anterior na ordem de conexão, preservando os jogadores que continuam conectados. O Windows decide a vaga final.
- Com a janela minimizada, a lista e a prévia dos botões aguardam a restauração. A leitura do controle, a saída virtual e a detecção USB continuam no mesmo ritmo.
- Se o controle responder no Windows, mas o jogo aberto não enxergar a saída, feche o jogo, ative a emulação e abra-o novamente. Alguns jogos identificam controles somente na inicialização.
- O perfil personalizado fica em **perfis-controles.xml**, na pasta do executável. Perfis anteriores por modelo continuam disponíveis. Se o adaptador não fornecer uma identificação física, o perfil usa o layout do dispositivo. Vibração depende do controle, do adaptador e do suporte do driver.

## Jogar pelo Parsec como Xbox

1. No PC onde o jogo roda, abra **Parsec → Settings → Host → Virtual Gamepad Type**, selecione **Xbox 360** e reinicie o Parsec. Essa configuração determina como o Windows reconhece os controles dos convidados. [Configuração de controles do Parsec](https://support.parsec.app/hc/en-us/articles/32381705301908-Setup-Gamepad)
2. No X3PLAYERBOX, use **Parsec · Xbox 360** para converter PS2 e PS3 conectados ao seu PC. Se algum amigo precisar converter o próprio controle para que o cliente do Parsec o leia, ele pode selecionar o mesmo modo no computador dele.
3. Depois de entrar na sessão, cada amigo pode pressionar um botão para ativar seu controle. Confira as vagas no jogo ou em **Testar no Windows**. Os modos Xbox usam as quatro vagas XInput do Windows, incluindo os controles físicos e remotos.

Para partidas com mais de quatro jogadores, o modo **DualShock 4 · até 10** cria saídas PlayStation. Nesse caso, use também **DualShock 4** no Parsec do anfitrião e confirme se o jogo aceita o formato e a quantidade de jogadores.

## Jogar pela Steam como Xbox

1. No PC onde o PS2 ou PS3 está conectado, escolha **Steam Remote · Xbox 360** e ative a emulação. Em **Steam → Configurações → Controle**, confira o Xbox 360 virtual. A Steam encaminha a entrada do convidado ao jogo no anfitrião. [Steam Remote Play](https://help.steampowered.com/pt-br/faqs/view/0689-74B8-92AC-10F2)
2. Se um único controle físico responder por dois jogadores ou aparecer como PlayStation e Xbox na Steam, marque **Evitar controles duplicados**. O HidHide precisa estar instalado. Abra a Steam depois que a janela mostrar os controles físicos ocultos. [Guia oficial do HidHide](https://docs.nefarius.at/projects/HidHide/Simple-Setup-Guide/)
3. Se o controle já estiver em modo Xbox pelo próprio driver ou adaptador, use **Entrada direta**. Para mostrar **Xbox One** na Steam do PC onde o controle está ligado, use **XInput** no DsHidMini v3 com um DualShock 3 ou adaptador compatível. O X3PLAYERBOX mantém essa entrada e indica quando o Windows detecta Xbox One. O ViGEmBus usado na conversão do programa oferece Xbox 360 e DualShock 4. [Modo Xbox One do DsHidMini](https://docs.nefarius.at/projects/DsHidMini/v3/XInput-Mode-Explained/) · [Saídas do ViGEmBus](https://github.com/nefarius/ViGEmBus#emulated-devices)
4. Reabra o jogo depois da troca de modo e refaça o convite se a sessão já estava aberta. O tipo mostrado dentro da partida também depende de como o Steam Input e o jogo leem as entradas. [Emulação de controles do Steam Input](https://partner.steamgames.com/doc/features/steam_controller/steam_input_gamepad_emulation_bestpractices)

O número de vagas XInput na janela é o que o Windows informa ao X3PLAYERBOX. Entradas que o Steam Input entrega diretamente ao jogo podem aparecer apenas na Steam ou no menu do jogo. [Como funciona a emulação do Steam Input](https://partner.steamgames.com/doc/features/steam_controller/steam_input_gamepad_emulation_bestpractices)

### Alternar entre o controle físico e uma saída virtual

- Em **DualShock 4 · até 10** ou nos modos Xbox, selecione o controle e marque **Converter este controle**. Com a emulação ativa, confira que a janela mostra uma saída virtual. Se o controle físico também aparecer na Steam, feche a Steam pelo menu **Steam → Sair**, clique em **Ocultar físico na Steam** e abra a Steam novamente.
- Em **Entrada direta**, um controle marcado para ocultação na Steam aparece como **Oculto na Steam** na lista. Para usar o físico, feche a Steam, clique em **Mostrar na Steam** e abra a Steam novamente. O botão remove só o identificador do controle selecionado da lista da Steam.
- Esses botões salvam um backup do arquivo `config.vdf` na pasta `config` da Steam. O filtro da Steam vale para controles com o mesmo identificador USB. [Discussão sobre a lista de controles da Steam](https://steamcommunity.com/discussions/forum/0/601910081412480705/)

## Código-fonte e compilação

O projeto usa C# e Windows Forms. A entrada usa SDL3 e a saída usa ViGEm.NET. O código próprio está sob a licença MIT. O inventário de bibliotecas, drivers, imagens e voz fica em **licenses/COMPONENTES.md** no código-fonte e em **licencas/COMPONENTES.md** no pacote do aplicativo. A pasta **VIIPER** contém o programa auxiliar, seu código-fonte compactado e os avisos específicos. Os drivers têm instalação separada.

Em um PowerShell com .NET Framework 4.8 ou superior, rode **.\build.ps1 -Teste**. O script verifica os hashes das dependências, compila o executável x64 e gera **dist/X3PLAYERBOX-0.6.5-win-x64.zip** e **dist/X3PLAYERBOX-0.6.5-codigo-fonte.zip**. Acrescente **-Pendrive** para criar **dist/X3PLAYERBOX-0.6.5-pendrive-win-x64.zip** com os instaladores oficiais inalterados. Os avisos estão em **licencas/ViGEmBus.txt** e **licencas/HidHide.txt**. Para compilar com as dependências já em **build/deps**, acrescente **-Offline**.

As 41 falas da Runna em **assets/runna** usam a voz sintética Marin em português brasileiro, gerada no [OpenAI.fm](https://www.openai.fm/) e no [TTSOpen](https://ttsopen.ai/openai-tts/). Os clipes foram separados, revisados e nivelados em WAV PCM mono de 24 kHz e 16 bits. O arquivo `roteiro.tsv` associa identificador, pose, pergunta, legenda, texto de síntese e, para as interações, nome da prévia. A compilação incorpora os áudios prontos. Reproduzir as falas dispensa conta, chave de API e instalações de voz.

O utilitário legado **assets/runna/gerar-voz.py** permite sintetizar uma versão alternativa com [Letícia-F123](https://github.com/RHVoice/leticia-f123-pt-br). Use outra pasta de saída para preservar as gravações da Marin. A pasta de ferramentas usa `packages` com `rhvoice-wrapper` 0.8.0 e `rhvoice-wrapper-bin` 0.5.0, `voice` com os dados da Letícia e `language` com os [dados do português brasileiro](https://github.com/RHVoice/Brazilian-Portuguese). A etapa de síntese alternativa usa Python e NumPy. Consulte **licenses/RHVoice-Leticia.txt**.

Use **.\build.ps1 -TesteXInput** com ViGEmBus 1.22.0 instalado e uma vaga XInput livre para testar as saídas no Windows. Os testes usam entradas SDL simuladas de PS3 e de adaptador PS2, leem a saída pelas APIs XInput atual e legada e conferem as vagas independentes quando há espaço para dois controles.

Use **.\build.ps1 -TesteDualShock4** com o mesmo driver para testar dez saídas DualShock 4 simultâneas, com entradas simuladas e leitura dos relatórios dos dispositivos no Windows.

Use **.\build.ps1 -TesteXboxModerno** com USB/IP 0.9.8.0 instalado, uma vaga livre e os jogos fechados para testar os dois modelos experimentais. O teste confere as respostas no Windows com uma entrada simulada de DualShock 4.
