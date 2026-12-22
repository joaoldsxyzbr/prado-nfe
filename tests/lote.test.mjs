import test from 'node:test';
import assert from 'node:assert/strict';
import { proximoPendente, transicionarItem } from '../extension/lote.mjs';

const CHAVE = '42250249337791000139550010000012161586968759';

test('deve_pausar_para_captcha_e_retomar_ate_concluir', () => {
  let item = { chave: CHAVE, status: 'pendente', tentativas: 0, erro: null };
  item = transicionarItem(item, 'iniciar');
  assert.equal(item.status, 'processando');
  item = transicionarItem(item, 'captcha_solicitado');
  assert.equal(item.status, 'aguardando_captcha');
  item = transicionarItem(item, 'captcha_resolvido');
  assert.equal(item.status, 'processando');
  item = transicionarItem(item, 'sucesso');
  assert.equal(item.status, 'concluida');
  assert.equal(item.erro, null);
});

test('deve_registrar_erro_e_permitir_repeticao', () => {
  let item = { chave: CHAVE, status: 'processando', tentativas: 0, erro: null };
  item = transicionarItem(item, 'erro', 'Download não localizado.');
  assert.equal(item.status, 'erro');
  assert.equal(item.tentativas, 1);
  assert.equal(item.erro, 'Download não localizado.');
  item = transicionarItem(item, 'repetir');
  assert.equal(item.status, 'pendente');
  assert.equal(item.tentativas, 1);
});

test('deve_rejeitar_transicao_invalida', () => {
  const item = { chave: CHAVE, status: 'pendente', tentativas: 0, erro: null };
  assert.throws(
    () => transicionarItem(item, 'sucesso'),
    /Transição inválida: pendente \+ sucesso/
  );
});

test('deve_selecionar_somente_o_proximo_item_pendente', () => {
  const itens = [
    { chave: '1', status: 'concluida' },
    { chave: '2', status: 'erro' },
    { chave: '3', status: 'pendente' },
    { chave: '4', status: 'pendente' }
  ];
  assert.equal(proximoPendente(itens), 2);
  assert.equal(proximoPendente(itens.slice(0, 2)), -1);
});
