'use strict';

export const ID_EXTENSAO = 'ojbimoiboekedibfadoadbepioagoekk';

const ERRO_AUSENTE = 'A extensão não foi detectada. Instale-a e libere o acesso a este site.';
const ERRO_CONEXAO = 'Não foi possível conectar. Confira se a extensão está ativa, se o ID não mudou e se o acesso a este site está liberado.';
const ERRO_RESPOSTA = 'A extensão retornou uma resposta inválida. Recarregue-a e tente novamente.';
const ERRO_TEMPO = 'A extensão não respondeu. Recarregue-a e tente novamente.';
const FORMATO_VERSAO = /^\d+\.\d+\.\d+$/;

export function verificarExtensao({
  runtime = globalThis.chrome?.runtime,
  tempoLimiteMs = 5000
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

      if (resposta?.tipo === 'erro') {
        const mensagem = typeof resposta.mensagem === 'string'
          ? resposta.mensagem.trim()
          : '';
        finalizar(new Error(mensagem || ERRO_RESPOSTA));
        return;
      }

      const respostaValida = resposta?.tipo === 'status'
        && typeof resposta.versao === 'string'
        && FORMATO_VERSAO.test(resposta.versao)
        && typeof resposta.consultaReal === 'boolean';

      if (!respostaValida) {
        finalizar(new Error(ERRO_RESPOSTA));
        return;
      }

      finalizar(null, {
        versao: resposta.versao,
        consultaReal: resposta.consultaReal
      });
    };

    try {
      runtime.sendMessage(ID_EXTENSAO, { tipo: 'status' }, receberResposta);
    } catch {
      finalizar(new Error(ERRO_CONEXAO));
    }
  });
}
