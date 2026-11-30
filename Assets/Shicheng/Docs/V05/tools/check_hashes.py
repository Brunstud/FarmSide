#!/usr/bin/env python3
"""Compare the project's .story files with the author's baseline snapshot (SHA-256).

  python check_hashes.py --root Assets/Shicheng --sources Docs/V05/V05_sources.json

SAME   -> the project file is byte-identical to the baseline the author reviewed.
DIFF   -> the project moved on; read the diff for the touched IDs before overwriting anything.
"""
import argparse, hashlib, json, pathlib

ap = argparse.ArgumentParser()
ap.add_argument('--root', required=True)
ap.add_argument('--sources', required=True)
a = ap.parse_args()

src = json.loads(pathlib.Path(a.sources).read_text(encoding='utf-8'))
root = pathlib.Path(a.root)
for s in src:
    found = sorted(root.rglob(s['logical']))
    if not found:
        print('%-18s MISSING' % s['logical']); continue
    for p in found:
        h = hashlib.sha256(p.read_bytes()).hexdigest()
        print('%-18s %-5s size=%d (baseline %d)  %s' % (s['logical'], 'SAME' if h == s['sha256'] else 'DIFF', p.stat().st_size, s['size'], p))
