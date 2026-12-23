'use strict';

import { prepararLote } from './chaves.mjs';
import {
  enviarMensagemExtensao,
  verificarExtensao
} from './extensao.mjs';
import {
  executarLote,
  repetirItem,
  validarQuantidadeLote
} from './lote.mjs';
import { baixarXml, renderizarLote } from './interface.mjs';

export function mensagemConexaoSucesso({
  versao,
  consultaReal,
  implementada,
  validadaPortal
}) {
  const mensagem = `Extensão v${versao} conectada.`;
  if (implementada && validadaPortal === false) {
    return `${mensagem} Automação implementada; validação real no Portal ainda pendente.`;
  }
  if (!consultaReal) {
    return `${mensagem} A consulta real ainda não está implementada.`;
  }
  return mensagem;
}

export async function conectarPelaInterface({ botao, status, runtime }) {
  const desabilitadoAnteriormente = botao.disabled;
  botao.disabled = true;
  status.textContent = 'Conectando à extensão...';

  try {
    const resultado = await verificarExtensao({ runtime });
    status.textContent = mensagemConexaoSucesso(resultado);
    return resultado;
  } catch (erro) {
    status.textContent = erro instanceof Error
      ? erro.message
      : 'Não foi possível conectar à extensão.';
    return null;
  } finally {
    botao.disabled = desabilitadoAnteriormente;
  }
}

