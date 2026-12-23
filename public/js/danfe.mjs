'use strict';

import {
  elementosDescendentes,
  elementosFilhos,
  nomeLocal,
  primeiroFilho,
  textoFilho
} from './xml.mjs';
import { aplicarCatalogoVerdinhos } from './verdinhos.mjs';

function pessoa(elemento) {
  if (!elemento) {
    return null;
  }

  const tagEndereco = nomeLocal(elemento) === 'emit' ? 'enderEmit' : 'enderDest';
  const endereco = primeiroFilho(elemento, tagEndereco);
  return {
    documento: textoFilho(elemento, 'CNPJ') || textoFilho(elemento, 'CPF'),
    nome: textoFilho(elemento, 'xNome'),
    fantasia: textoFilho(elemento, 'xFant'),
    inscricaoEstadual: textoFilho(elemento, 'IE'),
    endereco: {
      logradouro: textoFilho(endereco, 'xLgr'),
      numero: textoFilho(endereco, 'nro'),
      complemento: textoFilho(endereco, 'xCpl'),
      bairro: textoFilho(endereco, 'xBairro'),
      municipio: textoFilho(endereco, 'xMun'),
      uf: textoFilho(endereco, 'UF'),
      cep: textoFilho(endereco, 'CEP')
    }
  };
}

export function extrairDadosDanfe(documento) {
  const infinfe = elementosDescendentes(documento, 'infNFe')[0];
  if (!infinfe) {
    throw new Error('NF-e não encontrada no XML validado.');
  }

  const ide = primeiroFilho(infinfe, 'ide');
  const emit = primeiroFilho(infinfe, 'emit');
  const dest = primeiroFilho(infinfe, 'dest');
  const totais = primeiroFilho(primeiroFilho(infinfe, 'total'), 'ICMSTot');
  const protocolo = elementosDescendentes(documento, 'infProt')[0] || null;
  const id = String(infinfe.getAttribute('Id') || '');

  const produtos = elementosFilhos(infinfe, 'det').map(detalhe => {
    const prod = primeiroFilho(detalhe, 'prod');
    const imposto = primeiroFilho(detalhe, 'imposto');
    return {
      item: detalhe.getAttribute('nItem') || '',
      codigo: textoFilho(prod, 'cProd'),
      descricao: textoFilho(prod, 'xProd'),
      ncm: textoFilho(prod, 'NCM'),
      cfop: textoFilho(prod, 'CFOP'),
      unidade: textoFilho(prod, 'uCom'),
      quantidade: textoFilho(prod, 'qCom'),
      valorUnitario: textoFilho(prod, 'vUnCom'),
      valorTotal: textoFilho(prod, 'vProd'),
      tributos: textoFilho(imposto, 'vTotTrib')
    };
  });

  const camposTotais = [
    'vBC', 'vICMS', 'vICMSDeson', 'vFCP', 'vBCST', 'vST', 'vFCPST',
    'vProd', 'vFrete', 'vSeg', 'vDesc', 'vII', 'vIPI', 'vIPIDevol',
    'vPIS', 'vCOFINS', 'vOutro', 'vNF', 'vTotTrib'
  ];
  const valoresTotais = {};
  for (const campo of camposTotais) {
    valoresTotais[campo] = textoFilho(totais, campo);
  }

  const tpAmb = textoFilho(ide, 'tpAmb');
  const ambiente = tpAmb === '1'
    ? 'Produção'
    : tpAmb === '2' ? 'Homologação' : 'Desconhecido';

  return aplicarCatalogoVerdinhos({
    chave: id.replace(/^NFe/i, ''),
    numero: textoFilho(ide, 'nNF'),
    serie: textoFilho(ide, 'serie'),
    dataEmissao: textoFilho(ide, 'dhEmi'),
    naturezaOperacao: textoFilho(ide, 'natOp'),
    ambiente,
    emitente: pessoa(emit),
    destinatario: pessoa(dest),
    produtos,
    totais: valoresTotais,
    protocolo: {
      numero: textoFilho(protocolo, 'nProt'),
      dataAutorizacao: textoFilho(protocolo, 'dhRecbto')
    }
  });
}

export function formatarMoeda(valor) {
  if (valor === '' || valor === null || valor === undefined) {
    return '';
  }
  const numero = Number(valor);
  if (!Number.isFinite(numero)) {
    return '';
  }
  return new Intl.NumberFormat('pt-BR', {
    style: 'currency',
    currency: 'BRL'
  }).format(numero);
}

