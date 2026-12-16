'use strict';

// Popup da extensão: valida a chave e abre a página de consulta do Portal.
// Endereços públicos do Portal, os mesmos que o app usa no PortalForm.

const NFE_CONSULTA = 'https://www.nfe.fazenda.gov.br/portal/consultaRecaptcha.aspx?tipoConsulta=completa&tipoConteudo=XbSeqxE8pl8=';
const CTE_INICIO = 'https://www.cte.fazenda.gov.br/portal/principal.aspx';

const el = id => document.getElementById(id);

el('inpChave').addEventListener('input', () => {
  const chave = PradoChave.soDigitos(el('inpChave').value);
  if (chave.length === 0) el('status').textContent = '';
  else if (chave.length !== 44) el('status').textContent = 'Faltam ' + (44 - chave.length) + ' dígitos.';
  else el('status').textContent = PradoChave.valida(chave)
    ? 'Chave válida (' + (PradoChave.ehCTe(chave) ? 'CT-e' : 'NF-e') + ').'
    : 'Dígito verificador não confere.';
});

async function abrir(url) {
  const chave = PradoChave.soDigitos(el('inpChave').value);
  if (!PradoChave.valida(chave)) {
    el('status').textContent = 'Cole uma chave válida (44 dígitos).';
    return;
  }
  await chrome.storage.local.set({ 'prado:chave': chave });
  await chrome.tabs.create({ url: url });
  window.close();
}

el('btNFe').addEventListener('click', () => abrir(NFE_CONSULTA));
el('btCTe').addEventListener('click', () => abrir(CTE_INICIO));

// Estado da captura: o XML lido do Portal fica guardado para o site.
chrome.storage.local.get('prado:xml', dados => {
  const xml = dados['prado:xml'];
  el('xml').textContent = xml
    ? 'XML em mãos: ' + xml.chave + ', ' + Math.round(xml.bytes / 1024) + ' KB, via ' + xml.origem + '.'
    : 'Nenhum XML capturado nesta máquina ainda.';
});
