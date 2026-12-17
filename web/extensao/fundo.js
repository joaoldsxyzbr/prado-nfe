'use strict';

// Service worker: valida o XML que a página do Portal leu, guarda e avisa o
// site, que é dono do acervo. Também avisa falhas de captura, para o cartão
// da chave não ficar parado sem explicação. Não baixa arquivo, não grava
// nada em disco. Uma aba por chave a cada 5 s.

const HOSTS = ['nfe.fazenda.gov.br', 'www.nfe.fazenda.gov.br',
  'cte.fazenda.gov.br', 'www.cte.fazenda.gov.br'];
const LIMITE = 5 * 1024 * 1024;
const RAIZ = /<(nfeProc|NFe|cteProc|CTe)[\s>]/;

function validaChave(c) {
  return PradoChave.valida(c);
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
  avisarAbas('prado:xml');
  return true;
}

async function avisarAbas(tipo) {
  try {
    const abas = await chrome.tabs.query({});
    for (const aba of abas) {
      if (aba.id) chrome.tabs.sendMessage(aba.id, { tipo: tipo }).catch(function () {});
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

  if (mensagem.tipo === 'prado:falha') {
    const chave = String(mensagem.chave || '');
    const motivo = String(mensagem.motivo || 'erro');
    if (validaChave(chave)) {
      chrome.storage.local.set({ 'prado:falha': { chave: chave, motivo: motivo, quando: Date.now() } });
      avisarAbas('prado:falha');
    }
    responder({ ok: true });
    return true;
  }

  if (mensagem.tipo === 'prado:ler-xml') {
    chrome.storage.local.get('prado:xml').then(function (dados) {
      responder(dados['prado:xml'] || null);
    });
    return true;
  }
});
