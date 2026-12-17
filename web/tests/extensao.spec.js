// Teste da extensão: carrega web/extensao num contexto persistente, abre o
// site via file:// e confere o handshake. O ponto crítico é o teste anti-loop:
// prado:extensao deve aparecer EXATAMENTE uma vez. O loop da 2.0.0 gerava
// centenas por segundo e travava o navegador — este teste o teria pego.
// Precisa rodar com xvfb-run em CI (Chromium headed suporta MV3).

import { test, expect } from '@playwright/test';
import path from 'path';

const extensao = path.resolve('web/extensao');
const siteUrl = 'file://' + path.resolve('web/site/index.html');

test('extensao: handshake unico e sem loop de mensagens', async ({ browser }) => {
  const context = await browser.browserType().launchPersistentContext('', {
    headless: false,
    args: [
      '--load-extension=' + extensao,
      '--disable-extensions-except=' + extensao,
      '--no-first-run'
    ]
  });
  try {
    const page = await context.newPage();
    await page.addInitScript(() => {
      window.__pradoContagem = 0;
      window.addEventListener('message', (e) => {
        if (e.data && e.data.tipo === 'prado:extensao') window.__pradoContagem++;
      });
    });
    const erros = [];
    page.on('pageerror', e => erros.push(String(e)));

    await page.goto(siteUrl);
    await page.waitForFunction(() => window.__pradoContagem > 0, null, { timeout: 10000 });
    await page.waitForTimeout(3000); // se houver loop, explode aqui

    const contagem = await page.evaluate(() => window.__pradoContagem);
    expect(contagem).toBe(1); // uma única vez: presença, sem eco
    expect(erros).toEqual([]);
  } finally {
    await context.close();
  }
});

test('extensao: popup valida a chave', async ({ browser }) => {
  const context = await browser.browserType().launchPersistentContext('', {
    headless: false,
    args: [
      '--load-extension=' + extensao,
      '--disable-extensions-except=' + extensao
    ]
  });
  try {
    let sw = context.serviceWorkers()[0];
    if (!sw) sw = await context.waitForEvent('serviceworker', { timeout: 10000 });
    const id = new URL(sw.url()).host;
    const page = await context.newPage();
    await page.goto('chrome-extension://' + id + '/popup.html');
    await page.fill('#inpChave', '123');
    await expect(page.locator('#status')).toContainText('Faltam');
  } finally {
    await context.close();
  }
});