export function renderizarDanfe(container, dados, { document = globalThis.document } = {}) {
  if (!container || !document) {
    throw new Error('Container do DANFE não disponível.');
  }

  container.replaceChildren();
  const article = document.createElement('article');
  article.className = 'danfe';

  const titulo = document.createElement('h3');
  titulo.textContent = `DANFE — NF-e ${dados.numero || ''}`.trim();
  article.appendChild(titulo);

  const chave = document.createElement('p');
  chave.className = 'danfe-chave';
  chave.textContent = `Chave: ${dados.chave}`;
  article.appendChild(chave);

  const adicionarSecao = (tituloSecao, linhas) => {
    const section = document.createElement('section');
    const heading = document.createElement('h4');
    heading.textContent = tituloSecao;
    section.appendChild(heading);
    const lista = document.createElement('dl');
    for (const [rotulo, valor] of linhas) {
      if (!valor) {
        continue;
      }
      const termo = document.createElement('dt');
      termo.textContent = rotulo;
      const descricao = document.createElement('dd');
      descricao.textContent = String(valor);
      lista.appendChild(termo);
      lista.appendChild(descricao);
    }
    section.appendChild(lista);
    article.appendChild(section);
  };

  const linhaPessoa = (rotulo, dadosPessoa) => {
    if (!dadosPessoa) {
      return;
    }
    const endereco = dadosPessoa.endereco;
    adicionarSecao(rotulo, [
      ['Nome', dadosPessoa.nome],
      ['CNPJ/CPF', dadosPessoa.documento],
      ['Inscrição estadual', dadosPessoa.inscricaoEstadual],
      ['Endereço', [endereco.logradouro, endereco.numero, endereco.complemento,
        endereco.bairro, endereco.municipio, endereco.uf, endereco.cep]
        .filter(Boolean).join(', ')]
    ]);
  };

  adicionarSecao('Identificação', [
    ['Natureza da operação', dados.naturezaOperacao],
    ['Série', dados.serie],
    ['Emissão', dados.dataEmissao],
    ['Ambiente', dados.ambiente]
  ]);
  linhaPessoa('Emitente', dados.emitente);
  linhaPessoa('Destinatário', dados.destinatario);

  if (dados.produtos.length > 0) {
    const section = document.createElement('section');
    const heading = document.createElement('h4');
    heading.textContent = 'Produtos e serviços';
    section.appendChild(heading);
    const verdinhos = dados.verdinhos;
    if (verdinhos) {
      const resumo = document.createElement('p');
      resumo.className = 'danfe-verdinhos';
      resumo.textContent = verdinhos.aplicavel
        ? `Fornecedor: ${verdinhos.fornecedor} — Itens: ${dados.produtos.length} (${verdinhos.comCodigo} com código, ${verdinhos.semCodigo} sem código).`
        : 'Códigos internos disponíveis somente para Fernando Klein e Dionísio Koch; lista exibida sem códigos.';
      section.appendChild(resumo);
    }
    const rotulos = ['Item', 'Código fornecedor'];
    if (verdinhos?.aplicavel) {
      rotulos.push('Cód. interno');
    }
    rotulos.push('Descrição', 'Qtd.', 'Unitário', 'Total');
    const tabela = document.createElement('table');
    const cabecalho = document.createElement('thead');
    const linhaCabecalho = document.createElement('tr');
    for (const rotulo of rotulos) {
      const celula = document.createElement('th');
      celula.textContent = rotulo;
      linhaCabecalho.appendChild(celula);
    }
    cabecalho.appendChild(linhaCabecalho);
    tabela.appendChild(cabecalho);
    const corpo = document.createElement('tbody');
    for (const produto of dados.produtos) {
      const linha = document.createElement('tr');
      const valores = [produto.item, produto.codigo];
      if (verdinhos?.aplicavel) {
        valores.push(produto.codigoInterno);
      }
      valores.push(
        produto.descricao,
        produto.quantidade,
        formatarMoeda(produto.valorUnitario),
        formatarMoeda(produto.valorTotal)
      );
      for (const valor of valores) {
        const celula = document.createElement('td');
        celula.textContent = valor;
        linha.appendChild(celula);
      }
      corpo.appendChild(linha);
    }
    tabela.appendChild(corpo);
    section.appendChild(tabela);
    article.appendChild(section);
  }

  adicionarSecao('Totais', [
    ['Produtos', formatarMoeda(dados.totais.vProd)],
    ['Frete', formatarMoeda(dados.totais.vFrete)],
    ['Descontos', formatarMoeda(dados.totais.vDesc)],
    ['ICMS', formatarMoeda(dados.totais.vICMS)],
    ['ICMS ST', formatarMoeda(dados.totais.vST)],
    ['PIS', formatarMoeda(dados.totais.vPIS)],
    ['COFINS', formatarMoeda(dados.totais.vCOFINS)],
    ['Total da NF-e', formatarMoeda(dados.totais.vNF)],
    ['Tributos aproximados', formatarMoeda(dados.totais.vTotTrib)]
  ]);
  adicionarSecao('Autorização', [
    ['Protocolo', dados.protocolo.numero],
    ['Data de autorização', dados.protocolo.dataAutorizacao]
  ]);

  container.appendChild(article);
  return container;
}
