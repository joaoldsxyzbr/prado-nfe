'use strict';

// Ponte entre o site (arquivo local ou pradonfe.joaolds.xyz.br) e a extensão.
// Regra anti-loop: o anuncio de presença acontece UMA vez, no carregamento.
// O handler de leitura so responde — nunca reanuncia, senão o site responde
// pedindo o XML de novo e a extensao responde reanunciando, sem fim (foi isso
// que travou o navegador na 2.0.0).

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
    // So responde. Nao anuncia presenca aqui.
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

// Presenca anunciada uma unica vez, com o XML que ja existir em maos.
window.postMessage({ tipo: 'prado:extensao' }, '*');
chrome.runtime.sendMessage({ tipo: 'prado:ler-xml' }, function (xml) {
  if (xml) avisar(xml);
});
