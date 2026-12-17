import { test, expect } from '@playwright/test';
import path from 'path';
import os from 'os';
import { mkdtempSync } from 'fs';

const extensao = path.resolve('web/extensao');
const siteUrl = 'file://' + path.resolve('web/site/index.html');

// Cada teste precisa de um perfil proprio: launchPersistentContext recusa
// diretorio vazio e reutilizar o mesmo perfil entre testes vaza estado da
// extensao.
function novoPerfil() {
  return mkdtempSync(path.join(os.tmpdir(), 'prado-ext-'));
}

function contextoExtensao(browser) {
  return browser.browserType().launchPersistentContext(novoPerfil(), {
    headless: false,
    args: [
      '--load-extension=' + extensao,
      '--disable-extensions-except=' + extensao,
      '--no-first-run'
    ]
  });
}

test('extensao: handshake unico e sem loop de mensagens', async ({ browser }) => {
  const context = await contextoExtensao(browser);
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
    await page.waitForTimeout(3000); // se houver eco, a contagem explode aqui

    const contagem = await page.evaluate(() => window.__pradoContagem);
    expect(contagem).toBe(1); // uma unica vez: presenca, sem eco
    expect(erros).toEqual([]);
  } finally {
    await context.close();
  }
});

test('extensao: popup valida a chave', async ({ browser }) => {
  const context = await contextoExtensao(browser);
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
