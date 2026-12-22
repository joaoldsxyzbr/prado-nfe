# Plano de testes da v1

## Automatizados

Os testes usam node:test, sem instalação de pacotes. A suíte cobre:

- chave válida, formatação, tamanho, caracteres, dígito verificador e duplicidade;
- preparação do lote e contagem de itens;
- transições de pendente, processando, aguardando captcha, concluída e erro;
- proibição de transições inválidas e seleção do próximo item;
- cabeçalhos de segurança retornados pelo Worker;
- estrutura estática do site, manifesto MV3 e ausência de dependências externas;
- tema escuro, layout fluido, movimento reduzido e metadados da interface;
- ID da extensão, mensagem de status, timeout e respostas inválidas;
- origem oficial, domínio semelhante, remetente ausente e mensagens desconhecidas;
- integração entre site e extensão sem envio de chaves;
- versões 0.0.1 e 0.0.2, pacotes e instruções das releases.

Comando de execução no ambiente de desenvolvimento:

node --test tests/*.test.mjs

## Fixtures

Somente chaves e XMLs fictícios. Nenhum certificado, senha, XML fiscal real ou dado de empresa deve ser usado nos testes automatizados.

## Validação manual obrigatória antes de declarar a v1 pronta

1. Extrair o ZIP da v0.0.2 na mesma pasta da instalação atual e recarregar a extensão.
2. Confirmar a versão 0.0.2 e o ID `ojbimoiboekedibfadoadbepioagoekk` no Chrome ou Edge.
3. Publicar o site e clicar em Testar conexão, conferindo a mensagem com a versão 0.0.2.
4. Confirmar que o teste não lê nem envia as chaves digitadas.
5. Consultar uma NF-e fictícia ou de teste quando a automação estiver implementada.
6. Repetir com A1 real e hCaptcha manual, sem armazená-los nos testes.
7. Verificar pausa e retomada, download oficial, validação do XML e DANFE.
8. Executar lote com sucesso, erro, duplicidade, cancelamento e repetição.
9. Confirmar permissões de certificado e múltiplos downloads no navegador.
10. Conferir o site escuro em telas estreitas e com movimento reduzido ativado.

Estado desta etapa: PENDENTE. Os testes automatizados não provam a comunicação em um navegador real nem a interação com o Portal oficial.
