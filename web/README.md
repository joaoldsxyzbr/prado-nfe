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

## Publicação

O site roda como Worker `prado-nfe` no Cloudflare, com os arquivos
estáticos de web/site:

- URL: https://pradonfe.joaolds.xyz.br
- configuração: wrangler.jsonc (assets de web/site, módulo web/worker.js)
- build vinculado à branch experiencia/site-e-extensao (npm install, npm run deploy)
- push na branch que toque em web/**, wrangler.jsonc ou package.json dispara novo build

O projeto local continua funcionando sem build: abra web/site/index.html.

## Site (web/site/)

Duas visões, como o app:

- Consulta por chave: uma ou várias chaves, em qualquer formato; duplicatas
  são ignoradas e chaves com dígito verificador errado são recusadas sem
  consultar nada. A busca é local, sem certificado e sem rede. Mostra status
  por chave (completo, só resumo, cópia do Portal, evento, não encontrada)
  com ações por linha: DANFE, XML (exporta o arquivo) e Detalhe. Para o que
  não está no acervo, o botão Portal abre a consulta da SEFAZ com a chave
  preenchida pela extensão, ou copia a chave e abre o Portal quando a
  extensão não está disponível.
- Notas salvas: lista do acervo com busca por chave, trecho da chave ou nome
  do emitente/destinatário, resumo por status e detalhe por nota.
- Prévia de DANFE (NF-e): leiaute em HTML e CSS puro, sem a banda
  Transportador/Volumes e com cada página marcada como prévia interna, como
  no app. "Imprimir / Salvar PDF" usa a impressão do navegador em A4. O
  DACTE não faz parte do experimento.

Validações herdadas do app: HTML é rejeitado, o Id do documento precisa
conferir com a chave do nome do arquivo, limite de 20 MB por arquivo, e
resumo, evento e cópia do Portal aparecem com status próprio.

## Extensão (web/extensao/)

Carregue em chrome://extensions com "Modo do desenvolvedor" ativado, usando
"Carregar sem compactação" e apontando para web/extensao/. Para o botão
Portal do site funcionar, ative também "Permitir acesso a URLs de arquivo"
na página da extensão (vale para o site aberto em file://; em
pradonfe.joaolds.xyz.br a ponte já é injetada pelo endereço).

Uso: pelo popup, cole a chave e abra a consulta NF-e (ou o portal CT-e); ou
direto do site, pelo botão Portal da consulta. A extensão:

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
- A prévia de DANFE é para conferência, marcada PRÉVIA INTERNA em cada
  página; não é documento fiscal. DACTE fora do experimento.
- O download é renomeado com a chave atual guardada pela extensão; um
  download manual no Portal com outra chave em uso pode receber o nome
  errado. O site marca o arquivo quando o Id diverge do nome.
- A consulta do site não consulta a SEFAZ: é acervo local ou Portal.
- Branch de experimento: nada aqui altera o app em src/.

## Releases da extensão

O cabeçalho do site tem o botão "Baixar extensão", que leva para as Releases
do repositório. O pacote é montado por workflow: ele compacta web/extensao em
prado-nfe-extensao-1.0.0.zip e publica a release de tag extensao-v1.0.0.

O workflow está pronto em .github/extensao-release.yml, fora de
.github/workflows/ porque o conector usado para fazer commit não tem o escopo
workflow (403 nesse caminho). Para ativar, mova o arquivo para
.github/workflows/extensao.yml pelo editor do GitHub e faça o commit. Depois
disso ele roda sozinho a cada push que toque em web/extensao/**, ou pelo
botão "Run workflow". O zip mantém manifest.json na raiz: extraia e carregue
a pasta em chrome://extensions.
