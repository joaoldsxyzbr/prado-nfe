export const NS_NFE = 'http://www.portalfiscal.inf.br/nfe';
export const CHAVE_FICTICIA = '42250249337791000139550010000012161586968759';
export const OUTRA_CHAVE_FICTICIA = '42250249337791000139550010000012161586968767';

export class NoFalso {
  constructor(localName = '', {
    namespaceURI = NS_NFE,
    nodeType = 1,
    attributes = {},
    textContent = ''
  } = {}) {
    this.localName = localName;
    this.nodeName = localName;
    this.namespaceURI = namespaceURI;
    this.nodeType = nodeType;
    this.attributes = { ...attributes };
    this.textContent = textContent;
    this.childNodes = [];
    this.parentNode = null;
    this.className = '';
    this.listeners = new Map();
    this.clicado = false;
  }

  appendChild(filho) {
    filho.parentNode = this;
    this.childNodes.push(filho);
    return filho;
  }

  append(...filhos) {
    for (const filho of filhos) {
      this.appendChild(filho);
    }
  }

  replaceChildren(...filhos) {
    this.childNodes = [];
    this.append(...filhos);
  }

  getAttribute(nome) {
    return Object.hasOwn(this.attributes, nome) ? this.attributes[nome] : null;
  }

  setAttribute(nome, valor) {
    this.attributes[nome] = String(valor);
  }

  addEventListener(tipo, callback) {
    const callbacks = this.listeners.get(tipo) || [];
    callbacks.push(callback);
    this.listeners.set(tipo, callbacks);
  }

  remove() {
    if (!this.parentNode) return;
    const indice = this.parentNode.childNodes.indexOf(this);
    if (indice >= 0) this.parentNode.childNodes.splice(indice, 1);
    this.parentNode = null;
  }

  click() {
    this.clicado = true;
    for (const callback of this.listeners.get('click') || []) {
      callback({ target: this });
    }
  }

  contains(alvo) {
    if (alvo === this) return true;
    return this.childNodes.some(filho => filho.contains?.(alvo));
  }
}

export function elemento(nome, conteudo = '', {
  namespace = NS_NFE,
  attributes = {}
} = {}) {
  const no = new NoFalso(nome, { namespaceURI: namespace, attributes });
  if (Array.isArray(conteudo)) {
    no.append(...conteudo);
  } else {
    no.textContent = String(conteudo);
  }
  return no;
}

export function criarDocumentoNfe({
  chave = CHAVE_FICTICIA,
  chaveProtocolo = chave,
  cStat = '100',
  nomeRaiz = 'nfeProc',
  namespace = NS_NFE,
  quantidadeProdutos,
  descricao = 'Produto fictício',
  descricoes = null,
  nomeEmitente = 'Empresa Fictícia'
} = {}) {
  const ide = elemento('ide', [
    elemento('nNF', '123'),
    elemento('serie', '1'),
    elemento('dhEmi', '2026-01-02T10:00:00-03:00'),
    elemento('natOp', 'Venda fictícia'),
    elemento('tpAmb', '2')
  ], { namespace });
  const emit = elemento('emit', [
    elemento('CNPJ', '00000000000000'),
    elemento('xNome', nomeEmitente),
    elemento('xFant', 'Fictícia'),
    elemento('IE', '000000'),
    elemento('enderEmit', [
      elemento('xLgr', 'Rua Fictícia'),
      elemento('nro', '100'),
      elemento('xBairro', 'Centro'),
      elemento('xMun', 'Cidade Fictícia'),
      elemento('UF', 'SP'),
      elemento('CEP', '00000000')
    ], { namespace })
  ], { namespace });
  const dest = elemento('dest', [
    elemento('CPF', '00000000000'),
    elemento('xNome', 'Destinatário Fictício'),
    elemento('enderDest', [
      elemento('xLgr', 'Avenida Fictícia'),
      elemento('nro', '200'),
      elemento('xBairro', 'Bairro Fictício'),
      elemento('xMun', 'Cidade Fictícia'),
      elemento('UF', 'SP'),
      elemento('CEP', '00000000')
    ], { namespace })
  ], { namespace });
  const detalhes = Array.from({ length: quantidadeProdutos ?? descricoes?.length ?? 1 }, (_, indice) =>
    elemento('det', [
      elemento('prod', [
        elemento('cProd', `ITEM-${indice + 1}`),
        elemento('xProd', descricoes?.[indice] ?? descricao),
        elemento('NCM', '00000000'),
        elemento('CFOP', '5102'),
        elemento('uCom', 'UN'),
        elemento('qCom', '1.0000'),
        elemento('vUnCom', '100.00'),
        elemento('vProd', '100.00')
      ], { namespace }),
      elemento('imposto', [elemento('vTotTrib', '10.00')], { namespace })
    ], { namespace, attributes: { nItem: String(indice + 1) } })
  );
  const total = elemento('total', [
    elemento('ICMSTot', [
      elemento('vBC', '100.00'),
      elemento('vICMS', '18.00'),
      elemento('vProd', '100.00'),
      elemento('vFrete', '0.00'),
      elemento('vDesc', '0.00'),
      elemento('vST', '0.00'),
      elemento('vPIS', '1.65'),
      elemento('vCOFINS', '7.60'),
      elemento('vNF', '100.00'),
      elemento('vTotTrib', '10.00')
    ], { namespace })
  ], { namespace });
  const infNFe = elemento('infNFe', [
    ide,
    emit,
    dest,
    ...detalhes,
    total
  ], { namespace, attributes: { Id: `NFe${chave}` } });
  const nfe = elemento('NFe', [infNFe], { namespace });
  const infProt = elemento('infProt', [
    elemento('chNFe', chaveProtocolo),
    elemento('cStat', cStat),
    elemento('xMotivo', 'Autorizado o uso da NF-e fictícia'),
    elemento('nProt', '000000000000000'),
    elemento('dhRecbto', '2026-01-02T10:00:01-03:00')
  ], { namespace });
  const protNFe = elemento('protNFe', [infProt], { namespace });
  const raiz = nomeRaiz === 'NFe'
    ? nfe
    : elemento(nomeRaiz, [nfe, protNFe], { namespace });

  return {
    nodeType: 9,
    nodeName: '#document',
    localName: '',
    childNodes: [raiz],
    documentElement: raiz
  };
}

export function parserPara(documento) {
  return class ParserFalso {
    parseFromString() {
      return documento;
    }
  };
}

export function criarDocumentoParserError() {
  const raiz = elemento('parsererror', 'XML malformado', {
    namespace: 'http://www.mozilla.org/newlayout/xml/parsererror.xml'
  });
  return {
    nodeType: 9,
    nodeName: '#document',
    localName: '',
    childNodes: [raiz],
    documentElement: raiz
  };
}

export function criarDocumentoHtml() {
  return {
    body: new NoFalso('body', { namespaceURI: null }),
    createElement(tagName) {
      return new NoFalso(tagName, { namespaceURI: null });
    }
  };
}

export function percorrerNos(raiz) {
  const nos = [];
  const pilha = [raiz];
  while (pilha.length > 0) {
    const no = pilha.pop();
    if (!no) continue;
    nos.push(no);
    for (let indice = no.childNodes.length - 1; indice >= 0; indice -= 1) {
      pilha.push(no.childNodes[indice]);
    }
  }
  return nos;
}
