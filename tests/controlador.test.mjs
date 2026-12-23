import test from 'node:test';
import assert from 'node:assert/strict';
import { ControladorConsultas } from '../extension/controlador.mjs';
import {
  CHAVE_FICTICIA,
  OUTRA_CHAVE_FICTICIA
} from './helpers/fakes.mjs';

const CONSULTA_ID = 'consulta-teste-1';
const URL_XML = 'https://www.nfe.fazenda.gov.br/portal/download.aspx';

function estadoAtivo() {
  return {
    ativa: {
      chave: CHAVE_FICTICIA,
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
}

function criarContexto(estado, agora = () => 1000) {
  const chamadas = { iniciar: 0, preparar: [], cancelar: [] };
  const portal = {
    async iniciar() {
      chamadas.iniciar += 1;
      return 7;
    },
    async preparar(...args) {
      chamadas.preparar.push(args);
    },
    async cancelar(tabId) {
      chamadas.cancelar.push(tabId);
    }
  };
  const storage = {
    async load() { return estado; },
    async save() {}
  };
  const controlador = new ControladorConsultas({ portal, storage, agora });
  return { controlador, estado, chamadas };
}

test('deve_iniciar_uma_consulta_e_rejeitar_concorrencia', async () => {
  const estado = { ativa: null, ultimaInicio: 0 };
  const { controlador, chamadas } = criarContexto(estado);

  const inicio = await controlador.iniciar(CHAVE_FICTICIA, CONSULTA_ID);
  assert.equal(inicio.tipo, 'consulta_iniciada');
  assert.equal(estado.ativa.tabId, 7);
  assert.equal(estado.ativa.status, 'processando');
  assert.equal(estado.ultimaInicio, 1000);

  const concorrente = await controlador.iniciar(
    OUTRA_CHAVE_FICTICIA,
    'consulta-teste-2'
  );
  assert.equal(concorrente.tipo, 'erro');
  assert.equal(concorrente.codigo, 'CONSULTA_ATIVA');
  assert.equal(concorrente.consultaId, CONSULTA_ID);
  assert.equal(chamadas.iniciar, 1);
});

test('deve_respeitar_o_intervalo_entre_inicios', async () => {
  let agora = 1000;
  const estado = { ativa: null, ultimaInicio: 1000 };
  const { controlador, chamadas } = criarContexto(estado, () => agora);

  const espera = await controlador.iniciar(CHAVE_FICTICIA, CONSULTA_ID);
  assert.equal(espera.tipo, 'aguardar');
  assert.equal(espera.restanteMs, 10_000);
  assert.equal(chamadas.iniciar, 0);

  agora = 11_000;
  const inicio = await controlador.iniciar(CHAVE_FICTICIA, CONSULTA_ID);
  assert.equal(inicio.tipo, 'consulta_iniciada');
  assert.equal(chamadas.iniciar, 1);
});

test('deve_validar_chave_e_identificador_antes_de_abrir_o_portal', async () => {
  const estado = { ativa: null, ultimaInicio: 0 };
  const { controlador, chamadas } = criarContexto(estado);

  const chaveInvalida = await controlador.iniciar('123', CONSULTA_ID);
  assert.equal(chaveInvalida.codigo, 'CHAVE_INVALIDA');
  const idInvalido = await controlador.iniciar(CHAVE_FICTICIA, 'x');
  assert.equal(idInvalido.codigo, 'ID_INVALIDO');
  assert.equal(chamadas.iniciar, 0);
});

test('deve_atualizar_captcha_e_processamento_somente_da_aba_ativa', async () => {
  const { controlador, estado, chamadas } = criarContexto(estadoAtivo());

  const ignorada = await controlador.captchaSolicitado(
    8,
    CHAVE_FICTICIA,
    CONSULTA_ID
  );
  assert.equal(ignorada.tipo, 'ignorada');
  assert.equal(estado.ativa.status, 'processando');

  await controlador.captchaSolicitado(7, CHAVE_FICTICIA, CONSULTA_ID);
  assert.equal(estado.ativa.status, 'aguardando_captcha');
  await controlador.processando(7, CHAVE_FICTICIA, CONSULTA_ID, 'Captcha resolvido');
  assert.equal(estado.ativa.status, 'processando');
  assert.equal(estado.ativa.detalhe, 'Captcha resolvido');

  await controlador.prepararPagina(7);
  assert.deepEqual(chamadas.preparar, [[7, CHAVE_FICTICIA, CONSULTA_ID]]);
});

test('deve_rejeitar_evento_interno_de_origem_nao_oficial', async () => {
  const { controlador, estado } = criarContexto(estadoAtivo());

  const resposta = await controlador.despacharInterna(
    {
      tipo: 'portal_captcha',
      chave: CHAVE_FICTICIA,
      consultaId: CONSULTA_ID
    },
    { url: 'https://exemplo.invalido/', tab: { id: 7 } }
  );

  assert.equal(resposta.tipo, 'erro');
  assert.equal(resposta.codigo, 'ORIGEM_INVALIDA');
  assert.equal(estado.ativa.status, 'processando');
});

test('deve_disponibilizar_xml_para_validacao_e_limpar_ao_concluir', async () => {
  const { controlador, estado } = criarContexto(estadoAtivo());

  const origemInvalida = await controlador.receberXml(7, {
    chave: CHAVE_FICTICIA,
    consultaId: CONSULTA_ID,
    xml: '<nfeProc/>',
    url: 'https://exemplo.invalido/xml'
  });
  assert.equal(origemInvalida.codigo, 'ORIGEM_INVALIDA');

  const recebida = await controlador.receberXml(7, {
    chave: CHAVE_FICTICIA,
    consultaId: CONSULTA_ID,
    xml: '<nfeProc/>',
    url: URL_XML
  });
  assert.equal(recebida.tipo, 'ok');
  assert.equal(estado.ativa.aguardandoValidacao, true);

  const status = await controlador.obterStatus(CHAVE_FICTICIA, CONSULTA_ID);
  assert.equal(status.xml, '<nfeProc/>');

  const conclusao = await controlador.xmlValidado(CHAVE_FICTICIA, CONSULTA_ID);
  assert.equal(conclusao.tipo, 'consulta_concluida');
  assert.equal(estado.ativa.status, 'concluida');
  assert.equal(estado.ativa.xml, null);
  assert.equal(estado.ativa.aguardandoValidacao, false);

  const statusFinal = await controlador.obterStatus(CHAVE_FICTICIA, CONSULTA_ID);
  assert.equal(Object.hasOwn(statusFinal, 'xml'), false);
});

test('deve_registrar_rejeicao_do_xml_e_limpar_o_conteudo', async () => {
  const { controlador, estado } = criarContexto(estadoAtivo());
  await controlador.receberXml(7, {
    chave: CHAVE_FICTICIA,
    consultaId: CONSULTA_ID,
    xml: '<nfeProc/>',
    url: URL_XML
  });

  const resposta = await controlador.xmlRejeitado(
    CHAVE_FICTICIA,
    CONSULTA_ID,
    'XML divergente'
  );

  assert.equal(resposta.tipo, 'erro_registrado');
  assert.equal(estado.ativa.status, 'erro');
  assert.equal(estado.ativa.erro, 'XML divergente');
  assert.equal(estado.ativa.xml, null);
});

test('deve_cancelar_somente_a_consulta_identificada', async () => {
  const { controlador, estado, chamadas } = criarContexto(estadoAtivo());

  const divergente = await controlador.cancelar(
    CHAVE_FICTICIA,
    'consulta-divergente'
  );
  assert.equal(divergente.codigo, 'CONSULTA_INEXISTENTE');
  assert.equal(chamadas.cancelar.length, 0);

  const cancelada = await controlador.cancelar(CHAVE_FICTICIA, CONSULTA_ID);
  assert.equal(cancelada.tipo, 'consulta_cancelada');
  assert.equal(estado.ativa, null);
  assert.deepEqual(chamadas.cancelar, [7]);
});

test('deve_marcar_erro_quando_a_aba_ativa_for_fechada', async () => {
  const { controlador, estado } = criarContexto(estadoAtivo());

  const resposta = await controlador.abaFechada(7);

  assert.equal(resposta.tipo, 'ok');
  assert.equal(estado.ativa.status, 'erro');
  assert.match(estado.ativa.erro, /aba do Portal foi fechada/);
});
