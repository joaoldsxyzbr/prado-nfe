'use strict';

// Site do Prado NF-e v2: HTML, CSS e JS puro, sem dependências.
// Filosofia desta versão: nada acontece sem explicação. Cada chave vira um
// cartão com estado, e a barra de status sempre diz qual é o próximo passo.
// Mensagens prado:* só são aceitas da própria janela (e.origin === window.origin).

const LIMITE_BYTES = 20 * 1024 * 1024;

// Endereços públicos do Portal, os mesmos do app e do popup.
const NFE_CONSULTA = 'https://www.nfe.fazenda.gov.br/portal/consultaRecaptcha.aspx?tipoConsulta=completa&tipoConteudo=XbSeqxE8pl8=';
const CTE_INICIO = 'https://www.cte.fazenda.gov.br/portal/principal.aspx';

// Alvo das mensagens postMessage: a origem própria quando é http(s), e '*'
// quando é opaca (file://, onde window.origin é a STRING "null" — passar essa
// string como targetOrigin lança exceção no Chrome; a validação de origem
// continua no recebimento, e.origin === window.origin).
const origemAlvo = window.origin && window.origin !== 'null' ? window.origin : '*';

const STATUS = {
  completo: 'Completo', portal: 'Cópia do Portal', resumo: 'Só resumo',
  evento: 'Evento', divergente: 'Id divergente', invalido: 'Inválido',
  grande: 'Acima de 20 MB', desconhecido: 'Desconhecido'
};
const ORDEM_STATUS = {
  completo: 0, portal: 1, divergente: 2, resumo: 3, evento: 4,
  grande: 5, invalido: 6, desconhecido: 7
};

const el = id => document.getElementById(id);
const soDigitos = t => String(t || '').replace(/\D+/g, '');
const normaliza = t => String(t || '').normalize('NFD').replace(/[\u0300-\u036f]/g, '')
  .replace(/\s+/g, ' ').trim().toLowerCase();
const validaChave = c => PradoChave.valida(c);
const moeda = v => typeof v === 'number' && isFinite(v)
  ? v.toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' }) : '—';
const dataLegivel = t => {
  if (!t) return '—';
  const d = new Date(t);
  return isNaN(d.getTime()) ? '—' : d.toLocaleDateString('pt-BR');
};
const kb = n => n ? Math.round(n / 1024) + ' kB' : '—';

// ---------- Barra de status ----------

function statusz(texto, tom, link) {
  const barra = el('barra');
  barra.className = tom || '';
  barra.textContent = '';
  barra.append(texto);
  if (link) barra.append(' ', link);
  return barra;
}

function linkDoPortal(url, chave) {
  const link = document.createElement('a');
  link.href = url;
  link.target = '_blank';
  link.rel = 'noopener';
  link.textContent = 'abrir o Portal';
  return link;
}

// ---------- Análise de XML (igual ao v1, validado) ----------

function textoDe(doc, seletor) {
  const e = doc.querySelector(seletor);
  return e ? e.textContent.trim() : '';
}
// O XML da SEFAZ usa ponto decimal (xsd:decimal: "10.00"); texto humano usa
// vírgula ("1.234,56"). Trata os dois: só normaliza milhar/vírgula quando
// há vírgula; senão é número de XML, que já é dot-decimal. Apagar ponto em
// "10.00" dava 1000 (bug herdado do v1, pego pelo CI).
function numeroDe(doc, seletor) {
  const t = textoDe(doc, seletor);
  if (t === '') return null;
  const n = t.indexOf(',') >= 0
    ? Number(t.replace(/\./g, '').replace(',', '.'))
    : Number(t);
  return isFinite(n) ? n : null;
}
function classificarPasta(caminho) {
  const m = caminho.match(/^(\d{14})\/(NFe|CTe)\/(\d{4}-\d{2})\//);
  if (m) return m[2] + ' ' + m[3] + ' (' + m[1] + ')';
  return /^Portal\//.test(caminho) ? 'Portal' : '—';
}

function analisar(texto, nomeArquivo, caminho, tamanho) {
  const base = {
    caminho: caminho, tamanho: tamanho,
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
      chave: chave, tipo: raiz === 'resNFe' ? 'NF-e' : 'CT-e', status: 'resumo',
      emit: textoDe(doc, 'xNome'), cnpjEmit: soDigitos(textoDe(doc, 'CNPJ')),
      emissao: textoDe(doc, 'dhEmi, dEmi'), valor: numeroDe(doc, 'vNF, vTPrest')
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
      chave: id || chave, tipo: tipo, status: status,
      emit: textoDe(doc, 'emit > xNome'), cnpjEmit: soDigitos(textoDe(doc, 'emit > CNPJ')),
      destino: textoDe(doc, 'dest > xNome, toma > xNome, rem > xNome, exped > xNome, receb > xNome'),
      emissao: textoDe(doc, 'ide > dhEmi, ide > dEmi'),
      valor: infNFe ? numeroDe(doc, 'total > ICMSTot > vNF') : numeroDe(doc, 'vPrest > vTPrest')
    });
  }
  return Object.assign({}, base, { chave: chave });
}

