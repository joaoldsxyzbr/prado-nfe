#!/usr/bin/env python3
"""Prado NFe - Helper Python para crypto, SOAP, PDF e janela nativa (app).

Uso:
    python helper.py cert-info <pfx_path> <senha>
    python helper.py app            # abre a janela nativa (modo desktop)

No modo "app" (PyInstaller), o servidor Blood (prado-nfe.exe) e a pasta
static/ vao embutidos no executavel e sao extraidos em runtime.
"""

import sys
import os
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


def _resource_dir() -> str:
    if getattr(sys, "frozen", False):
        return sys._MEIPASS
    return os.path.dirname(os.path.abspath(__file__))


def cmd_app() -> None:
    import subprocess
    import time
    import urllib.request
    import shutil

    res = _resource_dir()
    frozen = getattr(sys, "frozen", False)
    work_dir = os.path.dirname(sys.executable) if frozen else res

    server_exe = None
    for name in ("prado-nfe.exe", "prado-nfe", "prado_nfe"):
        candidate = os.path.join(res, name)
        if os.path.exists(candidate):
            server_exe = candidate
            break
    if server_exe is None:
        err("servidor prado-nfe nao encontrado")

    static_src = os.path.join(res, "static")
    static_dst = os.path.join(work_dir, "static")
    if os.path.isdir(static_src) and not os.path.exists(static_dst):
        shutil.copytree(static_src, static_dst)

    proc = subprocess.Popen(
        [server_exe],
        cwd=work_dir,
        stdout=subprocess.DEVNULL,
        stderr=subprocess.DEVNULL,
    )

    url = "http://localhost:8080"
    up = False
    for _ in range(80):
        if proc.poll() is not None:
            break
        try:
            urllib.request.urlopen(url + "/api/xmls", timeout=1)
            up = True
            break
        except Exception:
            time.sleep(0.25)

    if not up:
        proc.terminate()
        err("servidor nao iniciou na porta 8080")

    try:
        import webview
        webview.create_window("Prado NFe", url, width=960, height=720)
        webview.start()
    finally:
        proc.terminate()
        try:
            proc.wait(timeout=5)
        except Exception:
            proc.kill()


def main() -> None:
    frozen = getattr(sys, "frozen", False)
    if len(sys.argv) < 2:
        if frozen:
            cmd_app()
            return
        err("uso: helper.py <comando> [args...]")

    cmd = sys.argv[1]

    if cmd == "cert-info":
        if len(sys.argv) < 4:
            err("uso: helper.py cert-info <pfx_path> <senha>")
        cmd_cert_info(sys.argv[2], sys.argv[3])
    elif cmd == "app":
        cmd_app()
    else:
        err(f"comando desconhecido: {cmd}")


if __name__ == "__main__":
    main()
