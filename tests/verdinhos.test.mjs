import test from 'node:test';
import assert from 'node:assert/strict';
import {
  aplicarCatalogoVerdinhos,
  buscarCodigoInterno,
  identificarFornecedorVerdinhos,
  normalizarTexto
} from '../public/js/verdinhos.mjs';

test('deve_aplicar_o_catalogo_sem_chutar_codigos', () => {
  const casos = [
    ['ALFACE', '73457'],
    ['ALFACE CRESPA', '73457'],
    ['ALFACE LISA', '104128'],
    ['ALFACE ROXA', '104129'],
    ['ALFACE AMERICANA', '30228'],
    ['AMERICANA', '30228'],
    ['ALFAVACA', '104130'],
    ['AGRIAO', '104109'],
    ['BROCOLIS', '104108'],
    ['CEBOLA', '104106'],
    ['CEBOLINHA', '104106'],
    ['COENTRO', '104113'],
    ['COUVE', '104107'],
    ['COUVE FOLHA', '104107'],
    ['CHICORIA', '104104'],
    ['ESPINAFRE', '104110'],
    ['HORTELA', '104115'],
    ['MANJERICAO', '104114'],
    ['RUCULA', '104111'],
    ['RADITE', '104112'],
    ['SALSA', '104105'],
    ['SALSINHA', '104105'],
    ['ALECRIM', '104144']
  ];

  for (const [descricao, codigo] of casos) {
    assert.equal(buscarCodigoInterno(descricao), codigo, descricao);
  }

  assert.equal(buscarCodigoInterno('TOMATE ITALIANO'), '');
  assert.equal(buscarCodigoInterno('CEBOLA ROXA'), '');
});

test('deve_normalizar_prefixos_medidas_e_termos_secundarios', () => {
  assert.equal(normalizarTexto('  Hortaliça folhosa: alface americana orgânica 500g '), 'HORTALICA FOLHOSA ALFACE AMERICANA ORGANICA 500G');
  assert.equal(buscarCodigoInterno('VERDURA ALFACE CRESPA HIDROPONICA'), '73457');
  assert.equal(buscarCodigoInterno('HORTALICA FOLHOSA ALFACE AMERICANA ORGANICA 500G'), '30228');
  assert.equal(buscarCodigoInterno('SALSA FRESCA UN'), '104105');
  assert.equal(buscarCodigoInterno('COUVE MACO'), '104107');
});

test('deve_reconhecer_somente_os_fornecedores_do_catalogo', () => {
  assert.equal(
    identificarFornecedorVerdinhos({ nome: 'Fernando Klein ME' })?.id,
    'fernando-klein'
  );
  assert.equal(
    identificarFornecedorVerdinhos({ nome: 'Dionísio Koch Produtor Rural' })?.id,
    'dionisio-koch'
  );
  assert.equal(
    identificarFornecedorVerdinhos({ nome: 'DIONISIO' })?.id,
    'dionisio-koch'
  );
  assert.equal(
    identificarFornecedorVerdinhos({ nome: 'Empresa Fictícia' }),
    null
  );
});

test('deve_aplicar_codigos_na_ordem_da_nf_e_contar_os_sem_codigo', () => {
  const entrada = {
    emitente: { nome: 'Fernando Klein ME', documento: '' },
    produtos: [
      { item: '1', codigo: 'F001', descricao: 'ALFACE AMERICANA', quantidade: '1.000' },
      { item: '2', codigo: 'F002', descricao: 'TOMATE ITALIANO', quantidade: '2.000' },
      { item: '3', codigo: 'F003', descricao: 'COUVE MACO', quantidade: '3.000' }
    ]
  };

  const resultado = aplicarCatalogoVerdinhos(entrada);

  assert.equal(resultado.verdinhos.aplicavel, true);
  assert.equal(resultado.verdinhos.fornecedor, 'Fernando Klein');
  assert.equal(resultado.verdinhos.comCodigo, 2);
  assert.equal(resultado.verdinhos.semCodigo, 1);
  assert.deepEqual(
    resultado.produtos.map(produto => produto.codigoInterno),
    ['30228', '', '104107']
  );
  assert.deepEqual(
    resultado.produtos.map(produto => produto.item),
    ['1', '2', '3']
  );
  assert.deepEqual(
    resultado.produtos.map(produto => produto.quantidade),
    ['1.000', '2.000', '3.000']
  );
  assert.equal(resultado.produtos[0].codigo, 'F001');
  assert.equal(Object.hasOwn(entrada.produtos[0], 'codigoInterno'), false);
});

test('deve_exibir_lista_simples_para_fornecedor_desconhecido', () => {
  const resultado = aplicarCatalogoVerdinhos({
    emitente: { nome: 'Empresa Fictícia', documento: '00000000000000' },
    produtos: [{ item: '1', descricao: 'ALFACE', quantidade: '1.000' }]
  });

  assert.equal(resultado.verdinhos.aplicavel, false);
  assert.equal(resultado.verdinhos.comCodigo, 0);
  assert.equal(resultado.verdinhos.semCodigo, 1);
  assert.equal(resultado.produtos[0].codigoInterno, '');
});
