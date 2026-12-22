# Resultado da etapa inicial

## Implementado

- Especificação da v1 e plano de testes.
- Validação de chave NF-e com 44 dígitos e dígito verificador.
- Extração de chaves por linha, vírgula ou ponto e vírgula.
- Identificação de chaves inválidas e duplicadas.
- Máquina de estados do lote com pausa para hCaptcha, retomada, erro e repetição.
- Worker para Workers Assets com cabeçalhos mínimos de segurança.
- Estrutura estática inicial do site.
- Manifesto Manifest V3 com permissões mínimas e conexão externa desabilitada.
- Publicação inicial na main com 19 arquivos.

## Verificação executada

- Sintaxe de todos os arquivos JavaScript: aprovada.
- Leitura dos JSONs do manifesto e do Worker: aprovada.
- Testes automatizados: 15 de 15 aprovados.
- Pacotes instalados: nenhum.
- Comparação entre a cópia local e a remota: 19 de 19 arquivos idênticos.

O ambiente emitiu avisos sobre um recurso experimental do Node.js/Undici. Eles não alteraram o resultado dos testes.

## Pendente

- Definir domínio do Worker, ID da extensão e origem permitida.
- Implementar a comunicação entre site e extensão.
- Implementar e testar os seletores do Portal Nacional.
- Capturar e validar o XML oficial.
- Renderizar o DANFE e oferecer o download individual.
- Implementar cancelamento do lote.
- Validar no Windows com A1, hCaptcha real e lote real.
- Fazer deploy, mediante autorização separada.

Estado atual: base publicada na main. Não há consulta real funcionando nesta etapa.
