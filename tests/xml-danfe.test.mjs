import test from 'node:test';
import assert from 'node:assert/strict';
import { validarXmlNfe, NF_E_NAMESPACE } from '../public/js/xml.mjs';
import {
  extrairDadosDanfe,
  formatarMoeda,
  renderizarDanfe
} from '../public/js/danfe.mjs';
import {
  CHAVE_FICTICIA,
  OUTRA_CHAVE_FICTICIA,
  criarDocumentoNfe,
  criarDocumentoParserError,
  criarDocumentoHtml,
  parserPara,
  percorrerNos
} from './helpers/fakes.mjs';

const XML_FICTICIO = '<nfeProc/>';

function validar(documento, chaveEsperada = CHAVE_FICTICIA) {
  return validarXmlNfe({
    xml: XML_FICTICIO,
    chaveEsperada,
    Parser: parserPara(documento)
  });
}

test('deve_validar_nfeProc_ficticio_e_extrair_os_dados_do_danfe', () => {
  const documento = criarDocumentoNfe();
  const resultado = validar(documento);

  assert.equal(resultado.valido, true);
  assert.equal(resultado.chave, CHAVE_FICTICIA);

  const dados = extrairDadosDanfe(documento);
  assert.equal(dados.chave, CHAVE_FICTICIA);
  assert.equal(dados.numero, '123');
  assert.equal(dados.emitente.nome, 'Empresa Fictícia');
  assert.equal(dados.destinatario.nome, 'Destinatário Fictício');
  assert.equal(dados.produtos.length, 1);
  assert.equal(dados.totais.vNF, '100.00');
  assert.equal(dados.protocolo.numero, '000000000000000');
  assert.equal(dados.ambiente, 'Homologação');
});

test('deve_rejeitar_dtd_antes_de_acionar_o_parser', () => {
  let chamado = false;
  class ParserEspiao {
    parseFromString() {
      chamado = true;
      return criarDocumentoNfe();
    }
  }

  const resultado = validarXmlNfe({
    xml: '<!DOCTYPE nfeProc [<!ENTITY xxe SYSTEM "file:///etc/passwd">]><nfeProc/>',
    chaveEsperada: CHAVE_FICTICIA,
    Parser: ParserEspiao
  });

  assert.equal(resultado.valido, false);
  assert.match(resultado.erro, /DTD e entidades/);
  assert.equal(chamado, false);
});

test('deve_rejeitar_erro_de_parser_e_namespace_invalido', () => {
  const parserError = validar(criarDocumentoParserError());
  assert.equal(parserError.valido, false);
  assert.match(parserError.erro, /malformado/);

  const namespaceInvalido = validar(criarDocumentoNfe({ namespace: 'https://exemplo.invalido' }));
  assert.equal(namespaceInvalido.valido, false);
  assert.match(namespaceInvalido.erro, /namespace oficial/);
  assert.equal(NF_E_NAMESPACE, 'http://www.portalfiscal.inf.br/nfe');
});

test('deve_rejeitar_chave_divergente_no_documento_ou_no_protocolo', () => {
  const documentoDivergente = validar(
    criarDocumentoNfe({ chave: OUTRA_CHAVE_FICTICIA })
  );
  assert.equal(documentoDivergente.valido, false);
  assert.match(documentoDivergente.erro, /chave diferente/);

  const protocoloDivergente = validar(criarDocumentoNfe({
    chaveProtocolo: OUTRA_CHAVE_FICTICIA
  }));
  assert.equal(protocoloDivergente.valido, false);
  assert.match(protocoloDivergente.erro, /protocolo pertence a uma chave diferente/);
});

test('deve_exigir_protocolo_autorizado_e_ao_menos_um_produto', () => {
  const semProtocolo = validar(criarDocumentoNfe({ nomeRaiz: 'NFe' }));
  assert.equal(semProtocolo.valido, false);
  assert.match(semProtocolo.erro, /nfeProc/);

  const naoAutorizada = validar(criarDocumentoNfe({ cStat: '101' }));
  assert.equal(naoAutorizada.valido, false);
  assert.match(naoAutorizada.erro, /não está autorizada/);

  const semProdutos = validar(criarDocumentoNfe({ quantidadeProdutos: 0 }));
  assert.equal(semProdutos.valido, false);
  assert.match(semProdutos.erro, /1 a 990 produtos/);
});

test('deve_renderizar_texto_do_xml_sem_interpretar_html', () => {
  const documento = criarDocumentoNfe({
    descricao: '<img src=x onerror=alert(1)>'
  });
  const dados = extrairDadosDanfe(documento);
  const document = criarDocumentoHtml();
  const container = document.createElement('div');

  renderizarDanfe(container, dados, { document });

  const nos = percorrerNos(container);
  assert.equal(nos.some(no => no.localName === 'img'), false);
  assert.equal(
    nos.some(no => String(no.textContent).includes('<img src=x onerror=alert(1)>')),
    true
  );
  assert.equal(nos.some(no => no.innerHTML !== undefined), false);
});

test('deve_formatar_moeda_e_preservar_valores_vazios_ou_invalidos', () => {
  assert.match(formatarMoeda('100.00'), /R\$/);
  assert.match(formatarMoeda('100.00'), /100,00/);
  assert.equal(formatarMoeda(''), '');
  assert.equal(formatarMoeda('valor inválido'), '');
});
