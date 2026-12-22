import test from 'node:test';
import assert from 'node:assert/strict';
import { mensagemInicioPendente } from '../public/js/app.mjs';

test('deve_informar_que_a_conexao_ainda_nao_foi_configurada', () => {
  assert.equal(
    mensagemInicioPendente(),
    'A conexão com a extensão ainda não foi configurada.'
  );
});
