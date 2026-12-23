'use strict';

import { analisarChave } from './chaves.mjs';
import {
  CAMINHOS_OFICIAIS,
  INTERVALO_CONSULTAS_MS,
  ORIGEM_PORTAL,
  TAMANHO_MAXIMO_XML,
  origemDoRemetente
} from './protocolo.mjs';

const ERRO_OPERACAO = 'Não foi possível concluir a operação. Recarregue a extensão e tente novamente.';
const ESTADOS_FINAIS = new Set(['concluida', 'erro']);
const FORMATO_CONSULTA_ID = /^[A-Za-z0-9-]{8,64}$/;

function respostaErro(mensagem, codigo = 'ERRO_OPERACAO') {
  return { tipo: 'erro', codigo, mensagem };
}

function textoLimitado(valor, limite = 500) {
  return typeof valor === 'string' ? valor.trim().slice(0, limite) : '';
}

function idValido(consultaId) {
  return typeof consultaId === 'string' && FORMATO_CONSULTA_ID.test(consultaId);
}

function estadoInicial() {
  return { ativa: null, ultimaInicio: 0 };
}

export class ControladorConsultas {
  constructor({ portal, storage, agora = () => Date.now() }) {
    if (!portal || !storage) {
      throw new Error('Portal e armazenamento são obrigatórios.');
    }
    this.portal = portal;
    this.storage = storage;
    this.agora = agora;
    this.fila = Promise.resolve();
  }

  serializar(operacao) {
    const resultado = this.fila.then(operacao);
    this.fila = resultado.catch(() => {});
    return resultado;
  }

  async lerEstado() {
    return await this.storage.load() || estadoInicial();
  }

  async salvarEstado(estado) {
    await this.storage.save(estado);
  }

  async despacharExterna(mensagem) {
    return this.serializar(async () => {
      try {
        switch (mensagem?.tipo) {
          case 'consultar':
            return await this.iniciar(mensagem.chave, mensagem.consultaId);
          case 'status_consulta':
            return await this.obterStatus(mensagem.chave, mensagem.consultaId);
          case 'xml_validado':
            return await this.xmlValidado(mensagem.chave, mensagem.consultaId);
          case 'xml_rejeitado':
            return await this.xmlRejeitado(
              mensagem.chave,
              mensagem.consultaId,
              mensagem.mensagem
            );
          case 'cancelar':
            return await this.cancelar(mensagem.chave, mensagem.consultaId);
          default:
            return respostaErro('Mensagem não reconhecida.', 'MENSAGEM_DESCONHECIDA');
        }
      } catch {
        return respostaErro(ERRO_OPERACAO);
      }
    });
  }

  async despacharInterna(mensagem, remetente) {
    const url = remetente?.url || remetente?.tab?.url;
    if (origemDoRemetente({ url }) !== ORIGEM_PORTAL) {
      return respostaErro('Origem interna não permitida.', 'ORIGEM_INVALIDA');
    }

    const tabId = remetente?.tab?.id;
    if (!Number.isInteger(tabId)) {
      return respostaErro('Aba de origem não identificada.', 'ABA_INVALIDA');
    }

    return this.serializar(async () => {
      try {
        switch (mensagem?.tipo) {
          case 'portal_pronta':
            return await this.prepararPagina(tabId);
          case 'portal_captcha':
            return await this.captchaSolicitado(
              tabId,
              mensagem.chave,
              mensagem.consultaId
            );
          case 'portal_processando':
            return await this.processando(
              tabId,
              mensagem.chave,
              mensagem.consultaId,
              mensagem.detalhe
            );
          case 'portal_xml':
            return await this.receberXml(tabId, mensagem);
          case 'portal_erro':
            return await this.erroPortal(
              tabId,
              mensagem.chave,
              mensagem.consultaId,
              mensagem.mensagem
            );
          default:
            return respostaErro('Mensagem interna não reconhecida.', 'MENSAGEM_DESCONHECIDA');
        }
      } catch {
        return respostaErro(ERRO_OPERACAO);
      }
    });
  }

