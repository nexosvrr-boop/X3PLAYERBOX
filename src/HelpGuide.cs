using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace PlayParaXbox
{
    internal sealed class HelpTopic
    {
        public readonly string Id;
        public readonly string Title;
        public readonly string Body;
        public readonly string[] Keywords;
        public readonly string[] Links;

        public HelpTopic(string id, string title, string body, string keywords, params string[] links)
        {
            Id = id;
            Title = title;
            Body = body;
            Keywords = keywords.Split('|');
            Links = links;
        }

        public override string ToString() { return Title; }
    }

    internal static class HelpGuide
    {
        public static readonly HelpTopic[] Topics =
        {
            new HelpTopic("inicio", "Primeira execução",
                "Em Opções, abra Primeiros passos para rever o guia ou Central de configurações para acessar as preferências. Pular fecha o guia sem instalar nada.\r\n\r\n"
                + "1. Extraia o ZIP inteiro em uma pasta sua no Windows 10 ou 11 de 64 bits e abra X3PLAYERBOX.exe.\r\n\r\n"
                + "2. Na aba Drivers, confira os componentes para Xbox 360. Use Instalar necessários se faltar o ViGEmBus. Conecte o PS3 via USB, ou o PS2 com adaptador USB.\r\n\r\n"
                + "3. Na aba Controles, selecione Xbox 360 e clique em Ativar emulação. Cada controle convertido deve mostrar sua saída na lista. Selecione um controle e clique em Testar controle para seguir o diagnóstico guiado.\r\n\r\n"
                + "4. Ative a saída antes de abrir o jogo e deixe o programa aberto durante a partida. Marque Ativar ao abrir se quiser iniciar a emulação automaticamente na próxima execução.",
                "começar|primeira execução|como usar|primeiros passos|como iniciar|abrir o programa"),
            new HelpTopic("drivers", "Requisitos e downloads",
                "Windows 10 ou 11 de 64 bits com .NET Framework 4.8 ou 4.8.1. As bibliotecas SDL e ViGEm.NET já vêm na pasta do app.\r\n\r\n"
                + "ViGEmBus é necessário para as saídas virtuais Xbox 360 e DualShock 4. HidHide é opcional, para ocultar a origem física quando o jogo a enxerga junto com a saída virtual.\r\n\r\n"
                + "O DsHidMini é opcional. Se o PS3 já funciona, mantenha o driver atual. Para Bluetooth, consulte o BthPS3. O PS2 precisa de um adaptador USB reconhecido como controle pelo Windows.\r\n\r\n"
                + "Parsec e Steam são opcionais e só entram na configuração de jogo remoto. Os links abaixo abrem as páginas oficiais.",
                "baixar|instalar|download|requisito|requisitos|driver|drivers|vigembus|dotnet|net framework",
                "ViGEmBus", "https://github.com/nefarius/ViGEmBus/releases/tag/v1.22.0",
                "HidHide", "https://github.com/nefarius/HidHide/releases/latest",
                "DsHidMini", "https://docs.nefarius.at/projects/DsHidMini/v3/",
                "BthPS3", "https://docs.nefarius.at/projects/BthPS3/How-to-Install/"),
            new HelpTopic("central", "Central de Drivers",
                "Na aba Controles, escolha a saída e se deseja evitar duplicados. Em Drivers, o ponto marca os componentes necessários. Uso PS3 por Bluetooth sugere o BthPS3. O DsHidMini continua opcional.\r\n\r\n"
                + "Verificar drivers consulta o Windows. Verificar atualizações consulta os projetos oficiais. O aviso diário pode ser desligado. O download automático é opcional e vale apenas para atualizações. Os pacotes ficam em %LOCALAPPDATA%\\X3PLAYERBOX\\Instaladores.\r\n\r\n"
                + "Feche os jogos, desative a emulação em Controles e desligue o Wi-Fi na aba Celular. Instalar necessários pede confirmação para cada pacote ausente. A Central confere a assinatura e o fabricante antes de chamar o instalador. Autorize no Windows e reinicie se solicitado.\r\n\r\n"
                + "O pacote para pendrive inclui ViGEmBus e HidHide na pasta Instaladores. Extraia o ZIP inteiro e clique em Instalar na linha desejada. Para escolher um pacote já baixado, selecione a linha e clique em Usar arquivo… O nome esperado aparece no diagnóstico.\r\n\r\n"
                + "Selecione uma linha para ver o diagnóstico. Reparar usa o Windows Installer quando disponível. Histórico mostra as operações recentes. Confira o resultado em Testar controle antes de jogar.",
                "central|central de drivers|atualização|atualizações|atualizar|reparar|histórico|componentes|instalar necessários"),
            new HelpTopic("celular", "Celular por Wi-Fi",
                "Com o ViGEmBus instalado, abra Celular e escolha a rede doméstica. O computador pode usar cabo. Conecte o celular ao Wi-Fi da mesma rede e clique em Ativar Wi-Fi. Não use redes públicas nem abra portas no roteador.\r\n\r\n"
                + "Leia o QR em até 90 segundos. Em caso de aviso do navegador, compare a impressão SHA-256 inteira do certificado com Ver certificado no PC. Se o navegador não mostrar os dados ou se forem diferentes, cancele. Configurações permite usar um certificado HTTPS já confiável com DNS local.\r\n\r\n"
                + "Digite um nome no celular e peça conexão. Clique em Autorizar no PC somente se os seis números coincidirem. Cada pessoa usa um novo QR e uma vaga entre as quatro do XInput, compartilhadas com os controles físicos.\r\n\r\n"
                + "Gire o celular na horizontal. Em Ajustes, escolha o layout ou edite os botões. Arraste os gatilhos para baixo para reduzir a intensidade. Corrida oferece direção por inclinação em aparelhos compatíveis. Vibração e tela cheia dependem do navegador.\r\n\r\n"
                + "A aba Celular tem ativação própria. Ao perder o sinal, o programa solta os comandos e reserva a vaga por 15 segundos. Para sair, use Desconectar ou Desligar Wi-Fi. Isso não desliga o adaptador de rede do PC.",
                "celular|telefone|wi-fi|wifi|qr|qr code|parear celular|smartphone|android|iphone|inclinação|tela de toque"),
            new HelpTopic("faltabus", "ViGEmBus ausente",
                "Para Xbox 360, Parsec, Steam Remote ou DualShock 4, abra Drivers e escolha Instalar na linha ViGEmBus. A última versão oficial é a 1.22.0. Se já estiver instalado, consulte Diagnóstico antes de fazer alterações.",
                "vigembus ausente|falta vigembus|instalar vigembus",
                "Fim do suporte", "https://docs.nefarius.at/projects/ViGEm/End-of-Life/"),
            new HelpTopic("faltahide", "HidHide ausente",
                "Se o jogo recebe dois comandos de um só controle, instale o HidHide em Drivers. Reinicie se solicitado e selecione Evitar controles duplicados na aba Controles. Mantenha a saída Xbox virtual visível.",
                "hidhide ausente|instalar hidhide|falta hidhide"),
            new HelpTopic("moderno", "Xbox One e Series",
                "Saída experimental para controles reconhecidos e mapeados. Desative a emulação e escolha One / Series, depois Xbox One ou Xbox Series X|S. Consulte Drivers e instale USB/IP 0.9.8.0 no local padrão. Outra versão pode ser necessária para outros programas. Se houver conflito, mantenha o Xbox 360.\r\n\r\n"
                + "Volte a Controles, ative a emulação e aguarde o número do jogador. Confira em Testar controle se o Windows responde. O VIIPER usa uma conexão local com o USB/IP. Preserve a pasta VIIPER ao extrair o ZIP.\r\n\r\n"
                + "O mapeamento permanece igual. O limite do XInput continua em quatro vagas. O reconhecimento do modelo depende do Windows e do jogo. Para voltar, desative e selecione Xbox 360.",
                "xbox one|one|series|xbox series|usb/ip|usbip|viiper|gip",
                "VIIPER", "https://github.com/JuanJSAR93/VIIPER/releases/tag/0.7.3",
                "USB/IP", "https://github.com/vadimgrn/usbip-win2/releases/tag/v.0.9.8.0"),
            new HelpTopic("conexao", "Como conectar",
                "PS3 por USB. Use um cabo de dados e teste o controle. Se o Windows não reconhecer um DualShock 3 ou SIXAXIS original mesmo após testar outro cabo e outra porta, considere o DsHidMini opcional. Se optar por ele, selecione CGP (Common Gamepad) para usar o mapeamento do X3PLAYERBOX e reconecte o controle.\r\n\r\n"
                + "PS3 por Bluetooth. Consulte o BthPS3. O pareamento inicial é feito pelo cabo USB, com um adaptador Bluetooth compatível.\r\n\r\n"
                + "PS2. Conecte o controle a um adaptador PS2 para USB. Ligue o modo Analog se houver esse botão. Se aparecer Pendente, use Mapear na linha do controle.\r\n\r\n"
                + "Para réplicas ou controles que não aparecem, teste outro cabo ou porta e confira Testar no Windows.",
                "conectar|cabo|bluetooth|adaptador|controle não aparece|controle não detectado|ps2|ps3|sixaxis",
                "Configurar DsHidMini", "https://docs.nefarius.at/projects/DsHidMini/v3/",
                "Parear com BthPS3", "https://docs.nefarius.at/projects/BthPS3/How-to-Install/"),
            new HelpTopic("saidas", "Modos de saída",
                "Xbox 360 é a saída para jogos de PC compatíveis com XInput. As quatro vagas incluem controles Xbox físicos e outras entradas XInput. Parsec e Steam Remote usam a mesma saída Xbox 360 para a origem local.\r\n\r\n"
                + "Cada vaga externa aparece como Controle XInput do Windows. Confira o número do jogador e use Testar controle. Um celular ocupa uma vaga própria. As saídas criadas pelo programa ficam na linha do controle convertido.\r\n\r\n"
                + "DualShock 4 cria até dez saídas. O jogo precisa aceitar esse formato e a quantidade de jogadores.\r\n\r\n"
                + "Entrada direta deixa o Windows e o jogo lerem o dispositivo apresentado pelo seu driver. Use para um controle que o driver já expõe como Xbox, inclusive Xbox One quando o driver oferece esse modo.\r\n\r\n"
                + "Ativar ou desativar emulação afeta todas as saídas virtuais. Converter este controle afeta a origem selecionada. Ao trocar de modo, confirme a saída antes de abrir o jogo.",
                "modo|modos|saída|saídas|dualshock 4|xbox 360|entrada direta|ativar emulação|converter controle|vagas",
                "Modo Xbox One", "https://docs.nefarius.at/projects/DsHidMini/v3/XInput-Mode-Explained/"),
            new HelpTopic("mapa", "Mapear e calibrar",
                "Selecione um controle e clique em Mapear ou Configurar botões. Escolha um comando na imagem do Xbox 360, pressione o botão físico ou mova o eixo correspondente e salve o perfil. Deixe em Automático os comandos que já funcionam.\r\n\r\n"
                + "Em Jogador, escolha o apelido, a cor e Identificar controle. A vibração depende do dispositivo. Ative os ajustes individuais para mudar ganho, inversão, gatilhos e zona morta da entrada convertida. Auto usa a calibração. Para desfazer tudo nessa janela, use Restaurar padrão e Salvar.\r\n\r\n"
                + "Para ajustar os analógicos, solte os dois e clique em Calibrar. O app mede o centro e a zona morta. Se indicar um eixo no limite, veja o nome do eixo, deixe-o solto e tente novamente. O ajuste anterior desse eixo é preservado.\r\n\r\n"
                + "Xbox direto significa que o Windows já recebe comandos Xbox. Use Ajustes para testar e abrir as propriedades do Windows. O remapeamento depende da origem física. Para PS3 com DsHidMini, veja Como conectar.\r\n\r\n"
                + "A prévia abaixo da lista mostra botões, gatilhos e analógicos. Quando a janela indica Saída Xbox no Windows, a leitura veio da saída XInput.",
                "jogador|sensibilidade|vibração|inverter eixo|botão|botões|mapear|mapeamento|calibrar|calibro|calibração|analógico|analógicos|eixo|zona morta|gatilho"),
            new HelpTopic("diagnostico", "Duplicados e diagnóstico",
                "Em Opções → Diagnóstico dos controles, inicie a medição e mexa cada controle por vez. Solte os analógicos e pressione Cruz. Confira a entrada e a resposta do Windows. Sem movimento, o resultado fica inconclusivo. Exportar TXT grava só o relatório exibido, sem enviá-lo.\r\n\r\n"
                + "Se o controle aparece duas vezes no jogo, instale o HidHide e marque Evitar controles duplicados. Espere a janela indicar que a entrada física foi ocultada antes de abrir o jogo. Testar no Windows mostra o que um aplicativo separado consegue detectar.\r\n\r\n"
                + "Na Steam, feche pelo menu Steam, use Ocultar físico na Steam para a origem selecionada quando a saída virtual estiver ativa e reabra a Steam. Em Entrada direta, use Mostrar na Steam para reverter esse filtro.\r\n\r\n"
                + "Se o Windows lê o Xbox virtual e o jogo não, feche o jogo e reabra com a emulação já ativa. Ao reconectar o mesmo controle, a vaga Xbox fica reservada por até três segundos e meio.",
                "diagnóstico dos controles|exportar diagnóstico|duplicado|duplicados|dois controles|dois jogadores|hidhide|baixar hidhide|instalar hidhide|não funciona|problema|teste|diagnóstico|reconectar|reconexão",
                "Guia do HidHide", "https://docs.nefarius.at/projects/HidHide/Simple-Setup-Guide/"),
            new HelpTopic("parsec", "Jogar pelo Parsec",
                "No PC que roda o jogo, abra as configurações de anfitrião do Parsec, escolha Xbox 360 em Virtual Gamepad Type e reinicie o Parsec.\r\n\r\n"
                + "Use Parsec · Xbox 360 no X3PLAYERBOX para os PS2 e PS3 locais que precisam de conversão. O convidado só precisa converter no PC dele se o cliente do Parsec não reconhecer o controle. Peça que ele pressione um botão e confira a vaga em Testar no Windows ou no jogo.\r\n\r\n"
                + "Para uma partida acima de quatro, confirme se jogo e sessão aceitam DualShock 4 antes de trocar o formato.",
                "parsec|anfitrião|virtual gamepad|baixar o parsec|instalar o parsec|baixar parsec|instalar parsec",
                "Baixar Parsec", "https://parsec.app/downloads",
                "Configurar controles", "https://support.parsec.app/hc/en-us/articles/32381705301908-Setup-Gamepad"),
            new HelpTopic("steam", "Jogar pela Steam",
                "No PC onde o PS2 ou PS3 está conectado, selecione Steam Remote · Xbox 360 e ative a emulação. Confira a saída em Steam, Configurações, Controle. O jogo e a Steam decidem como apresentar o controle dentro da partida.\r\n\r\n"
                + "Se aparecerem PS3 e Xbox para a mesma origem, siga Duplicados e diagnóstico. Reabra o jogo e refaça o convite depois de trocar o modo de saída.\r\n\r\n"
                + "Se o driver já fornece uma saída Xbox, use Entrada direta.",
                "steam remote|steam|remote play|controle remoto|baixar a steam|instalar a steam",
                "Steam Remote Play", "https://store.steampowered.com/remoteplay"),
            new HelpTopic("jogos", "Biblioteca de jogos",
                "Em Jogos → Buscar em pastas, clique em + Adicionar pasta para cada local e depois em Buscar agora. A busca inclui as subpastas e ignora links, duplicatas e auxiliares conhecidos. Ela não executa os arquivos. Lembrar pastas nesta instalação guarda a lista na pasta do programa, fora dos backups.\r\n\r\n"
                + "Revise os ícones e os caminhos. Se aparecer Versões, escolha o executável que prefere. Marque os jogos desejados e clique em Adicionar. Para cancelar, feche a janela. Se faltar um jogo, use Adicionar jogo e escolha o .exe manualmente. Você pode selecionar vários arquivos.\r\n\r\n"
                + "F11 ou Opções → Modo Console abre a biblioteca em tela cheia. Navegue com o direcional, o analógico esquerdo ou as setas. Troque de coleção com LB/RB ou Page Up/Page Down. Use A ou Enter para jogar, X para favoritar, Y para opções e B ou Esc para voltar. Segure Shift ao iniciar para abrir na janela. Em Preferências de jogo você pode limitar a navegação a teclado e mouse.\r\n\r\n"
                + "Se ativar Painel de partida nas preferências, pressione Ctrl + Alt + F10 ou segure Back e Start durante um segundo. O jogo também pode receber essa combinação. A janela funciona melhor em jogos sem bordas.\r\n\r\n"
                + "Em Opções → Estatísticas e perfis, marque Registrar partidas. Os perfis separam o histórico por pessoa. A duração corresponde ao executável iniciado. Use o .exe do jogo se o iniciador fechar antes dele.\r\n\r\n"
                + "Para obter artes, configure sua chave em Opções → Capas e SteamGridDB e escolha Artes na aba Jogos. Você pode automatizar a pesquisa de prévias e a aplicação de uma capa para um título idêntico. O nome da busca é enviado ao serviço.\r\n\r\n"
                + "Em Personalizar jogos, escolha Padrão, Panorama, Portátil, Mosaico, Estante, Galeria ou Catálogo. Escolha se quer mostrar títulos e exibir a capa inteira. Aplicar salva a escolha para Jogos e Modo Console. Cancelar desfaz a prévia. Para usar o carrossel original só em tela cheia, marque essa opção ou pressione Y no console e altere Visual do console com A ou Enter. Repita para voltar ao visual da biblioteca.\r\n\r\n"
                + "Use o coração para marcar ou desmarcar um favorito. Em Todos os jogos, filtre por favoritos ou por jogos com ou sem capa. Nos novos visuais, clique na biblioteca e use as setas para navegar, Espaço para alternar o favorito e Enter para jogar.\r\n\r\n"
                + "Use Buscar jogo, Ordem e Capas para organizar a grade. Selecione um jogo e clique em Editar jogo para mudar o nome exibido ou escolher uma imagem PNG, JPG ou BMP. Use o botão Usar ícone do jogo para restaurar a capa original.\r\n\r\n"
                + "Se o jogo mudou de pasta, selecione Localizar executável e indique o novo arquivo .exe. O nome e a capa são mantidos.\r\n\r\n"
                + "Clique em Jogar ou dê um duplo clique no atalho para abrir o jogo. Remover atalho preserva o executável. A biblioteca fica em jogos.xml e as imagens personalizadas na pasta capas.",
                "modo console|big picture|carrossel|catálogo|tela cheia|painel de partida|estatísticas|steamgriddb|biblioteca|personalizar jogos|visual da biblioteca|favorito|favoritos|estante|panorama|jogo|jogos|atalho|atalhos|adicionar jogo|buscar em pastas|buscar jogos|busca automática|pastas de jogos|encontrar jogos|remover jogo|abrir jogo|editar jogo|trocar capa|renomear jogo|executável|fifa|formula"),
            new HelpTopic("backup", "Backup e exportação",
                "Um backup é uma cópia de segurança do que você configurou no X3PLAYERBOX. Inclui os atalhos da biblioteca, as capas, os mapeamentos, as calibrações salvas e as preferências, inclusive a interface.\r\n\r\n"
                + "Antes de atualizar o programa ou trocar de computador, abra Backup, clique em Criar perfil, dê um nome e salve. Selecione o perfil e use Exportar ZIP. Guarde o arquivo fora da pasta do programa, de preferência em outra unidade.\r\n\r\n"
                + "O ZIP guarda os caminhos dos jogos. Os jogos, o progresso das partidas e os drivers ficam de fora. Para recuperar seus ajustes, veja Restaurar um backup.",
                "backup|backups|cópia de segurança|exportar|exportar zip|fazer backup|salvar backup|atualizar programa"),
            new HelpTopic("perfil", "Perfis de backup",
                "Cada perfil de backup guarda uma cópia dos dados no momento da criação. Em Backup, clique em Criar perfil, escolha um nome como “Antes de calibrar” e clique em Salvar. A cópia fica na pasta backups.\r\n\r\n"
                + "O perfil fica como foi salvo. Crie outro para guardar alterações posteriores. Renomear muda só o nome da cópia. Excluir perfil apaga aquela cópia local e preserva os ajustes em uso e os arquivos já exportados.\r\n\r\n"
                + "Em Mapear, o botão Salvar perfil grava os comandos de um controle. Em Backup, o perfil reúne os dados de todos os controles e da biblioteca.",
                "perfil|perfis|perfil de backup|perfis de backup|criar perfil|renomear perfil|excluir perfil"),
            new HelpTopic("restaurar", "Restaurar um backup",
                "1. Guarde os dados atuais em um novo perfil se quiser poder voltar a eles. Encerre a partida antes de restaurar, pois a emulação pode parar por alguns instantes.\r\n\r\n"
                + "2. Abra Backup. Se o perfil já estiver na lista, selecione-o. Se tiver um ZIP de backup do X3PLAYERBOX, use Importar ZIP e escolha o arquivo. Importar apenas adiciona o perfil à lista.\r\n\r\n"
                + "3. Clique em Restaurar e confirme a substituição dos dados atuais. O programa reabre com a biblioteca, as capas, os ajustes e as preferências da cópia. Se algum jogo mudou de pasta, use Jogos → Localizar executável.",
                "restaurar|restauro|restauração|restaurar backup|restaurar um backup|restauro um backup|restaurar perfil|importar|importar zip|importar backup|recuperar|recuperar backup"),
            new HelpTopic("interface", "Personalizar a interface",
                "Em Opções → Personalizar interface, escolha Padrão, Steam, Clássico, Futurista ou Xbox. Cada tema traz uma paleta. Clique em + para criar outra cor de destaque ou no código da cor de fundo para ajustar a base.\r\n\r\n"
                + "Em Fundo, escolha Tema, Aurora, Ondas, Liso ou Foto. Para usar uma imagem sua, escolha um PNG ou JPEG de até 24 MB. Ajuste a intensidade e confira a prévia. Uma cópia da foto acompanha os backups. Antes de compartilhar, confira se deseja incluir essa imagem.\r\n\r\n"
                + "Ver abertura mostra uma demonstração. Mostrar tela de abertura e Animar transições podem ser desligados separadamente. Aplicar salva. Cancelar ou Esc descarta a prévia.\r\n\r\n"
                + "Opções → Atualizar e voltar de versão usa o endereço HTTPS e a chave pública fornecidos pelo autor. Confira a origem antes de configurar. O download exige confirmação. Um backup é criado antes da mudança. Feche o programa e abra o executável da nova pasta. Versão anterior abre a pasta antiga.\r\n\r\n"
                + "Para voltar à aparência original, clique em Restaurar padrão e depois em Aplicar. A saída, os jogadores, o mapeamento e a calibração permanecem os mesmos.",
                "personalizar|interface|tema|temas|visual|aparência|mudar tema|tema xbox|tema steam|mudar o visual|cores|fundo|foto de fundo|abertura|animações"),
            new HelpTopic("voz", "Runna e voz",
                "Clique em Runna no canto superior direito. Arraste o avatar ou a barra com o nome para movê-la dentro da janela principal. Use a seta para ver as perguntas, a busca e as opções. A resposta aparece em legenda sob o avatar.\r\n\r\n"
                + "Em Voz e interações, escolha se a Runna deve cumprimentar você ao abrir o programa e se deve comentar ações como conectar um controle ou salvar um perfil. Desmarque Ativar voz para manter só as legendas. Para evitar aparições espontâneas, desligue as duas opções automáticas. Você ainda pode abrir a Runna sempre que quiser.\r\n\r\n"
                + "A voz Marin é gerada por inteligência artificial em português brasileiro. Os áudios vêm no executável e funcionam sem internet. Selecione uma das 20 interações e clique em Reproduzir para ouvir uma prévia. Na lista de perguntas, use Ouvir de novo, Parar voz ou Ler no manual.",
                "runna|voz|áudio|falar|falante|assistente|pronúncia|português|silenciar|saudação|interações|marin"),
            new HelpTopic("status", "Situação dos controles", null,
                "situação atual|status|emulação ativa|quantos controles|quantas saídas|quantas vagas")
        };

        public static HelpTopic Find(string question)
        {
            string normalized = " " + Normalize(question) + " ";
            return Topics.Select(topic => new
                {
                    Topic = topic,
                    Score = topic.Keywords.Select(Normalize).Where(keyword => normalized.Contains(" " + keyword + " "))
                        .Sum(keyword => 1 + keyword.Count(letter => letter == ' ') * 4)
                }).Where(match => match.Score > 0).OrderByDescending(match => match.Score)
                .Select(match => match.Topic).FirstOrDefault();
        }

        private static string Normalize(string value)
        {
            var text = new StringBuilder();
            foreach (char letter in value.Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(letter) == UnicodeCategory.NonSpacingMark)
                    continue;
                text.Append(Char.IsLetterOrDigit(letter) ? Char.ToLowerInvariant(letter) : ' ');
            }
            return String.Join(" ", text.ToString().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
