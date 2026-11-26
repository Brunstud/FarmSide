#!/usr/bin/env python3
"""Audit category exports and fetch missing pending voices through Fish Audio."""
import argparse, csv, fnmatch, hashlib, json, os, random, re, sys, tempfile, threading, time, urllib.error, urllib.request
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor

HERE = os.path.dirname(os.path.abspath(__file__))
CJK = re.compile('[一-鿿　-〿＀-￯぀-ヿ가-힯]')
TONE = re.compile(r'^\s*\[([^\]]*)\]\s*')
STORY_LINE = re.compile(r'^\s*(say|line|think)\s+(L_\w+)\s+"((?:[^"\\]|\\.)*)"(?:\s+nowait)?(?:\s+tone="((?:[^"\\]|\\.)*)")?')


def load_config(path):
    with open(path, encoding='utf-8') as f:
        cfg = json.load(f)
    for k in ('out_dir', 'category_dir', 'story_dir'):
        cfg[k] = os.path.normpath(os.path.join(HERE, cfg[k]))
    return cfg


def story_files(cfg):
    return sorted((Path(cfg['story_dir']) / 'Scripts').glob('*.story'))


def csv_rows(path):
    with open(path, encoding='utf-8-sig', newline='') as stream:
        return list(csv.DictReader(stream))


def sha256(data):
    return hashlib.sha256(data).hexdigest()


CATEGORY = re.compile(r'[1-5]_[A-Za-z_][A-Za-z0-9_]*\Z')
AUDIO_EXTENSIONS = {'.wav', '.mp3', '.ogg'}
MANUAL_PREFIX = '@'


def read_input(cfg):
    """Read the actual category TXT prompts, indexed by the Unity export."""
    root = Path(cfg['category_dir'])
    data = Path(cfg['story_dir'])
    sources = {row['path']: row['sha256'] for row in csv_rows(root / 'sources.csv')}
    current = story_files(cfg) + [data / name for name in ('lines.csv', 'TtsGroups.csv', 'TtsCategoryInfo.csv', 'StoryAudioConfig.asset')]
    paths = {path.relative_to(data).as_posix(): path for path in current}
    stale = set(sources).symmetric_difference(paths)
    stale.update(name for name in set(sources).intersection(paths)
                 if not paths[name].is_file() or sha256(paths[name].read_bytes()) != sources[name])
    if stale:
        raise ValueError('Category export is out of date. Run Export TTS Script. Changed sources: ' + ', '.join(sorted(stale)))

    categories = {}
    prompts = {}
    for info in csv_rows(root / 'index.csv'):
        category = info['category']
        if not CATEGORY.fullmatch(category) or category in categories:
            raise ValueError('Invalid or duplicate category: ' + category)
        categories[category] = info
        count = 0
        for line in (root / (category + '.txt')).read_text(encoding='utf-8-sig').split('\n'):
            if not line or line.startswith('#'):
                continue
            line_id, separator, text = line.partition('|')
            if not separator or not re.fullmatch(r'[A-Za-z_][A-Za-z0-9_]*', line_id) or line_id in prompts:
                raise ValueError('Invalid or duplicate line in %s.txt: %s' % (category, line_id))
            prompts[line_id] = (category, text)
            count += 1
        if count != int(info['count']):
            raise ValueError('Line count mismatch in ' + category + '.txt. Run Export TTS Script.')

    live = {row['id']: row for row in csv_rows(data / 'TtsManifest.csv')}
    rows = csv_rows(root / 'tts_lines.csv')
    for row in rows:
        line_id = row['id']
        category, text = prompts.pop(line_id, ('', ''))
        if category != row['category'] or sha256(text.encode('utf-8')) != row['promptHash']:
            raise ValueError('Prompt changed after export: ' + line_id + '. Edit the source and run Export TTS Script.')
        row['text'] = text
        if entry := live.get(line_id):
            row['status'] = entry['status']
            row['audioHash'] = entry['textHash'] if entry['status'] in ('locked', 'generated') else ''
            row['syncedAudio'] = entry['audioPath']
    if prompts:
        raise ValueError('Category text contains unindexed lines. Run Export TTS Script.')
    return rows, categories


def day_ids(cfg, day):
    prefix = {'day1': 'day1', 'day2': 'day2', 'd3': 'd3_'}[day]
    return {match.group(2) for path in story_files(cfg) if path.name.startswith(prefix)
            for line in path.read_text(encoding='utf-8-sig').splitlines() if (match := STORY_LINE.match(line))}


