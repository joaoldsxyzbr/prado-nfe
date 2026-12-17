# Prado NF-e — site + extensão

Alternativa web e enxuta ao FSist: informe a chave de acesso e baixe/veja o DANFE. Feito em HTML, CSS e JavaScript estrito, sem dependências.

## O que é

- **Site** (`web/site/`): consulta por chave, notas salvas do acervo local e prévia interna do DANFE. Abra `web/site/index.html` direto no navegador ou publique como Cloudflare Worker.
- **Extensão** (`web/extensao/`, Manifest V3, v2.0.0): preenche a chave no Portal da SEFAZ, lê o XML no endereço do próprio botão de download (sem clicar) e entrega ao site. Não grava nada em disco.

## Como usar

1. Abra o site e clique em **Abrir pasta do acervo** apontando sua pasta de XMLs.
2. Cole as chaves e clique **Consultar**. O que já está na pasta aparece com DANFE e botão de exportar; o que falta vira fila.
3. Clique em **Consultar SEFAZ** na primeira da fila. A extensão abre o Portal com a chave preenchida. Resolva o hCaptcha, clique Continuar.
4. Quando o XML chega, o cartão da chave muda para "recebida" sozinho, com DANFE e exportação disponíveis.

## Instalar a extensão

Baixe o zip da release, extraia e carregue em `chrome://extensions` com o modo do desenvolvedor ligado. Para usar com o site aberto como arquivo local, ative "Permitir acesso a URLs de arquivo".

## Limitações

- Cópia do Portal é conferência: só o XML da Distribuição DF-e vale como documento fiscal.
- Sem a extensão, o site copia a chave e abre o Portal, mas o XML precisa ser baixado à mão.
- CT-e: a extensão preenche a chave no portal, mas não há download de XML de CT-e por chave.

## Deploy

```
npm install && npm run deploy
```

Ou conecte o repositório em Workers Builds (branch `main`) para publicar a cada push.
