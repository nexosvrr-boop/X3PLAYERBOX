# Como contribuir

Confira a [situação da versão](SECURITY.md) antes de testar e o [inventário de componentes](licenses/COMPONENTES.md) antes de incluir novas dependências ou recursos.

Use Windows x64 com .NET Framework 4.8 ou 4.8.1. Na pasta do código-fonte, execute `.\build.ps1 -Teste` em PowerShell. A primeira execução baixa dependências com hashes fixados. Com o cache preparado, acrescente `-Offline`.

1. Explique a mudança e o cenário que ela resolve.
2. Preserve os mapeamentos existentes, a ordem de jogadores e a leitura simultânea. Inclua uma verificação para o comportamento alterado.
3. Informe quais testes executou e se utilizou dispositivos reais ou entradas simuladas. Testes de saídas virtuais exigem os drivers correspondentes e vagas livres, conforme o [guia](GUIA.md).
4. Confira o conteúdo da alteração. Mantenha fora do repositório pacotes, dados pessoais, chaves e relatórios.

Para falhas de segurança, consulte [SECURITY.md](SECURITY.md).
