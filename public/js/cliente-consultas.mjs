'use strict';

import { enviarMensagemExtensao } from './extensao.mjs';
import { validarXmlNfe } from './xml.mjs';
import { extrairDadosDanfe } from './danfe.mjs';

export const TEMPO_LIMITE_CONSULTA_MS = 30 * 60 * 1000;
const FORMATO_CONSULTA_ID = /^[A-Za-z0-9-]{8,64}$/;

export function erroCancelamento() {
  const erro = new Error('Consulta cancelada.');
  erro.name = 'AbortError';
  return erro;
}

export function aguardar(ms, signal) {
  if (signal?.aborted) {
    return Promise.reject(erroCancelamento());
  }
  return new Promise((resolve, reject) => {
    const limpar = () => signal?.removeEventListener?.('abort', aoAbortar);
    const timer = setTimeout(() => {
      limpar();
      resolve();
    }, ms);
    const aoAbortar = () => {
      clearTimeout(timer);
      limpar();
      reject(erroCancelamento());
    };
    signal?.addEventListener?.('abort', aoAbortar, { once: true });
  });
}

function verificarSinal(signal) {
  if (signal?.aborted) {
    throw erroCancelamento();
  }
}

async function rejeitarXml(enviar, chave, consultaId, mensagem) {
  try {
    await enviar({ tipo: 'xml_rejeitado', chave, consultaId, mensagem });
  } catch {
    // O erro original do XML é mais útil para o usuário.
  }
  const erro = new Error(mensagem);
  erro.codigo = 'XML_REJEITADO';
  throw erro;
}

export async function consultarChave({
  chave,
  consultaId: consultaIdRecebido,
  gerarId = () => globalThis.crypto.randomUUID(),
  signal,
  aoStatus = async () => {},
  aoValidarXml = async () => {},
  enviar = enviarMensagemExtensao,
  esperar = aguardar,
  intervaloPollMs = 500,
  Parser = globalThis.DOMParser,
  agora = () => Date.now(),
  tempoLimiteConsultaMs = TEMPO_LIMITE_CONSULTA_MS
}) {
  const consultaId = consultaIdRecebido || gerarId();
  if (typeof consultaId !== 'string' || !FORMATO_CONSULTA_ID.test(consultaId)) {
    const erro = new Error('O identificador da consulta é inválido.');
    erro.codigo = 'ID_INVALIDO';
    throw erro;
  }

  const iniciadoEm = agora();
  let inicioSolicitado = false;
  let cancelamentoTentado = false;
  const verificarTempo = () => {
    if (tempoLimiteConsultaMs > 0 && agora() - iniciadoEm >= tempoLimiteConsultaMs) {
      const minutos = Math.ceil(tempoLimiteConsultaMs / 60_000);
      const erro = new Error(`A consulta excedeu o tempo máximo de ${minutos} minutos.`);
      erro.codigo = 'TEMPO_LIMITE';
      throw erro;
    }
  };
  const verificarCondicoes = () => {
    verificarSinal(signal);
    verificarTempo();
  };
  const cancelarRemoto = async () => {
    if (cancelamentoTentado || !inicioSolicitado) {
      return true;
    }
    cancelamentoTentado = true;
    try {
      const resposta = await enviar({ tipo: 'cancelar', chave, consultaId });
      return resposta?.tipo === 'consulta_cancelada';
    } catch (erro) {
      return erro?.codigo === 'CONSULTA_INEXISTENTE';
    }
  };

  try {
    while (true) {
      verificarCondicoes();
      inicioSolicitado = true;
      const inicio = await enviar({ tipo: 'consultar', chave, consultaId });
      verificarCondicoes();

      if (inicio?.tipo === 'aguardar') {
        const restanteMs = Number(inicio.restanteMs);
        if (!Number.isFinite(restanteMs) || restanteMs <= 0) {
          throw new Error('A extensão retornou um tempo de espera inválido.');
        }
        await aoStatus({
          tipo: 'status_consulta',
          chave,
          consultaId,
          status: 'processando',
          detalhe: inicio.mensagem
        });
        await esperar(restanteMs, signal);
        continue;
      }

      if (inicio?.tipo !== 'consulta_iniciada' || inicio.consultaId !== consultaId) {
        throw new Error('A extensão não confirmou o início da consulta.');
      }
      break;
    }

    while (true) {
      verificarCondicoes();
      const atual = await enviar({ tipo: 'status_consulta', chave, consultaId });
      verificarCondicoes();
      if (atual?.tipo !== 'status_consulta' || atual.consultaId !== consultaId) {
        throw new Error('A extensão retornou um status de consulta inválido.');
      }
      await aoStatus(atual);
      verificarCondicoes();

      if (atual.status === 'erro') {
        throw new Error(atual.erro || 'A consulta terminou com erro.');
      }

      if (atual.aguardandoValidacao) {
        if (typeof atual.xml !== 'string') {
          throw new Error('A extensão não forneceu o XML para validação.');
        }
        const validacao = validarXmlNfe({
          xml: atual.xml,
          chaveEsperada: chave,
          Parser
        });
        if (!validacao.valido) {
          await rejeitarXml(enviar, chave, consultaId, validacao.erro);
        }

        let dados;
        try {
          dados = extrairDadosDanfe(validacao.documento);
          await aoValidarXml({ xml: atual.xml, dados, documento: validacao.documento, consultaId });
        } catch (erro) {
          if (signal?.aborted || erro?.name === 'AbortError') {
            throw erro;
          }
          await rejeitarXml(
            enviar,
            chave,
            consultaId,
            'O XML foi validado, mas não foi possível preparar o DANFE.'
          );
        }

        verificarCondicoes();
        const conclusao = await enviar({ tipo: 'xml_validado', chave, consultaId });
        verificarCondicoes();
        if (conclusao?.tipo !== 'consulta_concluida' || conclusao.consultaId !== consultaId) {
          throw new Error('A extensão não confirmou a conclusão da consulta.');
        }
        return { chave, consultaId, xml: atual.xml, dados };
      }

      if (atual.status === 'concluida') {
        throw new Error('A consulta foi concluída sem um XML validado pelo site.');
      }

      await esperar(intervaloPollMs, signal);
    }
  } catch (erro) {
    const cancelou = await cancelarRemoto();
    if (!cancelou && erro && typeof erro === 'object') {
      erro.cancelamentoRemotoFalhou = true;
    }
    throw erro;
  }
}
