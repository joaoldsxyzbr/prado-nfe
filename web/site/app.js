'use strict';

// Site do Prado NF-e em HTML, CSS e JS puro, sem dependências e sem servidor.
// Duas visões, como o app: consulta por chave (uma ou várias) e notas salvas.
// A consulta é local: procura primeiro no acervo em disco, sem certificado e
// sem rede. O que não está no acervo pode ser aberto no Portal pela extensão.

const LIMITE_BYTES = 20 * 1024 * 1024;

// Endereços públicos do Portal, os mesmos do PortalForm.
const NFE_CONSULTA = 'https://www.nfe.fazenda.gov.br/portal/consultaRecaptcha.aspx?tipoConsulta=completa&tipoConteudo=XbSeqxE8pl8=';
const CTE_INICIO = 'https://www.cte.fazenda.gov.br/portal/principal.aspx';

const STATUS = {
  completo: 'Completo',
  portal: 'Cópia do Portal',
  resumo: 'Só resumo',
  evento: 'Evento',
  divergente: 'Id divergente',
  invalido: 'Inválido',
  grande: 'Acima de 20 MB',
  desconhecido: 'Desconhecido'
};

// Para o índice da consulta: o melhor documento de cada chave.
const ORDEM_STATUS = {
  completo: 0, portal: 1, divergente: 2, resumo: 3, evento: 4,
  grande: 5, invalido: 6, desconhecido: 7
};

const el = id => document.getElementById(id);
const soDigitos = t => String(t || '').replace(/\D+/g, '');
const normaliza = t => String(t || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '')
  .replace(/\s+/g, ' ').trim().toLowerCase();

const validaChave = c => {
  if (!/^\d{44}$/.test(c)) return false;
  let peso = 2, soma = 0;
  for (let i = 42; i >= 0; i--) {
    soma += Number(c[i]) * peso;
    peso = peso === 9 ? 2 : peso + 1;
  }
  const dv = 11 - (soma % 11);
  return (dv >= 10 ? 0 : dv) === Number(c[43]);
};

const moeda = v => typeof v === 'number' && isFinite(v)
  ? v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' })
  : '—';

const dataLegivel = t => {
  if (!t) return '—';
  const d = new Date(t);
  return isNaN(d.getTime()) ? '—' : d.toLocaleDateString('pt-BR');
};

const kb = n => n ? Math.round(n / 1024) + ' kB' : '—';

function textoDe(doc, seletor) {
  const e = doc.querySelector(seletor);
  return e ? e.textContent.trim() : '';
}

function numeroDe(doc, seletor) {
  const t = textoDe(doc, seletor).replace(/\./g, '').replace(',', '.');
  if (t === '') return null;
  const n = Number(t);
  return isFinite(n) ? n : null;
}

