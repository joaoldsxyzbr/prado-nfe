# Especificação da v1 — Prado NF-e web

## 1. Resumo executivo

Alternativa pessoal ao FSist para consultar NF-e pela chave de acesso. O site recebe uma ou várias chaves e uma extensão Chromium automatiza a consulta pública do Portal Nacional da NF-e. O captcha é resolvido manualmente por João; depois, o fluxo deve retomar automaticamente. O tipo atual do desafio e os seletores do Portal ainda precisam ser confirmados.

A v1 não usa web service da SEFAZ, não contorna captcha e não envia certificado ou XML ao Worker.

## 2. Objetivos e não objetivos

### Objetivos

- RF-01: aceitar chaves separadas por linha, vírgula ou ponto e vírgula, admitindo espaços, pontos e hífens na formatação.
- RF-02: validar chave NF-e com 44 dígitos e dígito verificador, recusando vazias, alfanuméricas, incompletas e duplicadas.
- RF-03: exibir o estado de cada chave: pendente, processando, aguardando captcha, concluída, inválida ou erro.
- RF-04: pausar o lote quando o Portal solicitar captcha e retomar automaticamente depois da resolução manual.
- RF-05: preencher e enviar a consulta no Portal Nacional da NF-e pela extensão.
- RF-06: capturar somente o download oficial do XML e confirmar que o XML pertence à chave consultada.
- RF-07: exibir o DANFE em HTML/CSS a partir do XML validado e permitir baixar o XML individual.
- RF-08: permitir cancelar o lote e repetir somente as chaves com erro.
- RF-09: servir o site por Cloudflare Workers Assets com cabeçalhos mínimos de segurança.
- RF-10: disponibilizar a extensão em release versionada, com ZIP de instalação e manifesto na raiz.
- RF-11: validar a conexão entre site e extensão com uma mensagem de status, sem ler ou enviar as chaves digitadas.
- RF-12: para NF-e de Fernando Klein ou Dionísio Koch, exibir os itens na ordem da NF com os códigos internos do Prado Verdinhos, deixando sem código toda descrição sem correspondência segura e informando a contagem.

### Não objetivos da v1

- Consulta direta à SEFAZ ou Distribuição DF-e.
- Contorno, resolução automática ou ocultação de captcha.
- CT-e, NFC-e e outros documentos fiscais.
- DANFE em PDF e pacote ZIP de documentos fiscais. A distribuição da extensão em ZIP é permitida.
- Seleção automática do certificado A1.
- Cadastro de usuários, banco de dados e armazenamento de XML no Worker.
- Deploy pelo Vibe sem autorização explícita separada.

## 3. Requisitos não funcionais

- RNF-01: HTML, CSS e JavaScript puros, sem framework, biblioteca, CDN, npm ou etapa de build.
- RNF-02: todo o código da extensão deve estar no pacote local, em Manifest V3.
- RNF-03: nenhum script inline, eval ou código fiscal inserido como HTML.
- RNF-04: o Worker não recebe chaves, XML, certificado, senha ou chave privada.
- RNF-05: a extensão acessa somente o host oficial do Portal da NF-e e aceita conexões web somente de https://pradonfe.joaolds.xyz.br.
- RNF-06: a interface deve informar progresso e erro por chave, com região aria-live.
- RNF-07: testes automatizados usam somente node:test e arquivos fictícios.
- RNF-08: a interface deve ser minimalista, escura por padrão, responsiva e fluida, com transições curtas e suporte a `prefers-reduced-motion`.
- RNF-09: a extensão deve ser distribuída em ZIP com `manifest.json` na raiz e versão semântica visível no manifesto.
- RNF-10: a conexão deve validar o ID, a origem e o formato das mensagens. Origens não permitidas não devem receber resposta.

## 4. Critérios de aceitação

