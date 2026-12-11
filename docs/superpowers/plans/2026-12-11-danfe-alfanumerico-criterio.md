# DANFE alfanumérico: condição de avanço e evidências

## Decisão

Manter a fase local isolada: o aplicativo aceita e pesquisa arquivos com chaves alfanuméricas vindos de XML local, conserva chaves numéricas e CPF, e bloqueia o PDF alfanumérico, o Portal e a consulta remota desse formato. Não houve emissão, chamada SEFAZ, uso de certificado real ou transmissão. Nada foi promovido.

## Parecer sobre Code 128

- A [NT Conjunta DF-e 2025.001 v1.00, p. 9](https://portalsped.fazenda.mg.gov.br/spedmg/export/sites/spedmg/nfeabi/downloads/DFe-NTCJ-2025.001_CNPJ-Alfa_v1.00-1.pdf#page=9) manda alternar A/C com o valor 100. O [exemplo e a tabela das pp. 11–12](https://www.nfe.fazenda.gov.br/PORTal/exibirArquivo.aspx?AspxAutoDetectCookieSupport=1&conteudo=5ZkvIZt10mQ%3D#page=12) usam 101 para entrar em A e 99 para voltar a C. A tabela também soma apenas dez módulos no START C, apesar de a nota especificar onze na estrutura.
- A [NT NF-e 2026.004 v1.01, p. 4](https://www.nfe.fazenda.gov.br/portal/exibirArquivo.aspx?AspxAutoDetectCookieSupport=1&conteudo=BTZQzgsO9Ws%3D#page=4) descreve escopo de schemas e remete as regras de formação à NT Conjunta. Não localizei errata oficial da parte de barras do DANFE NF-e.
- Tecnicamente há alternativa sem trocar o gerador: o [FastReport Barcode128](https://github.com/FastReports/FastReport/blob/master/FastReport.Base/Barcode/Barcode128.cs) admite desativar AutoEncode e fornecer os conjuntos explicitamente. Isso não resolve por si a inconsistência na publicação fiscal. O FRX do Zeus hoje usa AutoEncode; não há evidência de que use a sequência C/A esperada. Não foi mexido.

## Evidência já verificada e o que falta

- [Windows 79/79](https://github.com/joaoldsxyzbr/prado-nfe/actions/runs/48867322902), com consulta de fixture local numérica e alfanumérica, CPF, dígito verificador, preservação da chave no XML e prefixos NFe/CTe na colagem.
- Para autorizar futura implementação: uma referência oficial corrigida ou decisão explícita quanto à precedência do exemplo técnico. Usar o exemplo oficial 5225AB83 e uma chave sintética de 44 posições; conferir símbolos C/A, checksum módulo 103, decodificação da saída real e medidas/zonas de silêncio do DANFE. O caminho numérico deve permanecer idêntico. Esses testes não implicam homologação, emissão ou disponibilidade da consulta remota.
