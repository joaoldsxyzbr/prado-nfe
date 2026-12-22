import test from 'node:test';
import assert from 'node:assert/strict';
import { analisarChave, extrairChaves, prepararLote } from '../extension/chaves.mjs';

const CHAVE_VALIDA = '42250249337791000139550010000012161586968759';
const OUTRA_CHAVE_VALIDA = '42250249337791000139550010000012161586968767';

test('deve_aceitar_chave_nfe_valida_com_formatacao', () => {
  const formatada = CHAVE_VALIDA.match(/.{4}/g).join(' ');
  assert.deepEqual(analisarChave(formatada), {
    chave: CHAVE_VALIDA,
    valida: true,
    erro: null
  });
});

test('deve_rejeitar_chave_com_digito_verificador_invalido', () => {
  const resultado = analisarChave(CHAVE_VALIDA.slice(0, -1) + '8');
  assert.equal(resultado.valida, false);
  assert.equal(resultado.erro, 'Dígito verificador inválido.');
});

test('deve_rejeitar_chave_com_tamanho_incorreto', () => {
  const resultado = analisarChave(CHAVE_VALIDA.slice(1));
  assert.equal(resultado.valida, false);
  assert.equal(resultado.erro, 'A chave deve ter 44 dígitos.');
});

test('deve_rejeitar_chave_com_letras', () => {
  const resultado = analisarChave('X' + CHAVE_VALIDA.slice(1));
  assert.equal(resultado.valida, false);
  assert.equal(resultado.erro, 'Use somente números, espaços, pontos ou hífens.');
});

test('deve_extrair_chaves_por_linha_virgula_e_ponto_e_virgula', () => {
  const formatada = CHAVE_VALIDA.match(/.{4}/g).join(' ');
  const texto = `${formatada},${OUTRA_CHAVE_VALIDA};\n${CHAVE_VALIDA}`;
  assert.deepEqual(extrairChaves(texto), [formatada, OUTRA_CHAVE_VALIDA, CHAVE_VALIDA]);
});

test('deve_preparar_lote_e_marcar_duplicadas_e_invalidas', () => {
  const lote = prepararLote(`${CHAVE_VALIDA}\n${CHAVE_VALIDA}\n123\n${OUTRA_CHAVE_VALIDA}`);
  assert.equal(lote.total, 4);
  assert.equal(lote.validas, 2);
  assert.equal(lote.invalidas, 2);
  assert.deepEqual(lote.itens.map(item => item.status), [
    'pendente',
    'invalida',
    'invalida',
    'pendente'
  ]);
  assert.equal(lote.itens[1].erro, 'Chave duplicada.');
});
