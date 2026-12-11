# Plano de implementação: segurança, chaves fiscais e busca em lote

> **Para execução:** use superpowers:executing-plans, test-driven-development e verification-before-completion.

**Objetivo:** corrigir a dependência do executável e validar compatibilidade fiscal e desempenho local sem chamar SEFAZ.
**Arquitetura:** preservar WinForms e o Zeus como submódulo; separar correção de dependência, experimento .NET 10, formato fiscal e desempenho em commits/branches comparáveis.
**Base:** 57c1f62640362c6c4c08c406885e0b5a254bfae4.
**Restrições:** sem main/release, certificados ou XMLs reais; manter Windows x64, .exe único e consulta numérica existente.

## P0: dependência do executável
- [ ] Confirmar no advisory Microsoft e no grafo `project.assets.json` do app win-x64 que a cadeia Zeus → System.Security.Cryptography.Xml → Microsoft.Bcl.Cryptography usa versão afetada; registrar falha no gate de versão.
- [ ] Ajustar a resolução no Prado sem editar Zeus; conferir grafo e o pacote/versão usado pelo publish. Validar ausência do advisory e testar binário portátil com DANFE, WinForms e consulta local de fixture.
- [ ] Separar teste reversível no .NET 10 LTS; conferir runtime win-x64 incluído e não integrar sem aprovação.

## Chave de acesso e CNPJ
- [ ] Confrontar NT 2026.004 v1.01, XSD oficial e commit Zeus: confirmar posições, DV, escopo NF-e/CT-e e especificação de código de barras.
- [ ] Testar texto colado, formatos numéricos antigos/CPF, caracteres indevidos, CNPJ com letras, nota XML salva, localização e prévia, preservando a origem.
- [ ] Aceitar localmente apenas o que os testes e o contrato Zeus sustentarem; deixar consulta remota/portal sem alegação de compatibilidade e não adivinhar codificação do DANFE.

## Pesquisa local
- [ ] Medir em Windows com 4.000 XMLs, lotes de 1 e 250 chaves e três ou mais execuções com mediana.
- [ ] Testar paridade de resultados e prioridade com duplicata, XML deslocado e cancelamento, incluindo chave ausente.
- [ ] Usar mês/tipo como atalho só quando preserva precedência e fallback global; manter apenas se houver ganho verificável. Coordenar `Lote.cs` e `Armazenamento.cs` com a trilha Ciência/Portal.

## Verificação
- [ ] Rodar `dotnet test tests/PradoNFe.Tests -c Release` e `dotnet publish src/PradoNFe.App -c Release -o publish` no Windows; anexar status CI, relatório de grafo e medições. Downloads novos, certificados e SEFAZ ficam expressamente fora do teste.
