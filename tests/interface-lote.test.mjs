import test from 'node:test';
import assert from 'node:assert/strict';
import {
  INTERVALO_CONSULTAS_MS,
  MAXIMO_CHAVES_LOTE,
  executarLote,
  repetirItem,
  validarQuantidadeLote
} from '../public/js/lote.mjs';
import {
  INTERVALO_CONSULTAS_MS as INTERVALO_EXTENSAO,
  MAXIMO_CHAVES_LOTE as MAXIMO_EXTENSAO
} from '../extension/protocolo.mjs';
import {
  baixarXml,
  renderizarLote,
  rotuloDeStatus
} from '../public/js/interface.mjs';
import {
  CHAVE_FICTICIA,
  OUTRA_CHAVE_FICTICIA,
  criarDocumentoHtml,
  percorrerNos
} from './helpers/fakes.mjs';

const CONSULTA_ID = 'consulta-teste-1';

function itemPendente(chave) {
  return { chave, status: 'pendente', tentativas: 0, erro: null };
}

test('deve_manter_os_limites_do_site_e_da_extensao_sincronizados', () => {
  assert.equal(MAXIMO_CHAVES_LOTE, 10);
  assert.equal(INTERVALO_CONSULTAS_MS, 10_000);
  assert.equal(MAXIMO_EXTENSAO, MAXIMO_CHAVES_LOTE);
  assert.equal(INTERVALO_EXTENSAO, INTERVALO_CONSULTAS_MS);
  assert.equal(validarQuantidadeLote(10), null);
  assert.match(validarQuantidadeLote(11), /no máximo 10 chaves/);
});

test('deve_continuar_o_lote_apos_erro_e_permitir_repetir_o_item', async () => {
  const itens = [itemPendente(CHAVE_FICTICIA), itemPendente(OUTRA_CHAVE_FICTICIA)];
  let chamada = 0;

  const resultado = await executarLote({
    itens,
    gerarId: () => CONSULTA_ID,
    consultar: async () => {
      chamada += 1;
      if (chamada === 1) throw new Error('Falha fictícia');
      return { xml: '<nfeProc/>', dados: { numero: '2' } };
    }
  });

  assert.equal(resultado.concluidas, 1);
  assert.equal(resultado.erros, 1);
  assert.equal(itens[0].status, 'erro');
  assert.equal(itens[0].tentativas, 1);
  assert.equal(itens[1].status, 'concluida');

  repetirItem(itens[0]);
  assert.equal(itens[0].status, 'pendente');
  assert.equal(itens[0].erro, null);
  assert.equal(itens[0].xml, null);
  assert.equal(itens[0].consultaId, null);
});

test('deve_nao_iniciar_consulta_quando_o_lote_já_estiver_cancelado', async () => {
  const item = itemPendente(CHAVE_FICTICIA);
  let chamado = false;

  const resultado = await executarLote({
    itens: [item],
    signal: { aborted: true },
    consultar: async () => { chamado = true; }
  });

  assert.equal(resultado.cancelado, true);
  assert.equal(chamado, false);
  assert.equal(item.status, 'pendente');
});

test('deve_devolver_o_item_atual_para_pendente_ao_cancelar', async () => {
  const item = itemPendente(CHAVE_FICTICIA);
  const signal = { aborted: false };

  const resultado = await executarLote({
    itens: [item],
    signal,
    gerarId: () => CONSULTA_ID,
    consultar: async () => {
      signal.aborted = true;
      const erro = new Error('Consulta cancelada.');
      erro.name = 'AbortError';
      throw erro;
    }
  });

  assert.equal(resultado.cancelado, true);
  assert.equal(item.status, 'pendente');
});

test('deve_renderizar_erros_como_texto_e_reconhecer_status_desconhecido', () => {
  const document = criarDocumentoHtml();
  const container = document.createElement('div');
  const item = {
    chave: CHAVE_FICTICIA,
    status: 'erro',
    erro: '<img src=x onerror=alert(1)>',
    detalhe: '<script>alert(1)</script>'
  };

  renderizarLote(container, [item], { document });

  const nos = percorrerNos(container);
  assert.equal(nos.some(no => no.localName === 'img' || no.localName === 'script'), false);
  assert.equal(nos.some(no => String(no.textContent).includes('<img src=x')), true);
  assert.equal(nos.some(no => String(no.textContent).includes('<script>')), true);
  assert.equal(rotuloDeStatus('__proto__'), 'Desconhecido');
  assert.equal(rotuloDeStatus('concluida'), 'Concluída');
});

test('deve_baixar_o_xml_validado_e_revogar_a_url_temporaria', () => {
  const document = criarDocumentoHtml();
  let urlRevogada = '';
  const urlApi = {
    createObjectURL(blob) {
      assert.equal(blob instanceof Blob, true);
      return 'blob:teste';
    },
    revokeObjectURL(url) { urlRevogada = url; }
  };

  const nome = baixarXml(
    { chave: CHAVE_FICTICIA, xml: '<nfeProc/>' },
    {
      document,
      urlApi,
      BlobClass: Blob,
      agendar: callback => { callback(); return 1; }
    }
  );

  assert.equal(nome, `NFe-${CHAVE_FICTICIA}.xml`);
  assert.equal(urlRevogada, 'blob:teste');
  assert.equal(document.body.childNodes.length, 0);
  assert.throws(() => baixarXml({ chave: CHAVE_FICTICIA, xml: '' }, { document }), /XML não disponível/);
});