export function iniciarAplicacao({
  documento = globalThis.document,
  runtime = globalThis.chrome?.runtime,
  preparar = prepararLote,
  executar = executarLote,
  enviar = enviarMensagemExtensao,
  renderizar = renderizarLote,
  baixarXmlItem = baixarXml,
  criarAbortController = () => new AbortController()
} = {}) {
  const campoChaves = documento.querySelector('#chaves');
  const botaoConsultar = documento.querySelector('#consultar');
  const botaoTestar = documento.querySelector('#iniciar');
  const botaoCancelar = documento.querySelector('#cancelar');
  const botaoRepetir = documento.querySelector('#repetir');
  const status = documento.querySelector('#status');
  const lista = documento.querySelector('#lista-resultados');

  let itens = [];
  let emAndamento = false;
  let cancelando = false;
  let consultaOrfa = false;
  let consultaOrfaId = null;
  let consultaOrfaChave = null;
  let controlador = null;
  let chaveAtual = null;
  let consultaIdAtual = null;
  let ultimaChave = null;
  let ultimaConsultaId = null;
  let ultimaAssinatura = null;

  const assinaturaItens = () => itens.map(item => [
    item.chave,
    item.status,
    item.erro,
    item.detalhe,
    Boolean(item.xml),
    Boolean(item.dadosDanfe)
  ].join('|')).join('||');

  const atualizar = () => {
    const assinatura = assinaturaItens();
    if (assinatura !== ultimaAssinatura) {
      renderizar(lista, itens, {
        document: documento,
        aoBaixarXml: item => baixarXmlItem(item, { document: documento })
      });
      ultimaAssinatura = assinatura;
    }
    const ocupado = emAndamento || cancelando;
    botaoConsultar.disabled = ocupado || consultaOrfa;
    botaoTestar.disabled = ocupado;
    botaoCancelar.disabled = cancelando || !(emAndamento || consultaOrfa);
    botaoCancelar.textContent = consultaOrfa && !emAndamento
      ? 'Cancelar consulta ativa'
      : 'Cancelar lote';
    botaoRepetir.disabled = ocupado || consultaOrfa || !itens.some(item => item.status === 'erro');
  };

  const processar = async alvos => {
    if (emAndamento || cancelando) {
      return;
    }
    if (consultaOrfa) {
      status.textContent = 'Cancelar a consulta ativa antes de iniciar outro lote.';
      atualizar();
      return;
    }

    emAndamento = true;
    const controller = criarAbortController();
    controlador = controller;
    chaveAtual = null;
    consultaIdAtual = null;
    consultaOrfaId = null;
    consultaOrfaChave = null;
    status.textContent = 'Processando lote...';
    atualizar();

    try {
      const resultado = await executar({
        itens: alvos,
        signal: controller.signal,
        aoMudarItem: async item => {
          if (item) {
            chaveAtual = item.chave;
            consultaIdAtual = item.consultaId;
            ultimaChave = item.chave;
            ultimaConsultaId = item.consultaId;
          } else {
            chaveAtual = null;
            consultaIdAtual = null;
          }
        },
        aoAtualizar: atualizar
      });

      if (resultado.cancelamentoRemotoFalhou) {
        consultaOrfa = true;
        consultaOrfaId = ultimaConsultaId;
        consultaOrfaChave = ultimaChave;
        status.textContent = 'Não foi possível confirmar o cancelamento remoto. Use Cancelar consulta ativa para tentar novamente.';
      } else if (resultado.cancelado || controller.signal.aborted) {
        status.textContent = 'Lote cancelado. Os itens não processados continuam pendentes.';
      } else {
        const concluidas = itens.filter(item => item.status === 'concluida').length;
        const erros = itens.filter(item => item.status === 'erro').length;
        const invalidas = itens.filter(item => item.status === 'invalida').length;
        status.textContent = `Lote finalizado: ${concluidas} concluída(s), ${erros} com erro e ${invalidas} inválida(s).`;
      }
    } catch (erro) {
      if (erro?.codigo === 'CONSULTA_ATIVA') {
        consultaOrfa = true;
        consultaOrfaId = erro.consultaId || ultimaConsultaId;
        consultaOrfaChave = erro.chave || ultimaChave;
        status.textContent = 'Já existe uma consulta ativa na extensão. Use Cancelar consulta ativa antes de continuar.';
      } else {
        status.textContent = erro instanceof Error
          ? erro.message
          : 'Não foi possível processar o lote.';
      }
    } finally {
      emAndamento = false;
      cancelando = false;
      controlador = null;
      chaveAtual = null;
      consultaIdAtual = null;
      atualizar();
    }
  };

  const iniciarLote = async () => {
    if (emAndamento || cancelando) {
      return;
    }
    if (consultaOrfa) {
      status.textContent = 'Cancelar a consulta ativa antes de iniciar outro lote.';
      atualizar();
      return;
    }

    const lote = preparar(campoChaves.value);
    itens = lote.itens;
    ultimaAssinatura = null;
    atualizar();

    if (lote.total === 0) {
      status.textContent = 'Informe ao menos uma chave de acesso.';
      return;
    }
    const erroQuantidade = validarQuantidadeLote(lote.total);
    if (erroQuantidade) {
      status.textContent = erroQuantidade;
      return;
    }
    if (lote.validas === 0) {
      status.textContent = 'Nenhuma chave válida para consultar. Corrija os itens destacados.';
      return;
    }

    await processar(itens.filter(item => item.status === 'pendente'));
  };

  const cancelarLote = async () => {
    if (cancelando || (!emAndamento && !consultaOrfa)) {
      return;
    }

    if (emAndamento) {
      cancelando = true;
      controlador?.abort();
      status.textContent = 'Cancelando lote...';
      atualizar();
      return;
    }

    cancelando = true;
    status.textContent = 'Cancelando consulta ativa...';
    atualizar();
    try {
      const consultaId = consultaOrfaId || ultimaConsultaId;
      const mensagem = { tipo: 'cancelar' };
      if (consultaId) {
        mensagem.consultaId = consultaId;
        mensagem.chave = consultaOrfaChave || ultimaChave;
      }
      const resposta = await enviar(mensagem, { runtime });
      if (resposta?.tipo !== 'consulta_cancelada') {
        throw new Error('A extensão não confirmou o cancelamento.');
      }
      consultaOrfa = false;
      consultaOrfaId = null;
      consultaOrfaChave = null;
      status.textContent = 'Consulta ativa cancelada. Você já pode iniciar outro lote.';
    } catch (erro) {
      if (erro?.codigo === 'CONSULTA_INEXISTENTE') {
        consultaOrfa = false;
        consultaOrfaId = null;
        consultaOrfaChave = null;
        status.textContent = 'A consulta ativa foi encerrada ou substituída. Tente iniciar novamente.';
      } else {
        consultaOrfa = true;
        status.textContent = erro instanceof Error
          ? erro.message
          : 'Não foi possível cancelar a consulta ativa.';
      }
    } finally {
      cancelando = false;
      atualizar();
    }
  };

  const repetirErros = async () => {
    if (emAndamento || cancelando || consultaOrfa) {
      return;
    }
    const alvos = itens.filter(item => item.status === 'erro');
    for (const item of alvos) {
      repetirItem(item);
    }
    atualizar();
    await processar(alvos);
  };

  botaoConsultar.addEventListener('click', () => { void iniciarLote(); });
  botaoTestar.addEventListener('click', () => {
    void conectarPelaInterface({ botao: botaoTestar, status, runtime });
  });
  botaoCancelar.addEventListener('click', () => { void cancelarLote(); });
  botaoRepetir.addEventListener('click', () => { void repetirErros(); });
  atualizar();

  return {
    iniciarLote,
    cancelarLote,
    repetirErros,
    obterEstado: () => ({
      itens,
      emAndamento,
      cancelando,
      consultaOrfa,
      consultaOrfaId,
      chaveAtual,
      consultaIdAtual
    })
  };
}

if (typeof document !== 'undefined') {
  iniciarAplicacao({ documento: document });
}
