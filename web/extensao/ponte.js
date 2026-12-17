'use strict';

// Ponte entre o site (arquivo local ou pradonfe.joaolds.xyz.br) e a extensão.
// Regras:
// 1. Anuncio de presença acontece UMA vez, no carregamento. Nunca dentro de
//    handler — anunciar em resposta a um pedido do site faz o site pedir de
//    novo e a extensão reanunciar, sem fim (travou o navegador na 2.0.0).
// 2. Todo postMessage recebido é conferido contra event.origin ===
//    location.origin: em file:// ambos são "null"; em https batem. Página
//    maliciosa não consegue forjar a origem.

function avisar(xml) {
  window.postMessage({ tipo: 'prado:xml', xml: xml || null }, location.origin || '*');
}

function origemConfere(evento) {
  // file:// tem origin "null" tanto no evento quanto em location.
  return evento.origin === location.origin;
}

window.addEventListener('message', function (evento) {
  if (evento.source !== window || !origemConfere(evento)) return;
  const pedido = evento.data;
  if (!pedido || typeof pedido.tipo !== 'string') return;

  if (pedido.tipo === 'prado:abrir-portal') {
    const chave = String(pedido.chave || '');
    if (!PradoChave.valida(chave)) return;
    chrome.storage.local.set({ 'prado:chave': chave }, function () {
      chrome.runtime.sendMessage({ tipo: 'prado:abrir', url: String(pedido.url || '') });
    });
    return;
  }

  if (pedido.tipo === 'prado:ler-xml') {
    // Só responde. Nunca reanuncia presença aqui.
    chrome.runtime.sendMessage({ tipo: 'prado:ler-xml' }, function (xml) {
      avisar(xml);
    });
  }
});

chrome.runtime.onMessage.addListener(function (mensagem) {
  if (!mensagem || typeof mensagem.tipo !== 'string') return;
  if (mensagem.tipo === 'prado:falha') {
    chrome.storage.local.get('prado:falha', function (dados) {
      window.postMessage({ tipo: 'prado:falha', falha: dados['prado:falha'] || null },
        location.origin || '*');
    });
  }
  if (mensagem.tipo === 'prado:xml') {
    chrome.runtime.sendMessage({ tipo: 'prado:ler-xml' }, function (xml) {
      if (xml) avisar(xml);
    });
  }
});

// Presença anunciada uma única vez, com o XML que já existir em mãos.
window.postMessage({ tipo: 'prado:extensao' }, location.origin || '*');
chrome.runtime.sendMessage({ tipo: 'prado:ler-xml' }, function (xml) {
  if (xml) avisar(xml);
});
