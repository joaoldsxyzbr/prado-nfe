# Consulta unificada por chave

## Objetivo
A mesma entrada da janela principal recebe uma ou várias chaves. Consultar é uma ação explícita. O usuário consulta, confere resultados e salva/abre os documentos sem abrir outra janela de consulta.

## Fluxo
1. Colar chaves, aceitar formatos que o analisador atual já aceita, ignorar duplicatas e avisar se não houver chave válida.
2. Procurar XMLs já baixados em segundo plano, antes de preparar certificado ou fazer uma chamada à SEFAZ.
3. Se falta NF-e, usar o lote existente, a mesma fila, regras de cota, intervalo, certificado e manifestação. CT-e sem cópia local continua dependendo da busca geral ou do Portal.
4. Mostrar resumo e status por chave na janela principal, com ações para os XMLs disponíveis. O resultado mantém o que já tinha sido encontrado mesmo se uma consulta falhar.
5. Buscar novas notas (por NSU) permanece separado. Não alterar eventos fiscais, limites, state files nem dados reais para testar.

## Aceite
- Uma chave e várias chaves usam a mesma tela e não precisam de certificado quando os XMLs já estão no disco.
- Repetições não geram buscas duplicadas; entrada inválida não gera rede.
- Ações de abrir DANFE, exportar XML e retornar à lista de notas ficam acessíveis.
- O fluxo de várias chaves usa os testes de cota existentes. No Windows CI, usar somente XMLs fictícios, sem certificado ou SEFAZ.
- Sem merge ou release nesta prévia.
