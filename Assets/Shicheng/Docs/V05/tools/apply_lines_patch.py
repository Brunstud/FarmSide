#!/usr/bin/env python3
"""Apply the V0.5 dialogue decisions to .story files by line ID.

Dry-run by default. Matches `line <ID> "..."` / `say <ID> "..."` definitions (text in quotes),
so it does not depend on line numbers or file names.

  python apply_lines_patch.py --root Assets/Shicheng/Story --patch Docs/V05/V05_lines_patch.json            # dry run
  python apply_lines_patch.py --root Assets/Shicheng/Story --patch Docs/V05/V05_lines_patch.json --apply    # write

Rules
- kind=replace   -> text, tone and the Chinese trailing comment are replaced.
- kind=tone_only -> only tone="..." is replaced.
- kind=keep      -> never touched. kind=split -> never touched (needs routing logic, handled by hand).
- DRIFT: the project text differs from the author's baseline snapshot -> skipped unless --accept-drift.
- Optional minor-polish rows are skipped unless --include-optional.
- Multi-expression faces (e.g. joy->shy): the FIRST face is applied, the line is listed under MULTI_FACE.
- A backup `<file>.v05bak~` (ignored by Unity) is written once per changed file.
"""
import argparse, json, pathlib, re, sys

DEF_RE = re.compile(r'^(?P<pre>\s*(?:line|say)\s+)(?P<id>L_[A-Za-z0-9_]+)\s+"(?P<text>(?:[^"\\]|\\.)*)"(?P<rest>.*?)(?P<nl>\r?\n?)$')
TONE_RE = re.compile(r'tone="((?:[^"\\]|\\.)*)"')
TAG_RE = re.compile(r'^(\[[A-Za-z_]+\])+')
CJK_RE = re.compile(r'[㐀-鿿]')
PAREN_RE = re.compile(r'([（(][^）)]*[）)])\s*$')


def strip_tags(s):
    return TAG_RE.sub('', s).strip()


def first_face(face):
    return re.split(r'[→>]', face)[0].strip()


def build_rest(rest, tone, zh):
    """Return the new text after the closing quote (tone attribute + trailing comment)."""
    if tone:
        if TONE_RE.search(rest):
            rest = TONE_RE.sub(lambda m: 'tone="%s"' % tone.replace('"', '\\"'), rest, count=1)
        else:
            head, sep, tail = rest.partition('#')
            rest = head.rstrip() + ' tone="%s"' % tone.replace('"', '\\"') + ('   #' + tail if sep else '')
    if zh:
        head, sep, tail = rest.partition('#')
        if sep:
            old_c = tail.strip()
            keep = PAREN_RE.search(old_c)
            new_c = zh + (keep.group(1) if keep and keep.group(1) not in zh else '')
            rest = head.rstrip() + '   # ' + new_c
        else:
            rest = rest.rstrip() + '   # ' + zh
    return rest


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--root', required=True)
    ap.add_argument('--patch', required=True)
    ap.add_argument('--apply', action='store_true')
    ap.add_argument('--accept-drift', action='store_true')
    ap.add_argument('--include-optional', action='store_true')
    a = ap.parse_args()

    patch = json.loads(pathlib.Path(a.patch).read_text(encoding='utf-8'))
    files = sorted(p for p in pathlib.Path(a.root).rglob('*.story'))
    data = {}
    for p in files:
        raw = p.read_bytes()
        bom = raw.startswith(b'\xef\xbb\xbf')
        data[p] = dict(bom=bom, lines=raw.decode('utf-8-sig').splitlines(keepends=True), dirty=False)

    index = {}
    for p, d in data.items():
        for i, ln in enumerate(d['lines']):
            m = DEF_RE.match(ln)
            if m:
                index.setdefault(m.group('id'), []).append((p, i))

    rep = dict(APPLIED=[], ALREADY=[], KEEP=[], SPLIT=[], MISSING=[], MULTIPLE=[], DRIFT=[], MULTI_FACE=[], OPTIONAL_SKIPPED=[])
    for r in patch:
        rid, kind = r['id'], r['kind']
        if r.get('optional') and not a.include_optional:
            rep['OPTIONAL_SKIPPED'].append(rid); continue
        if kind == 'keep':
            rep['KEEP'].append(rid); continue
        if kind == 'split':
            rep['SPLIT'].append('%s -> %s' % (rid, r['new_id'])); continue
        hits = index.get(rid, [])
        if not hits:
            rep['MISSING'].append(rid); continue
        if len(hits) > 1:
            rep['MULTIPLE'].append('%s x%d' % (rid, len(hits))); continue
        p, i = hits[0]
        d = data[p]
        m = DEF_RE.match(d['lines'][i])
        cur_text = m.group('text')
        new_text = ('[%s]' % first_face(r['face']) if r['face'] else '') + r['en']
        if kind == 'tone_only':
            new_text = cur_text
        if '→' in r['face'] or '>' in r['face']:
            rep['MULTI_FACE'].append('%s (%s)' % (rid, r['face']))
        if kind == 'replace' and strip_tags(cur_text) != strip_tags(r['old']) and strip_tags(cur_text) != strip_tags(new_text):
            if not a.accept_drift:
                rep['DRIFT'].append('%s | project: %s' % (rid, strip_tags(cur_text)[:70])); continue
        new_rest = build_rest(m.group('rest'), r['tone'], r['zh'] if kind == 'replace' else '')
        new_line = m.group('pre') + rid + ' "' + new_text + '"' + new_rest + m.group('nl')
        if new_line == d['lines'][i]:
            rep['ALREADY'].append(rid); continue
        d['lines'][i] = new_line
        d['dirty'] = True
        rep['APPLIED'].append('%s (%s)' % (rid, p.name))

    if a.apply:
        for p, d in data.items():
            if d['dirty']:
                bak = p.with_name(p.name + '.v05bak~')
                if not bak.exists():
                    bak.write_bytes(p.read_bytes())
                body = ''.join(d['lines']).encode('utf-8')
                p.write_bytes((b'\xef\xbb\xbf' if d['bom'] else b'') + body)

    print('MODE:', 'APPLY' if a.apply else 'DRY-RUN', '| story files scanned:', len(files))
    for k, v in rep.items():
        print('%-17s %3d' % (k, len(v)), ('| ' + '; '.join(v)) if v and k not in ('KEEP', 'ALREADY') else '')
    return 0


if __name__ == '__main__':
    sys.exit(main())
