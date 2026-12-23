'use strict';

const TRANSICOES = {
  iniciar: { pendente: 'processando' },
  captcha_solicitado: { processando: 'aguardando_captcha' },
  captcha_resolvido: { aguardando_captcha: 'processando' },
  sucesso: { processando: 'concluida', aguardando_captcha: 'concluida' },
  erro: { processando: 'erro', aguardando_captcha: 'erro' },
  repetir: { erro: 'pendente' },
  cancelar: { processando: 'pendente', aguardando_captcha: 'pendente' }
};

export function transicionarItem(item, evento, detalhe = '') {
  const novoStatus = TRANSICOES[evento]?.[item.status];
  if (!novoStatus) {
    throw new Error(`Transição inválida: ${item.status} + ${evento}`);
  }

  const proximo = { ...item, status: novoStatus };
  if (evento === 'erro') {
    proximo.tentativas = item.tentativas + 1;
    proximo.erro = detalhe;
    proximo.detalhe = '';
  }
  if (['iniciar', 'repetir', 'sucesso', 'cancelar'].includes(evento)) {
    proximo.erro = null;
  }
  if (evento === 'cancelar' || evento === 'repetir') {
    proximo.detalhe = '';
  }
  return proximo;
}

export function aplicarTransicao(item, evento, detalhe = '') {
  return Object.assign(item, transicionarItem(item, evento, detalhe));
}

export function proximoPendente(itens) {
  return itens.findIndex(item => item.status === 'pendente');
}
