# Experimento web: site e extensão (HTML, CSS e JS puro)

Versão web do Prado NF-e sem dependências: um site estático e uma extensão de
navegador, só HTML, CSS e JS estrito. O site cobre a tela principal do app
(consulta por chave e notas salvas, com prévia interna do DANFE) e a extensão
cobre o PortalForm, o fallback de conferência pelo Portal da SEFAZ.

O que continua fora do navegador: os caminhos NSU e chave da Distribuição
DF-e exigem assinatura XML com a chave privada do certificado e-CNPJ, que o
navegador não acessa. Não há distDFeInt, consChNFe nem Ciência da Operação
(evento 210210) nesta versão. O Portal entrega cópia de conferência, dentro da
janela de cerca de 90 dias, e cópia nunca substitui o XML fiscal.

## Publicação do site

O site roda como Worker prado-nfe no Cloudflare, com os arquivos estáticos de
web/site e o módulo web/worker.js. Não há build automático: não existe
configuração de build no worker, então push nenhum publica. Para publicar:

- URL: https://pradonfe.joaolds.xyz.br
- comando: npm install e npm run deploy na raiz, na branch experiencia/site-e-extensao
- alternativa: conectar o repositório em Workers Builds (branch e wrangler.jsonc),
  o que passa a publicar a cada push

O projeto local continua funcionando sem deploy: abra web/site/index.html.

## Site (web/site/)

Duas visões, como o app:

- Consulta por chave: uma ou várias chaves, em qualquer formato. O que já
  está no acervo é lido do disco. O Consultar abre sozinho o Portal, pela
  extensão, para a primeira chave que falta, e enfileira as demais: cada XML
  recebido abre a próxima. Se a aba não abrir, o status mostra um link
  "abrir o Portal" e a chave fica copiada. Sem a extensão, o botão Portal da
  linha copia a chave e abre o Portal em aba nova. Ações por linha: DANFE,
  XML (exporta o arquivo) e Detalhe.
- Notas salvas: lista do acervo com busca por chave, trecho da chave ou nome
  do emitente/destinatário, resumo por status e detalhe por nota.
- Prévia de DANFE (NF-e): leiaute em HTML e CSS puro, sem a banda
  Transportador/Volumes e com cada página marcada como prévia interna, como
  no app. "Imprimir / Salvar PDF" usa a impressão do navegador em A4. O DACTE
  não faz parte do experimento.

Validações herdadas do app: HTML é rejeitado, o Id do documento precisa
conferir com a chave do nome do arquivo, limite de 20 MB por arquivo, e
resumo, evento e cópia do Portal aparecem com status próprio.

## Extensão (web/extensao/)

Versão 1.2.0. Carregue em chrome://extensions com "Modo do desenvolvedor"
ativado, usando "Carregar sem compactação" e apontando para web/extensao/.
Para o botão Portal do site funcionar com o site aberto em file://, ative
"Permitir acesso a URLs de arquivo"; em pradonfe.joaolds.xyz.br a ponte já é
injetada pelo endereço.

Uso: pelo popup, cole a chave e abra a consulta NF-e (ou o portal CT-e); ou
direto do site, pelo Consultar. A extensão:

1. preenche a chave no campo do Portal; o captcha e o Continuar ficam com você;
2. na página da nota, busca o XML no endereço do próprio botão "Download do
   documento", na sessão do Portal, e entrega o texto ao site, que guarda no
   acervo em memória.

A extensão não clica, não baixa arquivo e não grava nada em disco: a permissão
"downloads" e o unlimitedStorage saíram na 1.2.0, depois de um laço de abas e
downloads ter travado uma máquina. Uma tentativa por chave a cada 30 s e uma
aba por chave a cada 5 s.

Regras herdadas do app: só hosts oficiais (nfe/www.nfe/cte/www.cte.
fazenda.gov.br, https, sem userinfo), cabeçalho "Dados da NF-e" único, rótulo
"Chave de acesso" conferindo com a chave consultada e um único botão de
download habilitado. A validação de conteúdo (raiz nfeProc/NFe/cteProc/CTe,
chave presente no texto, 200 B a 5 MB) fica no service worker.

## Limitações conhecidas

- Sem assinatura XML: sem Distribuição DF-e, sem consulta por chave no
  serviço oficial e sem ciência da operação.
- Se o botão "Download do documento" não tiver href legível, a 1.2.0 não
  captura nada; o site avisa pela mensagem de falha.
- A prévia de DANFE é para conferência, marcada PRÉVIA INTERNA em cada
  página; não é documento fiscal. DACTE fora do experimento. Os campos da
  reforma tributária (IBS, CBS, IS da NT 2025.002) ainda não aparecem na prévia.
- O acervo do site é em memória: recarregar a página apaga as notas recebidas
  pela extensão. Só o acervo aberto em disco persiste.
- Branch de experimento: nada aqui altera o app em src/.

## Releases da extensão

O cabeçalho do site tem o botão "Baixar extensão", que leva para as Releases
do repositório. O pacote é montado pelo workflow .github/workflows/extensao.yml
(na main): ele lê a versão do manifest de web/extensao, compacta a branch
experiencia/site-e-extensao em prado-nfe-extensao-(versao).zip, confere o zip e
cria a release extensao-v(versao) como pré-release, com o zip de asset. Rode em
Actions > Extensão > Run workflow. O zip mantém manifest.json na raiz:
extraia e carregue a pasta em chrome://extensions.

Atenção: a release extensao-v1.0.0 continua marcada como "latest" no repositório
porque foi criada antes de virar pré-release. Quem usar /releases/latest pega a
versão antiga, sem a ponte com o site. Marque-a como pré-release na página da
release.