function classificarPasta(caminho) {
  const m = caminho.match(/^(\d{14})\/(NFe|CTe)\/(\d{4}-\d{2})\//);
  if (m) return m[2] + ' ' + m[3] + ' (' + m[1] + ')';
  return /^Portal\//.test(caminho) ? 'Portal' : '—';
}

function analisar(texto, nomeArquivo, caminho, tamanho) {
  const base = {
    caminho: caminho,
    tamanho: tamanho,
    chave: (soDigitos(nomeArquivo).match(/\d{44}/) || [''])[0],
    tipo: '—', emit: '', cnpjEmit: '', destino: '', emissao: '', valor: null,
    pasta: classificarPasta(caminho), status: 'desconhecido'
  };
  if (tamanho > LIMITE_BYTES) return Object.assign({}, base, { status: 'grande' });
  const doc = new DOMParser().parseFromString(texto, 'text/xml');
  const raiz = doc.documentElement ? doc.documentElement.tagName : '';
  if (!raiz || doc.querySelector('parsererror') || /^html$/i.test(raiz)) {
    return Object.assign({}, base, { status: 'invalido' });
  }
  const chaveResumo = soDigitos(textoDe(doc, 'chNFe, chCTe'));
  const chave = base.chave || chaveResumo;
  if (raiz === 'resNFe' || raiz === 'resCte') {
    return Object.assign({}, base, {
      chave: chave,
      tipo: raiz === 'resNFe' ? 'NF-e' : 'CT-e',
      status: 'resumo',
      emit: textoDe(doc, 'xNome'),
      cnpjEmit: soDigitos(textoDe(doc, 'CNPJ')),
      emissao: textoDe(doc, 'dhEmi, dEmi'),
      valor: numeroDe(doc, 'vNF, vTPrest')
    });
  }
  if (/evento/i.test(raiz)) return Object.assign({}, base, { chave: chave, status: 'evento' });
  const infNFe = doc.querySelector('infNFe');
  const infCte = doc.querySelector('infCte');
  if (infNFe || infCte) {
    const inf = infNFe || infCte;
    const id = (inf.getAttribute('Id') || '').replace(/^(NFe|CTe)/, '');
    const tipo = infNFe ? 'NF-e' : 'CT-e';
    const status = id && chave && id !== chave ? 'divergente'
      : /^Portal\//.test(caminho) ? 'portal' : 'completo';
    return Object.assign({}, base, {
      chave: id || chave,
      tipo: tipo,
      status: status,
      emit: textoDe(doc, 'emit > xNome'),
      cnpjEmit: soDigitos(textoDe(doc, 'emit > CNPJ')),
      destino: textoDe(doc, 'dest > xNome, toma > xNome, rem > xNome, exped > xNome, receb > xNome'),
      emissao: textoDe(doc, 'ide > dhEmi, ide > dEmi'),
      valor: infNFe ? numeroDe(doc, 'total > ICMSTot > vNF') : numeroDe(doc, 'vPrest > vTPrest')
    });
  }
  return Object.assign({}, base, { chave: chave });
}

let notas = [];
let indice = new Map();
let visaoAtual = 'consulta';
let extensaoDisponivel = false;
let origemDanfe = 'consulta';
let fila = [];
let abertos = new Set();

// ---------- Acervo ----------

async function varrer(dir, prefixo, saida) {
  for await (const par of dir.entries()) {
    const nome = par[0];
    const item = par[1];
    const caminho = prefixo + nome;
    if (item.kind === 'file') {
      if (/\.xml$/i.test(nome)) saida.push({ arquivo: await item.getFile(), caminho: caminho });
    } else if (item.kind === 'directory' && nome !== '_prado') {
      await varrer(item, caminho + '/', saida);
    }
  }
}

function montarIndice() {
  indice = new Map();
  for (const n of notas) {
    if (!n.chave) continue;
    const atual = indice.get(n.chave);
    if (!atual || ORDEM_STATUS[n.status] < ORDEM_STATUS[atual.status]) indice.set(n.chave, n);
  }
}

async function lerEntradas(entradas) {
  notas = notas.filter(n => n.origemExtensao);
  el('caminho').textContent = 'Lendo ' + entradas.length + ' arquivos...';
  for (const entrada of entradas) {
    let nota = null;
    try {
      const texto = await entrada.arquivo.text();
      nota = analisar(texto, entrada.arquivo.name, entrada.caminho, entrada.arquivo.size);
    } catch (e) {
      nota = Object.assign({}, {
        caminho: entrada.caminho, tamanho: entrada.arquivo.size, chave: '', tipo: '—',
        emit: '', cnpjEmit: '', destino: '', emissao: '', valor: null,
        pasta: classificarPasta(entrada.caminho), status: 'invalido'
      });
    }
    nota.arquivo = entrada.arquivo;
    notas.push(nota);
  }
  montarIndice();
  el('caminho').textContent = entradas.length + ' arquivos XML';
  desenhar();
}

async function abrirPasta() {
  if (window.showDirectoryPicker) {
    try {
      const dir = await window.showDirectoryPicker({ mode: 'read' });
      const saida = [];
      await varrer(dir, '', saida);
      await lerEntradas(saida);
      return;
    } catch (e) {
      if (e && e.name === 'AbortError') return;
    }
  }
  el('inpPasta').click();
}

// ---------- Visões ----------

function mostrarVisao(nome) {
  visaoAtual = nome;
  el('visaoConsulta').hidden = nome !== 'consulta';
  el('visaoSalvas').hidden = nome !== 'salvas';
  el('visaoDanfe').hidden = nome !== 'danfe';
  el('btConsulta').classList.toggle('ativa', nome === 'consulta');
  el('btSalvas').classList.toggle('ativa', nome === 'salvas');
}

// ---------- Consulta por chave ----------

function extrairChaves(texto) {
  const bruto = String(texto || '');
  const vistas = new Set();
  const add = c => { if (c && !vistas.has(c)) vistas.add(c); };
  for (const linha of bruto.split(/\r?\n/)) {
    for (const c of (soDigitos(linha).match(/\d{44}/g) || [])) add(c);
  }
  for (const token of bruto.split(/[\s,;]+/)) {
    const d = soDigitos(token);
    if (d.length === 44) add(d);
  }
  return Array.from(vistas);
}

const chaveBonita = c => c.replace(/(\d{4})(?=\d)/g, '$1 ');

function botaoAcao(texto, aoClicar) {
  const b = document.createElement('button');
  b.type = 'button';
  b.className = 'acao';
  b.textContent = texto;
  b.addEventListener('click', aoClicar);
  return b;
}

async function textoDaNota(nota) {
  if (typeof nota.texto === 'string') return nota.texto;
  return nota.arquivo.text();
}

// XML que a extensão leu no Portal entra no acervo em memória, com o mesmo
// tratamento de um arquivo da pasta Portal: nada é gravado em disco.
function incorporarXml(xml) {
  if (!xml || typeof xml.texto !== 'string') return false;
  const chave = String(xml.chave || '');
  if (!validaChave(chave)) return false;
  const nota = analisar(xml.texto, chave + '.xml', 'Portal/' + chave + '.xml',
    xml.bytes || xml.texto.length);
  if (!nota.chave) return false;
  nota.texto = xml.texto;
  nota.origemExtensao = true;
  guardarCaptura(nota.chave, xml.texto);
  notas = notas.filter(n => !(n.origemExtensao && n.chave === nota.chave));
  notas.push(nota);
  montarIndice();
  desenhar();
  consultar();
  el('statusConsulta').textContent = 'XML recebido da extensão: ' + chave
    + '. Já dá para ver o DANFE e baixar o arquivo.';
  fila = fila.filter(c => c !== chave && !indice.has(c));
  if (fila.length) setTimeout(() => abrirProximo(true), 1200);
  return true;
}

async function baixarXml(nota) {
  try {
    const texto = await textoDaNota(nota);
    const url = URL.createObjectURL(new Blob([texto], { type: 'application/xml' }));
    const a = document.createElement('a');
    a.href = url;
    a.download = nota.chave + '.xml';
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(() => URL.revokeObjectURL(url), 5000);
  } catch (e) {
    el('statusConsulta').textContent = 'Não consegui ler o XML de ' + nota.chave + '.';
  }
}

function linkDoPortal(url) {
  const link = document.createElement('a');
  link.href = url;
  link.target = '_blank';
  link.rel = 'noopener';
  link.textContent = 'abrir o Portal';
  return link;
}

// Abre o Portal com a chave preenchida. O link fica sempre visível: window.open
// fora do clique é bloqueado e a extensão pode não estar nesta aba.
function abrirNoPortal(chave) {
  const url = chave.slice(20, 22) === '57' ? CTE_INICIO : NFE_CONSULTA;
  try { navigator.clipboard.writeText(chave); } catch (e) {}
  if (extensaoDisponivel) {
    window.postMessage({ tipo: 'prado:abrir-portal', chave: chave, url: url }, '*');
    el('statusConsulta').textContent = 'Abrindo o Portal com a chave preenchida. '
      + 'Resolva o captcha e clique em Continuar. Se a aba não abrir, use ';
    el('statusConsulta').appendChild(linkDoPortal(url));
    el('statusConsulta').append(': a chave já está copiada.');
  } else {
    window.open(url, '_blank');
    el('statusConsulta').textContent =
      'Sem a extensão: a chave foi copiada, cole no campo do Portal.';
  }
}

// Fila das chaves fora do acervo: abre uma por vez e só avança quando o XML da
// anterior chega.
function abrirProximo(automatico) {
  fila = fila.filter(c => !indice.has(c));
  const chave = fila[0];
  if (!chave) {
    el('statusConsulta').textContent = 'Todas as chaves consultadas já estão no acervo.';
    return;
  }
  if (automatico && abertos.has(chave)) {
    el('statusConsulta').textContent = 'Aguardando o XML de ' + chave
      + '. Se a aba do Portal se perdeu, use o botão Portal na linha.';
    return;
  }
  abertos.add(chave);
  abrirNoPortal(chave);
}

function consultarEAbrir() {
  consultar();
  fila = extrairChaves(el('inpChaves').value).filter(validaChave)
    .filter(c => !indice.has(c));
  abertos = new Set();
  abrirProximo(true);
}

function podeDanfe(nota) {
  return nota.tipo === 'NF-e' &&
    (nota.status === 'completo' || nota.status === 'portal' || nota.status === 'divergente');
}

async function abrirDanfe(nota, origem) {
  if (!podeDanfe(nota)) return;
  origemDanfe = origem;
  let texto;
  try {
    texto = await textoDaNota(nota);
  } catch (e) {
    el('tituloDanfe').textContent = 'Não consegui ler o XML de ' + nota.chave + '.';
    mostrarVisao('danfe');
    return;
  }
  el('danfe').textContent = '';
  el('danfe').appendChild(Danfe.renderizar(texto, true));
  el('tituloDanfe').textContent =
    'Prévia interna: sem banda de transportador, marcada em cada página.';
  mostrarVisao('danfe');
}

function verDetalhe(nota) {
  el('inpBusca').value = nota.chave || '';
  desenhar();
  mostrarVisao('salvas');
  mostrarDetalhe(nota);
}

function consultar() {
  const chaves = extrairChaves(el('inpChaves').value);
  const validas = chaves.filter(validaChave);
  const recusadas = chaves.length - validas.length;
  const tbody = el('linhasConsulta');
  tbody.textContent = '';
  el('vazioConsulta').hidden = validas.length > 0;
  if (!validas.length) {
    el('resumoConsulta').textContent = chaves.length
      ? 'Nenhuma chave válida: ' + recusadas + ' com dígito verificador errado.'
      : 'Cole uma ou mais chaves de acesso.';
    return;
  }
  let noAcervo = 0;
  for (const chave of validas) {
    const nota = indice.get(chave);
    const tr = document.createElement('tr');
    const tipo = nota ? nota.tipo : (chave.slice(20, 22) === '57' ? 'CT-e' : 'NF-e');
    const status = nota ? (STATUS[nota.status] || nota.status) : 'Não encontrada';
    const celulas = [
      ['chave', chaveBonita(chave)],
      ['', tipo],
      [nota ? 'status status-' + nota.status : 'status status-nao', status],
      ['', nota ? (nota.emit || '—') : '—'],
      ['valor', nota ? moeda(nota.valor) : '—']
    ];
    for (const par of celulas) {
      const td = document.createElement('td');
      td.textContent = par[1];
      if (par[0]) td.className = par[0];
      tr.appendChild(td);
    }
    const acoes = document.createElement('td');
    acoes.className = 'acoes';
    if (nota) {
      noAcervo++;
      if (podeDanfe(nota)) acoes.appendChild(botaoAcao('DANFE', () => abrirDanfe(nota, 'consulta')));
      acoes.appendChild(botaoAcao('XML', () => baixarXml(nota)));
      acoes.appendChild(botaoAcao('Detalhe', () => verDetalhe(nota)));
    } else {
      acoes.appendChild(botaoAcao('Portal', () => abrirNoPortal(chave)));
      acoes.appendChild(botaoAcao('Copiar', () => {
        try { navigator.clipboard.writeText(chave); } catch (e) {}
      }));
    }
    tr.appendChild(acoes);
    tbody.appendChild(tr);
  }
  el('resumoConsulta').textContent = validas.length + ' chaves válidas: '
    + noAcervo + ' no acervo, ' + (validas.length - noAcervo) + ' fora do acervo'
    + (recusadas ? '; ' + recusadas + ' ignoradas (dígito verificador).' : '.');
}

// ---------- Notas salvas ----------

function visiveis() {
  const bruto = el('inpBusca').value;
  const digitos = soDigitos(bruto);
  let teste;
  if (digitos.length === 44) teste = n => n.chave === digitos;
  else if (digitos.length) teste = n => n.chave.includes(digitos);
  else {
    const q = normaliza(bruto);
    teste = !q ? () => true
      : n => normaliza(n.emit).includes(q) || normaliza(n.destino).includes(q);
  }
  return notas.filter(teste)
    .sort((a, b) => String(b.emissao).localeCompare(String(a.emissao)));
}

function desenhar() {
  const lista = visiveis();
  const tbody = el('linhas');
  tbody.textContent = '';
  el('vazio').hidden = lista.length > 0;
  for (const n of lista) {
    const tr = document.createElement('tr');
    tr.addEventListener('click', () => mostrarDetalhe(n));
    const celulas = [
      ['', dataLegivel(n.emissao)],
      ['', n.tipo],
      ['', n.emit || '—'],
      ['valor', moeda(n.valor)],
      ['status status-' + n.status, STATUS[n.status] || n.status],
      ['', n.pasta]
    ];
    for (const par of celulas) {
      const td = document.createElement('td');
      td.textContent = par[1];
      if (par[0]) td.className = par[0];
      tr.appendChild(td);
    }
    tbody.appendChild(tr);
  }
  const contar = s => lista.filter(n => n.status === s).length;
  const total = lista.filter(n => n.status === 'completo')
    .reduce((s, n) => s + (n.valor || 0), 0);
  el('resumo').textContent = lista.length
    ? lista.length + ' documentos: ' + contar('completo') + ' completos, '
      + contar('portal') + ' cópias do Portal, ' + contar('resumo') + ' só resumo, '
      + contar('evento') + ' eventos, '
      + (contar('divergente') + contar('invalido') + contar('grande')) + ' com problema. '
      + 'Total dos completos: ' + moeda(total)
    : '';
}

function mostrarDetalhe(n) {
  const painel = el('detalhe');
  painel.hidden = false;
  painel.textContent = '';
  const fechar = document.createElement('button');
  fechar.type = 'button';
  fechar.textContent = 'Fechar';
  fechar.addEventListener('click', () => { painel.hidden = true; });
  painel.appendChild(fechar);
  if (podeDanfe(n)) painel.appendChild(botaoAcao('Ver DANFE', () => abrirDanfe(n, 'salvas')));
  const dl = document.createElement('dl');
  const campos = [
    ['Status', STATUS[n.status] || n.status],
    ['Chave', n.chave || '—'],
    ['Tipo', n.tipo],
    ['Emitente', n.emit || '—'],
    ['CNPJ do emitente', n.cnpjEmit || '—'],
    ['Destinatário', n.destino || '—'],
    ['Emissão', dataLegivel(n.emissao)],
    ['Valor', moeda(n.valor)],
    ['Pasta', n.pasta],
    ['Caminho', n.caminho],
    ['Tamanho', kb(n.tamanho)]
  ];
  for (const campo of campos) {
    const dt = document.createElement('dt');
    dt.textContent = campo[0];
    const dd = document.createElement('dd');
    dd.textContent = campo[1];
    dl.appendChild(dt);
    dl.appendChild(dd);
  }
  painel.appendChild(dl);
}

// ---------- Acervo do navegador ----------
// Só as notas recebidas da extensão são guardadas aqui: o texto do XML, não o
// arquivo. O acervo aberto em disco continua efêmero, como antes.

const BANCO = 'prado-nfe';
const LOJA = 'capturas';
const LIMITE_CAPTURAS = 30;

function abrirBanco() {
  return new Promise((ok, falha) => {
    const pedido = indexedDB.open(BANCO, 1);
    pedido.onupgradeneeded = () => {
      pedido.result.createObjectStore(LOJA, { keyPath: 'chave' });
    };
    pedido.onsuccess = () => ok(pedido.result);
    pedido.onerror = () => falha(pedido.error);
  });
}

async function guardarCaptura(chave, texto) {
  try {
    const banco = await abrirBanco();
    await new Promise((ok, falha) => {
      const tx = banco.transaction(LOJA, 'readwrite');
      const loja = tx.objectStore(LOJA);
      loja.put({ chave: chave, texto: texto, quando: Date.now() });
      const todas = loja.getAll();
      todas.onsuccess = () => {
        const lista = todas.result || [];
        if (lista.length > LIMITE_CAPTURAS) {
          lista.sort((x, y) => x.quando - y.quando)
            .slice(0, lista.length - LIMITE_CAPTURAS)
            .forEach(item => loja.delete(item.chave));
        }
      };
      tx.oncomplete = ok;
      tx.onerror = () => falha(tx.error);
    });
  } catch (e) { /* sem IndexedDB: segue só em memória */ }
}

async function lerCapturas() {
  try {
    const banco = await abrirBanco();
    return await new Promise((ok, falha) => {
      const pedido = banco.transaction(LOJA, 'readonly').objectStore(LOJA).getAll();
      pedido.onsuccess = () => ok(pedido.result || []);
      pedido.onerror = () => falha(pedido.error);
    });
  } catch (e) { return []; }
}

async function restaurarCapturas() {
  const salvas = await lerCapturas();
  if (!salvas.length) return;
  for (const item of salvas) {
    if (!validaChave(item.chave) || typeof item.texto !== 'string') continue;
    const nota = analisar(item.texto, item.chave + '.xml', 'Portal/' + item.chave + '.xml', item.texto.length);
    if (!nota.chave) continue;
    nota.texto = item.texto;
    nota.origemExtensao = true;
    notas = notas.filter(n => !(n.origemExtensao && n.chave === nota.chave));
    notas.push(nota);
  }
  montarIndice();
  desenhar();
  consultar();
}

function pedirXml() {
  window.postMessage({ tipo: 'prado:ler-xml' }, '*');
}

// ---------- Ligação com a extensão e eventos ----------

window.addEventListener('message', e => {
  if (e.source !== window || !e.data) return;
  if (e.data.tipo === 'prado:extensao') {
    extensaoDisponivel = true;
    pedirXml();
    return;
  }
  if (e.data.tipo === 'prado:xml') {
    extensaoDisponivel = true;
    incorporarXml(e.data.xml);
  }
});

// Ao voltar do Portal, pede o XML que a extensão tiver capturado.
window.addEventListener('focus', pedirXml);
document.addEventListener('visibilitychange', () => { if (!document.hidden) pedirXml(); });

el('btPasta').addEventListener('click', abrirPasta);
el('inpPasta').addEventListener('change', e => {
  const entradas = Array.from(e.target.files)
    .filter(f => /\.xml$/i.test(f.name))
    .map(f => ({ arquivo: f, caminho: f.webkitRelativePath || f.name }));
  lerEntradas(entradas);
});
el('inpBusca').addEventListener('input', desenhar);
el('btConsulta').addEventListener('click', () => mostrarVisao('consulta'));
el('btSalvas').addEventListener('click', () => mostrarVisao('salvas'));
el('btConsultar').addEventListener('click', consultarEAbrir);
el('btVoltarLista').addEventListener('click', () => mostrarVisao(origemDanfe));
el('btImprimir').addEventListener('click', () => window.print());
mostrarVisao('consulta');
pedirXml();
restaurarCapturas();
