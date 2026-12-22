'use strict';

import { tratarMensagemExterna } from './protocolo.mjs';

if (globalThis.chrome?.runtime?.onMessageExternal) {
  globalThis.chrome.runtime.onMessageExternal.addListener(tratarMensagemExterna);
}
