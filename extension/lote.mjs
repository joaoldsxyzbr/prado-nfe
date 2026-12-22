'use strict';

const TRANSICOES = {
  iniciar: { pendente: 'processando' },
  captcha_solicitado: { processando: 'aguardando_captcha' },
  captcha_resolvido: { aguardando_captcha: 'processando' },
  sucesso: { processando: 'concluida' },
  erro: { processando: 'erro' },
  repetir: { erro: 'pendente' }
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
  }
  if (evento === 'iniciar' || evento === 'repetir' || evento === 'sucesso') {
    proximo.erro = null;
  }

  return proximo;
}

export function proximoPendente(itens) {
  return itens.findIndex(item => item.status === 'pendente');
}
