'use strict';

export const ORIGEM_PERMITIDA = 'https://pradonfe.joaolds.xyz.br';
export const VERSAO_EXTENSAO = '0.0.2';

export function origemDoRemetente(remetente) {
  if (typeof remetente?.origin === 'string') {
    return remetente.origin;
  }

  if (typeof remetente?.url !== 'string') {
    return '';
  }

  try {
    return new URL(remetente.url).origin;
  } catch {
    return '';
  }
}

export function tratarMensagemExterna(mensagem, remetente, sendResponse) {
  if (origemDoRemetente(remetente) !== ORIGEM_PERMITIDA) {
    return;
  }

  if (mensagem?.tipo === 'status') {
    sendResponse({
      tipo: 'status',
      versao: VERSAO_EXTENSAO,
      consultaReal: false
    });
    return;
  }

  sendResponse({
    tipo: 'erro',
    mensagem: 'Mensagem não reconhecida.'
  });
}
