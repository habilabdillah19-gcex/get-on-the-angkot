#!/usr/bin/env python3
"""Writes a minimal .meta file for every asset that has none, so GUIDs are the same on every machine.

Unity fills in the import settings on first open; AngkotAssetImport.cs decides them.
"""
import hashlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent / 'Assets'

for path in sorted(ROOT.rglob('*')):
    meta = path.with_name(path.name + '.meta')
    if path.suffix == '.meta' or path.name.startswith('.') or meta.exists():
        continue
    guid = hashlib.md5(('get-on-the-angkot/' + path.relative_to(ROOT).as_posix()).encode()).hexdigest()
    text = f'fileFormatVersion: 2\nguid: {guid}\n'
    if path.is_dir():
        text += 'folderAsset: yes\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n'
    meta.write_text(text)
    print(meta.relative_to(ROOT))