- Dado um texto com chaves válidas, quando o lote for preparado, então cada chave válida deve ficar pendente e cada inválida ou duplicada deve ser identificada.
- Dado um item processando, quando o Portal pedir captcha, então o item deve mudar para aguardando captcha sem avançar para outra chave.
- Dado um item aguardando captcha, quando João resolver o desafio, então o item deve voltar a processando sem nova ação na interface.
- Dado um XML baixado, quando sua chave não conferir com a consulta, então o arquivo deve ser recusado e o item deve ficar com erro.
- Dado o Worker em execução, quando um asset for retornado, então a resposta deve conter CSP sem unsafe-inline e os demais cabeçalhos de segurança.
- Dada a configuração do projeto, quando ela for validada, então o Worker e a extensão devem usar somente o domínio pradonfe.joaolds.xyz.br.
- Dado o pacote inicial, quando os testes forem executados, então todos devem passar sem instalar pacotes.
- Dado o site estático, quando for renderizado, então deve usar tema escuro, layout responsivo e movimento reduzido quando solicitado pelo sistema.
- Dado o pacote da extensão v0.0.1, quando for extraído, então `manifest.json` deve estar na raiz e indicar a versão 0.0.1.
- Dado o site oficial, quando solicitar status à extensão, então a resposta deve informar a versão, a implementação e a validação real separadamente, sem receber chaves.
- Dada uma origem diferente de https://pradonfe.joaolds.xyz.br, quando ela solicitar status, então a extensão não deve responder.
- Dada uma NF-e de fornecedor reconhecido, quando o DANFE for renderizado, então os itens devem preservar a ordem da NF, exibir os códigos internos confirmados e contar os itens sem código; descrições ambíguas não devem receber código inferido.

## 5. Riscos e mitigações

- Mudança no HTML do Portal: isolar seletores em um adaptador e falhar de forma visível.
- Novo captcha durante o lote: pausar novamente, sem tentar contornar.
- Aviso de certificado ou múltiplos downloads: exibir instrução e interromper somente o item afetado.
- XML malicioso ou divergente: rejeitar DTD, parsererror, tipo incorreto e divergência de chave.
- ID pode mudar ao carregar a extensão descompactada de outra pasta: atualizar na mesma pasta ou adotar uma chave pública e atualizar o ID no site.
- Ausência de teste real: não declarar a automação pronta antes de validar no Windows com A1 e Portal oficial.
- Descrição ambígua no catálogo Verdinhos: deixar o código interno em branco em vez de inferi-lo por semelhança.

## 6. Decisões confirmadas

- Domínio publicado por João: https://pradonfe.joaolds.xyz.br.
- Origem permitida na extensão: https://pradonfe.joaolds.xyz.br/*.
- ID informado por João: `fllemehpcaoenidmjfimigedaklcadaf`.
- Interface escura por padrão, minimalista e sem dependências externas.
- Versão inicial da extensão: v0.0.1, distribuída em ZIP pelo GitHub Releases.
- Versão com teste de conexão: v0.0.2.
- Novas publicações pelo Vibe continuam exigindo autorização separada.

## 7. Implementação atual, ainda não validada no Portal

- Código da extensão na main: v1.0.0, sem ZIP ou release publicada nesta integração.
- O status diferencia `implementada: true` de `validadaPortal: false` e `consultaReal: false`.
- Padrão atual do lote: 10 chaves e 10 segundos entre inícios. Não é um limite oficial nem uma preferência confirmada por João.
- O adaptador contém seletores para hCaptcha e reCAPTCHA. O tipo atual do desafio no Portal precisa ser confirmado antes do uso real.
- O download é restringido ao host oficial. O retorno real, o certificado A1 e o formato `nfeProc` precisam ser validados no navegador.
- A validação do XML é estrutural: não verifica assinatura criptográfica nem aplica o XSD oficial.
- O DANFE aplica o catálogo Prado Verdinhos somente aos fornecedores reconhecidos, preserva a ordem dos itens e não inventa códigos para descrições sem correspondência.
- Deploy e publicação de release exigem autorização separada.

## 8. Questões em aberto

- Tipo atual do captcha e seletores reais do Portal: A CONFIRMAR.
- Limites de quantidade e intervalo para o lote: A CONFIRMAR.
- Formato real do download e comportamento do certificado A1: A CONFIRMAR.
- Suporte futuro a CT-e, PDF e ZIP de documentos fiscais: A CONFIRMAR.
- CNPJ/CPF de Fernando Klein e Dionísio Koch para reconhecimento adicional por documento: A CONFIRMAR.
