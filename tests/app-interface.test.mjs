import test from 'node:test';
import assert from 'node:assert/strict';
import { iniciarAplicacao } from '../public/js/app.mjs';
import { CHAVE_FICTICIA, NoFalso } from './helpers/fakes.mjs';

const CONSULTA_ID = 'consulta-teste-1';

function criarDocumento() {
  const elementos = new Map();
  for (const seletor of [
    '#chaves', '#consultar', '#iniciar', '#cancelar', '#repetir',
    '#status', '#lista-resultados'
  ]) {
    const elemento = new NoFalso(seletor, { namespaceURI: null });
    elemento.disabled = false;
    elemento.value = '';
    elementos.set(seletor, elemento);
  }
  return {
    elementos,
    querySelector(seletor) { return elementos.get(seletor) || null; }
  };
}

function loteComUmaChave() {
  const item = {
    chave: CHAVE_FICTICIA,
    status: 'pendente',
    tentativas: 0,
    erro: null
  };
  return {
    item,
    lote: { itens: [item], total: 1, validas: 1, invalidas: 0 }
  };
}

test('deve_iniciar_o_lote_pela_interface_e_mostrar_o_resumo', async () => {
  const documento = criarDocumento();
  const { lote } = loteComUmaChave();
  let execucoes = 0;
  const app = iniciarAplicacao({
    documento,
    preparar: () => lote,
    renderizar: () => {},
    executar: async ({ itens, aoMudarItem, aoAtualizar }) => {
      execucoes += 1;
      const item = itens[0];
      item.consultaId = CONSULTA_ID;
      await aoMudarItem(item);
      item.status = 'concluida';
      item.xml = '<nfeProc/>';
      item.dadosDanfe = { numero: '123' };
      await aoMudarItem(null);
      await aoAtualizar();
      return {
        concluidas: 1,
        erros: 0,
        cancelado: false,
        cancelamentoRemotoFalhou: false
      };
    }
  });

  await app.iniciarLote();

  assert.equal(execucoes, 1);
  assert.equal(
    documento.elementos.get('#status').textContent,
    'Lote finalizado: 1 concluída(s), 0 com erro e 0 inválida(s).'
  );
  assert.equal(documento.elementos.get('#consultar').disabled, false);
  assert.equal(app.obterEstado().emAndamento, false);
});

test('deve_recusar_lote_acima_do_limite_antes_de_executar', async () => {
  const documento = criarDocumento();
  const itens = Array.from({ length: 11 }, (_, indice) => ({
    chave: String(indice + 1),
    status: 'pendente',
    tentativas: 0,
    erro: null
  }));
  let executou = false;
  const app = iniciarAplicacao({
    documento,
    preparar: () => ({ itens, total: 11, validas: 11, invalidas: 0 }),
    renderizar: () => {},
    executar: async () => { executou = true; }
  });

  await app.iniciarLote();

  assert.equal(executou, false);
  assert.match(
    documento.elementos.get('#status').textContent,
    /no máximo 10 chaves por lote; você informou 11/
  );
});

test('deve_permitir_cancelar_uma_consulta_ativa_ou_orfa', async () => {
  const documento = criarDocumento();
  const { lote } = loteComUmaChave();
  const mensagens = [];
  const app = iniciarAplicacao({
    documento,
    preparar: () => lote,
    renderizar: () => {},
    executar: async () => {
      const erro = new Error('Já existe uma consulta ativa na extensão.');
      erro.codigo = 'CONSULTA_ATIVA';
      erro.consultaId = CONSULTA_ID;
      erro.chave = CHAVE_FICTICIA;
      throw erro;
    },
    enviar: async mensagem => {
      mensagens.push(mensagem);
      return {
        tipo: 'consulta_cancelada',
        chave: mensagem.chave,
        consultaId: mensagem.consultaId
      };
    }
  });

  await app.iniciarLote();
  assert.equal(app.obterEstado().consultaOrfa, true);
  assert.equal(documento.elementos.get('#cancelar').disabled, false);

  await app.cancelarLote();

  assert.deepEqual(mensagens, [{
    tipo: 'cancelar',
    consultaId: CONSULTA_ID,
    chave: CHAVE_FICTICIA
  }]);
  assert.equal(app.obterEstado().consultaOrfa, false);
  assert.match(
    documento.elementos.get('#status').textContent,
    /Consulta ativa cancelada/
  );
});
