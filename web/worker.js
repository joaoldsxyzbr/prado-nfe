// Worker do site do Prado NF-e: os arquivos estáticos vêm de web/site
// (binding de assets no wrangler.jsonc). Este módulo só responde o que não é
// arquivo, para o site não ficar com rota aberta.

export default {
  async fetch(request) {
    return new Response('Não encontrado. Abra a raiz do site.', {
      status: 404,
      headers: { 'content-type': 'text/plain; charset=utf-8' }
    });
  }
};
