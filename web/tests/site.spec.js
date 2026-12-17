import { test, expect } from '@playwright/test';
import { fileURLToPath } from 'url';
import path from 'path';
import { readFileSync } from 'fs';

const siteUrl = 'file://' + path.resolve('web/site/index.html');

// Gera uma chave de 44 dígitos com DV módulo 11, igual à regra da SEFAZ.
function chaveValida(seed) {
  let base = '';
  for (let i = 0; i < 43; i++) base += (seed * (i + 7)) % 10;
  base = base.slice(0, 43).padEnd(43, '1');
  let peso = 2, soma = 0;
  for (let i = 42; i >= 0; i--) {
    soma += Number(base[i]) * peso;
    peso = peso === 9 ? 2 : peso + 1;
  }
  const dv = (11 - (soma % 11)) >= 10 ? 0 : (11 - (soma % 11));
  return base + dv;
}

// XML de NF-e mínimo, válido o bastante para o analisador do site.
function xmlNFe(chave) {
  return '<?xml version="1.0" encoding="UTF-8"?>\n' +
    '<nfeProc versao="4.00"><NFe><infNFe Id="NFe' + chave + '">' +
    '<ide><dhEmi>2026-12-01T10:00:00-03:00</dhEmi><nNF>123</nNF><serie>1</serie>' +
    '<natOp>VENDA</natOp><tpNF>1</tpNF></ide>' +
    '<emit><CNPJ>12345678000199</CNPJ><xNome>ACME LTDA</xNome></emit>' +
    '<dest><CNPJ>98765432000199</CNPJ><xNome>DESTINO LTDA</xNome></dest>' +
    '<det nItem="1"><prod><cProd>1</cProd><xProd>PRODUTO A</xProd><NCM>0001</NCM>' +
    '<CFOP>5102</CFOP><uCom>UN</uCom><qCom>1.0000</qCom><vUnCom>10.00</vUnCom>' +
    '<vProd>10.00</vProd></prod><imposto><ICMS><ICMS00><CST>00</CST><vBC>10.00</vBC>' +
    '<pICMS>18.00</pICMS><vICMS>1.80</vICMS></ICMS00></ICMS></imposto></det>' +
    '<total><ICMSTot><vNF>10.00</vNF><vBC>10.00</vBC><vICMS>1.80</vICMS>' +
    '<vProd>10.00</vProd></ICMSTot></total>' +
    '</infNFe></NFe><protNFe><infProt><nProt>123456</nProt>' +
    '<dhRecbto>2026-12-01T10:05:00-03:00</dhRecbto></infProt></protNFe></nfeProc>';
}

test.beforeEach(async ({ page }) => {
  const erros = [];
  page.on('pageerror', e => erros.push(String(e)));
  page.on('console', m => { if (m.type() === 'error') erros.push(m.text()); });
  await page.goto(siteUrl);
  await page.evaluate(() => window.__erros);
});

test('carrega sem erro de console', async ({ page }) => {
  await expect(page.locator('#barra')).toContainText('Cole uma ou mais chaves');
  await page.waitForTimeout(500);
  const erros = [];
  page.on('pageerror', e => erros.push(String(e)));
  await page.reload();
  await page.waitForTimeout(800);
  expect(erros).toEqual([]);
});

test('consultar separa validas de invalidas e desenha os cartoes', async ({ page }) => {
  const boa1 = chaveValida(3);
  const boa2 = chaveValida(7);
  const ruim = boa1.slice(0, 43) + ((Number(boa1[43]) + 1) % 10);
  await page.fill('#inpChaves', boa1 + '\n' + ruim + '\n' + boa2);
  await page.click('#btConsultar');
  await expect(page.locator('.cartao')).toHaveCount(2);
  await expect(page.locator('#resumo')).toContainText('2 chaves válidas');
  await expect(page.locator('#resumo')).toContainText('1 ignoradas');
  await expect(page.locator('.cartao .b').first()).toHaveText('NA FILA');
  await expect(page.locator('#barra')).toContainText('extensão não está instalada');
});

test('chave invalida solta e o site avisa em vez de ficar mudo', async ({ page }) => {
  await page.fill('#inpChaves', '123');
  await page.click('#btConsultar');
  await expect(page.locator('.cartao')).toHaveCount(0);
  await expect(page.locator('#barra')).toContainText('44 dígitos');
});

test('danfe renderiza previa interna a partir do XML', async ({ page }) => {
  const chave = chaveValida(11);
  const xml = xmlNFe(chave);
  const nota = await page.evaluate(async (args) => {
    const { xml, chave } = args;
    const n = analisar(xml, chave + '.xml', 'Portal/' + chave + '.xml', xml.length);
    n.texto = xml;
    return n;
  }, { xml, chave });
  const renderizado = await page.evaluate((n) => {
    const frag = Danfe.renderizar(n.texto, true);
    const div = document.createElement('div');
    div.appendChild(frag);
    return div.innerHTML;
  }, nota);
  expect(renderizado).toContain('PRÉVIA INTERNA');
  expect(renderizado).toContain('ACME LTDA');
  expect(renderizado).toContain('PRODUTO A');
});

test('analisar classifica xml de portal como copia', async ({ page }) => {
  const chave = chaveValida(13);
  const nota = await page.evaluate(async (args) => {
    return analisar(args.xml, args.chave + '.xml', 'Portal/' + args.chave + '.xml', args.xml.length);
  }, { xml: xmlNFe(chave), chave });
  expect(nota.status).toBe('portal');
  expect(nota.tipo).toBe('NF-e');
  expect(nota.emit).toBe('ACME LTDA');
  expect(nota.valor).toBe(10);
});

test('chave.js confere DV na pagina', async ({ page }) => {
  const boa = chaveValida(17);
  const res = await page.evaluate((c) => ({
    valida: PradoChave.valida(c),
    modelo: PradoChave.modelo(c),
    ehCTe: PradoChave.ehCTe(c)
  }), boa);
  expect(res.valida).toBe(true);
});
