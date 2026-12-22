# Prado NF-e

Projeto web pessoal para consulta de NF-e pelo Portal Nacional, usando site estático e extensão Chromium.

Estado atual: interface escura minimalista e extensão v0.0.2 com teste de conexão. A automação real do Portal, o DANFE e a consulta por lote ainda não foram implementados.

## Stack

- HTML, CSS e JavaScript puros.
- Sem dependências, build ou código remoto.
- Interface escura, responsiva e com suporte a movimento reduzido.
- Site servido por Cloudflare Workers Assets.
- Extensão Manifest V3 com código local.
- Testes com node:test.

## Documentos

- `docs/spec-v1.md`: escopo, requisitos, critérios de aceite e riscos.
- `docs/plano-de-testes.md`: testes automatizados e validação manual pendente.
- `docs/release-v0.0.2.md`: pacote atual, atualização, limites e publicação.
- `docs/release-v0.0.1.md`: registro da primeira versão.

## Extensão

A versão atual é 0.0.2. O ID informado por João é `fllemehpcaoenidmjfimigedaklcadaf`.

O teste envia somente uma mensagem de status. Ele não lê nem envia as chaves digitadas no site.

Para preservar o ID em uma instalação descompactada, extraia a nova versão na mesma pasta e recarregue a extensão. Carregá-la como uma nova instalação em outra pasta pode mudar o ID.

O pacote `prado-nfe-extensao-v0.0.2.zip` deve conter o manifesto na raiz. A criação da release no GitHub Releases e o upload do ZIP estão pendentes.

## Testes

node --test tests/*.test.mjs

Nenhum comando de instalação é necessário.
