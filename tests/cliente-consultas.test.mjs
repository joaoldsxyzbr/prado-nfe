import test from 'node:test';
import assert from 'node:assert/strict';
import { consultarChave } from '../public/js/cliente-consultas.mjs';
import {
  CHAVE_FICTICIA,
  OUTRA_CHAVE_FICTICIA,
  criarDocumentoNfe,
  parserPara
} from './helpers/fakes.mjs';

const CONSULTA_ID = 'consulta-teste-1';
const XML_FICTICIO = '<nfeProc/>';

function respostaIniciada(mensagem) {
  return {
    tipo: 'consulta_iniciada',
    chave: mensagem.chave,
    consultaId: mensagem.consultaId
  };
}

function respostaCancelada(mensagem) {
  return {
    tipo: 'consulta_cancelada',
    chave: mensagem.chave,
    consultaId: mensagem.consultaId
  };
}

test('deve_aguardar_o_intervalo_validar_o_xml_e_concluir', async () => {
  const mensagens = [];
  const esperas = [];
  let inicios = 0;
  let danfePreparado = false;
  const documento = criarDocumentoNfe();
  const enviar = async mensagem => {
    mensagens.push(mensagem);
    if (mensagem.tipo === 'consultar') {
      inicios += 1;
      if (inicios === 1) {
        return { tipo: 'aguardar', restanteMs: 25, mensagem: 'Aguarde um segundo.' };
      }
      return respostaIniciada(mensagem);
    }
    if (mensagem.tipo === 'status_consulta') {
      return {
        tipo: 'status_consulta',
        chave: mensagem.chave,
        consultaId: mensagem.consultaId,
        status: 'processando',
        detalhe: 'XML recebido',
        aguardandoValidacao: true,
        xml: XML_FICTICIO
      };
    }
    if (mensagem.tipo === 'xml_validado') {
      return {
        tipo: 'consulta_concluida',
        chave: mensagem.chave,
        consultaId: mensagem.consultaId
      };
    }
    if (mensagem.tipo === 'cancelar') return respostaCancelada(mensagem);
    throw new Error(`Mensagem inesperada: ${mensagem.tipo}`);
  };

  const resultado = await consultarChave({
    chave: CHAVE_FICTICIA,
    consultaId: CONSULTA_ID,
    enviar,
    Parser: parserPara(documento),
    esperar: async ms => { esperas.push(ms); },
    aoValidarXml: async () => { danfePreparado = true; }
  });

  assert.equal(inicios, 2);
  assert.deepEqual(esperas, [25]);
  assert.equal(danfePreparado, true);
  assert.equal(resultado.xml, XML_FICTICIO);
  assert.equal(resultado.dados.numero, '123');
  assert.deepEqual(
    mensagens.map(mensagem => mensagem.tipo),
    ['consultar', 'consultar', 'status_consulta', 'xml_validado']
  );
});

test('deve_rejeitar_xml_divergente_e_tentar_cancelar_a_consulta', async () => {
  const mensagens = [];
  const documento = criarDocumentoNfe({
    chaveProtocolo: OUTRA_CHAVE_FICTICIA
  });
  const enviar = async mensagem => {
    mensagens.push(mensagem);
    if (mensagem.tipo === 'consultar') return respostaIniciada(mensagem);
    if (mensagem.tipo === 'status_consulta') {
      return {
        tipo: 'status_consulta',
        chave: mensagem.chave,
        consultaId: mensagem.consultaId,
        status: 'processando',
        aguardandoValidacao: true,
        xml: XML_FICTICIO
      };
    }
    if (mensagem.tipo === 'xml_rejeitado') {
      return {
        tipo: 'erro_registrado',
        chave: mensagem.chave,
        consultaId: mensagem.consultaId
      };
    }
    if (mensagem.tipo === 'cancelar') return respostaCancelada(mensagem);
    throw new Error(`Mensagem inesperada: ${mensagem.tipo}`);
  };

  await assert.rejects(
    consultarChave({
      chave: CHAVE_FICTICIA,
      consultaId: CONSULTA_ID,
      enviar,
      Parser: parserPara(documento),
      esperar: async () => {}
    }),
    erro => {
      assert.equal(erro.codigo, 'XML_REJEITADO');
      assert.match(erro.message, /protocolo pertence a uma chave diferente/);
      return true;
    }
  );

  assert.deepEqual(
    mensagens.map(mensagem => mensagem.tipo),
    ['consultar', 'status_consulta', 'xml_rejeitado', 'cancelar']
  );
});

