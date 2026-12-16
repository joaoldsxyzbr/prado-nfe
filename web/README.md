# Experimento web: site e extensão (HTML, CSS e JS puro)

Versão web do Prado NF-e sem dependências: um site estático e uma extensão de
navegador. Este experimento substitui apenas o PortalForm, o fallback de
conferência pelo Portal da SEFAZ. Ele não substitui os caminhos NSU e chave da
Distribuição DF-e: navegador não acessa a chave privada do certificado e-CNPJ,
então não há distDFeInt, consChNFe nem Ciência da Operação (evento 210210)
nesta versão. O Portal entrega cópia de conferência, dentro da janela de cerca
de 90 dias, e cópia nunca substitui o XML fiscal.

## Site (web/site/)

Abra web/site/index.html no navegador (funciona em file://) e aponte para a
pasta do acervo:

- lista os documentos com data, tipo, emitente, valor, status e pasta
  (CNPJ/tipo/mês, seguindo o layout do app);
- busca por chave de acesso (valida o dígito verificador), por trecho da chave
  ou por nome do emitente/destinatário;
- valida cada XML: rejeita HTML, exige Id="NFe(chave)" / Id="CTe(chave)"
  coerente com o nome do arquivo e marca divergências;
- resumo (resNFe/resCte), evento, cópia do Portal e arquivos acima de 20 MB
  aparecem com status próprio.

Sem servidor, sem build e sem bibliotecas. A pasta é lida com a File System
Access API (Chrome/Edge) ou pelo seletor de pasta padrão do navegador.

## Extensão (web/extensao/)

Carregue em chrome://extensions com "Modo do desenvolvedor" ativado, usando
"Carregar sem compactação" e apontando para web/extensao/.

Uso: cole a chave de 44 dígitos no popup e abra a consulta NF-e (ou o portal
CT-e). A extensão:

1. preenche a chave no campo do Portal; o captcha e o Continuar ficam com você;
2. na página da nota, clica sozinha em "Download do documento" (só NF-e; no
   CT-e o clique é manual, como no app);
3. salva o XML como Prado/Portal/(chave).xml dentro da pasta de downloads,
   no mesmo layout de cópia do Portal que o app usa.

Regras herdadas do app: só hosts oficiais (nfe/www.nfe/cte/www.cte.
fazenda.gov.br, https, sem userinfo), chave confere com a página antes do
clique e um único botão de download visível. A validação de conteúdo (HTML,
Id, limite de 20 MB) fica no site, no momento de listar o acervo.

## Limitações conhecidas

- Sem assinatura XML: sem Distribuição DF-e, sem consulta por chave no
  serviço oficial e sem ciência da operação.
- O download é renomeado com a chave atual guardada pela extensão; um download
  manual no Portal com outra chave em uso pode receber o nome errado. O site
  marca o arquivo quando o Id diverge do nome.
- DANFE/DACTE não faz parte do experimento.
- Branch de experimento: nada aqui altera o app em src/.
