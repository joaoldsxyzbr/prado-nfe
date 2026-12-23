'use strict';

export function normalizarChave(valor) {
  return String(valor ?? '').trim().replace(/[\s.-]/g, '');
}

function digitoVerificadorValido(chave) {
  let soma = 0;
  let peso = 2;

  for (let indice = chave.length - 2; indice >= 0; indice -= 1) {
    soma += Number(chave[indice]) * peso;
    peso = peso === 9 ? 2 : peso + 1;
  }

  const resto = soma % 11;
  const digito = resto < 2 ? 0 : 11 - resto;
  return digito === Number(chave.at(-1));
}

export function analisarChave(valor) {
  const chave = normalizarChave(valor);

  if (!chave) {
    return { chave: '', valida: false, erro: 'Informe a chave de acesso.' };
  }
  if (!/^\d+$/.test(chave)) {
    return { chave, valida: false, erro: 'Use somente números, espaços, pontos ou hífens.' };
  }
  if (chave.length !== 44) {
    return { chave, valida: false, erro: 'A chave deve ter 44 dígitos.' };
  }
  if (!digitoVerificadorValido(chave)) {
    return { chave, valida: false, erro: 'Dígito verificador inválido.' };
  }

  return { chave, valida: true, erro: null };
}

export function extrairChaves(texto) {
  return String(texto ?? '')
    .split(/[\r\n,;]+/)
    .map(parte => parte.trim())
    .filter(Boolean);
}

export function prepararLote(texto) {
  const chavesVistas = new Set();
  const itens = extrairChaves(texto).map(valor => {
    const analise = analisarChave(valor);

    if (analise.valida && chavesVistas.has(analise.chave)) {
      return {
        ...analise,
        valida: false,
        erro: 'Chave duplicada.',
        status: 'invalida'
      };
    }

    if (analise.valida) {
      chavesVistas.add(analise.chave);
    }

    return {
      ...analise,
      status: analise.valida ? 'pendente' : 'invalida'
    };
  });

  return {
    itens,
    total: itens.length,
    validas: itens.filter(item => item.status === 'pendente').length,
    invalidas: itens.filter(item => item.status === 'invalida').length
  };
}