test('deve_propagar_erro_do_portal_e_solicitar_cancelamento', async () => {
  const mensagens = [];
  const enviar = async mensagem => {
    mensagens.push(mensagem);
    if (mensagem.tipo === 'consultar') return respostaIniciada(mensagem);
    if (mensagem.tipo === 'status_consulta') {
      return {
        tipo: 'status_consulta',
        chave: mensagem.chave,
        consultaId: mensagem.consultaId,
        status: 'erro',
        erro: 'Portal indisponível',
        aguardandoValidacao: false
      };
    }
    if (mensagem.tipo === 'cancelar') return respostaCancelada(mensagem);
    throw new Error(`Mensagem inesperada: ${mensagem.tipo}`);
  };

  await assert.rejects(
    consultarChave({
      chave: CHAVE_FICTICIA,
      consultaId: CONSULTA_ID,
      enviar,
      esperar: async () => {}
    }),
    /Portal indisponível/
  );
  assert.equal(mensagens.at(-1).tipo, 'cancelar');
});

test('deve_cancelar_remoto_quando_o_usuario_interrompe_a_espera', async () => {
  const mensagens = [];
  const controller = new AbortController();
  const enviar = async mensagem => {
    mensagens.push(mensagem);
    if (mensagem.tipo === 'consultar') return respostaIniciada(mensagem);
    if (mensagem.tipo === 'status_consulta') {
      return {
        tipo: 'status_consulta',
        chave: mensagem.chave,
        consultaId: mensagem.consultaId,
        status: 'processando',
        aguardandoValidacao: false
      };
    }
    if (mensagem.tipo === 'cancelar') return respostaCancelada(mensagem);
    throw new Error(`Mensagem inesperada: ${mensagem.tipo}`);
  };
  const temporizador = setTimeout(() => controller.abort(), 5);

  try {
    await assert.rejects(
      consultarChave({
        chave: CHAVE_FICTICIA,
        consultaId: CONSULTA_ID,
        enviar,
        signal: controller.signal,
        intervaloPollMs: 1000,
        tempoLimiteConsultaMs: 0
      }),
      erro => erro?.name === 'AbortError'
    );
  } finally {
    clearTimeout(temporizador);
  }

  assert.equal(mensagens.at(-1).tipo, 'cancelar');
});

test('deve_rejeitar_identificador_invalido_sem_contatar_a_extensao', async () => {
  let chamado = false;

  await assert.rejects(
    consultarChave({
      chave: CHAVE_FICTICIA,
      consultaId: 'x',
      enviar: async () => { chamado = true; }
    }),
    /identificador da consulta é inválido/
  );
  assert.equal(chamado, false);
});

test('deve_recusar_conclusao_sem_xml_validado', async () => {
  const enviar = async mensagem => {
    if (mensagem.tipo === 'consultar') return respostaIniciada(mensagem);
    if (mensagem.tipo === 'status_consulta') {
      return {
        tipo: 'status_consulta',
        chave: mensagem.chave,
        consultaId: mensagem.consultaId,
        status: 'concluida',
        aguardandoValidacao: false
      };
    }
    if (mensagem.tipo === 'cancelar') return respostaCancelada(mensagem);
    throw new Error(`Mensagem inesperada: ${mensagem.tipo}`);
  };

  await assert.rejects(
    consultarChave({
      chave: CHAVE_FICTICIA,
      consultaId: CONSULTA_ID,
      enviar,
      esperar: async () => {}
    }),
    /concluída sem um XML validado/
  );
});
