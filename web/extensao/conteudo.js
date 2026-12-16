'use strict';

// Content script do Portal da SEFAZ. Só lê: preenche a chave no campo da
// consulta e, na página da NF-e, busca o XML no endereço do próprio botão
// "Download do documento", na sessão do Portal, e entrega o texto ao site.
// Não clica e não baixa arquivo. O clique anterior abria uma aba nova por
// download, porque cada aba nascia com sessionStorage vazio e clicava de novo:
// era isso que enchia disco e travava a máquina. O captcha e o confirm() do
// Portal ficam com a pessoa.

const PADRAO_CAMPO = "input[id*='txtChaveAcesso'],input[name*='txtChaveAcesso']";
const LIMITE = 5 * 1024 * 1024;

const normaliza = s => String(s || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '')
  .replace(/\s+/g, ' ').trim().toLowerCase();

const visivel = e => e instanceof HTMLElement && e.getClientRects().length > 0 &&
  getComputedStyle(e).visibility === 'visible' && !e.closest("[hidden],[aria-hidden='true']");

async function preencher(chave) {
  const campo = Array.from(document.querySelectorAll(PADRAO_CAMPO)).find(visivel);
  if (!campo || campo.value) return false;
  campo.value = chave;
  campo.dispatchEvent(new Event('input', { bubbles: true }));
  campo.dispatchEvent(new Event('change', { bubbles: true }));
  return campo.value === chave;
}

function acharDownload(chave) {
  const exatos = (seletor, filtro) => Array.from(document.querySelectorAll(seletor))
    .filter(e => visivel(e) && filtro(normaliza(e.innerText)));
  const cabecalhos = exatos('h1,h2,h3,h4,legend,label,span,a,div,td,strong,b',
    t => /^dados da nf-?e$/.test(t))
    .filter(e => !Array.from(e.children).some(c => /^dados da nf-?e$/.test(normaliza(c.innerText))));
  if (cabecalhos.length !== 1) return null;
  const rotulos = exatos('label,span,td,strong,b,div,dt', t => /^chave de acesso:?$/.test(t))
    .filter(e => !Array.from(e.children).some(c => /^chave de acesso:?$/.test(normaliza(c.innerText))));
  if (rotulos.length !== 1) return null;
  const lerChave = e => {
    if (!visivel(e)) return '';
    const t = (e.innerText || '').trim();
    return /^[0-9 .\u00a0\r\n\t]+$/.test(t) ? t.replace(/[^0-9]/g, '') : '';
  };
  const rotulo = rotulos[0];
  const vizinhos = new Set([rotulo.nextElementSibling,
    rotulo.parentElement ? rotulo.parentElement.nextElementSibling : null]);
  const chaves = Array.from(vizinhos).filter(e => e && lerChave(e).length === 44);
  if (chaves.length !== 1 || lerChave(chaves[0]) !== chave) return null;
  const controles = nome => Array.from(
    document.querySelectorAll('button,input[type=button],input[type=submit],a'))
    .filter(e => visivel(e) && !e.matches(':disabled') && e.getAttribute('aria-disabled') !== 'true' &&
      normaliza(e instanceof HTMLInputElement ? e.value : e.innerText).replace(/\s*\*$/, '') === nome);
  if (controles('nova consulta').length !== 1) return null;
  const download = controles('download do documento');
  if (download.length !== 1) return null;
  const link = download[0];
  if (link instanceof HTMLAnchorElement && link.hasAttribute('href')) {
    const href = link.getAttribute('href').trim();
    if (!href.startsWith('#') && !href.startsWith('javascript:') &&
      new URL(href, location.href).origin !== location.origin) return null;
  }
  return link;
}

// Uma tentativa por chave a cada 30 s, para não repetir busca em navegação
// que recarrega a mesma página.
async function podeTentar(chave) {
  const k = 'prado:tentativa:' + chave;
  const dados = await chrome.storage.session.get(k);
  const agora = Date.now();
  if (agora - (dados[k] || 0) < 30000) return false;
  await chrome.storage.session.set({ [k]: agora });
  return true;
}

async function capturar(link, chave) {
  if (!(link instanceof HTMLAnchorElement)) return 'sem-href';
  const href = (link.getAttribute('href') || '').trim();
  if (!href || href.startsWith('#') || href.startsWith('javascript:')) return 'sem-href';
  let url;
  try { url = new URL(href, location.href); } catch (e) { return 'sem-href'; }
  if (url.origin !== location.origin) return 'sem-href';
  try {
    const resposta = await fetch(url.href, { credentials: 'include' });
    if (!resposta.ok) return 'http-' + resposta.status;
    const texto = await resposta.text();
    if (texto.length > LIMITE) return 'grande';
    const retorno = await chrome.runtime.sendMessage({ tipo: 'prado:xml', chave: chave, texto: texto });
    if (retorno && retorno.ok) return 'ok';
    return 'recusado';
  } catch (e) {
    return 'erro';
  }
}

async function aoCarregar() {
  if (window.top !== window) return;
  const dados = await chrome.storage.local.get(['prado:chave']);
  const chave = dados['prado:chave'] || '';
  if (!PradoChave.valida(chave)) return;
  if (await preencher(chave)) return;
  if (PradoChave.ehCTe(chave)) return;
  if (location.origin !== 'https://www.nfe.fazenda.gov.br') return;
  const botao = acharDownload(chave);
  if (!botao) return;
  if (!(await podeTentar(chave))) return;
  const resultado = await capturar(botao, chave);
  if (resultado !== 'ok') {
    chrome.runtime.sendMessage({ tipo: 'prado:falha', chave: chave, motivo: resultado });
  }
}

aoCarregar();