let notas = [];
let indice = new Map();
let extensaoDisponivel = false;
let origemDanfe = 'consulta';

// Estados dos cartões da consulta: acervo, fila, portal, ok, erro
let cartoes = new Map(); // chave -> { estado, motivo }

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
  statusz('Lendo ' + entradas.length + ' arquivos do acervo...', 'aviso');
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
  statusz('Acervo carregado: ' + entradas.length + ' arquivos, ' + notas.length + ' notas válidas.', 'ok');
  desenhar();
  desenharFila();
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

// ---------- Extração de chaves ----------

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

function botaoAcao(texto, aoClicar, principal) {
  const b = document.createElement('button');
  b.type = 'button';
  b.className = 'acao' + (principal ? ' principal' : '');
  b.textContent = texto;
  b.addEventListener('click', aoClicar);
  return b;
}

async function textoDaNota(nota) {
  if (typeof nota.texto === 'string') return nota.texto;
  return nota.arquivo.text();
}

// ---------- Cartões da fila ----------

function definirEstado(chave, estado, motivo) {
  cartoes.set(chave, { estado: estado, motivo: motivo || '' });
  desenharFila();
}

function desenharFila() {
  const fila = el('fila');
  fila.textContent = '';
  if (!cartoes.size) return;
  const rotulos = {
    acervo: 'NO ACERVO', fila: 'NA FILA', portal: 'AGUARDANDO NO PORTAL',
    ok: 'RECEBIDA', erro: 'ERRO'
  };
  for (const par of Array.from(cartoes)) {
    const chave = par[0];
    const info = par[1];
    const nota = indice.get(chave);
    const carta = document.createElement('div');
    carta.className = 'cartao s-' + info.estado;
    const b = document.createElement('span');
    b.className = 'b';
    b.textContent = rotulos[info.estado] || info.estado.toUpperCase();
    const ch = document.createElement('span');
    ch.className = 'ch';
    ch.textContent = chaveBonita(chave);
    const infoEl = document.createElement('span');
    infoEl.className = 'info';
    if (info.estado === 'acervo') infoEl.textContent = (nota.tipo || '') + (nota.emit ? ' · ' + nota.emit : '') + (nota.valor != null ? ' · ' + moeda(nota.valor) : '');
    else if (info.estado === 'fila') infoEl.textContent = 'Não está no acervo. Clique em "Consultar SEFAZ".';
    else if (info.estado === 'portal') infoEl.textContent = 'Portal aberto: resolva o hCaptcha, clique Continuar e volte aqui.';
    else if (info.estado === 'ok') infoEl.textContent = 'XML recebido do Portal. Já pode ver o DANFE e exportar.';
    else if (info.estado === 'erro') infoEl.textContent = 'Falha: ' + (info.motivo || 'motivo desconhecido') + '. Clique em "Consultar SEFAZ" para tentar de novo.';
    const acts = document.createElement('span');
    acts.className = 'acts';
    if (nota && podeDanfe(nota)) acts.appendChild(botaoAcao('DANFE', () => abrirDanfe(nota, 'consulta')));
    if (nota) {
      acts.appendChild(botaoAcao('XML', () => baixarXml(nota)));
      acts.appendChild(botaoAcao('Detalhe', () => verDetalhe(nota)));
    }
    if (info.estado === 'fila' || info.estado === 'erro') {
      acts.appendChild(botaoAcao('Consultar SEFAZ', () => abrirNoPortal(chave)));
      acts.appendChild(botaoAcao('Copiar', () => {
        try { navigator.clipboard.writeText(chave); } catch (e) {}
      }));
    }
    if (info.estado === 'portal') {
      acts.appendChild(botaoAcao('Copiar', () => {
        try { navigator.clipboard.writeText(chave); } catch (e) {}
      }));
    }
    carta.append(b, ch, infoEl, acts);
    fila.appendChild(carta);
  }
}

