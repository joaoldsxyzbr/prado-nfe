# Integridade operacional do Prado NF-e

Base: design/danfe-previa-interna @ 57c1f62. Branch isolada: fix/integridade-consulta-nfe.
Escopo: fluxo Windows portátil; não alterar CAPTCHA, quota, endpoints ou consultar serviços reais.

## 1. Ciência da Operação no lote
- [ ] Teste primeiro em LoteTests: via gateway falso, opção desligada e resposta com resumo deixam status "Só resumo" e enviam zero eventos; opção ligada mantém o fluxo vigente.
- [ ] Passe a preferência existente de MainForm a LoteChaves, incluindo outros pontos de entrada; manter default. Não enviar evento com opção desligada nem fazer nova consulta por conta do resumo.

## 2. Procedência e filial do arquivo do Portal
- [ ] Testes primeiro: duas filiais no XML (emitente e destinatário), duas candidatas válidas, nenhuma candidata, HTML, XML fora da chave e presença isolada de tag Signature. Portal primeiro/original depois e ordem inversa; arquivos de ambas as origens e legado intactos.
- [ ] Armazene bytes da cópia do Portal em área separada de conferência, sem migrar arquivos. Roteie por campos estruturados e exija escolha explícita de filial quando não conclusivo. Não inferir assinatura válida pela existência de tag.
- [ ] Arquivo de conferência permanece visualizável, mas não satisfaz busca fiscal/cache. Respeitar marcação legada sem mover/renomear automaticamente. A distribuição não deve destruir arquivo legado.
- [ ] Mostrar procedência/limitação na lista e no download; preservar XML fiscal original e impedir que falhas sejam apresentadas como sucesso.

## 3. Verificação
- [ ] Rodar dotnet test, incluindo gateway/arquivos fictícios; publicar um EXE Win-x64 e rodar smoke do Executável no Windows pelo workflow, sem certificado real. Medir apenas o que for testado; manter main e releases intactas.
