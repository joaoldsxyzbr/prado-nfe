'use strict';

// Service worker: renomeia o download do Portal para Prado/Portal/(chave).xml,
// no mesmo layout de cópia do Portal que o app guarda, e abre as abas pedidas
// pelo site (ponte.js). Só host oficial, https, sem userinfo. A validação de
// conteúdo (HTML, Id, 20 MB) fica no site, no momento de listar o acervo.

const HOSTS = ['nfe.fazenda.gov.br', 'www.nfe.fazenda.gov.br',
  'cte.fazenda.gov.br', 'www.cte.fazenda.gov.br'];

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
    return;
  }
  suggest();
});

// Ponte com o site: abrir a consulta do Portal com a chave já guardada.
chrome.runtime.onMessage.addListener(function (mensagem) {
  if (mensagem && mensagem.tipo === 'prado:abrir' && enderecoOficial(mensagem.url)) {
    chrome.tabs.create({ url: mensagem.url });
  }
});
