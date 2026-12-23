import test from 'node:test';
import assert from 'node:assert/strict';
import { ORIGEM_PERMITIDA } from '../extension/protocolo.mjs';

test('background_deve_registrar_e_encaminhar_mensagens_externas', async () => {
  const chromeAnterior = globalThis.chrome;
  let listener;

  globalThis.chrome = {
    runtime: {
      onMessageExternal: {
        addListener(callback) { listener = callback; }
      }
    }
  };

  try {
    await import('../extension/background.mjs?teste-registro');
    assert.equal(typeof listener, 'function');

    let resposta;
    listener(
      { tipo: 'status' },
      { origin: ORIGEM_PERMITIDA },
      valor => { resposta = valor; }
    );

    assert.deepEqual(resposta, {
      tipo: 'status',
      versao: '1.0.0',
      implementada: true,
      consultaReal: false,
      validadaPortal: false
    });
  } finally {
    if (chromeAnterior === undefined) {
      delete globalThis.chrome;
    } else {
      globalThis.chrome = chromeAnterior;
    }
  }
});
