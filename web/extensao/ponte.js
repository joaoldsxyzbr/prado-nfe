'use strict';

// Ponte entre o site (arquivo local ou pradonfe.joaolds.xyz.br) e a extensão:
// o site pede para abrir o Portal com uma chave preenchida, pede o XML capturado
// e recebe avisos de falha. Só aceita mensagens da própria janela; a URL é
// validada de novo no service worker.

function avisar(xml) {
  window.postMessage({ tipo: 'prado:xml', xml: xml || null }, '*');
}

window.addEventListener('message', function (evento) {
  if (evento.source !== window) return;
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
    window.postMessage({ tipo: 'prado:extensao' }, '*');
    chrome.runtime.sendMessage({ tipo: 'prado:ler-xml' }, function (xml) {
      avisar(xml);
    });
  }
});

chrome.runtime.onMessage.addListener(function (mensagem) {
  if (!mensagem || typeof mensagem.tipo !== 'string') return;
  if (mensagem.tipo === 'prado:falha') {
    chrome.storage.local.get('prado:falha', function (dados) {
      window.postMessage({ tipo: 'prado:falha', falha: dados['prado:falha'] || null }, '*');
    });
  }
  if (mensagem.tipo === 'prado:xml') {
    chrome.runtime.sendMessage({ tipo: 'prado:ler-xml' }, function (xml) {
      if (xml) avisar(xml);
    });
  }
});

// Avisa o site que a extensão está disponível e entrega o XML já capturado.
window.postMessage({ tipo: 'prado:extensao' }, '*');
chrome.runtime.sendMessage({ tipo: 'prado:ler-xml' }, function (xml) {
  if (xml) avisar(xml);
});
