'use strict';

(() => {
  const ORIGEM_PORTAL = 'https://www.nfe.fazenda.gov.br';
  const CAMINHOS_OFICIAIS = ['/portal/', '/arearestrita/'];
  const TAMANHO_MAXIMO_XML = 5 * 1024 * 1024;
  const FORMATO_CONSULTA_ID = /^[A-Za-z0-9-]{8,64}$/;
  const MENSAGEM_CERTIFICADO = 'Para fazer o download é necessário possuir um certificado digital.\n\nClique em Ok para iniciar o download.';
  const SELETORES = Object.freeze({
    chave: '#ctl00_ContentPlaceHolder1_txtChaveAcessoResumo, input.txtChaveAcesso',
    continuar: '#ctl00_ContentPlaceHolder1_btnConsultarHCaptcha',
    captcha: '.h-captcha, .g-recaptcha',
    token: '[name="h-captcha-response"], [name="g-recaptcha-response"]',
    download: '#ctl00_ContentPlaceHolder1_btnDownload',
    erros: '#ctl00_ContentPlaceHolder1_vdsErrosHCaptcha'
  });

  function validarUrlOficial(valor, urlBase) {
    let url;
    try {
      url = new URL(valor, urlBase);
    } catch {
      throw new Error('A origem do download é inválida.');
    }
    if (url.origin !== ORIGEM_PORTAL
      || !CAMINHOS_OFICIAIS.some(caminho => url.pathname.startsWith(caminho))) {
      throw new Error('Somente downloads do Portal Nacional são aceitos.');
    }
    return url;
  }

  function tokenCaptchaPreenchido(document) {
    return Array.from(document.querySelectorAll(SELETORES.token))
      .some(campo => String(campo.value || '').trim().length > 0);
  }

  function criarDadosDownload(form, botao, FormDataClass = globalThis.FormData) {
    if (!form || !botao?.name || typeof FormDataClass !== 'function') {
      throw new Error('O formulário oficial de download não foi localizado.');
    }
    const dados = new FormDataClass(form);
    dados.append(botao.name, botao.value || 'Download do documento*');
    return dados;
  }

  async function lerRespostaXml(response, { urlBase } = {}) {
    if (!response?.ok) {
      throw new Error('O Portal recusou o download. Confira o certificado e suas permissões.');
    }

    const url = validarUrlOficial(response.url || urlBase, urlBase);
    const headers = response.headers;
    const contentType = headers?.get?.('content-type') || '';
    if (/text\/html/i.test(contentType)) {
      throw new Error('O Portal retornou uma página em vez do XML. Confira o certificado e tente novamente.');
    }
    const tamanhoDeclarado = Number(headers?.get?.('content-length') || 0);
    if (tamanhoDeclarado > TAMANHO_MAXIMO_XML) {
      throw new Error('O XML excede o tamanho máximo permitido de 5 MB.');
    }

    const xml = await response.text();
    if (!xml.trim()) {
      throw new Error('O download oficial retornou um arquivo vazio.');
    }
    if (new TextEncoder().encode(xml).length > TAMANHO_MAXIMO_XML) {
      throw new Error('O XML excede o tamanho máximo permitido de 5 MB.');
    }
    return { xml, url: url.href };
  }

  function criarExecutorPortal({
    document = globalThis.document,
    location = globalThis.location,
    notificar = async () => ({ tipo: 'ok' }),
    fetchImpl = globalThis.fetch?.bind(globalThis),
    FormDataClass = globalThis.FormData,
    MutationObserverClass = globalThis.MutationObserver,
    confirmar = globalThis.confirm?.bind(globalThis),
    agendarIntervalo = (callback, ms) => globalThis.setInterval(callback, ms),
    cancelarIntervalo = id => globalThis.clearInterval(id)
  } = {}) {
    const estado = {
      chave: '',
      consultaId: '',
      captchaConfigurado: false,
      captchaTimer: null,
      verificandoToken: false,
      enviado: false,
      resultadoObservado: false,
      verificandoResultado: false,
      downloadEmAndamento: false,
      downloadConcluido: false,
      erroNotificado: false
    };
    const botoesConfigurados = new WeakSet();

    const avisar = (tipo, detalhe = '') => notificar({
      tipo,
      chave: estado.chave,
      consultaId: estado.consultaId,
      detalhe,
      mensagem: detalhe
    });

    const pararCaptcha = () => {
      if (estado.captchaTimer !== null) {
        cancelarIntervalo(estado.captchaTimer);
        estado.captchaTimer = null;
      }
    };

    const observarResultado = () => {
      if (estado.resultadoObservado || !document?.body
        || typeof MutationObserverClass !== 'function') {
        return;
      }
      estado.resultadoObservado = true;
      const observer = new MutationObserverClass(() => {
        void verificarResultado();
      });
      observer.observe(document.body, { childList: true, subtree: true });
    };

    const configurarDownload = async botao => {
      if (botoesConfigurados.has(botao)) {
        return;
      }
      botoesConfigurados.add(botao);
      await avisar(
        'portal_processando',
        'Na aba do Portal, clique em Download do documento, confirme o aviso e selecione o certificado A1 quando solicitado.'
      );

      document.addEventListener('click', async event => {
        const alvo = event.target;
        if (alvo !== botao && !botao.contains?.(alvo)) {
          return;
        }
        event.preventDefault();
        event.stopPropagation?.();
        event.stopImmediatePropagation?.();
        if (estado.downloadEmAndamento || estado.downloadConcluido) {
          return;
        }
        if (typeof confirmar === 'function' && !confirmar(MENSAGEM_CERTIFICADO)) {
          await avisar(
            'portal_processando',
            'Download cancelado. Clique no botão do Portal para tentar novamente.'
          );
          return;
        }

        estado.downloadEmAndamento = true;
        botao.disabled = true;
        try {
          await avisar(
            'portal_processando',
            'Download oficial solicitado; selecione o certificado A1 se o navegador pedir.'
          );
          const form = botao.form || document.querySelector('form');
          const acao = validarUrlOficial(form?.action || location.href, location.href).href;
          const dados = criarDadosDownload(form, botao, FormDataClass);
          const response = await fetchImpl(acao, {
            method: 'POST',
            body: dados,
            credentials: 'include',
            redirect: 'error'
          });
          const { xml, url } = await lerRespostaXml(response, { urlBase: acao });
          const resposta = await notificar({
            tipo: 'portal_xml',
            chave: estado.chave,
            consultaId: estado.consultaId,
            xml,
            url
          });
          if (resposta?.tipo !== 'ok') {
            throw new Error(
              resposta?.mensagem || 'A extensão ignorou o XML oficial; tente novamente.'
            );
          }
          estado.downloadConcluido = true;
        } catch (erro) {
          await avisar(
            'portal_erro',
            erro instanceof Error ? erro.message : 'Não foi possível capturar o XML oficial.'
          );
        } finally {
          estado.downloadEmAndamento = false;
          botao.disabled = estado.downloadConcluido;
        }
      }, true);
    };

    const verificarResultado = async () => {
      if (estado.verificandoResultado || estado.erroNotificado) {
        return;
      }
      estado.verificandoResultado = true;
      try {
        const botao = document.querySelector(SELETORES.download);
        if (botao) {
          await configurarDownload(botao);
          return;
        }
        const erros = document.querySelector(SELETORES.erros);
        const mensagem = String(erros?.textContent || '').trim();
        if (mensagem && erros?.style?.display !== 'none') {
          estado.erroNotificado = true;
          await avisar('portal_erro', mensagem);
        }
      } finally {
        estado.verificandoResultado = false;
      }
    };

    const configurarCaptcha = async () => {
      if (estado.captchaConfigurado) {
        return;
      }
      if (!document.querySelector(SELETORES.captcha)) {
        throw new Error('O captcha do Portal não foi localizado. Recarregue a página e tente novamente.');
      }
      const botaoContinuar = document.querySelector(SELETORES.continuar);
      if (!botaoContinuar) {
        throw new Error('O botão Continuar do Portal não foi localizado.');
      }
      estado.captchaConfigurado = true;
      await avisar(
        'portal_captcha',
        'Resolva o captcha na aba do Portal; o envio será automático após a validação.'
      );

      const verificarToken = async () => {
        if (estado.verificandoToken || estado.enviado
          || !tokenCaptchaPreenchido(document)) {
          return;
        }
        estado.verificandoToken = true;
        try {
          if (!tokenCaptchaPreenchido(document)) {
            return;
          }
          await avisar('portal_processando', 'Captcha resolvido; conferindo o token...');
          if (!tokenCaptchaPreenchido(document)) {
            await avisar(
              'portal_captcha',
              'O captcha foi reiniciado; resolva o novo desafio para continuar.'
            );
            return;
          }
          estado.enviado = true;
          pararCaptcha();
          botaoContinuar.click();
          observarResultado();
        } finally {
          estado.verificandoToken = false;
        }
      };

      if (typeof MutationObserverClass === 'function') {
        const observer = new MutationObserverClass(() => {
          void verificarToken();
        });
        observer.observe(document.body, {
          childList: true,
          subtree: true,
          attributes: true,
          attributeFilter: ['value', 'data-h-captcha-response']
        });
      }
      document.addEventListener('input', () => { void verificarToken(); }, true);
      document.addEventListener('change', () => { void verificarToken(); }, true);
      estado.captchaTimer = agendarIntervalo(() => { void verificarToken(); }, 500);
      await verificarToken();
      observarResultado();
    };

    const executar = async (chave, consultaId) => {
      try {
        if (!/^\d{44}$/.test(String(chave || ''))) {
          throw new Error('A chave recebida pela página do Portal é inválida.');
        }
        if (typeof consultaId !== 'string' || !FORMATO_CONSULTA_ID.test(consultaId)) {
          throw new Error('O identificador da consulta é inválido.');
        }
        if (location.origin !== ORIGEM_PORTAL) {
          throw new Error('A automação só pode executar no Portal Nacional oficial.');
        }
        estado.chave = chave;
        estado.consultaId = consultaId;

        const campoChave = document.querySelector(SELETORES.chave);
        if (campoChave) {
          if (campoChave.value !== chave) {
            campoChave.value = chave;
            campoChave.dispatchEvent(new Event('input', { bubbles: true }));
            campoChave.dispatchEvent(new Event('change', { bubbles: true }));
          }
          await configurarCaptcha();
          return { tipo: 'ok' };
        }

        const botaoDownload = document.querySelector(SELETORES.download);
        if (botaoDownload) {
          await configurarDownload(botaoDownload);
          return { tipo: 'ok' };
        }

        await avisar(
          'portal_processando',
          'Aguardando o resultado ou uma ação manual no Portal Nacional...'
        );
        observarResultado();
        await verificarResultado();
        return { tipo: 'ok' };
      } catch (erro) {
        pararCaptcha();
        const mensagem = erro instanceof Error
          ? erro.message
          : 'Não foi possível automatizar a página do Portal.';
        await avisar('portal_erro', mensagem);
        return { tipo: 'erro', mensagem };
      }
    };

    return { executar };
  }

  function criarListenerPortal(executor) {
    return (mensagem, remetente, sendResponse) => {
      if (mensagem?.tipo !== 'preparar_consulta') {
        return false;
      }
      sendResponse({ tipo: 'ok' });
      void executor.executar(mensagem.chave, mensagem.consultaId);
      return false;
    };
  }

  const api = {
    MENSAGEM_CERTIFICADO,
    SELETORES,
    criarDadosDownload,
    criarExecutorPortal,
    criarListenerPortal,
    lerRespostaXml,
    tokenCaptchaPreenchido,
    validarUrlOficial
  };

  if (typeof module !== 'undefined' && module.exports) {
    module.exports = api;
  }

  if (globalThis.chrome?.runtime?.onMessage
    && typeof document !== 'undefined'
    && typeof location !== 'undefined'
    && location.origin === ORIGEM_PORTAL) {
    const enviar = mensagem => new Promise(resolve => {
      globalThis.chrome.runtime.sendMessage(mensagem, resposta => {
        const erro = globalThis.chrome.runtime.lastError;
        resolve(erro ? { tipo: 'erro', mensagem: erro.message } : resposta);
      });
    });
    const executor = criarExecutorPortal({ notificar: enviar });
    globalThis.chrome.runtime.onMessage.addListener(criarListenerPortal(executor));
    enviar({ tipo: 'portal_pronta' });
  }
})();