def select_categories(categories, patterns):
    selected = set()
    for pattern in patterns:
        matches = {key for key, info in categories.items() if fnmatch.fnmatchcase(key.casefold(), pattern.casefold())
                   or fnmatch.fnmatchcase(info['group'].casefold(), pattern.casefold())}
        if not matches:
            raise ValueError('Unknown category or unmatched pattern: ' + pattern)
        selected.update(matches)
    return selected


def is_manual_audio(path):
    return path.stem.startswith(MANUAL_PREFIX) and len(path.stem) > len(MANUAL_PREFIX)


def line_id_for_stem(stem):
    return stem[len(MANUAL_PREFIX):].casefold() if stem.startswith(MANUAL_PREFIX) and len(stem) > len(MANUAL_PREFIX) else stem.casefold()


def scan_audio(root):
    clips = {}
    if root.is_dir():
        for folder, subdirs, files in os.walk(root):
            subdirs[:] = [name for name in subdirs if name.casefold() != '_archive']
            for name in files:
                path = Path(folder) / name
                if path.suffix.casefold() in AUDIO_EXTENSIONS:
                    clips.setdefault(line_id_for_stem(path.stem), []).append(path)
    return clips


def find_audio(row, clips):
    ids = {line_id_for_stem(row['id'])}
    resource = row['audioResource']
    if resource.casefold().startswith('storyaudio/'):
        ids.add(line_id_for_stem(resource.rsplit('/', 1)[-1]))
    return sorted((path for line_id in ids for path in clips.get(line_id, ())),
                  key=lambda path: (not is_manual_audio(path), path.stem.casefold() != (MANUAL_PREFIX + row['id']).casefold(),
                                    path.as_posix().casefold()))


def has_standard_audio(row, clips):
    return any(not is_manual_audio(path) for path in find_audio(row, clips))


def audio_audit(rows, categories, excluded, clips, receipts):
    for category in categories:
        batch = [row for row in rows if row['category'] == category and row['status'] != 'retired']
        missing, missing_standard, changed, unverified, duplicates, manual = [], [], [], [], [], []
        for row in batch:
            line_id = row['id']
            found = find_audio(row, clips)
            manual_count = sum(is_manual_audio(path) for path in found)
            baseline = row['audioHash'] or (None if manual_count else receipts.get(line_id, {}).get('textHash'))
            if not found:
                missing.append(line_id)
            if len(found) == manual_count:
                missing_standard.append(line_id)
            if manual_count:
                manual.append(line_id)
            if manual_count > 1 or len(found) - manual_count > 1:
                duplicates.append(line_id)
            if baseline and baseline != row['textHash']:
                changed.append(line_id)
            if found and (not baseline or (manual_count and not is_manual_audio(Path(row.get('syncedAudio', ''))))):
                unverified.append(line_id)
        mode = 'audit only' if category in excluded else 'eligible'
        print('%s [%s] %d lines | manual %d | missing %d | missing standard %d | changed %d | unverified %d | duplicates %d' %
              (category, mode, len(batch), len(manual), len(missing), len(missing_standard), len(changed), len(unverified), len(duplicates)))
        for label, ids in [('missing all audio', missing), ('missing standard audio', missing_standard), ('text/tone changed', changed),
                           ('present; sync to lock', unverified), ('multiple files', duplicates)]:
            if ids:
                print('  %s: %s' % (label, ', '.join(ids)))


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


