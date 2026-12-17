import { test, expect } from '@playwright/test';
import path from 'path';
import os from 'os';
import http from 'http';
import { mkdtempSync } from 'fs';

const extensao = path.resolve('web/extensao');
const siteDir = path.resolve('web/site');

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

// Servidor estatico minimo em 127.0.0.1. O Chrome bloqueia content script
// em file:// sem o toggle "Permitir acesso a URLs de arquivo", que o CI nao
// pode ligar; via http a ponte injeta normalmente — e e assim que o CI testa
// o handshake de verdade.
function servirSite() {
  const tipos = { '.html': 'text/html; charset=utf-8', '.js': 'text/javascript; charset=utf-8',
    '.css': 'text/css; charset=utf-8' };
  const servidor = http.createServer((req, res) => {
    const nome = req.url === '/' ? 'index.html' : req.url.slice(1);
    import('fs').then(fs => {
      fs.readFile(path.join(siteDir, nome), (erro, dados) => {
        if (erro) { res.writeHead(404); res.end('Não encontrado.'); return; }
        res.writeHead(200, { 'content-type': tipos[path.extname(nome)] || 'application/octet-stream' });
        res.end(dados);
      });
    });
  });
  return new Promise(ok => servidor.listen(0, '127.0.0.1', () => {
    ok({ servidor: servidor, url: 'http://127.0.0.1:' + servidor.address().port });
  }));
}

test('extensao: handshake unico e sem loop de mensagens', async ({ browser }) => {
  const { servidor, url } = await servirSite();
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

    await page.goto(url + '/');
    await page.waitForFunction(() => window.__pradoContagem > 0, null, { timeout: 15000 });
    await page.waitForTimeout(3000); // se houver eco, a contagem explode aqui

    const contagem = await page.evaluate(() => window.__pradoContagem);
    expect(contagem).toBe(1); // uma unica vez: presenca, sem eco
    expect(erros).toEqual([]);
  } finally {
    await context.close();
    servidor.close();
  }
});

test('extensao: popup valida a chave', async ({ browser }) => {
  const context = await contextoExtensao(browser);
  try {
    let sw = context.serviceWorkers()[0];
    if (!sw) sw = await context.waitForEvent('serviceworker', { timeout: 15000 });
    const id = new URL(sw.url()).host;
    const page = await context.newPage();
    await page.goto('chrome-extension://' + id + '/popup.html');
    await page.fill('#inpChave', '123');
    await expect(page.locator('#status')).toContainText('Faltam');
  } finally {
    await context.close();
  }
});
