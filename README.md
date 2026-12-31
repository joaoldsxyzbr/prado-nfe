# Prado NFe

Aplicativo Windows nativo para gerenciar XMLs de Nota Fiscal Eletrônica (NFe), escrito em **C# / .NET 8 + WinForms**.

Alternativa local ao FSist: roda na sua máquina, sem enviar dados para servidores externos.

## Funcionalidades

- **Upload e armazenamento local de XMLs** de NFe
- **Parse do XML** — extrai número, chave de acesso, emitente, destinatário, totais e itens
- **Visualização do DANFE** em janela própria (WebView2 embutido)
- **Certificado digital A1** — leitura do `.pfx` e consulta de dados (CNPJ, validade, emissor)

## Stack

- **.NET 8 (LTS)** — self-contained, single-file
- **WinForms** — janela nativa Windows
- **WebView2** — renderiza o DANFE em HTML dentro do app
- **System.Xml.Linq** — parse do XML da NFe
- **X509Certificate2** — leitura nativa do certificado `.pfx`

Tudo nativo do ecossistema .NET — sem dependências externas de crypto.

## Como rodar (app pronto)

Baixe o `PradoNFe-windows.zip` na [página de releases](https://github.com/joaoldsxyzbr/prado-nfe/releases), extraia e execute `PradoNFe.exe`. A janela abre sozinha — sem instalar .NET nem nada.

## Como compilar (dev)

Pré-requisito: [.NET 8 SDK](https://dotnet.microsoft.com/download) e Windows.

```bash
dotnet restore
dotnet build
```

### Gerar o executável portátil (single-file)

```bash
dotnet publish PradoNFe.csproj -c Release -r win-x64 \
  --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -o publish
```

O `publish/PradoNFe.exe` é portátil — leva o .NET embutido.

## Estrutura

```
├── PradoNFe.csproj        # projeto .NET 8 WinForms
├── Program.cs             # entry point
├── MainForm.cs            # janela principal (lista XMLs, upload, excluir)
├── DanfeForm.cs           # janela DANFE (WebView2)
├── CertForm.cs            # janela do certificado digital
├── app.manifest           # manifest Windows (DPI aware)
├── Models/
│   └── Nfe.cs             # modelos + parser do XML (XDocument)
└── Services/
    ├── DanfeRenderer.cs   # gera o HTML do DANFE
    ├── XmlStorage.cs      # storage local de XMLs (com path-traversal safe)
    └── CertService.cs     # leitura do .pfx (X509Certificate2)
```

## Segurança

- A senha do certificado **não** vai por linha de comando — é lida diretamente pelo `X509Certificate2` em memória.
- O storage sanitize os nomes de arquivo contra path traversal.
- O certificado é carregado com `EphemeralKeySet` (chave não persiste em disco).

## Roadmap

- [x] Janela nativa WinForms
- [x] Parse do XML da NFe
- [x] DANFE em janela própria (WebView2)
- [x] Storage local de XMLs
- [x] Leitura de certificado A1 `.pfx`
- [ ] Assinatura XML-DSig (SignedXml)
- [ ] Download de NFe direto da SEFAZ (SOAP + mTLS)
- [ ] Geração de PDF do DANFE

## Aviso

Projeto em desenvolvimento. Valide em ambiente de teste antes de uso fiscal real.
