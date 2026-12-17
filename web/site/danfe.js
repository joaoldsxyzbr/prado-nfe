'use strict';

// Prévia interna do DANFE em HTML e CSS puro, a partir do XML da NF-e: sem a
// banda Transportador/Volumes e com cada página marcada, como no app. A
// impressão em A4 fica com o navegador. O DACTE não faz parte do experimento.
// Usa os auxiliares de app.js (textoDe, numeroDe, moeda, dataLegivel).

const Danfe = (function () {

  const POR_PAGINA = 22;

  function div(classe, filhos) {
    const d = document.createElement('div');
    if (classe) d.className = classe;
    for (const f of filhos || []) d.appendChild(f);
    return d;
  }

  function linha(rot, val) {
    const r = document.createElement('span');
    r.className = 'r';
    r.textContent = rot;
    const v = document.createElement('span');
    v.className = 'v';
    v.textContent = val;
    return div('linha', [r, v]);
  }

  function quadro(titulo, corpo) {
    const t = document.createElement('div');
    t.className = 'titulo';
    t.textContent = titulo;
    return div('quadro', [t, div('corpo', corpo)]);
  }

  function aviso(texto) {
    return div('aviso-danfe', [document.createTextNode(texto)]);
  }

  function enderecoDe(no) {
    if (!no) return '—';
    const t = s => { const x = no.querySelector(s); return x ? x.textContent.trim() : ''; };
    const partes = [];
    if (t('xLgr')) partes.push(t('xLgr') + (t('nro') ? ', ' + t('nro') : ''));
    if (t('xBairro')) partes.push(t('xBairro'));
    if (t('xMun')) partes.push(t('xMun') + (t('UF') ? '/' + t('UF') : ''));
    if (t('CEP')) partes.push('CEP ' + t('CEP'));
    return partes.length ? partes.join(' - ') : '—';
  }

  function itemDe(det) {
    const prod = det.querySelector('prod');
    const p = s => {
      const x = prod ? prod.querySelector(s) : null;
      return x ? x.textContent.trim() : '';
    };
    const icms = det.querySelector('imposto > ICMS > *');
    const cst = icms
      ? (textoDe(icms, 'CST') || textoDe(icms, 'CSOSN') || icms.tagName.replace(/^ICMS/, ''))
      : '—';
    return [
      p('cProd') || '—',
      p('xProd') || '—',
      p('NCM') || '—',
      cst,
      p('CFOP') || '—',
      p('uCom') || '—',
      p('qCom') || '—',
      p('vUnCom') || '—',
      p('vProd') || '—',
      icms ? (textoDe(icms, 'vBC') || '—') : '—',
      icms ? (textoDe(icms, 'pICMS') || '—') : '—',
      icms ? (textoDe(icms, 'vICMS') || '—') : '—'
    ];
  }

  function tabelaItens(dets) {
    const table = document.createElement('table');
    table.className = 'itens';
    const thead = document.createElement('thead');
    const trh = document.createElement('tr');
    const titulos = ['Cód.', 'Descrição', 'NCM', 'CST/CSOSN', 'CFOP', 'Unid.',
      'Qtd.', 'Vl. Unit.', 'Vl. Total', 'BC ICMS', '% ICMS', 'Vl. ICMS'];
    for (const titulo of titulos) {
      const th = document.createElement('th');
      th.textContent = titulo;
      trh.appendChild(th);
    }
    thead.appendChild(trh);
    table.appendChild(thead);
    const tbody = document.createElement('tbody');
    for (const det of dets) {
      const tr = document.createElement('tr');
      itemDe(det).forEach(function (texto, i) {
        const td = document.createElement('td');
        td.textContent = texto;
        if (i >= 6) td.className = 'num';
        tr.appendChild(td);
      });
      tbody.appendChild(tr);
    }
    table.appendChild(tbody);
    return table;
  }

  function renderizar(textoXml, previa) {
    const doc = new DOMParser().parseFromString(textoXml, 'text/xml');
    if (doc.querySelector('parsererror')) return aviso('XML inválido.');
    const inf = doc.querySelector('infNFe');
    if (!inf) return aviso('XML sem infNFe: não é possível montar o DANFE.');

    const chave = (inf.getAttribute('Id') || '').replace(/^NFe/, '');
    const numero = textoDe(doc, 'ide > nNF');
    const serie = textoDe(doc, 'ide > serie');
    const emissao = dataLegivel(textoDe(doc, 'ide > dhEmi, ide > dEmi'));
    const natureza = textoDe(doc, 'ide > natOp');
    const tipoOper = textoDe(doc, 'ide > tpNF') === '1' ? 'Saída' : 'Entrada';
    const emitNome = textoDe(doc, 'emit > xNome');
    const emitFant = textoDe(doc, 'emit > xFant');
    const emitCnpj = textoDe(doc, 'emit > CNPJ');
    const emitIe = textoDe(doc, 'emit > IE');
    const emitEnd = enderecoDe(doc.querySelector('enderEmit'));
    const destNome = textoDe(doc, 'dest > xNome');
    const destDoc = textoDe(doc, 'dest > CNPJ, dest > CPF');
    const destIe = textoDe(doc, 'dest > IE');
    const destEnd = enderecoDe(doc.querySelector('enderDest'));
    const vNF = numeroDe(doc, 'total > ICMSTot > vNF');
    const nProt = textoDe(doc, 'protNFe > nProt');
    const dhProt = textoDe(doc, 'protNFe > dhRecbto');
    const infAdic = textoDe(doc, 'infAdic > infCpl');
    const dets = Array.from(doc.querySelectorAll('det'));

    const fmt = v => v === null ? '—' : v.toLocaleString('pt-BR', { minimumFractionDigits: 2 });
    const tot = s => fmt(numeroDe(doc, 'total > ICMSTot > ' + s));

    const fragment = document.createDocumentFragment();

    function folha(conteudo) {
      const f = div('folha', conteudo);
      if (previa) {
        const marca = document.createElement('div');
        marca.className = 'marca';
        marca.textContent = 'PRÉVIA INTERNA';
        f.appendChild(marca);
      }
      return f;
    }

    const canhoto = div('canhoto', [
      linha('Recebemos de', emitNome),
      linha('os produtos/serviços constantes da nota indicada ao lado', ''),
      linha('NF-e', 'Nº ' + (numero || '—') + ' série ' + (serie || '—')),
      linha('Data de emissão', emissao),
      linha('Valor total', moeda(vNF)),
      linha('Identificação e assinatura do recebedor', '')
    ]);

    const quadroEmit = quadro('EMITENTE', [
      linha('Nome/Razão social', emitNome || '—'),
      linha('Nome fantasia', emitFant || '—'),
      linha('CNPJ', emitCnpj || '—'),
      linha('IE', emitIe || '—'),
      linha('Endereço', emitEnd)
    ]);

    const quadroDest = quadro('DESTINATÁRIO/REMETENTE', [
      linha('Nome/Razão social', destNome || '—'),
      linha('CNPJ/CPF', destDoc || '—'),
      linha('IE', destIe || '—'),
      linha('Endereço', destEnd)
    ]);

    const quadroDados = quadro('DADOS DA NF-e', [
      linha('Chave de acesso', chave || '—'),
      linha('Natureza da operação', natureza || '—'),
      linha('Tipo de operação', tipoOper),
      linha('Protocolo de autorização', nProt || '—'),
      linha('Data/hora de autorização', dhProt ? dataLegivel(dhProt) : '—')
    ]);

    const quadroCalc = quadro('CÁLCULO DO IMPOSTO', [
      linha('Base de cálculo do ICMS', tot('vBC')),
      linha('Valor do ICMS', tot('vICMS')),
      linha('BC ICMS ST', tot('vBCST')),
      linha('Valor ICMS ST', tot('vST')),
      linha('Valor total dos produtos', tot('vProd')),
      linha('Valor do frete', tot('vFrete')),
      linha('Valor do seguro', tot('vSeg')),
      linha('Valor do desconto', tot('vDesc')),
      linha('Valor do II', tot('vII')),
      linha('Valor do IPI', tot('vIPI')),
      linha('Valor de PIS', tot('vPIS')),
      linha('Valor de COFINS', tot('vCOFINS')),
      linha('Outras despesas', tot('vOutro')),
      linha('Valor total da nota', moeda(vNF))
    ]);

    const blocos = [canhoto, quadroEmit, div('duas', [quadroDest, quadroDados]), quadroCalc];

    if (!previa) {
      const transp = doc.querySelector('transporta');
      const vol = doc.querySelector('vol');
      blocos.push(quadro('TRANSPORTADOR/VOLUMES TRANSPORTADOS', [
        linha('Transportador', transp ? (textoDe(transp, 'xNome') || '—') : '—'),
        linha('Placa/UF', transp
          ? ((textoDe(transp, 'xPlaca') || '—') + '/' + (textoDe(transp, 'UF') || '—'))
          : '—'),
        linha('Quantidade de volumes', vol ? (textoDe(vol, 'qVol') || '—') : '—'),
        linha('Espécie', vol ? (textoDe(vol, 'esp') || '—') : '—'),
        linha('Peso bruto', vol ? (textoDe(vol, 'pesoB') || '—') : '—'),
        linha('Peso líquido', vol ? (textoDe(vol, 'pesoL') || '—') : '—')
      ]));
    }

    if (infAdic) blocos.push(quadro('DADOS ADICIONAIS', [linha('Informações complementares', infAdic)]));

    const paginas = [];
    for (let i = 0; i < dets.length; i += POR_PAGINA) paginas.push(dets.slice(i, i + POR_PAGINA));
    if (!paginas.length) paginas.push([]);

    function rodape() {
      const r = div('rodape', []);
      const esquerda = document.createElement('span');
      esquerda.textContent = 'Valor total da nota: ' + moeda(vNF);
      const direita = document.createElement('span');
      direita.textContent = nProt ? ('Protocolo ' + nProt) : 'Sem protocolo';
      r.appendChild(esquerda);
      r.appendChild(direita);
      return r;
    }

    paginas.forEach(function (pagina, i) {
      const conteudo = i === 0 ? blocos.slice() : [];
      conteudo.push(tabelaItens(pagina));
      conteudo.push(rodape());
      fragment.appendChild(folha(conteudo));
    });
    return fragment;
  }

  return { renderizar: renderizar };
})();
