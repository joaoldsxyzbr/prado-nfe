'use strict';

// Service worker: guarda o XML que a página capturou e entrega ao site, que é
// dono do acervo. Não baixa arquivo, não renomeia download e não escreve no
// disco: a permissão "downloads" saiu, junto com o listener que renomeava todo
// download do Portal e refazia a busca a cada um.
//
// Uma aba por chave a cada 5 s evita pilha de abas se o site pedir várias vezes.

const HOSTS = ['nfe.fazenda.gov.br', 'www.nfe.fazenda.gov.br',
  'cte.fazenda.gov.br', 'www.cte.fazenda.gov.br'];
const LIMITE = 5 * 1024 * 1024;
const RAIZ = /<(nfeProc|NFe|cteProc|CTe)[\s>]/;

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
  } catch (e) { /* sem aba para avisar */ }
}

const ultimaAbertura = new Map();

chrome.runtime.onMessage.addListener(function (mensagem, remetente, responder) {
  if (!mensagem || typeof mensagem.tipo !== 'string') return;

  if (mensagem.tipo === 'prado:abrir' && enderecoOficial(mensagem.url)) {
    const chave = String(mensagem.chave || '');
    const agora = Date.now();
    const antes = ultimaAbertura.get(chave) || 0;
    if (chave && agora - antes < 5000) {
      responder({ ok: true, repetido: true });
      return true;
    }
    if (chave) ultimaAbertura.set(chave, agora);
    chrome.tabs.create({ url: mensagem.url }, function (aba) {
      responder({ ok: !chrome.runtime.lastError && !!aba });
    });
    return true;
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
