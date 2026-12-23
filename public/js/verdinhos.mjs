'use strict';

const CATALOGO = [
  { codigo: '73457', nome: 'ALFACE CRESPA', apelidos: ['ALFACE'] },
  { codigo: '104128', nome: 'ALFACE LISA', apelidos: ['ALFACE LISA'] },
  { codigo: '104129', nome: 'ALFACE ROXA', apelidos: ['ALFACE ROXA'] },
  { codigo: '30228', nome: 'ALFACE AMERICANA', apelidos: ['ALFACE AMERICANA', 'AMERICANA'] },
  { codigo: '104130', nome: 'ALFAVACA', apelidos: ['ALFAVACA'] },
  { codigo: '104109', nome: 'AGRIAO', apelidos: ['AGRIAO'] },
  { codigo: '104108', nome: 'BROCOLIS', apelidos: ['BROCOLIS'] },
  { codigo: '104106', nome: 'CEBOLINHA', apelidos: ['CEBOLA', 'CEBOLINHA'] },
  { codigo: '104113', nome: 'COENTRO', apelidos: ['COENTRO'] },
  { codigo: '104107', nome: 'COUVE', apelidos: ['COUVE', 'COUVE FOLHA'] },
  { codigo: '104104', nome: 'CHICORIA', apelidos: ['CHICORIA'] },
  { codigo: '104110', nome: 'ESPINAFRE', apelidos: ['ESPINAFRE'] },
  { codigo: '104115', nome: 'HORTELA', apelidos: ['HORTELA'] },
  { codigo: '104114', nome: 'MANJERICAO', apelidos: ['MANJERICAO'] },
  { codigo: '104111', nome: 'RUCULA', apelidos: ['RUCULA'] },
  { codigo: '104112', nome: 'RADITE', apelidos: ['RADITE'] },
  { codigo: '104105', nome: 'SALSINHA', apelidos: ['SALSA', 'SALSINHA'] },
  { codigo: '104144', nome: 'ALECRIM', apelidos: ['ALECRIM'] }
];

const FORNECEDORES = [
  {
    id: 'fernando-klein',
    nome: 'Fernando Klein',
    nomes: ['FERNANDO KLEIN'],
    documentos: []
  },
  {
    id: 'dionisio-koch',
    nome: 'Dionísio Koch',
    nomes: ['DIONISIO', 'DIONISIO KOCH'],
    documentos: []
  }
];

const PREFIXOS = new Set([
  'VERDURA', 'VERDURAS', 'HORTALICA', 'HORTALICAS',
  'FOLHOSO', 'FOLHOSOS', 'FOLHOSA', 'FOLHOSAS'
]);
const TERMOS_IGNORADOS = new Set([
  'HIDROPONICA', 'HIDROPONICO', 'HIDRO', 'ORGANICA', 'ORGANICO', 'COMUM',
  'NACIONAL', 'FRESCA', 'FRESCO', 'MACO', 'MACOS', 'MC', 'MAC', 'UN',
  'UND', 'UNID', 'UNIDADE', 'PE', 'PES', 'CX', 'KG', 'BDJ', 'BANDEJA',
  'PCT', 'PACOTE', 'DZ', 'G', 'P', 'M', 'GG', 'GRANDE', 'PEQUENA',
  'PEQUENO', 'MEDIA', 'MEDIO', 'TIPO', 'EXTRA'
]);
const SUFIXOS_FIRMA = new Set([
  'ME', 'MEI', 'EPP', 'EIRELI', 'LTDA', 'SA', 'PRODUTOR', 'RURAL',
  'CIA', 'FILHO', 'FILHOS'
]);

export function normalizarTexto(valor) {
  return String(valor ?? '')
    .normalize('NFD')
    .replace(/[\u0300-\u036f]/g, '')
    .toUpperCase()
    .replace(/[^A-Z0-9]+/g, ' ')
    .trim()
    .replace(/\s+/g, ' ');
}

const ALIASES = CATALOGO.flatMap(item =>
  [item.nome, ...item.apelidos].map(alias => ({
    alias: normalizarTexto(alias),
    codigo: item.codigo
  }))
).sort((a, b) =>
  b.alias.split(' ').length - a.alias.split(' ').length
  || b.alias.length - a.alias.length
);

function normalizarDescricao(valor) {
  const tokens = normalizarTexto(valor).split(' ').filter(Boolean);
  while (PREFIXOS.has(tokens[0])) {
    tokens.shift();
  }
  return tokens
    .filter(token => !TERMOS_IGNORADOS.has(token) && !/\d/.test(token))
    .join(' ');
}

function normalizarNomeFornecedor(valor) {
  const semDocumentoColado = String(valor ?? '').replace(/\d{11,14}/g, ' ');
  const tokens = normalizarTexto(semDocumentoColado)
    .split(' ')
    .filter(token => token && !['CNPJ', 'CPF'].includes(token) && !/\d/.test(token));
  while (SUFIXOS_FIRMA.has(tokens.at(-1))) {
    tokens.pop();
  }
  return tokens.join(' ');
}

export function buscarCodigoInterno(descricao) {
  const normalizada = normalizarDescricao(descricao);
  if (!normalizada) {
    return '';
  }
  return ALIASES.find(item => item.alias === normalizada)?.codigo || '';
}

export function identificarFornecedorVerdinhos(emitente) {
  const nome = normalizarNomeFornecedor(emitente?.nome);
  const documento = String(emitente?.documento ?? '').replace(/\D/g, '');
  const fornecedor = FORNECEDORES.find(item =>
    item.nomes.includes(nome)
    || (documento && item.documentos.includes(documento))
  );
  return fornecedor ? { id: fornecedor.id, nome: fornecedor.nome } : null;
}

export function aplicarCatalogoVerdinhos(dados) {
  const fornecedor = identificarFornecedorVerdinhos(dados.emitente);
  const produtos = dados.produtos.map(produto => ({
    ...produto,
    codigoInterno: fornecedor ? buscarCodigoInterno(produto.descricao) : ''
  }));
  const comCodigo = produtos.filter(produto => produto.codigoInterno).length;

  return {
    ...dados,
    produtos,
    verdinhos: {
      aplicavel: Boolean(fornecedor),
      fornecedor: fornecedor?.nome || '',
      comCodigo,
      semCodigo: produtos.length - comCodigo
    }
  };
}
