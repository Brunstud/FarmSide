#!/usr/bin/env python3
"""Batch Fish Audio TTS for FarmSide lines. Standard library only. Key comes from env FISH_API_KEY (never stored).

Input : Story/Data/Export/tts_export.csv (id,speaker,text,emotion; text already "[tone] clean text");
        falls back to lines.csv + inline `say|line L_id "..." tone="..."` in the .story files when the export is missing.
Output: <out_dir>/<id>.mp3  (= Resources/StoryAudio/<id>, the path NpcActor loads), lines.csv `audio` filled when empty.
See README.md.
"""
import argparse, csv, fnmatch, hashlib, io, json, os, random, re, sys, threading, time, urllib.error, urllib.request
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
CJK = re.compile('[一-鿿　-〿＀-￯぀-ヿ가-힯]')
TONE = re.compile(r'^\s*\[([^\]]*)\]\s*')
TAG = re.compile(r'\[[^\]]*\]')
STORY_LINE = re.compile(r'^\s*(say|line|think)\s+(L_\w+)\s+"((?:[^"\\]|\\.)*)"(?:\s+nowait)?(?:\s+tone="((?:[^"\\]|\\.)*)")?')


def load_config(path):
    with open(path, encoding='utf-8') as f:
        cfg = json.load(f)
    for k in ('out_dir', 'export_csv', 'lines_csv', 'story_dir'):
        cfg[k] = os.path.normpath(os.path.join(HERE, cfg[k]))
    return cfg


def clean(t):
    return re.sub(r'\s+', ' ', TAG.sub('', t)).strip()


def s2_text(tagged, tone):
    c = clean(tagged)
    return '[%s] %s' % (tone.strip(), c) if tone.strip() else c


def story_files(cfg):
    d = os.path.join(cfg['story_dir'], 'Scripts')
    files = [os.path.join(d, f) for f in sorted(os.listdir(d)) if f.endswith('.story')] if os.path.isdir(d) else []
    r = os.path.join(cfg['story_dir'], 'reactions.story')
    return files + ([r] if os.path.exists(r) else [])


def read_story_lines(cfg):
    """[(id, kind, text, tone, file)] of every inline say/line/think."""
    out = []
    for p in story_files(cfg):
        with open(p, encoding='utf-8-sig') as f:
            for ln in f:
                m = STORY_LINE.match(ln)
                if m:
                    out.append((m.group(2), m.group(1), m.group(3).replace('\\"', '"'), (m.group(4) or '').replace('\\"', '"'),
                                os.path.basename(p)))
    return out


def read_input(cfg, force_scripts):
    """-> list of dicts(id, speaker, text) in file order, and the source name."""
    exp = cfg['export_csv']
    if os.path.exists(exp) and not force_scripts:
        with open(exp, encoding='utf-8-sig', newline='') as f:
            rows = [{'id': r['id'], 'speaker': r.get('speaker') or 'kuri', 'text': r['text']} for r in csv.DictReader(f) if r.get('id')]
        newest = max([os.path.getmtime(p) for p in story_files(cfg) + [cfg['lines_csv']] if os.path.exists(p)] or [0])
        if newest > os.path.getmtime(exp):
            print('WARNING: tts_export.csv is older than lines.csv / .story. In Unity run FarmSide > Tools > Build > Story > '
                  'Export TTS Script, or use --source scripts.')
        return rows, 'tts_export.csv'
    rows, seen = [], set()
    if os.path.exists(cfg['lines_csv']):
        with open(cfg['lines_csv'], encoding='utf-8-sig', newline='') as f:
            for r in csv.DictReader(f):
                i = (r.get('id') or '').strip()
                if i and not i.startswith('#') and i not in seen:
                    seen.add(i)
                    rows.append({'id': i, 'speaker': r.get('speaker') or 'kuri', 'text': s2_text(r.get('text') or '', r.get('tone') or '')})
    for i, kind, text, tone, _ in read_story_lines(cfg):
        if i not in seen:
            seen.add(i)
            rows.append({'id': i, 'speaker': 'player_voice' if kind == 'think' else 'kuri', 'text': s2_text(text, tone)})
    return rows, 'lines.csv + .story (fallback)'


def day_ids(cfg, day):
    prefix = {'day1': 'day1', 'day2': 'day2', 'd3': 'd3_'}[day]
    return {i for i, _, _, _, f in read_story_lines(cfg) if f.startswith(prefix)}


