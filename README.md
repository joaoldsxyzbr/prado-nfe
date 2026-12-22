# Prado NF-e

Projeto web pessoal para consulta de NF-e pelo Portal Nacional, usando site estático e extensão Chromium.

Estado atual: fundação inicial com interface escura minimalista e extensão v0.0.1. A conexão entre site e extensão e a automação real do Portal ainda não foram implementadas.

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
- `docs/release-v0.0.1.md`: pacote, instalação, limites e estado da publicação.

## Extensão

A versão atual é 0.0.1. O pacote `prado-nfe-extensao-v0.0.1.zip` deve conter o manifesto na raiz. A criação da release no GitHub Releases e o upload do ZIP estão pendentes.

## Testes

node --test tests/*.test.mjs

Nenhum comando de instalação é necessário.
