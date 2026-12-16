'use strict';

// Ponte entre o site (aberto em file://) e a extensão: o site pede para abrir
// o Portal com uma chave preenchida. Exige "Permitir acesso a URLs de arquivo"
// ativado na página da extensão (chrome://extensions). Só aceita mensagens da
// própria janela; a URL é validada de novo no service worker.

window.addEventListener('message', function (evento) {
  if (evento.source !== window) return;
  const pedido = evento.data;
  if (!pedido || pedido.tipo !== 'prado:abrir-portal') return;
  const chave = String(pedido.chave || '');
  if (!PradoChave.valida(chave)) return;
  chrome.storage.local.set({ 'prado:chave': chave }, function () {
    chrome.runtime.sendMessage({ tipo: 'prado:abrir', url: String(pedido.url || '') });
  });
});

// Avisa o site que a extensão está disponível nesta página.
window.postMessage({ tipo: 'prado:extensao' }, '*');
