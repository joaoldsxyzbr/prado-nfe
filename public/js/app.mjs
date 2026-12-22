'use strict';

export function mensagemInicioPendente() {
  return 'A conexão com a extensão ainda não foi configurada.';
}

if (typeof document !== 'undefined') {
  const botao = document.querySelector('#iniciar');
  const status = document.querySelector('#status');

  botao.addEventListener('click', () => {
    status.textContent = mensagemInicioPendente();
  });
}
