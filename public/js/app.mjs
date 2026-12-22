'use strict';

import { verificarExtensao } from './extensao.mjs';

export function mensagemConexaoSucesso({ versao, consultaReal }) {
  const mensagem = `Extensão v${versao} conectada.`;
  return consultaReal
    ? mensagem
    : `${mensagem} A consulta real ainda não está implementada.`;
}

export async function conectarPelaInterface({ botao, status, runtime }) {
  botao.disabled = true;
  status.textContent = 'Conectando à extensão...';

  try {
    const resultado = await verificarExtensao({ runtime });
    status.textContent = mensagemConexaoSucesso(resultado);
    return resultado;
  } catch (erro) {
    status.textContent = erro instanceof Error
      ? erro.message
      : 'Não foi possível conectar à extensão.';
    return null;
  } finally {
    botao.disabled = false;
  }
}

if (typeof document !== 'undefined') {
  const botao = document.querySelector('#iniciar');
  const status = document.querySelector('#status');

  botao.addEventListener('click', () => {
    void conectarPelaInterface({ botao, status });
  });
}
