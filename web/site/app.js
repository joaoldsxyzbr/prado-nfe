'use strict';

// Site de conferência do acervo de NF-e/CT-e do Prado NF-e: HTML, CSS e JS
// puro, sem dependências e sem servidor (abre em file://).
// Regras herdadas do app: HTML é rejeitado, o Id do documento precisa conferir
// com a chave do nome do arquivo, limite de 20 MB por arquivo e a cópia do
// Portal nunca conta como XML fiscal.

const LIMITE_BYTES = 20 * 1024 * 1024;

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

async function lerEntradas(entradas) {
  notas = [];
  el('caminho').textContent = 'Lendo ' + entradas.length + ' arquivos...';
  for (const entrada of entradas) {
    try {
      const texto = await entrada.arquivo.text();
      notas.push(analisar(texto, entrada.arquivo.name, entrada.caminho, entrada.arquivo.size));
    } catch (e) {
      notas.push(Object.assign({}, {
        caminho: entrada.caminho, tamanho: entrada.arquivo.size, chave: '', tipo: '—',
        emit: '', cnpjEmit: '', destino: '', emissao: '', valor: null,
        pasta: classificarPasta(entrada.caminho), status: 'invalido'
      }));
    }
  }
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
  painel.appendChild(fechar);
  painel.appendChild(dl);
}

el('btPasta').addEventListener('click', abrirPasta);
el('inpPasta').addEventListener('change', e => {
  const entradas = Array.from(e.target.files)
    .filter(f => /\.xml$/i.test(f.name))
    .map(f => ({ arquivo: f, caminho: f.webkitRelativePath || f.name }));
  lerEntradas(entradas);
});
el('inpBusca').addEventListener('input', desenhar);
