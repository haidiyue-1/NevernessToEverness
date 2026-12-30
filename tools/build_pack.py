#!/usr/bin/env python3
# -*- coding: utf-8 -*-
"""Sign and package the Neverness to Everness game pack for Arietta.

Usage:
    python tools/build_pack.py --key /path/to/ecdsa-p256.pem

The script:
  1. reads pack/game.json (version, author-independent);
  2. computes the canonical payload Arietta's GamePackSignatureVerifier uses
     (every file except signature.json: lowercase relative path + SHA-256);
  3. signs it with ECDSA P-256 / SHA-256 and writes pack/signature.json;
  4. zips pack/ flat into dist/neverness-to-everness-<version>.zip and prints
     the zip's sha256.

Requires: Python 3.9+ and `cryptography`.
Never commit the private key: it is only read from --key.
"""
from __future__ import annotations

import argparse
import base64
import hashlib
import json
import sys
import zipfile
from pathlib import Path

from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec
from cryptography.hazmat.primitives.asymmetric.utils import decode_dss_signature, encode_dss_signature

ROOT = Path(__file__).resolve().parent.parent
PACK = ROOT / "pack"
DIST = ROOT / "dist"
PACK_ID = "neverness-to-everness"


def build_payload(folder: Path) -> bytes:
    """Mirror GamePackSignatureVerifier.BuildPayload (Arietta.Core)."""
    entries: list[tuple[str, str]] = []
    for full in folder.rglob("*"):
        if not full.is_file():
            continue
        rel = full.relative_to(folder).as_posix()
        if rel.lower() == "signature.json":
            continue
        digest = hashlib.sha256(full.read_bytes()).hexdigest().upper()
        entries.append((rel.lower(), digest))
    # Paths are ASCII, so Python's code-point order equals .NET ordinal order.
    entries.sort(key=lambda t: t[0])
    return "".join(f"{rel}\n{digest}\n" for rel, digest in entries).encode("utf-8")


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--key", required=True, help="PEM-encoded P-256 private key (PKCS#8, no password)")
    parser.add_argument("--skip-sign", action="store_true", help="only verify the existing signature and zip")
    args = parser.parse_args()

    manifest = json.loads((PACK / "game.json").read_text(encoding="utf-8"))
    version = manifest["version"]
    sig_path = PACK / "signature.json"

    if not args.skip_sign:
        key = serialization.load_pem_private_key(Path(args.key).read_bytes(), password=None)
        if not isinstance(key, ec.EllipticCurvePrivateKey) or not isinstance(key.curve, ec.SECP256R1):
            print("error: key must be an EC P-256 private key", file=sys.stderr)
            return 1
        pub_der = key.public_key().public_bytes(
            serialization.Encoding.DER, serialization.PublicFormat.SubjectPublicKeyInfo
        )
        payload = build_payload(PACK)
        der = key.sign(payload, ec.ECDSA(hashes.SHA256()))
        r, s = decode_dss_signature(der)
        doc = {
            "alg": "ecdsa-p256-sha256",
            "author": "haidiyue-1",
            "publicKey": base64.b64encode(pub_der).decode("ascii"),
            "signature": base64.b64encode(r.to_bytes(32, "big") + s.to_bytes(32, "big")).decode("ascii"),
        }
        sig_path.write_text(json.dumps(doc, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")

    # ---- verify what is on disk now (same math as the host) ----
    doc = json.loads(sig_path.read_text(encoding="utf-8"))
    payload = build_payload(PACK)
    raw_sig = base64.b64decode(doc["signature"])
    pub = serialization.load_der_public_key(base64.b64decode(doc["publicKey"]))
    pub.verify(
        encode_dss_signature(int.from_bytes(raw_sig[:32], "big"), int.from_bytes(raw_sig[32:], "big")),
        payload,
        ec.ECDSA(hashes.SHA256()),
    )
    print(f"author: {doc['author']}")
    print(f"publicKey: {doc['publicKey']}")

    # ---- zip flat at archive root ----
    DIST.mkdir(exist_ok=True)
    out = DIST / f"{PACK_ID}-{version}.zip"
    files = sorted((p for p in PACK.rglob("*") if p.is_file()), key=lambda p: p.relative_to(PACK).as_posix())
    with zipfile.ZipFile(out, "w", zipfile.ZIP_DEFLATED) as zf:
        for full in files:
            info = zipfile.ZipInfo(full.relative_to(PACK).as_posix(), date_time=(2026, 1, 1, 0, 0, 0))
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            zf.writestr(info, full.read_bytes())
    digest = hashlib.sha256(out.read_bytes()).hexdigest()
    print(f"zip: {out}")
    print(f"zip bytes: {out.stat().st_size}")
    print(f"zip sha256: {digest}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
