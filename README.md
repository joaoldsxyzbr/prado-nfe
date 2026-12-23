# Prado NF-e

Projeto web pessoal para consulta de NF-e pelo Portal Nacional, usando site estático e extensão Chromium.

Estado atual: o código da extensão v1.0.0 e o código do site incluem consulta, lote, validação estrutural do XML, visualização do DANFE e códigos internos do Prado Verdinhos para fornecedores reconhecidos. A automação está implementada, mas a validação real no Portal Nacional ainda está pendente. Deploy e release desta versão permanecem pendentes.

## Stack

- HTML, CSS e JavaScript puros.
- Sem dependências, build ou código remoto.
- Interface escura, responsiva e com suporte a movimento reduzido.
- Site servido por Cloudflare Workers Assets.
- Extensão Manifest V3 com código local.
- Testes com node:test e dados fictícios.

## Documentos

- `docs/spec-v1.md`: escopo, requisitos, critérios de aceite e riscos.
- `docs/plano-de-testes.md`: testes automatizados e validação manual pendente.
- `docs/resultado-v1.0.0.md`: resultado da integração e limites da validação atual.
- `docs/verdinhos.md`: catálogo de códigos internos, fornecedores e regras de correspondência.
- `docs/release-v0.0.2.md`: registro da versão anterior de conexão.
- `docs/release-v0.0.1.md`: registro da primeira versão.

## Prado Verdinhos

Para NF-e de Fernando Klein ou Dionísio Koch, o DANFE preserva a ordem dos itens e exibe o código do fornecedor e o código interno da loja. Itens sem correspondência ficam sem código, e o resumo informa a contagem. Outros fornecedores recebem a lista simples com um aviso explicativo.

## Extensão

A versão do código na main é 1.0.0. O ID informado por João é `fllemehpcaoenidmjfimigedaklcadaf`.

O teste de conexão envia somente uma mensagem de status. Ele não lê nem envia as chaves digitadas no site. Uma consulta real envia a chave diretamente à extensão somente depois que João iniciar a consulta. O Worker não recebe chaves nem XML.

Para preservar o ID em uma instalação descompactada, extraia a nova versão na mesma pasta e recarregue a extensão. Carregá-la como uma nova instalação em outra pasta pode mudar o ID.

Esta atualização não cria nem publica um ZIP ou uma release da versão 1.0.0.

## Testes

node --test tests/*.test.mjs

Resultado da integração: 88 testes aprovados, sem instalação de pacotes. Os testes usam simulações e não provam a interação real com o Portal, o certificado A1 ou o navegador.
