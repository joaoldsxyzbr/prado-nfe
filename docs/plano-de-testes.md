# Plano de testes da v1

## Automatizados

Os testes usam node:test, sem instalação de pacotes. A suíte cobre:

- chave válida, formatação, tamanho, caracteres, dígito verificador e duplicidade;
- preparação do lote e contagem de itens;
- transições de pendente, processando, aguardando captcha, concluída e erro;
- proibição de transições inválidas e seleção do próximo item;
- cabeçalhos de segurança retornados pelo Worker;
- estrutura estática do site, manifesto MV3 e ausência de dependências externas.

Comando de execução no ambiente de desenvolvimento:

node --test tests/*.test.mjs

## Fixtures

Somente chaves e XMLs fictícios. Nenhum certificado, senha, XML fiscal real ou dado de empresa deve ser usado nos testes automatizados.

## Validação manual obrigatória antes de declarar a v1 pronta

1. Carregar a extensão descompactada no Chrome ou Edge no Windows.
2. Confirmar a origem do site e o ID da extensão.
3. Consultar uma NF-e fictícia ou de teste quando disponível.
4. Repetir com A1 real e hCaptcha manual, sem armazená-los nos testes.
5. Verificar pausa e retomada, download oficial, validação do XML e DANFE.
6. Executar lote com sucesso, erro, duplicidade, cancelamento e repetição.
7. Confirmar permissões de certificado e múltiplos downloads no navegador.

Estado desta etapa: PENDENTE. Os testes automatizados não provam a interação com o Portal oficial.