  async iniciar(chave, consultaId) {
    const analise = analisarChave(chave);
    if (!analise.valida) {
      return respostaErro(analise.erro, 'CHAVE_INVALIDA');
    }
    if (!idValido(consultaId)) {
      return respostaErro('O identificador da consulta é inválido.', 'ID_INVALIDO');
    }

    const estado = await this.lerEstado();
    if (estado.ativa && !ESTADOS_FINAIS.has(estado.ativa.status)) {
      return {
        ...respostaErro('Já existe uma consulta em andamento.', 'CONSULTA_ATIVA'),
        chave: estado.ativa.chave,
        consultaId: estado.ativa.consultaId
      };
    }

    const agora = this.agora();
    const restante = estado.ultimaInicio > 0
      ? INTERVALO_CONSULTAS_MS - (agora - estado.ultimaInicio)
      : 0;
    if (restante > 0) {
      const restanteMs = Math.max(1, Math.ceil(restante));
      const segundos = Math.ceil(restanteMs / 1000);
      return {
        tipo: 'aguardar',
        restanteMs,
        mensagem: `Aguarde ${segundos} ${segundos === 1 ? 'segundo' : 'segundos'} antes da próxima consulta.`
      };
    }

    if (estado.ativa?.tabId) {
      try {
        await this.portal.cancelar(estado.ativa.tabId);
      } catch {
        // A aba anterior pode já ter sido fechada pelo usuário.
      }
    }

    let tabId;
    try {
      tabId = await this.portal.iniciar(analise.chave);
    } catch {
      return respostaErro(
        'Não foi possível abrir o Portal Nacional. Confira sua conexão e tente novamente.',
        'ABERTURA_PORTAL'
      );
    }
    if (!Number.isInteger(tabId)) {
      return respostaErro('O navegador não retornou uma aba válida para o Portal.', 'ABA_INVALIDA');
    }

    estado.ativa = {
      chave: analise.chave,
      consultaId,
      tabId,
      status: 'processando',
      erro: null,
      detalhe: 'Abrindo o Portal Nacional...',
      xml: null,
      aguardandoValidacao: false
    };
    estado.ultimaInicio = this.agora();
    await this.salvarEstado(estado);
    return { tipo: 'consulta_iniciada', chave: analise.chave, consultaId };
  }

  async obterStatus(chave, consultaId) {
    const estado = await this.lerEstado();
    const ativa = estado.ativa;
    if (!ativa || ativa.chave !== chave || ativa.consultaId !== consultaId) {
      return respostaErro('Consulta não encontrada ou já encerrada.', 'CONSULTA_INEXISTENTE');
    }

    const resposta = {
      tipo: 'status_consulta',
      chave: ativa.chave,
      consultaId: ativa.consultaId,
      status: ativa.status,
      erro: ativa.erro,
      detalhe: ativa.detalhe,
      aguardandoValidacao: ativa.aguardandoValidacao
    };
    if (ativa.aguardandoValidacao && typeof ativa.xml === 'string') {
      resposta.xml = ativa.xml;
    }
    return resposta;
  }

  async xmlValidado(chave, consultaId) {
    const estado = await this.lerEstado();
    const ativa = estado.ativa;
    if (!ativa || ativa.chave !== chave || ativa.consultaId !== consultaId) {
      return respostaErro('Consulta não encontrada ou já encerrada.', 'CONSULTA_INEXISTENTE');
    }
    if (!ativa.aguardandoValidacao) {
      return respostaErro('Não há XML aguardando validação para esta consulta.', 'XML_AUSENTE');
    }

    ativa.status = 'concluida';
    ativa.detalhe = 'XML validado; DANFE liberado.';
    ativa.erro = null;
    ativa.xml = null;
    ativa.aguardandoValidacao = false;
    await this.salvarEstado(estado);
    return { tipo: 'consulta_concluida', chave, consultaId };
  }

  async xmlRejeitado(chave, consultaId, mensagem) {
    const estado = await this.lerEstado();
    const ativa = estado.ativa;
    if (!ativa || ativa.chave !== chave || ativa.consultaId !== consultaId) {
      return respostaErro('Consulta não encontrada ou já encerrada.', 'CONSULTA_INEXISTENTE');
    }
    if (!ativa.aguardandoValidacao) {
      return respostaErro('Não há XML aguardando validação para esta consulta.', 'XML_AUSENTE');
    }

    ativa.status = 'erro';
    ativa.erro = textoLimitado(mensagem) || 'O XML oficial foi recusado.';
    ativa.detalhe = '';
    ativa.xml = null;
    ativa.aguardandoValidacao = false;
    await this.salvarEstado(estado);
    return { tipo: 'erro_registrado', chave, consultaId };
  }

  async cancelar(chave = null, consultaId = null) {
    const estado = await this.lerEstado();
    const ativa = estado.ativa;
    if (!ativa) {
      return respostaErro('Nenhuma consulta ativa para cancelar.', 'CONSULTA_INEXISTENTE');
    }
    if (!consultaId) {
      return respostaErro('O identificador da consulta é obrigatório.', 'ID_OBRIGATORIO');
    }
    if (!idValido(consultaId)) {
      return respostaErro('O identificador da consulta é inválido.', 'ID_INVALIDO');
    }
    if (ativa.consultaId !== consultaId || (chave && ativa.chave !== chave)) {
      return respostaErro('Consulta não encontrada ou já encerrada.', 'CONSULTA_INEXISTENTE');
    }

    const cancelada = { chave: ativa.chave, consultaId: ativa.consultaId };
    estado.ativa = null;
    await this.salvarEstado(estado);
    if (ativa.tabId) {
      try {
        await this.portal.cancelar(ativa.tabId);
      } catch {
        // A aba pode já ter sido fechada pelo usuário.
      }
    }
    return { tipo: 'consulta_cancelada', ...cancelada };
  }

