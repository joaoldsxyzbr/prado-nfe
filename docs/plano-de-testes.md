# Plano de testes da v1

## Automatizados

Os testes usam node:test, sem instalação de pacotes. A suíte atual tem 88 testes e cobre:

- chave válida, formatação, tamanho, caracteres, dígito verificador e duplicidade;
- preparação do lote, limite de itens, transições, cancelamento e repetição;
- concorrência, intervalo entre consultas, origem e identidade da aba na extensão;
- captcha manual simulado, polling, timeout, erro e cancelamento remoto;
- URL oficial, formulário e resposta do download simulado;
- XML fictício, DTD, parsererror, namespace, chave, protocolo e quantidade de produtos;
- extração e renderização do DANFE sem interpretar dados como HTML;
- catálogo Prado Verdinhos, fornecedores reconhecidos, normalização, ordem da NF, códigos internos e contagem de itens sem correspondência;
- download individual do XML e revogação da URL temporária;
- cabeçalhos de segurança retornados pelo Worker;
- estrutura estática do site, manifesto MV3 e ausência de dependências externas;
- tema escuro, layout fluido, movimento reduzido e metadados da interface;
- ID da extensão, mensagem de status, timeout e respostas inválidas;
- integração entre site e extensão sem envio de chaves no teste de conexão;
- regressões de XML vazio e conclusão imediatamente após o captcha;
- versões 0.0.1, 0.0.2 e 1.0.0 e instruções das releases anteriores.

Comando de execução no ambiente de desenvolvimento:

node --test tests/*.test.mjs

Resultado desta integração: 88 de 88 testes aprovados.

## Fixtures

Somente chaves e XMLs fictícios. Nenhum certificado, senha, XML fiscal real ou dado de empresa deve ser usado nos testes automatizados. Os documentos DOM e as páginas do Portal são simulados.

## Validação manual obrigatória antes de declarar a v1 pronta

1. Gerar o pacote da v1.0.0 somente após autorização e extraí-lo na mesma pasta da instalação atual.
2. Confirmar a versão 1.0.0 e o ID `fllemehpcaoenidmjfimigedaklcadaf` no Chrome ou Edge.
3. Publicar o site somente após autorização separada e clicar em Testar conexão. A mensagem deve separar implementação da validação real no Portal.
4. Confirmar que o teste de conexão não lê nem envia as chaves digitadas.
5. Confirmar no Portal oficial o tipo atual do captcha e os seletores. Se o desafio for uma imagem de seis caracteres, adaptar o código sem contornar o desafio.
6. Consultar uma NF-e de teste e repetir com A1 real e captcha manual, sem armazená-los nos testes.
7. Confirmar se o download oficial retorna `nfeProc` com protocolo e se o certificado é solicitado no fluxo usado pela extensão.
8. Verificar pausa e retomada, download oficial, validação estrutural do XML, correspondência da chave e DANFE.
9. Executar lote com sucesso, erro, duplicidade, cancelamento e repetição, usando o padrão atual de 10 chaves e 10 segundos.
10. Confirmar permissões de certificado e múltiplos downloads no navegador.
11. Conferir o site escuro em telas estreitas e com movimento reduzido ativado.
12. Consultar uma NF-e real de Fernando Klein ou Dionísio Koch e conferir a ordem dos itens, os códigos internos, os itens sem código, a contagem e o valor total.

Estado desta etapa: PENDENTE. Os testes automatizados não provam a comunicação em um navegador real nem a interação com o Portal oficial. A validação do XML é estrutural e não valida a assinatura criptográfica nem aplica o XSD oficial.
