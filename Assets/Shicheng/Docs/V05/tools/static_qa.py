#!/usr/bin/env python3
"""V0.5 S2 static QA (offline, read-only).

  python static_qa.py            (run from the project root)

Checks: every id of V05_lines_patch.json (non-keep) and V05_fireside_v4.json is declared exactly once; no say/teach/nudge/else
reference to a missing id; no face tag inside any tone=; no "Sora" in the fireside texts. Prints a summary, exit code 1 on any failure.
"""
import glob, json, os, re, sys

ROOT = "Assets/Shicheng"
scripts = sorted(glob.glob(f"{ROOT}/Story/Data/Scripts/*.story"))
decl = {}                                   # id -> [(file, lineno, text, tone)]
refs = []                                   # (file, lineno, id, kind)
DECL = re.compile(r'^\s*(?:line|say)\s+(L_\w+|[A-Za-z]\w*)\s+"((?:[^"\\]|\\.)*)"(?:\s+tone="((?:[^"\\]|\\.)*)")?')
LINE_ONLY = re.compile(r'^\s*line\s+(\S+)\s+"')
SAY = re.compile(r'^\s*say\s+(\S+)')
TEACH = re.compile(r'^\s*(?:teach|wait_signal|wait_until|receive|lead|seek|wait_gaze)\b')
OPT = re.compile(r'\b(intro|nudge|praise|all|else|catchup|missing)=([^\s]+)')

for f in scripts:
    for n, raw in enumerate(open(f, encoding="utf-8").read().split("\n"), 1):
        s = raw.split("   #")[0]
        if re.match(r'^\s*#', raw):
            continue
        m = LINE_ONLY.match(s)
        if m:
            t = re.match(r'^\s*line\s+(\S+)\s+"((?:[^"\\]|\\.)*)"(?:\s+tone="((?:[^"\\]|\\.)*)")?', s)
            decl.setdefault(t.group(1), []).append((os.path.basename(f), n, t.group(2), t.group(3) or ""))
            continue
        m = re.match(r'^\s*say\s+(\S+)\s+"((?:[^"\\]|\\.)*)"(?:\s+tone="((?:[^"\\]|\\.)*)")?', s)
        if m:                                # inline-text say = a declaration too
            decl.setdefault(m.group(1), []).append((os.path.basename(f), n, m.group(2), m.group(3) or ""))
            continue
        m = SAY.match(s)
        if m:
            refs.append((os.path.basename(f), n, m.group(1), "say"))
        if TEACH.match(s):
            for k, v in OPT.findall(s):
                for i in v.split("|"):
                    if i.startswith("L_"):
                        refs.append((os.path.basename(f), n, i, k))

fails = []
patch = json.load(open(f"{ROOT}/Docs/V05/V05_lines_patch.json", encoding="utf-8"))
fire = json.load(open(f"{ROOT}/Docs/V05/V05_fireside_v4.json", encoding="utf-8"))
retired = open(f"{ROOT}/Docs/V05/V05_RETIRED_LINES.md", encoding="utf-8").read()

# ids declared in the hand-kept line table (lines.csv: e.g. the L_r_* reactions) count as declared for the reference check
csv_ids = set()
csv_path = f"{ROOT}/Story/Data/lines.csv"
if os.path.exists(csv_path):
    for row in open(csv_path, encoding="utf-8-sig").read().split("\n")[1:]:
        cell = row.split(",")[0].strip().strip('"')
        if cell.startswith("L_"):
            csv_ids.add(cell)

# the fireside file uses NEW_* placeholders for its 5 new lines: resolve them by their English text
text_to_id = {}
for i, ds in decl.items():
    for _, _, text, _ in ds:
        text_to_id[re.sub(r"\[[^\]]*\]", "", text).strip()] = i

want = {}
for p in patch:
    if p["kind"] == "keep":
        continue
    want[p["new_id"] or p["id"]] = p
for p in fire:
    pid = p["id"]
    if pid.startswith("NEW_"):
        pid = text_to_id.get(p["en"].strip(), pid)
    want[pid] = p
for i in want:
    c = len(decl.get(i, []))
    if c != 1:
        fails.append(f"declared {c}x (want 1): {i}")

for f, n, i, k in refs:
    if i not in decl and i not in csv_ids:
        fails.append(f"{f}:{n}: {k} -> missing id {i}")

for i, ds in decl.items():
    for f, n, text, tone in ds:
        if "[" in tone or "]" in tone:
            fails.append(f"{f}:{n}: face tag inside tone of {i}")

for p in fire:
    if "sora" in p["en"].lower():
        fails.append(f"fireside {p['id']}: 'Sora' in text")

new_ids = {p["new_id"] for p in patch if p["new_id"]}
for i in sorted({p["id"] for p in patch if p["kind"] == "split"} - new_ids):
    if i in decl:
        fails.append(f"split old id still declared: {i}")
    if f"`{i}`" not in retired and f"| {i} |" not in retired:
        fails.append(f"split old id missing from V05_RETIRED_LINES.md: {i}")

print(f"declared ids: {len(decl)} | references: {len(refs)} | wanted (patch non-keep + fireside): {len(want)}")
for x in fails:
    print("FAIL", x)
print("OK" if not fails else f"{len(fails)} failure(s)")
sys.exit(1 if fails else 0)
