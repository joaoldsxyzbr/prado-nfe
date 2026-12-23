import test from 'node:test';
import assert from 'node:assert/strict';
import { ControladorConsultas } from '../extension/controlador.mjs';
import { executarLote } from '../public/js/lote.mjs';

const CHAVE = '42250249337791000139550010000012161586968759';
const CONSULTA_ID = 'consulta-teste-1';

test('deve_rejeitar_xml_vazio_recebido_pela_extensao', async () => {
  const estado = {
    ativa: {
      chave: CHAVE,
      consultaId: CONSULTA_ID,
      tabId: 7,
      status: 'processando',
      erro: null,
      detalhe: '',
      xml: null,
      aguardandoValidacao: false
    },
    ultimaInicio: 0
  };
  const controlador = new ControladorConsultas({
    portal: {},
    storage: {
      async load() { return estado; },
      async save() {}
    }
  });

  const resposta = await controlador.receberXml(7, {
    chave: CHAVE,
    consultaId: CONSULTA_ID,
    xml: '',
    url: 'https://www.nfe.fazenda.gov.br/portal/download.aspx'
  });

  assert.equal(resposta.tipo, 'erro');
  assert.equal(resposta.codigo, 'XML_INVALIDO');
  assert.equal(estado.ativa.aguardandoValidacao, false);
});

test('deve_concluir_se_o_resultado_chegar_antes_do_status_de_captcha_resolvido', async () => {
  const item = {
    chave: CHAVE,
    status: 'pendente',
    tentativas: 0,
    erro: null
  };

  const resultado = await executarLote({
    itens: [item],
    gerarId: () => CONSULTA_ID,
    consultar: async ({ aoStatus }) => {
      await aoStatus({
        status: 'aguardando_captcha',
        detalhe: 'Resolva o captcha.'
      });
      return { xml: '<nfeProc/>', dados: { numero: '1' } };
    }
  });

  assert.equal(item.status, 'concluida');
  assert.equal(resultado.concluidas, 1);
  assert.equal(resultado.erros, 0);
});
