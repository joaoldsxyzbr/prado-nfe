'use strict';

export const ID_EXTENSAO = 'fllemehpcaoenidmjfimigedaklcadaf';

const ERRO_AUSENTE = 'A extensão não foi detectada. Instale-a e libere o acesso a este site.';
const ERRO_CONEXAO = 'Não foi possível conectar. Confira se a extensão está ativa, se o ID não mudou e se o acesso a este site está liberado.';
const ERRO_RESPOSTA = 'A extensão retornou uma resposta inválida. Recarregue-a e tente novamente.';
const ERRO_TEMPO = 'A extensão não respondeu. Recarregue-a e tente novamente.';
const FORMATO_VERSAO = /^\d+\.\d+\.\d+$/;

export function enviarMensagemExtensao(mensagem, {
  runtime = globalThis.chrome?.runtime,
  tempoLimiteMs = 15_000
} = {}) {
  return new Promise((resolve, reject) => {
    if (typeof runtime?.sendMessage !== 'function') {
      reject(new Error(ERRO_AUSENTE));
      return;
    }

    let concluido = false;
    let timer;
    const finalizar = (erro, resultado) => {
      if (concluido) {
        return;
      }
      concluido = true;
      if (timer !== undefined) {
        clearTimeout(timer);
      }
      if (erro) {
        reject(erro);
      } else {
        resolve(resultado);
      }
    };

    timer = setTimeout(() => {
      finalizar(new Error(ERRO_TEMPO));
    }, tempoLimiteMs);

    const receberResposta = resposta => {
      if (runtime.lastError) {
        finalizar(new Error(ERRO_CONEXAO));
        return;
      }
      if (!resposta || typeof resposta !== 'object' || Array.isArray(resposta)) {
        finalizar(new Error(ERRO_RESPOSTA));
        return;
      }
      if (resposta.tipo === 'erro') {
        const mensagemErro = typeof resposta.mensagem === 'string'
          ? resposta.mensagem.trim()
          : '';
        const erro = new Error(mensagemErro || ERRO_RESPOSTA);
        erro.codigo = typeof resposta.codigo === 'string'
          ? resposta.codigo
          : 'ERRO_EXTENSAO';
        if (typeof resposta.consultaId === 'string') {
          erro.consultaId = resposta.consultaId;
        }
        if (typeof resposta.chave === 'string') {
          erro.chave = resposta.chave;
        }
        finalizar(erro);
        return;
      }
      finalizar(null, resposta);
    };

    try {
      runtime.sendMessage(ID_EXTENSAO, mensagem, receberResposta);
    } catch {
      finalizar(new Error(ERRO_CONEXAO));
    }
  });
}

export async function verificarExtensao(opcoes = {}) {
  const resposta = await enviarMensagemExtensao(
    { tipo: 'status' },
    { tempoLimiteMs: 5000, ...opcoes }
  );
  const respostaValida = resposta?.tipo === 'status'
    && typeof resposta.versao === 'string'
    && FORMATO_VERSAO.test(resposta.versao)
    && typeof resposta.consultaReal === 'boolean'
    && (resposta.implementada === undefined || typeof resposta.implementada === 'boolean')
    && (resposta.validadaPortal === undefined || typeof resposta.validadaPortal === 'boolean');

  if (!respostaValida) {
    throw new Error(ERRO_RESPOSTA);
  }

  const resultado = {
    versao: resposta.versao,
    consultaReal: resposta.consultaReal
  };
  if (typeof resposta.implementada === 'boolean') {
    resultado.implementada = resposta.implementada;
  }
  if (typeof resposta.validadaPortal === 'boolean') {
    resultado.validadaPortal = resposta.validadaPortal;
  }
  return resultado;
}
