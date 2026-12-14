// Contrato do DOM com dados artificiais; nenhuma consulta externa.
const fs = require('node:fs');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const js = fs.readFileSync('src/PradoNFe.App/portal-download.js', 'utf8');
const endereco = 'https://www.nfe.fazenda.gov.br/portal/consultaCompleta.aspx';
const chave = '1234'.repeat(11);
class Elemento {
  constructor(innerText, aparece = true) { this.innerText=innerText; this.aparece=aparece; this.children=[]; this.cliques=0; }
  getClientRects() { return this.aparece ? [1] : []; }
  closest() { return null; }
  matches() { return false; }
  getAttribute() { return null; }
  click() { ++this.cliques; }
}
function verificar(opts = {}) {
  const rotulo = new Elemento('Chave de Acesso:');
  rotulo.nextElementSibling = new Elemento(opts.outra ? '4321 '.repeat(11) : '1234 '.repeat(11));
  const download = new Elemento('Download do documento *', !opts.oculto);
  const controles = [download, new Elemento('Nova Consulta')];
  if (opts.duplicado) controles.push(new Elemento('Download do documento*'));
  const doc = { querySelectorAll(seletor) {
    if (seletor.startsWith("input[id")) return opts.formulario ? [new Elemento('')] : [];
    if (seletor.startsWith('h1')) return opts.semResultado ? [] : [new Elemento('Dados da NFe')];
    if (seletor.startsWith('label')) return [rotulo];
    return controles;
  }};
  const location = new URL(opts.externa ? 'https://outro.test/portal/consulta' : endereco);
  const window = {}; window.top = window;
  const fn = vm.runInNewContext(js, {window, location, document:doc,
    HTMLElement:Elemento, HTMLInputElement: class {}, HTMLAnchorElement: class {},
    getComputedStyle: () => ({visibility:'visible'}), URL});
  return [fn(location.href, chave, !opts.somenteSonda), download.cliques];
}
assert.deepEqual(verificar(),[true,1]);
assert.deepEqual(verificar({somenteSonda:true}),[true,0]);
for (const f of ['outra','oculto','duplicado','formulario','semResultado','externa'])
  assert.deepEqual(verificar({[f]:true}),[false,0],f);
console.log('Contrato DOM Portal: 8 casos passaram.');
