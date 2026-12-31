# Prado NFe

Sistema local para gerenciar XMLs de Nota Fiscal Eletrônica (NFe), escrito em [Blood](https://github.com/anomalyco/blood) com helper em Python para operações de criptografia.

Alternativa local ao FSist: roda na sua máquina, sem enviar dados para servidores externos.

## Funcionalidades

- **Upload e armazenamento local de XMLs** de NFe
- **Parse do XML** — extrai número, chave de acesso, emitente, destinatário, totais e itens
- **Visualização do DANFE** em HTML (com botão para imprimir / salvar em PDF pelo navegador)
- **Certificado digital A1** — upload do `.pfx` e consulta de dados (CNPJ, validade, emissor)

## Arquitetura

Híbrida, em duas camadas:

| Camada | Tecnologia | Responsabilidade |
|---|---|---|
| Aplicação | **Blood** | Servidor HTTP, API, parse do XML, DANFE em HTML, storage, orquestração |
| Janela + Crypto | **Python** (`helper.py` → `PradoNFe.exe`) | Janela nativa (pywebview/WebView2) e leitura do certificado `.pfx` (PKCS#12) via `cryptography` |

No app Windows, o `PradoNFe.exe` (PyInstaller) embute o servidor Blood e a interface web: ao abrir, inicia o servidor em background e abre uma **janela nativa** (WebView2) apontando para ele. O Blood chama o Python via subprocess (`std.sys.Process`) para as operações de criptografia, que ainda não têm ecossistema maduro em Blood.

## Pré-requisitos

- **Blood** 0.0.28+ ([instalação](https://github.com/anomalyco/blood)) — no Windows: Clang 16+, MSVC Build Tools e Windows SDK
- **Python 3.10+** com a biblioteca `cryptography`:
  ```bash
  pip install cryptography
  ```

## Como rodar

### App Windows (recomendado)

Baixe o `PradoNFe-windows.zip` na [página de releases](https://github.com/joaoldsxyzbr/prado-nfe/releases), extraia e execute `PradoNFe.exe`. A janela do app abre sozinha — sem instalar Blood nem Python.

### Modo servidor (dev)

```bash
# 1. Baixar as dependências do Blood (uma vez)
blood pkg lock

# 2. Compilar
blood build

# 3. Rodar
./prado_nfe          # Linux/macOS
prado-nfe.exe        # Windows
```

O servidor sobe em **http://localhost:8080** — abra no navegador.

### Configurar o Python

Por padrão o app chama `python3`. Para usar outro interpretador (ex.: no Windows), defina a variável de ambiente:

```bash
# Linux/macOS
export PRADO_PYTHON=/caminho/para/python3

# Windows (PowerShell)
$env:PRADO_PYTHON = "C:\Users\voce\AppData\Local\Programs\Python\Python312\python.exe"
```

## Estrutura

```
├── main.blood       # Entry point — sobe o servidor HTTP na porta 8080
├── app.blood        # Rotas da API e handlers HTTP
├── storage.blood    # Armazenamento local de XMLs e certificados
├── nfe.blood        # Parser streaming do XML da NFe
├── danfe.blood      # Gerador do DANFE em HTML
├── python.blood     # Ponte Blood → Python (subprocess)
├── helper.py        # Operações de crypto em Python (PKCS#12)
├── package.blood    # Manifest do pacote Blood
├── package.lock     # Dependências travadas (gerado por blood pkg lock)
└── static/
    └── index.html   # Interface web
```

## API

| Método | Rota | Descrição |
|---|---|---|
| `GET` | `/` | Interface web |
| `GET` | `/api/xmls` | Lista XMLs salvos |
| `POST` | `/api/xmls/{nome}` | Upload de XML (body = conteúdo) |
| `GET` | `/api/xmls/{nome}` | Baixa o XML |
| `DELETE` | `/api/xmls/{nome}` | Exclui o XML |
| `GET` | `/api/xmls/{nome}/parse` | Dados parseados em JSON |
| `GET` | `/api/xmls/{nome}/danfe` | DANFE em HTML |
| `POST` | `/api/cert` | Upload do certificado `.pfx` |
| `POST` | `/api/cert/info` | Dados do certificado (body = senha) |

## Roadmap

- [x] Servidor HTTP + interface web (Blood)
- [x] Parse do XML da NFe (Blood)
- [x] DANFE em HTML (Blood)
- [x] Leitura de certificado A1 `.pfx` (Python `cryptography`)
- [ ] Assinatura XML-DSig (Python `signxml`)
- [ ] Download de NFe direto da SEFAZ (Python `zeep` + mTLS)
- [ ] Geração de PDF do DANFE (Python `reportlab`)

## Aviso

Projeto pessoal em desenvolvimento. O Blood é pré-alpha e sua crypto/TLS não é auditada — por isso as operações criptográficas ficam no Python, que usa bibliotecas amadurecidas. Não use em produção para operações fiscais reais sem validação.