def main():
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    ap = argparse.ArgumentParser(description='Fetch Fish Audio TTS from the category export.')
    ap.add_argument('--config', default=os.path.join(HERE, 'fish_tts.json'))
    ap.add_argument('--category', nargs='+', default=[], metavar='CATEGORY', help='generate only these groups, folder names or globs')
    ap.add_argument('--skip-category', nargs='+', default=[], metavar='CATEGORY', help='audit these groups and skip their generation')
    ap.add_argument('--only', nargs='+', metavar='ID', help='line ids or globs')
    ap.add_argument('--day', choices=['day1', 'day2', 'd3'], help='only lines defined in those .story files')
    ap.add_argument('--limit', type=int, help='stop after N API calls')
    ap.add_argument('--dry-run', action='store_true', help='audit and show proposed jobs without API calls')
    a = ap.parse_args()
    if a.limit is not None and a.limit < 0:
        ap.error('--limit must be non-negative')

    try:
        cfg = load_config(a.config)
        rows, categories = read_input(cfg)
        selected = select_categories(categories, a.category) if a.category else set(categories)
        excluded = select_categories(categories, (cfg.get('skip_categories') or []) + a.skip_category)
    except (OSError, ValueError, KeyError) as error:
        sys.exit('Fetch TTS: %s' % error)
    allowed = day_ids(cfg, a.day) if a.day else None
    skip_ids = set(cfg.get('skip_ids') or [])
    manifest_path = Path(HERE) / 'manifest.json'
    manifest = json.loads(manifest_path.read_text(encoding='utf-8-sig')) if manifest_path.exists() else {}
    out_dir = Path(cfg['out_dir'])
    audio_format = cfg['format'].lower()
    if '.' + audio_format not in AUDIO_EXTENSIONS:
        sys.exit('Fetch TTS: output format must be wav, mp3 or ogg')
    clips = scan_audio(out_dir)
    audio_audit(rows, [name for name in categories if name in selected or name in excluded], excluded, clips, manifest)

    todo = []
    for row in rows:
        i, category = row['id'], row['category']
        if category not in selected or category in excluded or row['status'] == 'retired' or has_standard_audio(row, clips):
            continue
        if i in skip_ids or (a.only and not any(fnmatch.fnmatchcase(i, pattern) for pattern in a.only)):
            continue
        if allowed is not None and i not in allowed:
            continue
        tone_match = TONE.match(row['text'])
        body = row['text'][tone_match.end():] if tone_match else row['text']
        if CJK.search(body) or not re.sub(r'[\s\u2026.\-~!?,]', '', body):
            print('skip (non-English or empty) ' + i)
            continue
        speed = speed_for(cfg, i)
        material = (row['text'], row['cacheKey'], cfg.get('reference_id', ''), cfg['model'], speed, audio_format)
        key_hash = sha256(json.dumps(material, ensure_ascii=False).encode('utf-8'))
        todo.append((row, speed, key_hash, out_dir / category / (i + '.' + audio_format)))

    if a.limit is not None:
        todo = todo[:a.limit]
    print('Category export: %d to generate' % len(todo))
    if a.dry_run:
        for row, speed, _, out in todo:
            print('would generate [%s] %s (%.2f) -> %s' % (row['category'], row['id'], speed, out))
        return
    if not todo:
        return
    key = os.environ.get('FISH_API_KEY', '')
    if not key or not cfg.get('reference_id'):
        sys.exit('Set FISH_API_KEY and configure reference_id before generating audio.')
    stats = {'generated': 0, 'failed': 0, 'existing': 0}
    throttle, lock, stop = Throttle(), threading.Lock(), threading.Event()

    def work(item):
        row, speed, key_hash, out = item
        i = row['id']
        if stop.is_set():
            return
        # Recheck disk for audio supplied after planning. Reserve this destination before calling Fish.
        out.parent.mkdir(parents=True, exist_ok=True)
        reservation = out.with_name(out.name + '.part')
        try:
            stream = reservation.open('xb')
        except FileExistsError:
            log('skip (another job reserved the destination) ' + i)
            return
        try:
            with stream:
                if has_standard_audio(row, scan_audio(out_dir)):
                    with lock:
                        stats['existing'] += 1
                    return
                audio = request_audio(cfg, key, row['text'], speed, throttle)
                stream.write(audio)
            with lock:
                if has_standard_audio(row, scan_audio(out_dir)):
                    stats['existing'] += 1
                    return
                try:
                    os.link(reservation, out)
                except FileExistsError:
                    stats['existing'] += 1
                    return
                manifest[i] = {'hash': key_hash, 'textHash': row['textHash'],
                               'file': out.relative_to(out_dir).as_posix()}
                with tempfile.NamedTemporaryFile('w', encoding='utf-8', dir=HERE, delete=False) as receipt:
                    receipt_temp = Path(receipt.name)
                    json.dump(manifest, receipt, ensure_ascii=False, indent=1)
                try:
                    receipt_temp.replace(manifest_path)
                finally:
                    receipt_temp.unlink(missing_ok=True)
                stats['generated'] += 1
            log('ok [%s] %s (%d bytes)' % (row['category'], i, len(audio)))
        except Fatal:
            stop.set()
            raise
        except Exception as error:
            with lock:
                stats['failed'] += 1
            log('FAILED %s: %s' % (i, error))
        finally:
            reservation.unlink(missing_ok=True)

    try:
        with ThreadPoolExecutor(max_workers=max(1, int(cfg.get('concurrency', 2)))) as executor:
            list(executor.map(work, todo))
    except Fatal as error:
        sys.exit('STOPPED: %s' % error)
    print('Generated %(generated)d | failed %(failed)d | existing audio preserved %(existing)d' % stats)
    if stats['failed']:
        sys.exit(1)


if __name__ == '__main__':
    main()
