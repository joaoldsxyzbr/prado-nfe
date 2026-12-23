'use strict';

export const TAMANHO_MAXIMO_XML = 5 * 1024 * 1024;
export const NF_E_NAMESPACE = 'http://www.portalfiscal.inf.br/nfe';

const ERRO_GENERICO = 'O XML oficial é inválido ou não pertence à chave consultada.';

export function nomeLocal(no) {
  return String(no?.localName || no?.nodeName || '').split(':').pop();
}

export function elementosDescendentes(raiz, nome) {
  if (!raiz) {
    return [];
  }

  const encontrados = [];
  const pilha = [raiz];
  while (pilha.length > 0) {
    const no = pilha.pop();
    const corresponde = nome === '*' || nomeLocal(no) === nome;
    if (corresponde && (no === raiz || no.nodeType === 1)) {
      encontrados.push(no);
    }

    const filhos = Array.from(no?.childNodes || [])
      .filter(filho => filho.nodeType === 1);
    for (let indice = filhos.length - 1; indice >= 0; indice -= 1) {
      pilha.push(filhos[indice]);
    }
  }
  return encontrados;
}

export function elementosFilhos(raiz, nome) {
  return Array.from(raiz?.childNodes || []).filter(
    no => no.nodeType === 1 && nomeLocal(no) === nome
  );
}

export function primeiroFilho(raiz, nome) {
  return elementosFilhos(raiz, nome)[0] || null;
}

export function textoFilho(raiz, nome) {
  const elemento = primeiroFilho(raiz, nome);
  return elemento ? String(elemento.textContent || '').trim() : '';
}

export function textoCaminho(raiz, caminho) {
  let atual = raiz;
  for (const nome of caminho) {
    atual = primeiroFilho(atual, nome);
    if (!atual) {
      return '';
    }
  }
  return String(atual.textContent || '').trim();
}

function resultadoErro(erro) {
  return { valido: false, erro, documento: null, chave: '' };
}

export function validarXmlNfe({
  xml,
  chaveEsperada,
  Parser = globalThis.DOMParser
} = {}) {
  if (typeof xml !== 'string' || !xml.trim()) {
    return resultadoErro('O download não contém um XML válido.');
  }
  if (new TextEncoder().encode(xml).length > TAMANHO_MAXIMO_XML) {
    return resultadoErro('O XML excede o tamanho máximo permitido de 5 MB.');
  }
  if (!/^\d{44}$/.test(String(chaveEsperada || ''))) {
    return resultadoErro('A chave esperada é inválida.');
  }
  if (/<!\s*(?:DOCTYPE|ENTITY)\b/i.test(xml)) {
    return resultadoErro('DTD e entidades XML não são permitidos.');
  }
  if (typeof Parser !== 'function') {
    return resultadoErro('O validador XML do navegador não está disponível.');
  }

  let documento;
  try {
    documento = new Parser().parseFromString(xml, 'application/xml');
  } catch {
    return resultadoErro(ERRO_GENERICO);
  }

  if (!documento?.documentElement) {
    return resultadoErro(ERRO_GENERICO);
  }

  const errosParser = elementosDescendentes(documento, 'parsererror');
  if (errosParser.length > 0) {
    return resultadoErro('O XML está malformado.');
  }

  const raiz = documento.documentElement;
  if (!['NFe', 'nfeProc'].includes(nomeLocal(raiz))) {
    return resultadoErro('O arquivo não é um XML de NF-e.');
  }
  if (raiz.namespaceURI !== NF_E_NAMESPACE) {
    return resultadoErro('O XML está fora do namespace oficial da NF-e.');
  }

  const infinfe = elementosDescendentes(documento, 'infNFe');
  if (infinfe.length !== 1) {
    return resultadoErro('O XML deve conter exatamente uma NF-e.');
  }
  const infNFe = infinfe[0];
  if (infNFe.namespaceURI !== NF_E_NAMESPACE) {
    return resultadoErro('A NF-e está fora do namespace oficial.');
  }

  const id = String(infNFe.getAttribute('Id') || '');
  const correspondencia = /^NFe(\d{44})$/i.exec(id);
  if (!correspondencia) {
    return resultadoErro('O XML não contém uma chave de acesso válida.');
  }
  if (correspondencia[1] !== chaveEsperada) {
    return resultadoErro('O XML pertence a uma chave diferente da consultada.');
  }

  const ide = primeiroFilho(infNFe, 'ide');
  const emit = primeiroFilho(infNFe, 'emit');
  const dest = primeiroFilho(infNFe, 'dest');
  const total = primeiroFilho(infNFe, 'total');
  const icmsTot = primeiroFilho(total, 'ICMSTot');
  const detalhes = elementosFilhos(infNFe, 'det');
  const estruturaObrigatoria = [ide, emit, total, icmsTot];
  if (estruturaObrigatoria.some(elemento => elemento?.namespaceURI !== NF_E_NAMESPACE)
    || (dest && dest.namespaceURI !== NF_E_NAMESPACE)) {
    return resultadoErro('O XML não contém a estrutura fiscal mínima esperada.');
  }
  if (detalhes.length === 0 || detalhes.length > 990
    || detalhes.some(detalhe => {
      const prod = primeiroFilho(detalhe, 'prod');
      return detalhe.namespaceURI !== NF_E_NAMESPACE
        || prod?.namespaceURI !== NF_E_NAMESPACE;
    })) {
    return resultadoErro('O XML deve conter de 1 a 990 produtos com estrutura válida.');
  }

  if (nomeLocal(raiz) !== 'nfeProc') {
    return resultadoErro('O XML deve estar em nfeProc e incluir o protocolo de autorização.');
  }
  const protocolo = elementosDescendentes(documento, 'infProt');
  if (protocolo.length !== 1) {
    return resultadoErro('O pacote da NF-e deve conter exatamente um protocolo.');
  }
  const infProt = protocolo[0];
  const chaveProtocolo = primeiroFilho(infProt, 'chNFe');
  const cStat = primeiroFilho(infProt, 'cStat');
  const motivo = primeiroFilho(infProt, 'xMotivo');
  if (infProt.namespaceURI !== NF_E_NAMESPACE
    || chaveProtocolo?.namespaceURI !== NF_E_NAMESPACE
    || cStat?.namespaceURI !== NF_E_NAMESPACE
    || motivo?.namespaceURI !== NF_E_NAMESPACE) {
    return resultadoErro('O protocolo está fora do namespace oficial da NF-e.');
  }
  if (String(chaveProtocolo.textContent || '').trim() !== chaveEsperada) {
    return resultadoErro('O protocolo pertence a uma chave diferente da consultada.');
  }
  const codigoStatus = String(cStat.textContent || '').trim();
  if (!['100', '150'].includes(codigoStatus)) {
    return resultadoErro(`A NF-e não está autorizada (cStat ${codigoStatus || 'ausente'}).`);
  }
  if (!String(motivo.textContent || '').trim()) {
    return resultadoErro('O protocolo não informa o motivo da autorização.');
  }

  return {
    valido: true,
    erro: null,
    documento,
    chave: correspondencia[1]
  };
}
