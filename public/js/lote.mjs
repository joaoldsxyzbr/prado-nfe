'use strict';

import { consultarChave } from './cliente-consultas.mjs';
import {
  aplicarTransicao,
  proximoPendente,
  transicionarItem
} from './estados.mjs';

export const MAXIMO_CHAVES_LOTE = 10;
export const INTERVALO_CONSULTAS_MS = 10_000;

export function validarQuantidadeLote(quantidade) {
  if (quantidade > MAXIMO_CHAVES_LOTE) {
    return `Informe no máximo ${MAXIMO_CHAVES_LOTE} chaves por lote; você informou ${quantidade}.`;
  }
  return null;
}

export function repetirItem(item) {
  Object.assign(item, transicionarItem(item, 'repetir'));
  item.detalhe = '';
  item.xml = null;
  item.dadosDanfe = null;
  item.consultaId = null;
  return item;
}

export async function executarLote({
  itens,
  consultar = consultarChave,
  gerarId = () => globalThis.crypto.randomUUID(),
  aoAtualizar = async () => {},
  aoMudarItem = async () => {},
  signal = { aborted: false }
}) {
  let concluidas = 0;
  let erros = 0;
  let cancelado = false;
  let cancelamentoRemotoFalhou = false;
  let indice = proximoPendente(itens);

  while (indice !== -1) {
    const item = itens[indice];
    if (signal.aborted) {
      cancelado = true;
      break;
    }

    item.consultaId = gerarId();
    item.xml = null;
    item.dadosDanfe = null;
    aplicarTransicao(item, 'iniciar');
    item.detalhe = 'Iniciando consulta...';
    item.tentativas = item.tentativas || 0;
    await aoMudarItem(item);
    await aoAtualizar();

    try {
      const resultado = await consultar({
        chave: item.chave,
        consultaId: item.consultaId,
        signal,
        aoStatus: async status => {
          if (status.status === 'aguardando_captcha'
            && item.status !== 'aguardando_captcha') {
            aplicarTransicao(item, 'captcha_solicitado');
          } else if (status.status === 'processando'
            && item.status === 'aguardando_captcha') {
            aplicarTransicao(item, 'captcha_resolvido');
          }
          item.detalhe = status.detalhe || '';
          await aoAtualizar();
        },
        aoValidarXml: async ({ xml, dados }) => {
          item.xml = xml;
          item.dadosDanfe = dados;
          await aoAtualizar();
        }
      });
      aplicarTransicao(item, 'sucesso');
      item.erro = null;
      item.detalhe = 'XML validado e DANFE gerado.';
      item.xml = resultado.xml;
      item.dadosDanfe = resultado.dados;
      concluidas += 1;
    } catch (erro) {
      item.xml = null;
      item.dadosDanfe = null;
      cancelamentoRemotoFalhou ||= Boolean(erro?.cancelamentoRemotoFalhou);

      if (signal.aborted || erro?.name === 'AbortError') {
        aplicarTransicao(item, 'cancelar');
        cancelado = true;
      } else if (erro?.codigo === 'CONSULTA_ATIVA') {
        aplicarTransicao(item, 'cancelar');
        item.detalhe = erro.message;
        await aoMudarItem(null);
        await aoAtualizar();
        throw erro;
      } else {
        const mensagem = erro instanceof Error ? erro.message : 'Erro desconhecido na consulta.';
        aplicarTransicao(item, 'erro', mensagem);
        erros += 1;
      }
    }

    await aoMudarItem(null);
    await aoAtualizar();
    if (cancelado) {
      break;
    }
    indice = proximoPendente(itens);
  }

  return { concluidas, erros, cancelado, cancelamentoRemotoFalhou };
}
