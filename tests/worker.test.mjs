import test from 'node:test';
import assert from 'node:assert/strict';
import worker from '../src/worker.mjs';

test('deve_servir_assets_com_cabecalhos_minimos_de_seguranca', async () => {
  let urlRecebida = '';
  const env = {
    ASSETS: {
      async fetch(request) {
        urlRecebida = request.url;
        return new Response('<html></html>', {
          status: 200,
          headers: { 'Content-Type': 'text/html; charset=utf-8' }
        });
      }
    }
  };

  const response = await worker.fetch(new Request('https://prado-nfe.exemplo.workers.dev/'), env);
  assert.equal(response.status, 200);
  assert.equal(urlRecebida, 'https://prado-nfe.exemplo.workers.dev/');
  assert.equal(response.headers.get('X-Content-Type-Options'), 'nosniff');
  assert.equal(response.headers.get('Referrer-Policy'), 'no-referrer');
  const csp = response.headers.get('Content-Security-Policy');
  assert.match(csp, /default-src 'self'/);
  assert.match(csp, /script-src 'self'/);
  assert.doesNotMatch(csp, /unsafe-inline|unsafe-eval/);
  assert.equal(await response.text(), '<html></html>');
});