function podeDanfe(nota) {
  return nota.tipo === 'NF-e' &&
    (nota.status === 'completo' || nota.status === 'portal' || nota.status === 'divergente');
}

// ---------- Portal / extensão ----------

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
  definirEstado(chave, 'ok');
  desenhar();
  statusz('XML de ' + chave + ' recebido do Portal. ' + (cartoes.size > 1 ? 'Consulte a próxima chave da fila quando quiser.' : 'Pronto.'), 'ok');
  return true;
}

function registrarFalha(falha) {
  if (!falha || !validaChave(falha.chave)) return;
  if (indice.has(falha.chave)) return; // já chegou depois
  definirEstado(falha.chave, 'erro', traduzirMotivo(falha.motivo));
  statusz('A captura de ' + falha.chave + ' falhou: ' + traduzirMotivo(falha.motivo) + '. Tente de novo pelo botão da chave.', 'erro');
}

function traduzirMotivo(m) {
  const mapa = {
    'sem-href': 'o botão de download não tem endereço legível',
    'grande': 'o XML veio maior que 5 MB',
    'recusado': 'o service worker recusou o conteúdo',
    'erro': 'falha de rede ao ler o XML'
  };
  if (/^http-/.test(m)) return 'o Portal respondeu ' + m.slice(5);
  return mapa[m] || m;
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
    statusz('Não consegui ler o XML de ' + nota.chave + '.', 'erro');
  }
}

function abrirNoPortal(chave) {
  const url = PradoChave.ehCTe(chave) ? CTE_INICIO : NFE_CONSULTA;
  try { navigator.clipboard.writeText(chave); } catch (e) {}
  if (extensaoDisponivel) {
    window.postMessage({ tipo: 'prado:abrir-portal', chave: chave, url: url }, origemAlvo);
    definirEstado(chave, 'portal');
    statusz('Abrindo o Portal com a chave preenchida. Resolva o hCaptcha, clique Continuar e volte aqui. Se a aba não abrir, ', '', linkDoPortal(url));
  } else {
    window.open(url, '_blank');
    definirEstado(chave, 'portal');
    statusz('Sem a extensão: a chave foi copiada, cole no campo do Portal. Instale a extensão (releases do repo) para preencher e capturar sozinho.', 'aviso');
  }
}

// ---------- Consulta ----------

function consultar() {
  const chaves = extrairChaves(el('inpChaves').value);
  const validas = chaves.filter(validaChave);
  const recusadas = chaves.length - validas.length;
  cartoes = new Map();
  for (const chave of validas) {
    cartoes.set(chave, { estado: indice.has(chave) ? 'acervo' : 'fila', motivo: '' });
  }
  desenharFila();
  const noAcervo = validas.filter(c => indice.has(c)).length;
  const naFila = validas.length - noAcervo;
  if (!validas.length) {
    el('resumoConsulta').textContent = '';
    statusz(recusadas
      ? 'Nenhuma chave válida: ' + recusadas + ' com dígito verificador errado.'
      : 'Cole uma ou mais chaves de acesso (44 dígitos).', recusadas ? 'erro' : '');
    return;
  }
  el('resumoConsulta').textContent = validas.length + ' chaves válidas: ' + noAcervo + ' no acervo, '
    + naFila + ' para o Portal' + (recusadas ? '; ' + recusadas + ' ignoradas (dígito verificador)' : '') + '.';
  if (naFila === 0) {
    statusz('Todas as chaves já estão no acervo. Abra o DANFE, exporte o XML ou veja o detalhe pelos cartões acima.', 'ok');
  } else if (extensaoDisponivel) {
    statusz(naFila + ' chave(s) fora do acervo: clique em "Consultar SEFAZ" na primeira e siga a fila. O XML de cada uma chega sozinho quando você resolver o captcha.', 'aviso');
  } else {
    statusz(naFila + ' chave(s) fora do acervo e a extensão não está instalada. O botão abre o Portal com a chave copiada; instale a extensão para preencher e capturar sozinho.', 'aviso');
  }
}

