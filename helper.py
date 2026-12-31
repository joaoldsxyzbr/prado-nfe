#!/usr/bin/env python3
"""Prado NFe - Helper Python para operacoes de crypto, SOAP e PDF.

Uso:
    python helper.py cert-info <pfx_path> <senha>
    python helper.py sign-xml <pfx_path> <senha> <xml_path>
    python helper.py download-nfe <pfx_path> <senha> <cnpj> <ambiente>
    python helper.py danfe-pdf <xml_path> <out_pdf>
"""

import sys
import json
import base64
from datetime import datetime, timezone


def err(msg: str, code: int = 1) -> None:
    print(json.dumps({"ok": False, "error": msg}))
    sys.exit(code)


def cmd_cert_info(pfx_path: str, senha: str) -> None:
    from cryptography.hazmat.primitives.serialization import pkcs12

    try:
        with open(pfx_path, "rb") as f:
            pfx_data = f.read()
    except OSError as e:
        err(f"erro ao ler arquivo: {e}")

    try:
        key, cert, _ = pkcs12.load_key_and_certificates(
            pfx_data, senha.encode("utf-8")
        )
    except ValueError:
        err("senha incorreta ou arquivo .pfx invalido")
    except Exception as e:
        err(f"erro ao abrir .pfx: {e}")

    if cert is None:
        err("certificado nao encontrado no .pfx")

    subject = cert.subject
    issuer = cert.issuer

    def name_oid(oid_name: str) -> str:
        for attr in subject:
            if attr.oid._name == oid_name:
                return attr.value
        return ""

    cnpj = name_oid("x500UniqueIdentifier")
    if not cnpj:
        cn = name_oid("commonName")
        parts = cn.split(":")
        for p in parts:
            digits = "".join(c for c in p if c.isdigit())
            if len(digits) == 14:
                cnpj = digits
                break
        if not cnpj and len(parts) >= 2:
            digits = "".join(c for c in parts[1] if c.isdigit())
            if len(digits) == 14:
                cnpj = digits

    not_before = cert.not_valid_before_utc.isoformat()
    not_after = cert.not_valid_after_utc.isoformat()
    now = datetime.now(timezone.utc)
    valid = cert.not_valid_before_utc <= now <= cert.not_valid_after_utc

    print(json.dumps({
        "ok": True,
        "subject": subject.rfc4514_string(),
        "issuer": issuer.rfc4514_string(),
        "cnpj": cnpj,
        "nome": name_oid("organizationName") or name_oid("commonName"),
        "not_before": not_before,
        "not_after": not_after,
        "valid": valid,
        "serial_number": str(cert.serial_number),
    }))


def main() -> None:
    if len(sys.argv) < 2:
        err("uso: helper.py <comando> [args...]")

    cmd = sys.argv[1]

    if cmd == "cert-info":
        if len(sys.argv) < 4:
            err("uso: helper.py cert-info <pfx_path> <senha>")
        cmd_cert_info(sys.argv[2], sys.argv[3])
    else:
        err(f"comando desconhecido: {cmd}")


if __name__ == "__main__":
    main()
