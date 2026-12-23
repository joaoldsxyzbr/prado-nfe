import test from 'node:test';
import assert from 'node:assert/strict';
import { ID_EXTENSAO, verificarExtensao } from '../public/js/extensao.mjs';
import {
  ORIGEM_PERMITIDA,
  tratarMensagemExterna
} from '../extension/protocolo.mjs';

test('site_e_extensao_devem_trocar_status_sem_enviar_chaves', async () => {
  let mensagemRecebida;
  const runtime = {
    sendMessage(id, mensagem, callback) {
      assert.equal(id, ID_EXTENSAO);
      mensagemRecebida = mensagem;
      tratarMensagemExterna(
        mensagem,
        { origin: ORIGEM_PERMITIDA },
        callback
      );
    }
  };

  const resultado = await verificarExtensao({ runtime, tempoLimiteMs: 100 });

  assert.deepEqual(mensagemRecebida, { tipo: 'status' });
  assert.deepEqual(resultado, {
    versao: '1.0.0',
    implementada: true,
    consultaReal: false,
    validadaPortal: false
  });
});
