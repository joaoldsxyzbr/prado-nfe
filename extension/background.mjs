'use strict';

import { ControladorConsultas } from './controlador.mjs';
import {
  URL_PORTAL,
  tratarMensagemExterna
} from './protocolo.mjs';

const chromeApi = globalThis.chrome;
let controlador = null;

if (chromeApi) {
  const portal = {
    async iniciar() {
      const tab = await chromeApi.tabs.create({ url: URL_PORTAL, active: true });
      return tab.id;
    },
    async preparar(tabId, chave, consultaId) {
      await chromeApi.tabs.sendMessage(tabId, {
        tipo: 'preparar_consulta',
        chave,
        consultaId
      });
    },
    async cancelar(tabId) {
      await chromeApi.tabs.remove(tabId);
    }
  };
  const storage = {
    async load() {
      const resultado = await chromeApi.storage.session.get('estadoConsulta');
      return resultado.estadoConsulta || null;
    },
    async save(estado) {
      await chromeApi.storage.session.set({ estadoConsulta: estado });
    }
  };

  controlador = new ControladorConsultas({ portal, storage });

  if (chromeApi.runtime?.onMessageExternal) {
    chromeApi.runtime.onMessageExternal.addListener((mensagem, remetente, sendResponse) =>
      tratarMensagemExterna(mensagem, remetente, sendResponse, controlador)
    );
  }

  if (chromeApi.runtime?.onMessage) {
    chromeApi.runtime.onMessage.addListener((mensagem, remetente, sendResponse) => {
      if (remetente.id && chromeApi.runtime.id && remetente.id !== chromeApi.runtime.id) {
        return false;
      }
      controlador.despacharInterna(mensagem, remetente).then(sendResponse).catch(() => {
        sendResponse({ tipo: 'erro', mensagem: 'Não foi possível processar o evento do Portal.' });
      });
      return true;
    });
  }

  if (chromeApi.tabs?.onUpdated) {
    chromeApi.tabs.onUpdated.addListener((tabId, info, tab) => {
      if (info.status === 'complete' && tab.url) {
        void controlador.paginaCarregada(tabId, tab.url).catch(() => {});
      }
    });
  }

  if (chromeApi.tabs?.onRemoved) {
    chromeApi.tabs.onRemoved.addListener(tabId => {
      void controlador.abaFechada(tabId).catch(() => {});
    });
  }
}
