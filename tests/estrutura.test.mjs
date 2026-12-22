import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';

const raiz = new URL('../', import.meta.url);
const ler = caminho => readFile(new URL(caminho, raiz), 'utf8');

test('site_inicial_deve_ser_estatico_e_acessivel', async () => {
  const html = await ler('public/index.html');
  assert.match(html, /<html lang="pt-BR">/);
  assert.match(html, /<textarea[^>]*id="chaves"/);
  assert.match(html, /<button[^>]*id="iniciar"/);
  assert.match(html, /aria-live="polite"/);
  assert.match(html, /<script type="module" src="\.\/js\/app\.mjs"><\/script>/);
  assert.doesNotMatch(html, /(?:src|href)="https?:\/\//i);
  assert.doesNotMatch(html, /<script(?![^>]*\bsrc=)[^>]*>/i);
  await ler('public/styles.css');
  await ler('public/js/app.mjs');
});

test('extensao_inicial_deve_ser_mv3_local_e_com_permissoes_minimas', async () => {
  const manifest = JSON.parse(await ler('extension/manifest.json'));
  assert.equal(manifest.manifest_version, 3);
  assert.equal(manifest.background.type, 'module');
  assert.deepEqual(manifest.host_permissions, ['https://www.nfe.fazenda.gov.br/*']);
  assert.deepEqual(manifest.permissions.sort(), ['downloads', 'scripting', 'tabs']);
  assert.equal(manifest.externally_connectable, undefined);
  await ler(`extension/${manifest.background.service_worker}`);
  await ler('extension/portal.js');
});

test('worker_deve_usar_assets_estaticos_sem_dependencias', async () => {
  const config = await ler('wrangler.jsonc');
  assert.match(config, /"main"\s*:\s*"src\/worker\.mjs"/);
  assert.match(config, /"directory"\s*:\s*"\.\/public"/);
  assert.match(config, /"binding"\s*:\s*"ASSETS"/);
  assert.doesNotMatch(config, /node_modules|npm install/);
});
