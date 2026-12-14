const fs = require('node:fs');
const assert = require('node:assert/strict');
const { JSDOM } = require('jsdom');
const js = fs.readFileSync('src/PradoNFe.App/portal-download.js','utf8');
const url = 'https://www.nfe.fazenda.gov.br/portal/consultaCompleta.aspx';
const chave = '1234'.repeat(11);
function verificar({pagina='resultado',mudar=()=>{},endereco=url,clicar=true} = {}) {
  const html=fs.readFileSync('tests/fixtures/portal-'+pagina+'.html','utf8');
  const { window } = new JSDOM(html, {url:endereco,runScripts:'outside-only'});
  Object.defineProperty(window.HTMLElement.prototype,'innerText',{ configurable:true,get(){return this.textContent;} });
  window.HTMLElement.prototype.getClientRects=function(){
    return this.closest('[hidden]') || this.style.display==='none' ? [] : [{}];
  };
  mudar(window.document);
  let cliques=0;
  window.document.addEventListener('click',e=>{e.preventDefault();++cliques;});
  const resultado=window.eval(js)(endereco,chave,clicar);
  window.close();
  return [resultado,cliques];
}
assert.deepEqual(verificar(),[true,1]);
assert.deepEqual(verificar({clicar:false}),[true,0]);
assert.deepEqual(verificar({pagina:'formulario'}),[false,0]);
assert.deepEqual(verificar({endereco:'https://fora.test/portal/consulta'}),[false,0]);
assert.deepEqual(verificar({mudar:d=>d.querySelector('.chave').textContent='4321 '.repeat(11)}),[false,0]);
assert.deepEqual(verificar({mudar:d=>d.querySelector('h2').textContent='Erro de consulta'}),[false,0]);
assert.deepEqual(verificar({mudar:d=>d.querySelector('#baixar').hidden=true}),[false,0]);
assert.deepEqual(verificar({mudar:d=>d.querySelector('#baixar').remove()}),[false,0]);
assert.deepEqual(verificar({mudar:d=>d.body.append(d.querySelector('#baixar').cloneNode(true))}),[false,0]);
console.log('Fixtures HTML Portal: 9 casos passaram.');
