import test from 'node:test';
import assert from 'node:assert/strict';
import {
  mensagemConexaoSucesso,
  conectarPelaInterface
} from '../public/js/app.mjs';

test('deve_informar_a_versao_conectada_e_o_limite_da_consulta_real', () => {
  assert.equal(
    mensagemConexaoSucesso({ versao: '0.0.2', consultaReal: false }),
    'Extensão v0.0.2 conectada. A consulta real ainda não está implementada.'
  );
  assert.equal(
    mensagemConexaoSucesso({ versao: '1.0.0', consultaReal: true }),
    'Extensão v1.0.0 conectada.'
  );
});

test('deve_mostrar_progresso_e_reativar_o_botao_apos_a_conexao', async () => {
  let responder;
  const runtime = {
    sendMessage(id, mensagem, callback) { responder = callback; }
  };
  const botao = { disabled: false };
  const status = { textContent: '' };

  const conexao = conectarPelaInterface({ botao, status, runtime });

  assert.equal(botao.disabled, true);
  assert.equal(status.textContent, 'Conectando à extensão...');

  responder({ tipo: 'status', versao: '0.0.2', consultaReal: false });
  const resultado = await conexao;

  assert.deepEqual(resultado, { versao: '0.0.2', consultaReal: false });
  assert.equal(botao.disabled, false);
  assert.equal(
    status.textContent,
    'Extensão v0.0.2 conectada. A consulta real ainda não está implementada.'
  );
});

test('deve_mostrar_erro_e_reativar_o_botao_quando_a_conexao_falhar', async () => {
  const botao = { disabled: false };
  const status = { textContent: '' };

  const resultado = await conectarPelaInterface({ botao, status, runtime: {} });

  assert.equal(resultado, null);
  assert.equal(botao.disabled, false);
  assert.equal(
    status.textContent,
    'A extensão não foi detectada. Instale-a e libere o acesso a este site.'
  );
});
