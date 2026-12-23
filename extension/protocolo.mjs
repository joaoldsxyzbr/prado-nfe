'use strict';

export const ORIGEM_PERMITIDA = 'https://pradonfe.joaolds.xyz.br';
export const ORIGEM_PORTAL = 'https://www.nfe.fazenda.gov.br';
export const URL_PORTAL = `${ORIGEM_PORTAL}/portal/consultaRecaptcha.aspx?tipoConsulta=completa`;
export const VERSAO_EXTENSAO = '1.0.0';
export const VALIDADA_PORTAL = false;
export const MAXIMO_CHAVES_LOTE = 10;
export const INTERVALO_CONSULTAS_MS = 10_000;
export const TAMANHO_MAXIMO_XML = 5 * 1024 * 1024;
export const CAMINHOS_OFICIAIS = ['/portal/', '/arearestrita/'];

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

export function respostaStatus() {
  return {
    tipo: 'status',
    versao: VERSAO_EXTENSAO,
    implementada: true,
    consultaReal: VALIDADA_PORTAL,
    validadaPortal: VALIDADA_PORTAL
  };
}

export function tratarMensagemExterna(
  mensagem,
  remetente,
  sendResponse,
  controlador = null
) {
  if (origemDoRemetente(remetente) !== ORIGEM_PERMITIDA) {
    return false;
  }

  if (mensagem?.tipo === 'status') {
    sendResponse(respostaStatus());
    return false;
  }

  if (!controlador) {
    sendResponse({ tipo: 'erro', mensagem: 'Mensagem não reconhecida.' });
    return false;
  }

  controlador.despacharExterna(mensagem).then(sendResponse).catch(() => {
    sendResponse({
      tipo: 'erro',
      codigo: 'ERRO_OPERACAO',
      mensagem: 'Não foi possível concluir a operação. Recarregue a extensão e tente novamente.'
    });
  });
  return true;
}
