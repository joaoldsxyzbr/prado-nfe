'use strict';

// Content script do Portal da SEFAZ: preenche a chave no campo da consulta e,
// na página da NF-e, clica em "Download do documento". As condições de
// detecção são as mesmas do portal-download.js do app: cabeçalho "Dados da
// NF-e" único, rótulo "Chave de acesso" com a chave consultada e um único
// botão de download habilitado. O captcha e o confirm() ficam com a pessoa.

const PADRAO_CAMPO = "input[id*='txtChaveAcesso'],input[name*='txtChaveAcesso']";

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

function aoCarregar() {
  if (window.top !== window) return;
  chrome.storage.local.get(['prado:chave'], dados => {
    const chave = dados['prado:chave'] || '';
    if (!PradoChave.valida(chave)) return;
    preencher(chave).then(preenchido => {
      if (preenchido) return; // captcha e Continuar ficam com a pessoa
      // Download automático só para NF-e, como no app.
      if (PradoChave.ehCTe(chave)) return;
      if (location.origin !== 'https://www.nfe.fazenda.gov.br') return;
      if (sessionStorage.getItem('prado:download') === chave) return;
      const botao = acharDownload(chave);
      if (botao) {
        sessionStorage.setItem('prado:download', chave);
        botao.click(); // o confirm() do Portal aparece; a pessoa confirma
      }
    });
  });
}

aoCarregar();
