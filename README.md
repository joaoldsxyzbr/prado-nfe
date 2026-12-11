# Prado NF-e

Programa portátil para Windows que baixa da SEFAZ os XMLs de **NF-e e CT-e** emitidos contra a empresa,
usando o certificado digital instalado no próprio PC. É uma alternativa enxuta ao FSist.

- Não instala nada: é um `PradoNFe.exe` único (o .NET vai embutido).
- **A chave do certificado nunca sai do Windows.** O programa só pede ao Windows para usar o certificado
  na conexão e na assinatura; funciona com certificado marcado como não exportável.
- Os XMLs são gravados exatamente como a SEFAZ entrega (assinatura preservada).

## Como usar

1. Abra o `PradoNFe.exe` no PC onde o certificado está instalado.
2. Em **Configurações**: escolha o certificado, a pasta dos XMLs e cadastre as **empresas** (matriz e filiais).
   A SEFAZ entrega notas por CNPJ completo; o certificado da matriz consulta filiais de mesma raiz.
3. Na tela inicial, cole uma ou várias chaves e clique em **Consultar** (Ctrl+Enter). Chaves repetidas entram uma vez. O aplicativo procura primeiro na pasta dos XMLs; se encontrar os arquivos, não consulta a SEFAZ. Notas disponíveis podem ser abertas em DANFE/DACTE ou exportadas pela seleção da tabela de resultados. Para uma chave individual, **Pelo portal** continua disponível.
4. Em **Notas salvas**, confira os XMLs já baixados e use os filtros. Nessa tela, **Buscar notas novas** (F5) consulta as empresas cadastradas, respeitando as esperas da SEFAZ.
5. Selecione várias notas (Ctrl/Shift) para exportar XML ou gerar PDFs em lote sem travar a janela.

Organização da pasta:

```
<pasta>/<CNPJ>/NFe/2026-12/<chave>.xml              XML completo
<pasta>/<CNPJ>/NFe/2026-12/resumos/<chave>-resumo.xml
<pasta>/<CNPJ>/NFe/2026-12/eventos/<chave>-<tpEvento>-<seq>.xml
<pasta>/<CNPJ>/CTe/...
<pasta>/_prado/estado.json   controle de NSU e esperas (não apague)
<pasta>/_prado/log.txt       histórico de consultas
```

## Verdureiros (Fernando Klein, Dionisio Koch)

No DANFE desses fornecedores, cada item ganha o **código interno da loja** embaixo do código do fornecedor
(ex.: `01` / `[73457]` para alface crespa). A lista mostra "Verduras 12/14" e avisa quando algum item ficou sem código.

- O fornecedor é reconhecido pelo nome do emitente (ignora "ME", "EIRELI", acentos) ou pelo CNPJ/CPF, se cadastrado.
- O produto é reconhecido pelo nome, aceitando sobras como "HIDROPONICA", "MACO", "200G". Se houver dúvida
  (ex.: "CEBOLA ROXA" não é cebolinha), o item fica sem código em vez de receber um código errado.
- O catálogo fica em `<pasta>/_prado/verduras.json` e pode ser editado sem recompilar o programa.
- O XML salvo nunca é alterado: o código interno aparece só no DANFE.

## Como funciona

| Camada | O que faz | Observações |
|---|---|---|
| 1. NSU | Consulta a Distribuição DF-e (Ambiente Nacional) a partir do último NSU, para NF-e e CT-e. | Automática. |
| 2. Chave | "Baixar por chave": consulta uma NF-e pela chave de acesso (`consChNFe`). | Só NF-e: a SEFAZ não oferece consulta de CT-e por chave nesse serviço. |
| 3. Portal | Navegador embutido (Edge/WebView2) no portal nacional, com o certificado do Windows; o captcha é seu. O XML de "Download do documento" é guardado como cópia de conferência, separado do original. Se a filial não for inequívoca, escolha antes de importar. | Experimental. A pasta `conferencia` não conta como XML fiscal, independentemente de o arquivo conter uma tag de assinatura. O original da SEFAZ continua separado; cópias legadas marcadas não são movidas. CT-e no portal só mostra os dados. |

**Ciência da Operação:** quando a SEFAZ entrega só o resumo de uma NF-e, o programa registra a Ciência da
Operação (evento 210210) e o XML completo passa a vir nas consultas seguintes. Dá para desligar em Configurações, tanto para a busca geral quanto para a consulta por chave.

**Regra anti-656:** quando a SEFAZ responde "nenhum documento" (137) ou o NSU chega ao máximo, o programa
só consulta de novo depois de 1 hora. Essa espera fica gravada em `estado.json` e é respeitada mesmo se o
programa for fechado e aberto. Só uma cópia do programa pode ficar aberta por vez.

**Consulta por chave (lote):** a SEFAZ aceita cerca de 20 consultas por chave por hora por CNPJ (NT 2014.002).
O programa usa no máximo 18 por hora por CNPJ (controle em `_prado/cota-chave.json`), pausa 3 s entre consultas
e para tudo no primeiro 656. O que faltar fica marcado para continuar depois.

**Limite da SEFAZ:** a distribuição só entrega documentos dos últimos ~90 dias.

## Responsividade da interface

- A lista de XMLs é carregada em segundo plano; a interface troca a tabela quando os dados estão prontos. Os metadados e a observação de verdureiros usam uma única leitura do XML.
- O filtro de texto atualiza a tabela depois de uma pausa breve na digitação; Enter aplica na hora.
- DANFE e DACTE são gerados em segundo plano. Pedidos de PDF das duas janelas entram numa fila interna, sem executar dois renders concorrentes.
- O teste do Windows roda o executável portátil com XMLs fictícios, verifica que a janela processa eventos durante leituras e PDFs demorados, confere filtro e dois PDFs em sequência. Ele não consulta a SEFAZ nem usa certificado real.

## Desenvolvimento

- .NET 8 (app WinForms) + biblioteca [ZeusFiscal](https://github.com/Hercules-NET/ZeusFiscal) (LGPL-2.1)
  como submódulo em `lib/zeusfiscal`, fixada num commit.
- Compilar exige o SDK do .NET 10 (a biblioteca também gera net10.0).

```
git clone --recurse-submodules https://github.com/joaoldsxyzbr/prado-nfe
dotnet test tests/PradoNFe.Tests
dotnet publish src/PradoNFe.App -c Release -o publish   # gera publish/PradoNFe.exe
```

O GitHub Actions roda os testes e gera o `.exe` a cada push (artefato `PradoNFe-exe`).
