# Release v0.0.2

## Pacote

Arquivo: `prado-nfe-extensao-v0.0.2.zip`.

O ZIP deve conter `manifest.json` na raiz, sem uma pasta adicional.

## Novidades

- teste de conexão entre o site publicado e a extensão;
- validação da origem antes de responder qualquer mensagem;
- resposta de status com a versão da extensão;
- recusa de mensagens desconhecidas;
- nenhuma chave é lida ou enviada durante o teste.

## Atualização preservando o ID

1. Extraia `prado-nfe-extensao-v0.0.2.zip` na mesma pasta usada na instalação atual e substitua os arquivos.
2. Abra `chrome://extensions` no Chrome ou `edge://extensions` no Edge.
3. Clique em Recarregar na extensão Prado NF-e Portal.
4. Confira se o ID continua sendo `ojbimoiboekedibfadoadbepioagoekk`.
5. Abra o site e clique em Testar conexão.

Carregar a extensão como uma nova instalação em outra pasta pode mudar o ID. Nesse caso, o ID do site precisará ser atualizado.

## Limites

A consulta real ainda não está implementada. O teste comprova somente a comunicação entre o site e a extensão. A automação do Portal, o DANFE e os testes com A1 e hCaptcha real permanecem pendentes.

## Verificação

- Testes automatizados: 37 de 37 aprovados com `node --test tests/*.test.mjs`.
- Sintaxe JavaScript e leitura dos JSONs: aprovadas.
- Integridade do ZIP: aprovada, sem erros de compressão.
- Conteúdo: seis arquivos, com `manifest.json` na raiz e versão 0.0.2.
- Comparação após extração: seis de seis arquivos idênticos à pasta `extension`.
- SHA-256 do ZIP: `d81fd0af9422b48da328033227c4ae85633a8fe3086e388e098f131a6bb95fb5`.
- Comunicação e instalação em navegador real: pendentes de validação manual.

## Publicação

O ZIP foi disponibilizado como artefato para download na entrega. A criação da release no GitHub Releases e o upload do ZIP estão pendentes porque a conexão disponível não permite essa operação.
