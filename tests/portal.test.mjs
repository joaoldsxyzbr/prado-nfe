import test from 'node:test';
import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { CHAVE_FICTICIA } from './helpers/fakes.mjs';

const require = createRequire(import.meta.url);
const {
  SELETORES,
  criarDadosDownload,
  criarExecutorPortal,
  lerRespostaXml,
  validarUrlOficial
} = require('../extension/portal.js');

const ORIGEM = 'https://www.nfe.fazenda.gov.br';
const URL_PORTAL = `${ORIGEM}/portal/consultaRecaptcha.aspx?tipoConsulta=completa`;
const URL_DOWNLOAD = `${ORIGEM}/portal/download.aspx`;
const CONSULTA_ID = 'consulta-teste-1';

class FormDataFalso {
  constructor(form) {
    this.form = form;
    this.campos = [];
  }

  append(...args) {
    this.campos.push(args);
  }
}

test('deve_aceitar_somente_urls_oficiais_do_portal', () => {
  const url = validarUrlOficial('/portal/download.aspx?id=1', URL_PORTAL);
  assert.equal(url.href, `${URL_DOWNLOAD}?id=1`);
  assert.throws(
    () => validarUrlOficial('https://exemplo.invalido/xml', URL_PORTAL),
    /Somente downloads do Portal Nacional/
  );
  assert.throws(
    () => validarUrlOficial('/fora/do/portal', URL_PORTAL),
    /Somente downloads do Portal Nacional/
  );
});

test('deve_ler_xml_oficial_e_rejeitar_html_vazio_ou_excesso_de_tamanho', async () => {
  const respostaValida = {
    ok: true,
    url: URL_DOWNLOAD,
    headers: new Headers({ 'content-type': 'application/xml' }),
    async text() { return '<nfeProc/>'; }
  };
  const resultado = await lerRespostaXml(respostaValida, { urlBase: URL_DOWNLOAD });
  assert.equal(resultado.xml, '<nfeProc/>');
  assert.equal(resultado.url, URL_DOWNLOAD);

  await assert.rejects(
    lerRespostaXml({
      ...respostaValida,
      headers: new Headers({ 'content-type': 'text/html' })
    }),
    /retornou uma página/
  );
  await assert.rejects(
    lerRespostaXml({
      ...respostaValida,
      async text() { return '   '; }
    }),
    /arquivo vazio/
  );
  await assert.rejects(
    lerRespostaXml({
      ...respostaValida,
      headers: new Headers({ 'content-length': String(5 * 1024 * 1024 + 1) })
    }),
    /tamanho máximo/
  );
});

test('deve_montar_o_formulario_oficial_com_o_botao_de_download', () => {
  const form = { action: URL_DOWNLOAD };
  const botao = { name: 'btnDownload', value: 'Download do documento' };

  const dados = criarDadosDownload(form, botao, FormDataFalso);

  assert.equal(dados.form, form);
  assert.deepEqual(dados.campos, [['btnDownload', 'Download do documento']]);
  assert.throws(() => criarDadosDownload(form, {}, FormDataFalso), /formulário oficial/);
});

test('deve_aguardar_o_captcha_manual_antes_de_clickar_em_continuar', async () => {
  const campoChave = { value: '', dispatchEvent() {} };
  const botaoContinuar = {
    cliques: 0,
    click() { this.cliques += 1; }
  };
  const token = { value: '' };
  const document = {
    body: {},
    querySelector(seletor) {
      if (seletor === SELETORES.chave) return campoChave;
      if (seletor === SELETORES.continuar) return botaoContinuar;
      if (seletor === SELETORES.captcha) return { tipo: 'captcha' };
      return null;
    },
    querySelectorAll(seletor) {
      return seletor === SELETORES.token ? [token] : [];
    },
    addEventListener() {}
  };
  const mensagens = [];
  let callbackIntervalo;
  const executor = criarExecutorPortal({
    document,
    location: { origin: ORIGEM, href: URL_PORTAL },
    notificar: async mensagem => {
      mensagens.push(mensagem);
      return { tipo: 'ok' };
    },
    MutationObserverClass: undefined,
    agendarIntervalo: callback => {
      callbackIntervalo = callback;
      return 1;
    },
    cancelarIntervalo() {}
  });

  const resultado = await executor.executar(CHAVE_FICTICIA, CONSULTA_ID);

  assert.equal(resultado.tipo, 'ok');
  assert.equal(campoChave.value, CHAVE_FICTICIA);
  assert.equal(botaoContinuar.cliques, 0);
  assert.equal(mensagens[0].tipo, 'portal_captcha');

  token.value = 'token-preenchido-manualmente';
  callbackIntervalo();
  await new Promise(resolve => setTimeout(resolve, 0));

  assert.equal(botaoContinuar.cliques, 1);
  assert.equal(mensagens.some(mensagem => mensagem.tipo === 'portal_processando'), true);
});

test('deve_interceptar_o_download_e_enviar_somente_o_xml_oficial', async () => {
  const form = { action: URL_DOWNLOAD };
  const botao = {
    form,
    name: 'btnDownload',
    value: 'Download do documento',
    disabled: false,
    contains(alvo) { return alvo === this; }
  };
  const listeners = new Map();
  const document = {
    body: {},
    querySelector(seletor) {
      return seletor === SELETORES.download ? botao : null;
    },
    querySelectorAll() { return []; },
    addEventListener(tipo, callback) { listeners.set(tipo, callback); }
  };
  const mensagens = [];
  let fetchChamado = null;
  const executor = criarExecutorPortal({
    document,
    location: { origin: ORIGEM, href: URL_PORTAL },
    notificar: async mensagem => {
      mensagens.push(mensagem);
      return { tipo: 'ok' };
    },
    fetchImpl: async (url, opcoes) => {
      fetchChamado = { url, opcoes };
      return {
        ok: true,
        url,
        headers: new Headers({ 'content-type': 'application/xml' }),
        async text() { return '<nfeProc/>'; }
      };
    },
    FormDataClass: FormDataFalso,
    MutationObserverClass: undefined,
    confirmar: () => true
  });

  await executor.executar(CHAVE_FICTICIA, CONSULTA_ID);
  let eventoInterceptado = false;
  await listeners.get('click')({
    target: botao,
    preventDefault() { eventoInterceptado = true; },
    stopPropagation() {},
    stopImmediatePropagation() {}
  });

  assert.equal(eventoInterceptado, true);
  assert.equal(fetchChamado.url, URL_DOWNLOAD);
  assert.equal(fetchChamado.opcoes.method, 'POST');
  assert.equal(fetchChamado.opcoes.credentials, 'include');
  assert.equal(fetchChamado.opcoes.redirect, 'error');
  assert.equal(fetchChamado.opcoes.body instanceof FormDataFalso, true);

  const mensagemXml = mensagens.find(mensagem => mensagem.tipo === 'portal_xml');
  assert.equal(mensagemXml.xml, '<nfeProc/>');
  assert.equal(mensagemXml.url, URL_DOWNLOAD);
  assert.equal(mensagemXml.chave, CHAVE_FICTICIA);
  assert.equal(mensagemXml.consultaId, CONSULTA_ID);
  assert.equal(botao.disabled, true);
});