def speed_for(cfg, i):
    for pat, v in (cfg.get('speed_overrides') or {}).items():
        if fnmatch.fnmatch(i, pat):
            return min(2.0, max(0.5, float(v)))
    return min(2.0, max(0.5, float(cfg['speed'])))


PLOCK = threading.Lock()


def log(msg):
    with PLOCK:               # workers print from threads: one line at a time
        print(msg, flush=True)


class Throttle:
    """Shared slow-down: a 429 anywhere raises the pause every worker takes before its next request."""
    def __init__(self):
        self.lock, self.pause = threading.Lock(), 0.0

    def hit(self):
        with self.lock:
            self.pause = min(30.0, max(2.0, self.pause * 2))
            return self.pause

    def wait(self):
        if self.pause:
            time.sleep(self.pause)
            with self.lock:
                self.pause = max(0.0, self.pause * 0.7 - 0.1)


class Fatal(Exception):
    pass


def request_audio(cfg, key, text, speed, throttle):
    body = {'text': text, 'reference_id': cfg['reference_id'], 'format': cfg['format'], 'normalize': True,
            'prosody': {'speed': speed}}
    if cfg['format'] == 'mp3':
        body['mp3_bitrate'] = int(cfg.get('mp3_bitrate', 128))
    headers = {'Authorization': 'Bearer ' + key, 'Content-Type': 'application/json', 'model': cfg['model'],
               'User-Agent': 'fish-tts-batch/1.0'}
    data = json.dumps(body).encode('utf-8')
    last = None
    for attempt in range(3):
        throttle.wait()
        try:
            req = urllib.request.Request(cfg.get('api_url', 'https://api.fish.audio/v1/tts'), data=data, headers=headers, method='POST')
            with urllib.request.urlopen(req, timeout=120) as r:
                audio = r.read()
            if len(audio) < 500:
                raise RuntimeError('response too small (%d bytes)' % len(audio))
            return audio
        except urllib.error.HTTPError as e:
            msg = e.read()[:200].decode('utf-8', 'replace')
            last = 'HTTP %d %s' % (e.code, msg)
            if e.code in (401, 402):
                raise Fatal(last)                         # bad key / no credit: stop the whole run
            if e.code == 429:
                time.sleep(throttle.hit())                # docs: 429 has no Retry-After, back off exponentially
        except Exception as e:                             # network / timeout / small response
            last = str(e)
        time.sleep(2 ** attempt + random.random())
    raise RuntimeError(last)


def fill_audio_column(cfg, ids):
    """lines.csv: audio column = StoryAudio/<id> for these ids, only where it is empty. Other cells untouched."""
    p = cfg['lines_csv']
    if not os.path.exists(p) or not ids:
        return 0
    raw = open(p, 'rb').read().decode('utf-8')
    bom = raw.startswith('﻿')
    raw = raw.lstrip('﻿')
    nl = '\r\n' if '\r\n' in raw else '\n'
    lines = raw.split(nl)
    head = next(csv.reader([lines[0]]))
    if 'audio' not in head:
        return 0
    ai = head.index('audio')
    n = 0
    for k in range(1, len(lines)):
        if not lines[k]:
            continue
        try:
            row = next(csv.reader([lines[k]]))
        except Exception:
            continue
        if len(row) > ai and row[0] in ids and not row[ai].strip():
            row[ai] = 'StoryAudio/' + row[0]
            buf = io.StringIO()
            csv.writer(buf, lineterminator='').writerow(row)
            lines[k] = buf.getvalue()
            n += 1
    if n:
        open(p, 'wb').write((('﻿' if bom else '') + nl.join(lines)).encode('utf-8'))
    return n


