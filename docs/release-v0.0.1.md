# Release v0.0.1

## Pacote

Arquivo: `prado-nfe-extensao-v0.0.1.zip`.

O ZIP deve conter `manifest.json` na raiz, sem uma pasta adicional, para permitir a instalação direta no Chrome ou Edge.

## Novidades

- Site minimalista, responsivo e escuro por padrão.
- Transições curtas e suporte a `prefers-reduced-motion`.
- Extensão Manifest V3 versionada como 0.0.1.
- Pacote ZIP sem etapa de build.

## Instalação

1. Baixe e extraia `prado-nfe-extensao-v0.0.1.zip`.
2. Abra `chrome://extensions` no Chrome ou `edge://extensions` no Edge.
3. Ative o Modo do desenvolvedor.
4. Clique em Carregar sem compactação.
5. Selecione a pasta extraída que contém `manifest.json`.

## Limites

A consulta real ainda não está implementada. A conexão entre site e extensão, a automação do Portal, o DANFE e os testes com A1 e hCaptcha real permanecem pendentes. Esta etapa não faz deploy no Cloudflare.

## Verificação

- Testes automatizados: 17 de 17 aprovados com `node --test tests/*.test.mjs`.
- Integridade do ZIP: aprovada, sem erros de compressão.
- Conteúdo: cinco arquivos, com `manifest.json` na raiz e versão 0.0.1.
- Comparação após extração: cinco de cinco arquivos idênticos à pasta `extension`.
- SHA-256 do ZIP: `67efd719f5ecfa6bcbb96268343ee3cb31b6abe0eae78444128751060d061d2a`.
- Instalação e aparência em navegador real: pendentes de validação manual.

## Publicação

O ZIP foi disponibilizado como artefato para download na entrega. A criação da release no GitHub Releases e o upload do ZIP estão pendentes porque a conexão disponível não permite essa operação.
