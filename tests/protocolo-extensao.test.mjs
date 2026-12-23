import test from 'node:test';
import assert from 'node:assert/strict';
import {
  ORIGEM_PERMITIDA,
  VERSAO_EXTENSAO,
  origemDoRemetente,
  tratarMensagemExterna
} from '../extension/protocolo.mjs';

const ORIGEM = 'https://pradonfe.joaolds.xyz.br';

test('deve_configurar_a_origem_oficial_e_a_versao_da_extensao', () => {
  assert.equal(ORIGEM_PERMITIDA, ORIGEM);
  assert.equal(VERSAO_EXTENSAO, '1.0.0');
  assert.equal(origemDoRemetente({ origin: ORIGEM }), ORIGEM);
});

test('deve_derivar_a_origem_da_url_quando_o_campo_origin_estiver_ausente', () => {
  assert.equal(
    origemDoRemetente({ url: `${ORIGEM}/consulta?origem=teste` }),
    ORIGEM
  );
});

test('deve_rejeitar_origens_ausentes_invalidas_e_dominios_semelhantes', () => {
  const remetentes = [
    undefined,
    {},
    { origin: 'https://exemplo.com.br' },
    { origin: 'null', url: `${ORIGEM}/` },
    { url: 'https://pradonfe.joaolds.xyz.br.exemplo.com.br/' },
    { url: 'endereço inválido' }
  ];

  for (const remetente of remetentes) {
    assert.notEqual(origemDoRemetente(remetente), ORIGEM_PERMITIDA);
  }
});

test('deve_responder_status_para_a_origem_oficial', () => {
  let resposta;
  tratarMensagemExterna(
    { tipo: 'status' },
    { origin: ORIGEM },
    valor => { resposta = valor; }
  );

  assert.deepEqual(resposta, {
    tipo: 'status',
    versao: '1.0.0',
    implementada: true,
    consultaReal: false,
    validadaPortal: false
  });
});

test('deve_aceitar_a_url_oficial_quando_origin_nao_estiver_disponivel', () => {
  let resposta;
  tratarMensagemExterna(
    { tipo: 'status' },
    { url: `${ORIGEM}/` },
    valor => { resposta = valor; }
  );

  assert.equal(resposta?.tipo, 'status');
});

test('deve_ignorar_conexao_de_origem_nao_permitida', () => {
  let chamada = false;
  tratarMensagemExterna(
    { tipo: 'status' },
    { origin: 'https://exemplo.com.br' },
    () => { chamada = true; }
  );

  assert.equal(chamada, false);
});

test('deve_responder_erro_a_mensagem_desconhecida_sem_executar_consulta', () => {
  let resposta;
  tratarMensagemExterna(
    { tipo: 'consultar', chaves: ['dado que não deve ser processado'] },
    { origin: ORIGEM },
    valor => { resposta = valor; }
  );

  assert.deepEqual(resposta, {
    tipo: 'erro',
    mensagem: 'Mensagem não reconhecida.'
  });
});
