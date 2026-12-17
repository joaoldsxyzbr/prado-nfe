'use strict';

// Chave de acesso de 44 dígitos, validação DV módulo 11, igual ao app.
// Compartilhado: popup, conteúdo do Portal e site (carregado como script comum).

const PradoChave = (function () {
  function soDigitos(t) { return String(t || '').replace(/\D+/g, ''); }
  function valida(chave) {
    const c = soDigitos(chave);
    if (!/^\d{44}$/.test(c)) return false;
    let peso = 2, soma = 0;
    for (let i = 42; i >= 0; i--) {
      soma += Number(c[i]) * peso;
      peso = peso === 9 ? 2 : peso + 1;
    }
    const dv = 11 - (soma % 11);
    return (dv >= 10 ? 0 : dv) === Number(c[43]);
  }
  function modelo(chave) {
    const c = soDigitos(chave);
    return c.length === 44 ? c.slice(20, 22) : '';
  }
  function ehCTe(chave) { return modelo(chave) === '57'; }
  return { soDigitos: soDigitos, valida: valida, modelo: modelo, ehCTe: ehCTe };
})();
