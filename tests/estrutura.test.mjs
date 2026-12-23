import test from 'node:test';
import assert from 'node:assert/strict';
import { readFile } from 'node:fs/promises';

const raiz = new URL('../', import.meta.url);
const ler = caminho => readFile(new URL(caminho, raiz), 'utf8');

test('site_inicial_deve_ser_estatico_e_acessivel', async () => {
  const html = await ler('public/index.html');
  assert.match(html, /<html lang="pt-BR">/);
  assert.match(html, /<textarea[^>]*id="chaves"/);
  assert.match(html, /<button[^>]*id="iniciar"[^>]*>Testar conexão<\/button>/);
  assert.match(html, /O teste não envia as chaves/);
  assert.match(html, /aria-live="polite"/);
  assert.match(html, /<meta name="theme-color" content="#0b0d10">/);
  assert.match(html, /<meta name="description"/);
  assert.match(html, /<textarea[^>]*spellcheck="false"/);
  assert.match(html, /<script type="module" src="\.\/js\/app\.mjs"><\/script>/);
  assert.doesNotMatch(html, /(?:src|href)="https?:\/\//i);
  assert.doesNotMatch(html, /<script(?![^>]*\bsrc=)[^>]*>/i);
  await ler('public/styles.css');
  await ler('public/js/app.mjs');
  await ler('public/js/extensao.mjs');
});

test('extensao_inicial_deve_ser_mv3_local_e_com_permissoes_minimas', async () => {
  const manifest = JSON.parse(await ler('extension/manifest.json'));
  assert.equal(manifest.manifest_version, 3);
  assert.equal(manifest.version, '1.0.0');
  assert.equal(manifest.minimum_chrome_version, '102');
  assert.equal(manifest.background.type, 'module');
  assert.deepEqual(manifest.host_permissions, ['https://www.nfe.fazenda.gov.br/*']);
  assert.deepEqual(manifest.permissions.sort(), ['storage', 'tabs']);
  assert.deepEqual(manifest.content_scripts, [{
    matches: ['https://www.nfe.fazenda.gov.br/*'],
    js: ['portal.js'],
    run_at: 'document_idle'
  }]);
  assert.deepEqual(manifest.externally_connectable, {
    matches: ['https://pradonfe.joaolds.xyz.br/*']
  });
  const background = await ler(`extension/${manifest.background.service_worker}`);
  assert.match(background, /onMessageExternal\.addListener\(/);
  assert.match(background, /tratarMensagemExterna/);
  await ler('extension/protocolo.mjs');
  await ler('extension/portal.js');
  await ler('extension/controlador.mjs');

  const { VERSAO_EXTENSAO } = await import('../extension/protocolo.mjs');
  assert.equal(VERSAO_EXTENSAO, manifest.version);
});

test('site_deve_ser_escuro_fluido_e_respeitar_movimento_reduzido', async () => {
  const css = await ler('public/styles.css');
  assert.match(css, /color-scheme:\s*dark/);
  assert.match(css, /font-family:\s*system-ui/);
  assert.match(css, /clamp\(/);
  assert.match(css, /transition:/);
  assert.match(css, /@media \(prefers-reduced-motion:\s*reduce\)/);
  assert.doesNotMatch(css, /@import|https?:\/\//i);
});

test('release_v0_0_1_deve_ter_pacote_e_instrucoes_de_instalacao', async () => {
  const notas = await ler('docs/release-v0.0.1.md');
  assert.match(notas, /# Release v0\.0\.1/);
  assert.match(notas, /prado-nfe-extensao-v0\.0\.1\.zip/);
  assert.match(notas, /Carregar sem compactação/);
  assert.match(notas, /A consulta real ainda não está implementada/);
});

test('release_v0_0_2_deve_preservar_o_id_e_documentar_o_teste_de_conexao', async () => {
  const notas = await ler('docs/release-v0.0.2.md');
  assert.match(notas, /# Release v0\.0\.2/);
  assert.match(notas, /prado-nfe-extensao-v0\.0\.2\.zip/);
  assert.match(notas, /mesma pasta/);
  assert.match(notas, /teste de conexão/);
  assert.match(notas, /A consulta real ainda não está implementada/);
});

test('danfe_deve_ter_estilo_proprio_para_o_resumo_verdinhos', async () => {
  const css = await ler('public/styles.css');
  assert.match(css, /\.danfe-verdinhos\s*\{/);
});

test('worker_deve_usar_assets_estaticos_sem_dependencias', async () => {
  const texto = await ler('wrangler.jsonc');
  const config = JSON.parse(texto);
  assert.equal(config.main, 'src/worker.mjs');
  assert.equal(config.assets.directory, './public');
  assert.equal(config.assets.binding, 'ASSETS');
  assert.deepEqual(config.routes, [{
    pattern: 'pradonfe.joaolds.xyz.br',
    custom_domain: true
  }]);
  assert.doesNotMatch(texto, /node_modules|npm install/);
});