  async estadoPorTab(tabId) {
    const estado = await this.lerEstado();
    const ativa = estado.ativa;
    if (!ativa || ativa.tabId !== tabId || ESTADOS_FINAIS.has(ativa.status)) {
      return null;
    }
    return { estado, ativa };
  }

  async estadoParaEvento(tabId, chave, consultaId) {
    const contexto = await this.estadoPorTab(tabId);
    if (!contexto || contexto.ativa.chave !== chave
      || contexto.ativa.consultaId !== consultaId) {
      return null;
    }
    return contexto;
  }

  async prepararPagina(tabId) {
    const contexto = await this.estadoPorTab(tabId);
    if (!contexto) {
      return { tipo: 'ignorada' };
    }
    await this.portal.preparar(
      tabId,
      contexto.ativa.chave,
      contexto.ativa.consultaId
    );
    return { tipo: 'ok' };
  }

  async captchaSolicitado(tabId, chave, consultaId) {
    const contexto = await this.estadoParaEvento(tabId, chave, consultaId);
    if (!contexto) {
      return { tipo: 'ignorada' };
    }
    contexto.ativa.status = 'aguardando_captcha';
    contexto.ativa.detalhe = 'Resolva o captcha na aba do Portal; o envio será automático após a validação.';
    contexto.ativa.erro = null;
    await this.salvarEstado(contexto.estado);
    return { tipo: 'ok' };
  }

  async processando(tabId, chave, consultaId, detalhe) {
    const contexto = await this.estadoParaEvento(tabId, chave, consultaId);
    if (!contexto) {
      return { tipo: 'ignorada' };
    }
    contexto.ativa.status = 'processando';
    contexto.ativa.detalhe = textoLimitado(detalhe, 300)
      || 'Consulta em andamento no Portal Nacional...';
    contexto.ativa.erro = null;
    await this.salvarEstado(contexto.estado);
    return { tipo: 'ok' };
  }

  async receberXml(tabId, mensagem) {
    const contexto = await this.estadoParaEvento(
      tabId,
      mensagem?.chave,
      mensagem?.consultaId
    );
    if (!contexto || contexto.ativa.aguardandoValidacao) {
      return { tipo: 'ignorada' };
    }

    let url;
    try {
      url = new URL(mensagem.url);
    } catch {
      return respostaErro('A origem do XML é inválida.', 'ORIGEM_INVALIDA');
    }
    if (url.origin !== ORIGEM_PORTAL
      || !CAMINHOS_OFICIAIS.some(caminho => url.pathname.startsWith(caminho))) {
      return respostaErro('Somente downloads do Portal Nacional são aceitos.', 'ORIGEM_INVALIDA');
    }
    if (typeof mensagem.xml !== 'string'
      || !mensagem.xml.trim()
      || new TextEncoder().encode(mensagem.xml).length > TAMANHO_MAXIMO_XML) {
      return respostaErro('O XML está vazio ou excede o limite de 5 MB.', 'XML_INVALIDO');
    }

    contexto.ativa.status = 'processando';
    contexto.ativa.detalhe = 'XML oficial recebido; validando na página...';
    contexto.ativa.erro = null;
    contexto.ativa.xml = mensagem.xml;
    contexto.ativa.aguardandoValidacao = true;
    await this.salvarEstado(contexto.estado);
    return { tipo: 'ok' };
  }

  async erroPortal(tabId, chave, consultaId, mensagem) {
    const contexto = await this.estadoParaEvento(tabId, chave, consultaId);
    if (!contexto) {
      return { tipo: 'ignorada' };
    }
    contexto.ativa.status = 'erro';
    contexto.ativa.erro = textoLimitado(mensagem) || 'O Portal retornou um erro.';
    contexto.ativa.detalhe = '';
    contexto.ativa.xml = null;
    contexto.ativa.aguardandoValidacao = false;
    await this.salvarEstado(contexto.estado);
    return { tipo: 'ok' };
  }

  async paginaCarregada(tabId, url) {
    if (origemDoRemetente({ url }) !== ORIGEM_PORTAL) {
      return { tipo: 'ignorada' };
    }
    return this.serializar(() => this.prepararPagina(tabId));
  }

  async abaFechada(tabId) {
    return this.serializar(async () => {
      const contexto = await this.estadoPorTab(tabId);
      if (!contexto) {
        return { tipo: 'ignorada' };
      }
      contexto.ativa.status = 'erro';
      contexto.ativa.erro = 'A aba do Portal foi fechada antes da conclusão.';
      contexto.ativa.detalhe = '';
      contexto.ativa.xml = null;
      contexto.ativa.aguardandoValidacao = false;
      await this.salvarEstado(contexto.estado);
      return { tipo: 'ok' };
    });
  }
}