def main():
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    ap = argparse.ArgumentParser(description='Batch Fish Audio TTS for FarmSide lines.')
    ap.add_argument('--config', default=os.path.join(HERE, 'fish_tts.json'))
    ap.add_argument('--only', nargs='+', metavar='ID', help='line ids or globs, e.g. L_d1_wake_*')
    ap.add_argument('--day', choices=['day1', 'day2', 'd3'], help='only lines defined in that .story file(s)')
    ap.add_argument('--limit', type=int, help='stop after N API calls')
    ap.add_argument('--dry-run', action='store_true', help='list what would be generated, no API call')
    ap.add_argument('--force', action='store_true', help='ignore the cache')
    ap.add_argument('--all', action='store_true', help='also the player inner voice (think)')
    ap.add_argument('--source', choices=['export', 'scripts'], default='export', help='scripts = parse lines.csv/.story directly')
    a = ap.parse_args()

    cfg = load_config(a.config)
    key = os.environ.get('FISH_API_KEY', '')
    if not a.dry_run:
        if not key:
            sys.exit('Set the FISH_API_KEY environment variable first.')
        if not cfg.get('reference_id'):
            sys.exit('Set "reference_id" (her voice) in fish_tts.json first.')

    rows, source = read_input(cfg, a.source == 'scripts')
    allowed = day_ids(cfg, a.day) if a.day else None
    skip_ids = set(cfg.get('skip_ids') or [])
    manifest_path = os.path.join(HERE, 'manifest.json')
    manifest = json.load(open(manifest_path, encoding='utf-8')) if os.path.exists(manifest_path) else {}
    os.makedirs(cfg['out_dir'], exist_ok=True)

    stats = {'generated': 0, 'cached': 0, 'failed': 0, 'cjk': 0, 'skip_ids': 0, 'empty': 0, 'chars': 0, 'bytes': 0}
    todo = []
    for r in rows:
        i = r['id']
        if a.only and not any(fnmatch.fnmatch(i, p) for p in a.only):
            continue
        if allowed is not None and i not in allowed:
            continue
        if r['speaker'] == 'player_voice' and not a.all:
            continue
        m = TONE.match(r['text'])
        tone, body = (m.group(1), r['text'][m.end():]) if m else ('', r['text'])
        if CJK.search(body):
            stats['cjk'] += 1
            print('skip (CJK)     ' + i)
            continue
        if i in skip_ids:
            stats['skip_ids'] += 1
            print('skip (skip_ids) ' + i)
            continue
        if not re.sub(r'[\s….\-~!?,]', '', body):
            stats['empty'] += 1
            print('skip (no words) ' + i)
            continue
        speed = speed_for(cfg, i)
        h = hashlib.sha1(('%s|%s|%s|%s' % (r['text'], tone, cfg['reference_id'], speed)).encode('utf-8')).hexdigest()
        out = os.path.join(cfg['out_dir'], i + '.' + cfg['format'])
        if not a.force and manifest.get(i, {}).get('hash') == h and os.path.exists(out):
            stats['cached'] += 1
            continue
        todo.append((i, r['text'], speed, h, out))

    if a.limit is not None:
        todo = todo[:a.limit]
    print('input: %s · %d to generate' % (source, len(todo)))
    done_ids, throttle, lock, stop = set(), Throttle(), threading.Lock(), threading.Event()

    def work(item):
        i, text, speed, h, out = item
        if stop.is_set():
            return
        if a.dry_run:
            log('would generate %-28s speed %.2f  %s' % (i, speed, text))
            return
        try:
            audio = request_audio(cfg, key, text, speed, throttle)
        except Fatal:
            stop.set()
            raise
        except Exception as e:
            with lock:
                stats['failed'] += 1
            log('FAILED %s: %s' % (i, e))
            return
        tmp = out + '.part'
        with open(tmp, 'wb') as f:
            f.write(audio)
        os.replace(tmp, out)
        with lock:
            stats['generated'] += 1
            manifest[i] = {'hash': h, 'file': os.path.basename(out)}
            done_ids.add(i)
            json.dump(manifest, open(manifest_path, 'w', encoding='utf-8'), indent=1, ensure_ascii=False)
        log('ok     %-28s %d bytes' % (i, len(audio)))

    try:
        if a.dry_run:
            for item in todo:
                work(item)
        else:
            with ThreadPoolExecutor(max_workers=max(1, int(cfg.get('concurrency', 2)))) as ex:
                list(ex.map(work, todo))
    except Fatal as e:
        print('STOPPED: %s' % e)

    for i, text, *_ in todo:
        if a.dry_run or i in done_ids:
            stats['chars'] += len(text)
            stats['bytes'] += len(text.encode('utf-8'))
    filled = 0 if a.dry_run else fill_audio_column(cfg, done_ids)
    print('\n%s: generated %d · cached %d · failed %d · skipped CJK %d · skip_ids %d · no words %d · lines.csv audio filled %d'
          % ('DRY RUN' if a.dry_run else 'DONE', stats['generated'], stats['cached'], stats['failed'], stats['cjk'],
             stats['skip_ids'], stats['empty'], filled))
    print('~%d characters (%d UTF-8 bytes, Fish bills per byte) %s' % (stats['chars'], stats['bytes'],
                                                                        'would be sent' if a.dry_run else 'sent'))
    sys.exit(1 if stats['failed'] else 0)


if __name__ == '__main__':
    main()
