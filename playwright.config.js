import { defineConfig } from '@playwright/test';

// Dois projetos:
// - site: Chromium normal, abre web/site/index.html via file://
// - extensao: contexto persistente carregando web/extensao, com o site aberto
//   para o teste anti-loop. Em CI, o projeto extensao roda com xvfb-run
//   (modo headed), que é o único que suporta MV3 de forma estável.

export default defineConfig({
  testDir: 'web/tests',
  timeout: 30000,
  reporter: 'list',
  projects: [
    {
      name: 'site',
      use: { browserName: 'chromium' }
    }
  ]
});
