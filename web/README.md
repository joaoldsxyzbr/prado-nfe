# Prado NF-e v2 (site + extensão)

Reescrita do experimento web, do zero, em HTML, CSS e JS estrito, sem dependências.

## Diferenças do v1

- **Fila de chaves visível**: cada chave é um cartão com estado (no acervo, portal, recebida, erro). Nada de "colo a chave e nada acontece": se a extensão não está instalada, o site diz em um segundo e oferece alternativas.
- **Mensagem de progresso permanente**: a barra de status explica o próximo passo após toda ação.
- **Sem duplicação**: `chave.js` (validação módulo 11, modelo, NFe/CTe) é o mesmo arquivo no site, no popup e no conteúdo.
- **Avisos de falha**: o service worker comunica falhas de captura ao site, que mostra o motivo no cartão da chave.
- **Deploy manual ou automático**: `npm run deploy` publica o Worker; conectando Workers Builds na branch `prado-nfe-v2`, cada push publica.

## Site

Abra `web/site/index.html` no navegador (funciona em `file://`), ou publique como Cloudflare Worker:

```
npm install && npm run deploy
```

URL: https://pradonfe.joaolds.xyz.br

Como usar:
1. Clique em **Abrir pasta** e escolha sua pasta de XMLs. O site varre em segundo plano e classifica tudo.
2. Cole as chaves e clique **Consultar**. O que já está na pasta aparece com DANFE e botão de exportar. O que falta vira fila.
3. Clique em **Consultar SEFAZ** na primeira da fila. A extensão abre o Portal com a chave preenchida. Resolva o hCaptcha, clique Continuar.
4. Quando o XML chega, o cartão da chave muda para "recebida" sozinho, com DANFE e exportação disponíveis.

## Extensão

Mesma lógica do v1: só lê, não clica, não grava em disco. Os captchas ficam com você. Versão 2.0.0.

`chave.js` é compartilhado entre o popup, o conteúdo do Portal e o site.