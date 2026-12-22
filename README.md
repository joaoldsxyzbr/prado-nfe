# Prado NF-e

Projeto web pessoal para consulta de NF-e pelo Portal Nacional, usando site estático e extensão Chromium.

Estado atual: fundação inicial. A especificação, as regras de chave e lote, o Worker e a estrutura do site e da extensão foram criados. A conexão entre site e extensão e a automação real do Portal ainda não foram implementadas.

## Stack

- HTML, CSS e JavaScript puros.
- Sem dependências, build ou código remoto.
- Site servido por Cloudflare Workers Assets.
- Extensão Manifest V3 com código local.
- Testes com node:test.

## Documentos

- `docs/spec-v1.md`: escopo, requisitos, critérios de aceite e riscos.
- `docs/plano-de-testes.md`: testes automatizados e validação manual pendente.

## Testes

node --test tests/*.test.mjs

Nenhum comando de instalação é necessário.
