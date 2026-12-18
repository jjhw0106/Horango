#!/usr/bin/env python3
"""설치 파일을 GitHub 릴리스(초안)에 올린다 — 저장소가 공개라서 초안으로 두면 주인만 받을 수 있다.

  python3 tools/upload_release.py v0.9.0 unity/Build/installer/Horango_Setup_v0.9.0.exe notes.md

같은 태그의 릴리스가 있으면 거기에 올리고(같은 이름 파일은 바꿔 올림), 없으면 초안 릴리스를 새로 만든다.
로그인은 tools/pr.py 와 같은 방식(윈도우 Git 로그인 관리자)."""
import json, os, sys, urllib.request
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pr

if len(sys.argv) != 4: sys.exit(__doc__)
tag, path, notes = sys.argv[1:4]
o, r = pr.repo_slug()
rels = pr.call('GET', f'/repos/{o}/{r}/releases', query={'per_page': 30})
rel = next((x for x in rels if x['tag_name'] == tag), None)
if not rel:
    rel = pr.call('POST', f'/repos/{o}/{r}/releases', body={'tag_name': tag, 'target_commitish': 'main', 'name': f'Horango {tag}',
                                                           'body': open(notes, encoding='utf-8').read(), 'draft': True})
name = os.path.basename(path)
for a in rel.get('assets', []):
    if a['name'] == name: pr.call('DELETE', f"/repos/{o}/{r}/releases/assets/{a['id']}")
size = os.path.getsize(path)
req = urllib.request.Request(f"https://uploads.github.com/repos/{o}/{r}/releases/{rel['id']}/assets?name={name}", data=open(path, 'rb'), method='POST', headers={
    'Authorization': 'Bearer ' + pr.token(), 'Accept': 'application/vnd.github+json', 'Content-Type': 'application/octet-stream',
    'Content-Length': str(size), 'User-Agent': 'horango-tools'})
with urllib.request.urlopen(req, timeout=3000) as resp:
    j = json.loads(resp.read().decode())
print('올림:', j['name'], j['size'], j['state'], '· 초안 =', rel['draft'])
print('릴리스 페이지:', rel['html_url'])
