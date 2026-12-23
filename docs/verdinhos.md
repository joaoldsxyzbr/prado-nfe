# Prado Verdinhos no DANFE

Integração do catálogo da skill `prado-verdinhos` à visualização do DANFE, implementada em JavaScript puro no módulo `public/js/verdinhos.mjs`.

## Fornecedores reconhecidos

- Fernando Klein, pelo nome normalizado `FERNANDO KLEIN`.
- Dionísio Koch, pelos nomes normalizados `DIONISIO` e `DIONISIO KOCH`.

Sufixos de firma e documentos próximos ao nome são ignorados na comparação. Nenhum CNPJ ou CPF foi cadastrado sem confirmação do usuário; no estado atual, o reconhecimento é pelo nome do emitente.

## Processamento

1. Identificar o emitente do XML validado.
2. Preservar os produtos na ordem em que aparecem na NF-e.
3. Normalizar maiúsculas, acentos, pontuação, prefixos, medidas e termos secundários.
4. Comparar a descrição normalizada com os nomes e apelidos do catálogo, preferindo a correspondência mais longa.
5. Exibir o código do fornecedor e o código interno em colunas separadas.
6. Informar quantos itens ficaram com e sem código interno. O total da NF-e continua sendo exibido a partir de `total/ICMSTot/vNF`.

A correspondência é conservadora: depois da normalização, a descrição precisa corresponder exatamente a um nome ou apelido. Palavras que mudam o produto impedem a associação. Nenhum código é inferido por semelhança aproximada.

## Limites

- Item sem correspondência fica com a célula de código interno vazia.
- Fornecedor fora do catálogo recebe a lista simples, sem coluna de código interno, acompanhada de um aviso explicativo.
- Novos códigos e documentos de fornecedores precisam ser confirmados e adicionados ao módulo e aos testes.

## Manutenção

- Para adicionar um código, incluir o item em `CATALOGO` em `public/js/verdinhos.mjs` e cobrir o nome e os apelidos em `tests/verdinhos.test.mjs`.
- Para reconhecer um fornecedor por CNPJ/CPF, informar o documento, adicioná-lo em `documentos` e criar um teste com dado fictício ou previamente autorizado.

## Verificação

A suíte atual tem 88 testes aprovados localmente. A conferência com uma NF-e real de Fernando Klein ou Dionísio Koch permanece pendente na validação manual com o Portal e o certificado A1.
