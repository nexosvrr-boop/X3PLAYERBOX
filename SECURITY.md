# Segurança e privacidade

## Como identificar a versão 0.6.5

Baixe os arquivos na [página da versão 0.6.5](https://github.com/nexosvrr-boop/X3PLAYERBOX/releases/tag/v0.6.5). Compare o resultado de `Get-FileHash .\X3PLAYERBOX-0.6.5-win-x64.zip -Algorithm SHA256` no PowerShell com a linha correspondente em **X3PLAYERBOX-0.6.5-SHA256.txt**. Para o pacote de pendrive, use o nome do ZIP de pendrive.

Os dois pacotes para Windows contêm o mesmo **X3PLAYERBOX.exe**. O SHA-256 desse executável extraído é `D74CE4CE71C98BBBAD88438B69BC718F7CF774CAABF446C1DE50E41459FE72CA`. Se houver divergência ou alerta de proteção, interrompa a execução e comunique o ocorrido ao mantenedor.

### Alerta na primeira compilação de teste

O Microsoft Defender sinalizou o executável da primeira compilação de teste com o identificador `Behavior:Win32/Execution.A!ml`. A verificação também encontrou o alerta nos dois ZIPs daquela compilação. O registro disponível não permite determinar a causa. Não distribua esses binários antigos, não crie exclusões de antivírus e mantenha os arquivos detectados em quarentena.

Antes de liberar uma versão, confira a origem das dependências, analise o alerta, valide o programa e os arquivos finais com a proteção ativa e registre os resultados. A igualdade de hashes confirma apenas que o conteúdo comparado é idêntico. A [Microsoft recebe pedidos de análise de detecção](https://www.microsoft.com/en-us/wdsi/filesubmission). O envio de uma amostra exige autorização de quem pode compartilhá-la.

## Como relatar um problema

Não publique chaves, arquivos de configuração, backups, convites de celular ou capturas com informações pessoais. Revise o TXT do diagnóstico antes de compartilhá-lo.

Para comunicar uma falha de segurança, use um canal privado com o mantenedor. Use **Security → Report a vulnerability** somente se essa opção estiver habilitada. Evite publicar detalhes em uma issue aberta. Inclua a versão, o impacto e as condições em que observou o problema.

O controle por celular usa a rede local. Use uma rede de confiança e confira a identidade e os números de pareamento descritos no [guia](GUIA.md). Desligue a conexão ao terminar.

O atualizador aceita um manifesto assinado. Confirme a procedência da chave pública antes de salvar um canal. Não distribua a chave privada do autor. Verifique a assinatura dos instaladores e autorize apenas os componentes que deseja instalar.
