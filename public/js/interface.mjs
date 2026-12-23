'use strict';

import { renderizarDanfe } from './danfe.mjs';

export const ROTULOS_STATUS = {
  pendente: 'Pendente',
  processando: 'Processando',
  aguardando_captcha: 'Aguardando captcha',
  concluida: 'Concluída',
  invalida: 'Inválida',
  erro: 'Erro'
};

const ROTULO_DESCONHECIDO = 'Desconhecido';

export function rotuloDeStatus(status) {
  return Object.hasOwn(ROTULOS_STATUS, status)
    ? ROTULOS_STATUS[status]
    : ROTULO_DESCONHECIDO;
}

function classeDeStatus(status) {
  return Object.hasOwn(ROTULOS_STATUS, status) ? status : 'desconhecido';
}

function criarElemento(document, tagName, className, texto) {
  const elemento = document.createElement(tagName);
  if (className) {
    elemento.className = className;
  }
  if (texto !== undefined && texto !== null) {
    elemento.textContent = String(texto);
  }
  return elemento;
}

function renderizarItem(document, item, aoBaixarXml) {
  const status = typeof item?.status === 'string' ? item.status : '';
  const elemento = criarElemento(document, 'li', `item item-${classeDeStatus(status)}`);

  elemento.appendChild(
    criarElemento(document, 'p', 'item-chave', `Chave: ${item?.chave ?? ''}`)
  );
  elemento.appendChild(
    criarElemento(document, 'p', 'item-status', rotuloDeStatus(status))
  );

  if (item?.detalhe) {
    elemento.appendChild(criarElemento(document, 'p', 'item-detalhe', item.detalhe));
  }
  if (item?.erro) {
    elemento.appendChild(criarElemento(document, 'p', 'item-erro', item.erro));
  }

  if (item?.dadosDanfe) {
    const containerDanfe = criarElemento(document, 'div', 'item-danfe');
    renderizarDanfe(containerDanfe, item.dadosDanfe, { document });
    elemento.appendChild(containerDanfe);
  }

  const xmlDisponivel = typeof item?.xml === 'string' && item.xml.length > 0;
  if (xmlDisponivel && status === 'concluida') {
    const botao = criarElemento(document, 'button', 'item-baixar-xml', 'Baixar XML');
    botao.setAttribute('type', 'button');
    botao.addEventListener('click', () => {
      void aoBaixarXml(item);
    });
    elemento.appendChild(botao);
  }

  return elemento;
}

export function renderizarLote(container, itens, {
  document = globalThis.document,
  aoBaixarXml = () => {}
} = {}) {
  if (!container || !document) {
    throw new Error('Container da lista de resultados não disponível.');
  }

  container.replaceChildren();
  const lista = criarElemento(document, 'ul', 'lote');
  lista.setAttribute('aria-live', 'polite');
  for (const item of Array.isArray(itens) ? itens : []) {
    lista.appendChild(renderizarItem(document, item, aoBaixarXml));
  }
  container.appendChild(lista);
  return container;
}

export function baixarXml(item, {
  document = globalThis.document,
  urlApi = globalThis.URL,
  BlobClass = globalThis.Blob,
  agendar = globalThis.setTimeout
} = {}) {
  if (!item || typeof item.xml !== 'string' || item.xml.length === 0) {
    throw new Error('XML não disponível para download.');
  }
  if (!document || typeof document.createElement !== 'function' || !document.body) {
    throw new Error('Documento não disponível para o download do XML.');
  }

  const nome = `NFe-${item.chave}.xml`;
  const blob = new BlobClass([item.xml], { type: 'application/xml;charset=utf-8' });
  const url = urlApi.createObjectURL(blob);

  try {
    const ancora = document.createElement('a');
    ancora.href = url;
    ancora.download = nome;
    document.body.appendChild(ancora);
    try {
      ancora.click();
    } finally {
      ancora.remove();
    }
  } finally {
    agendar(() => urlApi.revokeObjectURL(url), 1000);
  }

  return nome;
}
