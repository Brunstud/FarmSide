#!/usr/bin/env python3
"""V0.5 S2: writes Docs/V05/V05_changed_ids.csv (id,file,status,tier,needs_audio). Read-only except that file; run from the project root.
status: changed / new / retired-unused (new = the id is not declared in git HEAD). Tier: 1 Menu, graves, stargaze, fireside, chase, old door,
Ending B; 2 other Day 3; 3 daily; 4 teaching. needs_audio: yes for changed / new, no for retired. No TTS is started."""
import csv, glob, json, os, re, subprocess

R = "Assets/Shicheng"
S = f"{R}/Story/Data/Scripts"
patch = json.load(open(f"{R}/Docs/V05/V05_lines_patch.json", encoding="utf-8"))
fire = json.load(open(f"{R}/Docs/V05/V05_fireside_v4.json", encoding="utf-8"))
retired_md = open(f"{R}/Docs/V05/V05_RETIRED_LINES.md", encoding="utf-8").read()

def head_ids():
    ids = set()
    for f in glob.glob(f"{S}/*.story"):
        rel = f.replace("\\", "/")
        out = subprocess.run(["git", "show", "HEAD:" + rel], capture_output=True, text=True, encoding="utf-8").stdout
        ids |= set(re.findall(r'^\s*(?:line|say)\s+(L_\w+)\s+"', out, re.M))
    return ids

def now_text():
    return "\n".join(open(f, encoding="utf-8").read() for f in glob.glob(f"{S}/*.story"))

def file_of(i):
    for f in glob.glob(f"{S}/*.story"):
        if re.search(r'^\s*(?:line|say)\s+' + re.escape(i) + r'\s+"', open(f, encoding="utf-8").read(), re.M):
            return os.path.basename(f)
    return ""

def tier(i, f):
    if f in ("menu.story", "ending_b.story") or i.startswith(("L_menu_", "L_endb_", "L_d2_talk_", "L_d3_shout_", "L_d3_base_", "L_d1_graves_", "L_d1_stars_", "L_d1_talk_stars", "L_d1_outfit")):
        return 1
    if i in ("L_d1_sow", "L_d1_water") or i.startswith(("L_d1_sow_", "L_d1_water_")):
        return 4
    if f in ("kuri_social.story", "d3_tea.story", "d3_main.story") or i.startswith("L_d3_"):
        return 2
    return 3

before = head_ids()
rows = {}
for p in patch:
    if p["kind"] == "keep":
        continue
    i = p["new_id"] or p["id"]
    rows[i] = ("changed" if i in before else "new", "yes")
for p in fire:
    i = p["id"]
    if i.startswith("NEW_"):
        # resolved by English text
        t = {re.sub(r"\[[^\]]*\]", "", m.group(2)).strip(): m.group(1)
             for m in re.finditer(r'^\s*(?:line|say)\s+(L_\w+)\s+"([^"]*)"', now_text(), re.M)}
        i = t.get(p["en"].strip(), i)
    rows[i] = ("changed" if i in before else "new", "yes")
# retired (S1 + S2): every id in the retired file that is no longer declared
text = now_text()
for i in re.findall(r"`(L_\w+)`", retired_md):
    if not re.search(r'^\s*(?:line|say)\s+' + re.escape(i) + r'\s+"', text, re.M):
        rows[i] = ("retired-unused", "no")

# any extra line modified in git diff (e.g. S1's L_d1_sow_nudge) not listed in patch/fireside
diff_out = subprocess.run(["git", "diff", "--", S], capture_output=True, text=True, encoding="utf-8").stdout
for i in sorted(set(re.findall(r'^[+-]\s*(?:line|say)\s+(L_\w+)\s+"', diff_out, re.M))):
    if i not in rows and re.search(r'^\s*(?:line|say)\s+' + re.escape(i) + r'\s+"', text, re.M):
        rows[i] = ("changed" if i in before else "new", "yes")

with open(f"{R}/Docs/V05/V05_changed_ids.csv", "w", newline="", encoding="utf-8") as fh:
    w = csv.writer(fh)
    w.writerow(["id", "file", "status", "tier", "needs_audio"])
    for i, (st, audio) in sorted(rows.items(), key=lambda kv: (kv[1][0] == "retired-unused", tier(kv[0], file_of(kv[0])), kv[0])):
        f = file_of(i) or "(retired)"
        w.writerow([i, f, st, tier(i, file_of(i)), audio])
print(len(rows), "ids written")
