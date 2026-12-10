# Prado NF-e

Programa portátil para Windows que baixa da SEFAZ os XMLs de **NF-e e CT-e** emitidos contra a empresa,
usando o certificado digital instalado no próprio PC. É uma alternativa enxuta ao FSist.

- Não instala nada: é um `PradoNFe.exe` único (o .NET vai embutido).
- **A chave do certificado nunca sai do Windows.** O programa só pede ao Windows para usar o certificado
  na conexão e na assinatura; funciona com certificado marcado como não exportável.
- Os XMLs são gravados exatamente como a SEFAZ entrega (assinatura preservada).

## Como usar

1. Abra o `PradoNFe.exe` no PC onde o certificado está instalado.
2. Escolha o certificado na lista. O log mostra se ele é **A1** (no Windows) ou **A3** (token/cartão),
   se a chave é exportável e quando vence.
3. Confira a UF e o CNPJ da empresa (o CNPJ é lido do certificado; digite se não aparecer).
4. Escolha a pasta onde os XMLs serão salvos.
5. Clique em **Baixar agora**. Dois cliques numa nota abrem o DANFE/DACTE em PDF.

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
| 3. Portal | Consulta manual no portal, com captcha. | **Ainda não implementado** (próxima fase). |

**Ciência da Operação:** quando a SEFAZ entrega só o resumo de uma NF-e, o programa registra a Ciência da
Operação (evento 210210) e o XML completo passa a vir nas consultas seguintes. Dá para desligar.

**Regra anti-656:** quando a SEFAZ responde "nenhum documento" (137) ou o NSU chega ao máximo, o programa
só consulta de novo depois de 1 hora. Essa espera fica gravada em `estado.json` e é respeitada mesmo se o
programa for fechado e aberto. Só uma cópia do programa pode ficar aberta por vez.

**Limite da SEFAZ:** a distribuição só entrega documentos dos últimos ~90 dias.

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
