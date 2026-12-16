# Segurança e privacidade

## Situação da 0.6.5

O Microsoft Defender sinalizou o executável da primeira compilação com o identificador `Behavior:Win32/Execution.A!ml`. A verificação também encontrou o alerta dentro dos pacotes normal e de pendrive. O registro disponível não permite determinar a causa. Não distribua esses binários, não crie exclusões de antivírus e mantenha os arquivos detectados em quarentena.

Antes de liberar uma versão, confira a origem das dependências, analise o alerta, valide o programa e os arquivos finais com a proteção ativa e registre os resultados. A igualdade de hashes confirma apenas que o conteúdo comparado é idêntico. A [Microsoft recebe pedidos de análise de detecção](https://www.microsoft.com/en-us/wdsi/filesubmission). O envio de uma amostra exige autorização de quem pode compartilhá-la.

## Como relatar um problema

Não publique chaves, arquivos de configuração, backups, convites de celular ou capturas com informações pessoais. Revise o TXT do diagnóstico antes de compartilhá-lo.

Para comunicar uma falha de segurança, use um canal privado com o mantenedor. Use **Security → Report a vulnerability** somente se essa opção estiver habilitada. Evite publicar detalhes em uma issue aberta. Inclua a versão, o impacto e as condições em que observou o problema.

O controle por celular usa a rede local. Use uma rede de confiança e confira a identidade e os números de pareamento descritos no [guia](GUIA.md). Desligue a conexão ao terminar.

O atualizador aceita um manifesto assinado. Confirme a procedência da chave pública antes de salvar um canal. Não distribua a chave privada do autor. Verifique a assinatura dos instaladores e autorize apenas os componentes que deseja instalar.