// ---------- DANFE ----------

async function abrirDanfe(nota, origem) {
  if (!podeDanfe(nota)) {
    statusz('DANFE só para NF-e completa, cópia do Portal ou divergente. Esta nota é ' + (nota.tipo || 'desconhecida') + ' (' + STATUS[nota.status] + ').', 'aviso');
    return;
  }
  origemDanfe = origem;
  let texto;
  try {
    texto = await textoDaNota(nota);
  } catch (e) {
    statusz('Não consegui ler o XML de ' + nota.chave + '.', 'erro');
    return;
  }
  el('danfe').textContent = '';
  el('danfe').appendChild(Danfe.renderizar(texto, true));
  el('tituloDanfe').textContent = 'Prévia interna: sem banda de transportador, marcada em cada página.';
  mostrarVisao('danfe');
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

function verDetalhe(nota) {
  el('inpBusca').value = nota.chave || '';
  desenhar();
  mostrarVisao('salvas');
  mostrarDetalhe(nota);
}

// ---------- Visões ----------

function mostrarVisao(nome) {
  el('visaoConsulta').hidden = nome !== 'consulta';
  el('visaoSalvas').hidden = nome !== 'salvas';
  el('visaoDanfe').hidden = nome !== 'danfe';
  el('btConsulta').classList.toggle('ativa', nome === 'consulta');
  el('btSalvas').classList.toggle('ativa', nome === 'salvas');
}

// ---------- Acervo do navegador (IndexedDB) ----------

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
  for (const item of salvas) {
    if (!validaChave(item.chave) || typeof item.texto !== 'string') continue;
    const nota = analisar(item.texto, item.chave + '.xml', 'Portal/' + item.chave + '.xml', item.texto.length);
    if (!nota.chave) continue;
    nota.texto = item.texto;
    nota.origemExtensao = true;
    notas = notas.filter(n => !(n.origemExtensao && n.chave === nota.chave));
    notas.push(nota);
  }
  if (salvas.length) {
    montarIndice();
    desenhar();
  }
}

function pedirXml() {
  window.postMessage({ tipo: 'prado:ler-xml' }, origemAlvo);
}

// ---------- Extensão e eventos ----------

let usuarioAgiu = false;
document.addEventListener('click', () => { usuarioAgiu = true; }, { capture: true });

window.addEventListener('message', e => {
  if (e.source !== window || e.origin !== window.origin || !e.data) return;
  if (e.data.tipo === 'prado:extensao') {
    extensaoDisponivel = true;
    pedirXml();
    desenharFila();
    return;
  }
  if (e.data.tipo === 'prado:xml') {
    extensaoDisponivel = true;
    incorporarXml(e.data.xml);
  }
  if (e.data.tipo === 'prado:falha') {
    extensaoDisponivel = true;
    registrarFalha(e.data.falha);
  }
});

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
el('btConsultar').addEventListener('click', () => { consultar(); });
el('btVoltarLista').addEventListener('click', () => mostrarVisao(origemDanfe));
el('btImprimir').addEventListener('click', () => window.print());

mostrarVisao('consulta');
statusz('Cole uma ou mais chaves de acesso (44 dígitos) e clique em Consultar. Se ainda não abriu a pasta do acervo, clique em "Abrir pasta do acervo" no topo.');
pedirXml();
setTimeout(() => {
  if (!extensaoDisponivel && !usuarioAgiu) {
    statusz('Extensão não detectada ainda. Funciona do mesmo jeito: a chave é copiada e o Portal abre; a extensão apenas preenche a chave e captura o XML sozinha.', 'aviso');
  }
}, 1500);
restaurarCapturas();
