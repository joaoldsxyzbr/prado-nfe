// Worker do site do Prado NF-e v2: os arquivos estáticos vêm de web/site
// (binding ASSETS no wrangler.jsonc). A raiz serve o index; o resto que não
// é arquivo responde 404 em vez de abrir rota.

export default {
  async fetch(request, env) {
    const url = new URL(request.url);
    if (url.pathname === '/') {
      const alvo = new URL('/index.html', url);
      return env.ASSETS.fetch(new Request(alvo.toString(), request));
    }
    return new Response('Não encontrado. Abra a raiz do site.', {
      status: 404,
      headers: { 'content-type': 'text/plain; charset=utf-8' }
    });
  }
};
