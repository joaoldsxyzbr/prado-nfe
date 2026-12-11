"""Gera XML fictício comprido e confirma integridade do PDF produzido pelo .exe."""
from copy import deepcopy
from pathlib import Path
from xml.etree import ElementTree as ET
import re
import sys


def preparar(origem, destino):
    doc = ET.parse(origem)
    ns = doc.getroot().tag.split("}")[0].lstrip("{")
    ET.register_namespace("", ns)
    prefixo = "{" + ns + "}"
    dados = doc.find(f".//{prefixo}infNFe")
    assert dados is not None
    item = dados.find(prefixo + "det")
    assert item is not None
    posicao = list(dados).index(item)
    for original in dados.findall(prefixo + "det"):
        dados.remove(original)
    for i in range(1, 36):
        novo = deepcopy(item)
        novo.set("nItem", str(i))
        produto = novo.find(prefixo + "prod")
        produto.find(prefixo + "cProd").text = f"ITEM{i:03}"
        produto.find(prefixo + "xProd").text = (
            "PRODUTO DE DEMONSTRACAO COM DESCRICAO LONGA PARA VALIDAR A QUEBRA "
            f"DE LINHA E A LEITURA NO DANFE MARCADOR{i:03}"
        )
        dados.insert(posicao + i - 1, novo)
    doc.write(destino, encoding="utf-8", xml_declaration=True)


def verificar(normal, verduras, lote):
    from pypdf import PdfReader
    for caminho in (normal, verduras, lote):
        pdf = PdfReader(caminho)
        for pagina in pdf.pages:
            assert abs(float(pagina.mediabox.width) - 595.28) < 2, caminho
            assert abs(float(pagina.mediabox.height) - 841.89) < 2, caminho
        texto = " ".join((p.extract_text() or "") for p in pdf.pages)
        assert "DANFE" in texto and "TRANSPORTADOR" in texto, caminho
        if caminho == verduras:
            assert re.search(r"\[\s*73457\s*\]", texto), "Código interno de verduras ausente"
        if caminho == lote:
            assert len(pdf.pages) > 1, "Documento comprido não paginou"
            compacto = re.sub(r"\s+", "", texto).upper()
            ausentes = [i for i in range(1, 36) if f"ITEM{i:03}" not in compacto or f"MARCADOR{i:03}" not in compacto]
            assert not ausentes, f"Linhas cortadas ou ausentes: {ausentes}"
            print(f"DANFE A4: {len(pdf.pages)} páginas no exemplo de 35 itens; todos os códigos e fins de descrição presentes.")


if __name__ == "__main__":
    modo, *args = sys.argv[1:]
    {"preparar": preparar, "verificar": verificar}[modo](*map(Path, args))
