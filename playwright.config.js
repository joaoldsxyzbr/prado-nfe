import { defineConfig } from '@playwright/test';

// Dois projetos separados, cada um com seu arquivo:
// - site: Chromium headless, abre web/site/index.html via file://
// - extensao: contexto persistente carregando web/extensao (MV3 so e
//   estavel em headed; em CI roda sob xvfb-run).
// Sem o testMatch de cada projeto, os dois arquivos rodariam juntos e os
// testes da extensao falhariam sem display.

export default defineConfig({
  testDir: 'web/tests',
  timeout: 30000,
  reporter: 'list',
  projects: [
    {
      name: 'site',
      use: { browserName: 'chromium' },
      testMatch: /site\.spec\.js/
    },
    {
      name: 'extensao',
      use: { browserName: 'chromium' },
      testMatch: /extensao\.spec\.js/
    }
  ]
});
