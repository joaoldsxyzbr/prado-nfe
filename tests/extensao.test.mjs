import test from 'node:test';
import assert from 'node:assert/strict';
import { ID_EXTENSAO, verificarExtensao } from '../public/js/extensao.mjs';

const ID_ESPERADO = 'ojbimoiboekedibfadoadbepioagoekk';

test('deve_usar_o_id_valido_informado_por_joao', () => {
  assert.equal(ID_EXTENSAO, ID_ESPERADO);
  assert.match(ID_EXTENSAO, /^[a-p]{32}$/);
});

test('deve_solicitar_somente_status_e_interpretar_a_resposta', async () => {
  let chamada;
  const runtime = {
    sendMessage(id, mensagem, callback) {
      chamada = { id, mensagem };
      callback({ tipo: 'status', versao: '0.0.2', consultaReal: false });
    }
  };

  const resultado = await verificarExtensao({ runtime, tempoLimiteMs: 100 });

  assert.deepEqual(chamada, {
    id: ID_ESPERADO,
    mensagem: { tipo: 'status' }
  });
  assert.deepEqual(resultado, { versao: '0.0.2', consultaReal: false });
});

test('deve_informar_quando_a_api_da_extensao_nao_estiver_disponivel', async () => {
  await assert.rejects(
    verificarExtensao({ runtime: {}, tempoLimiteMs: 10 }),
    { message: 'A extensão não foi detectada. Instale-a e libere o acesso a este site.' }
  );
});

test('deve_tratar_erro_de_conexao_sem_expor_detalhe_tecnico', async () => {
  const runtime = {
    lastError: { message: 'erro técnico interno' },
    sendMessage(id, mensagem, callback) { callback(); }
  };

  await assert.rejects(
    verificarExtensao({ runtime, tempoLimiteMs: 100 }),
    { message: 'Não foi possível conectar. Confira se a extensão está ativa, se o ID não mudou e se o acesso a este site está liberado.' }
  );
});

test('deve_rejeitar_resposta_sem_versao_ou_estado_valido', async () => {
  const runtime = {
    sendMessage(id, mensagem, callback) {
      callback({ tipo: 'status', versao: '0.0.2' });
    }
  };

  await assert.rejects(
    verificarExtensao({ runtime, tempoLimiteMs: 100 }),
    { message: 'A extensão retornou uma resposta inválida. Recarregue-a e tente novamente.' }
  );
});

test('deve_repassar_erro_funcional_devolvido_pela_extensao', async () => {
  const runtime = {
    sendMessage(id, mensagem, callback) {
      callback({ tipo: 'erro', mensagem: 'Mensagem não reconhecida.' });
    }
  };

  await assert.rejects(
    verificarExtensao({ runtime, tempoLimiteMs: 100 }),
    { message: 'Mensagem não reconhecida.' }
  );
});

test('deve_encerrar_quando_a_extensao_nao_responder', async () => {
  const runtime = { sendMessage() {} };

  await assert.rejects(
    verificarExtensao({ runtime, tempoLimiteMs: 5 }),
    { message: 'A extensão não respondeu. Recarregue-a e tente novamente.' }
  );
});

test('deve_tratar_excecao_ao_iniciar_a_conexao', async () => {
  const runtime = {
    sendMessage() { throw new Error('falha técnica'); }
  };

  await assert.rejects(
    verificarExtensao({ runtime, tempoLimiteMs: 100 }),
    { message: 'Não foi possível conectar. Confira se a extensão está ativa, se o ID não mudou e se o acesso a este site está liberado.' }
  );
});
