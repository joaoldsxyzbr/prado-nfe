# Índice local fiscal: plano de verificação

> **Para execução:** usar superpowers:executing-plans, test-driven-development e verification-before-completion.

**Base:** 953922b30f2187a46d509e553b89e4785e76234f. Não alterar a branch integrada.
**Premissa:** o benchmark de 4.000 arquivos mediu ~1,2 s vs. ~30 ms com índice estático, não o fluxo de tela. É insuficiente para liberar a otimização.

- [ ] Demonstrar a regressão da fotografia simples colocando XMLs depois da construção do índice: XML novo ausente na fotografia, XML fiscal novo com cópia Portal preexistente e XML de empresa/pasta prioritária criado depois.
- [ ] Preservar o contrato vivo de `Armazenamento.ProcurarCompleto`: ausência não é cacheada; Portal extraído e legado marcado não contam como original; dentro de cada mês o caminho `sefaz` vem antes do direto. Não guardar conteúdo dos arquivos.
- [ ] Validar a paridade com XML removido/substituído durante o lote, caminho deslocado, repetição, ordem, cancelamento, diretório sem acesso e alteração da pasta de mês. Fallback sempre retorna ao método original, não a outra fotografia.
- [ ] Medir ao menos sete rodadas numa única instância WinForms e informar tempo até resultado completo, para 1 e 250 chaves com 4.000 XMLs, mais um lote em que nenhuma das chaves existe. Sem certificado/SEFAZ. Só recomendar se a integridade e ganho permanecerem no fluxo real.
