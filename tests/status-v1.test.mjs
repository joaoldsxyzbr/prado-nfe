import test from 'node:test';
import assert from 'node:assert/strict';
import { mensagemConexaoSucesso } from '../public/js/app.mjs';
import {
  ID_EXTENSAO,
  enviarMensagemExtensao,
  verificarExtensao
} from '../public/js/extensao.mjs';

test('deve_distinguir_implementacao_da_validacao_real_no_portal', () => {
  assert.equal(
    mensagemConexaoSucesso({
      versao: '1.0.0',
      implementada: true,
      consultaReal: false,
      validadaPortal: false
    }),
    'Extensão v1.0.0 conectada. Automação implementada; validação real no Portal ainda pendente.'
  );
  assert.equal(
    mensagemConexaoSucesso({ versao: '0.0.2', consultaReal: false }),
    'Extensão v0.0.2 conectada. A consulta real ainda não está implementada.'
  );
});

test('deve_preservar_os_novos_campos_do_status', async () => {
  const runtime = {
    sendMessage(id, mensagem, callback) {
      assert.equal(id, ID_EXTENSAO);
      assert.deepEqual(mensagem, { tipo: 'status' });
      callback({
        tipo: 'status',
        versao: '1.0.0',
        implementada: true,
        consultaReal: false,
        validadaPortal: false
      });
    }
  };

  const resultado = await verificarExtensao({ runtime, tempoLimiteMs: 100 });

  assert.deepEqual(resultado, {
    versao: '1.0.0',
    consultaReal: false,
    implementada: true,
    validadaPortal: false
  });
});

test('deve_rejeitar_status_com_tipo_implementado_invalido', async () => {
  const runtime = {
    sendMessage(id, mensagem, callback) {
      callback({
        tipo: 'status',
        versao: '1.0.0',
        consultaReal: false,
        implementada: 'sim'
      });
    }
  };

  await assert.rejects(
    verificarExtensao({ runtime, tempoLimiteMs: 100 }),
    /resposta inválida/
  );
});

test('deve_preservar_codigo_e_contexto_em_erro_funcional', async () => {
  const runtime = {
    sendMessage(id, mensagem, callback) {
      callback({
        tipo: 'erro',
        codigo: 'CONSULTA_ATIVA',
        mensagem: 'Já existe uma consulta em andamento.',
        consultaId: 'consulta-ativa-1',
        chave: 'chave-contextual'
      });
    }
  };

  await assert.rejects(
    enviarMensagemExtensao({ tipo: 'consultar' }, { runtime, tempoLimiteMs: 100 }),
    erro => {
      assert.equal(erro.codigo, 'CONSULTA_ATIVA');
      assert.equal(erro.consultaId, 'consulta-ativa-1');
      assert.equal(erro.chave, 'chave-contextual');
      return true;
    }
  );
});
