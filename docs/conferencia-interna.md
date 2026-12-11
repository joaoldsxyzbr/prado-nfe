# Conferência interna do Prado NF-e

- Adicionar uma janela nativa de conferência NF-e a partir do XML já salvo, sem exibir transportador/volumes. Marcar explicitamente que a tela não é o DANFE fiscal.
- Manter o PDF completo em ações separadas. CTe, lote de PDFs, XML, Portal, certificado e consulta fiscal permanecem com os mesmos caminhos. Não modificar dados do XML.
- Ler em background; mostrar chave, emitente, destinatário, total e itens com código interno dos verdureiros quando aplicável.
- Testar extração de NF-e, rejeição de resumo/CT-e, código de verduras e preservação do XML; no Windows abrir a janela a partir de nota do modo demonstração e confirmar a ação de DANFE completo. Validar a geração do PDF como antes.
- Entregar build de teste, sem main/release.