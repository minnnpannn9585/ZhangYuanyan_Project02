# -*- coding: utf-8 -*-
import io
import re
import sys

sys.stdout = io.TextIOWrapper(sys.stdout.buffer, encoding='utf-8', errors='replace')


def decode_name(raw):
    s = raw.strip()
    if len(s) >= 2 and s[0] == '"' and s[-1] == '"':
        s = s[1:-1]
    return re.sub(r'\\u([0-9a-fA-F]{4})', lambda m: chr(int(m.group(1), 16)), s)


for scene in ['SampleScene', 'TalkSence']:
    path = rf'C:\Users\Administrator\Documents\GitHub\ZhangYuanyan_Project02\Assets\Scenes\{scene}.unity'
    text = open(path, encoding='utf-8').read()
    docs = re.split(r'^--- ', text, flags=re.M)
    go_names = {}
    for doc in docs:
        h = re.match(r'!u!1 &(\d+)', doc)
        if not h:
            continue
        m = re.search(r'^\s*m_Name: (.+)$', doc, flags=re.M)
        go_names[h.group(1)] = decode_name(m.group(1)) if m else ''

    text_components = {}
    for doc in docs:
        h = re.match(r'!u!114 &(\d+)', doc)
        if not h:
            continue
        if '5f7201a12d95ffc409449d95f23cf332' not in doc:  # legacy Text script guid
            continue
        gm = re.search(r'^\s*m_GameObject: \{fileID: (\d+)\}', doc, flags=re.M)
        tm = re.search(r'^\s*m_Text: (.+)$', doc, flags=re.M)
        fm = re.search(r'^\s*m_Font: (\{fileID: \d+, guid: [0-9a-f]{32}, type: \d\})', doc, flags=re.M)
        if not gm:
            continue
        text_components[h.group(1)] = (gm.group(1), tm.group(1).strip() if tm else '', fm.group(1) if fm else 'MISSING')

    print(f'=== {scene} ===')
    for cid, (goid, tval, font) in text_components.items():
        name = go_names.get(goid, '?')
        if 'back' in name.lower() or tval.lower().startswith('back') or name == 'BackText':
            print(f'  GO={goid} name={name!r} text={tval!r} componentFileID={cid}')
            print(f'    font={font}')
