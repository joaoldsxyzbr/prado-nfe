'use strict';

// Service worker: serve dois caminhos. O primeiro é o do app: renomeia o
// download do Portal para Prado/Portal/(chave).xml. O segundo é o da página:
// guarda o XML capturado (pela própria página da consulta ou pelo endereço do
// download) e entrega ao site, que não tem acesso ao disco nem ao cookie do
// Portal. A validação de conteúdo é a mesma do site: raiz de NF-e/CT-e, chave
// presente no texto e teto de tamanho.

const HOSTS = ['nfe.fazenda.gov.br', 'www.nfe.fazenda.gov.br',
  'cte.fazenda.gov.br', 'www.cte.fazenda.gov.br'];
const LIMITE = 5 * 1024 * 1024;
const RAIZ = /<(nfeProc|NFe|cteProc|CTe)[\s>]/;

// Mesma regra de chave.js (DV módulo 11); repetida aqui porque o service
// worker não compartilha o escopo dos content scripts.
function validaChave(c) {
  if (!/^\d{44}$/.test(c)) return false;
  let peso = 2, soma = 0;
  for (let i = 42; i >= 0; i--) {
    soma += Number(c[i]) * peso;
    peso = peso === 9 ? 2 : peso + 1;
  }
  const dv = 11 - (soma % 11);
  return (dv >= 10 ? 0 : dv) === Number(c[43]);
}

function enderecoOficial(url) {
  try {
    const u = new URL(url);
    return u.protocol === 'https:' && !u.username && !u.password &&
      (u.port === '' || u.port === '443') && HOSTS.includes(u.hostname);
  } catch (e) {
    return false;
  }
}

async function guardar(chave, texto, origem) {
  if (!validaChave(chave) || typeof texto !== 'string') return false;
  if (texto.length < 200 || texto.length > LIMITE) return false;
  if (!RAIZ.test(texto.slice(0, 4000)) || !texto.includes(chave)) return false;
  await chrome.storage.local.set({
    'prado:xml': { chave: chave, texto: texto, origem: origem, quando: Date.now(), bytes: texto.length }
  });
  avisar();
  return true;
}

async function avisar() {
  try {
    const abas = await chrome.tabs.query({});
    for (const aba of abas) {
      if (aba.id) chrome.tabs.sendMessage(aba.id, { tipo: 'prado:xml' }).catch(function () {});
    }
  } catch (e) { /* sem aba aberta para avisar */ }
}

async function capturar(url, chave) {
  try {
    const resposta = await fetch(url, { credentials: 'include' });
    if (!resposta.ok) return false;
    return await guardar(chave, await resposta.text(), 'download');
  } catch (e) {
    return false;
  }
}

let chaveAtual = null;
chrome.storage.onChanged.addListener(function (mudancas, area) {
  if (area === 'local' && 'prado:chave' in mudancas) {
    chaveAtual = mudancas['prado:chave'].newValue || null;
  }
});
chrome.storage.local.get('prado:chave').then(function (dados) {
  chaveAtual = dados['prado:chave'] || null;
});

chrome.downloads.onDeterminingFilename.addListener(function (item, suggest) {
  const origem = item.finalUrl || item.url;
  if (chaveAtual && validaChave(chaveAtual) && enderecoOficial(origem)) {
    suggest({ filename: 'Prado/Portal/' + chaveAtual + '.xml', conflictAction: 'overwrite' });
    capturar(origem, chaveAtual);
    return;
  }
  suggest();
});

chrome.runtime.onMessage.addListener(function (mensagem, remetente, responder) {
  if (!mensagem || typeof mensagem.tipo !== 'string') return;

  if (mensagem.tipo === 'prado:abrir' && enderecoOficial(mensagem.url)) {
    chrome.tabs.create({ url: mensagem.url });
    return;
  }

  if (mensagem.tipo === 'prado:xml' && remetente && remetente.tab) {
    guardar(String(mensagem.chave || ''), String(mensagem.texto || ''), 'pagina')
      .then(function (ok) { responder({ ok: ok }); });
    return true;
  }

  if (mensagem.tipo === 'prado:ler-xml') {
    chrome.storage.local.get('prado:xml').then(function (dados) {
      responder(dados['prado:xml'] || null);
    });
    return true;
  }
});
