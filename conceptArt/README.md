# 원화 보관함 (Horango)

Horango 3D 모델을 만들기 위한 **원화(설계 그림)**를 모으는 곳. 분위기 그림이 아니라 3D로 옮길 그림만 둔다.
제미나이에 붙여 넣을 작업 규칙은 `Horango\art\gemini_원화_작업규칙.md`.

## 폴더
| 폴더 | 무엇 | 게임 3D 모델 분류 |
|---|---|---|
| `_inbox` | 제미나이에서 받은 그림을 일단 던져 두는 곳. Claude에게 "inbox 정리해 줘" 하면 이름을 붙여 제자리로 옮긴다 | — |
| `characters` | 사람 캐릭터·NPC | characters |
| `creatures` | 공룡·동물 | creatures |
| `environment` | 나무·바위·풀·지형 등 배경 자연 | environment |
| `buildings` | 건물·설치물 (모닥불·작업대·상자·벽·화로·모루) | buildings |
| `equipment` | 무기·방어구 (도끼·창·투구·갑옷) | equipment |
| `props` | 재료·소품 (나무토막·고기·가죽·뼈·이빨·호박·흑요석) | props |
| `effects` | 불꽃·타격·발광 같은 효과 참고 그림 | — |
| `ui` | 가방·버튼·창 틀 같은 화면 디자인 참고. **`ui/icons/<id>.png`는 가방 아이콘 원본**(게임에 실제로 들어감 — `tools/make_icons.py`가 배경을 빼 `Resources/Icons`로, id는 게임 아이템 id) | — |
| `references` | 내가 그린 게 아닌 참고 자료. `game_screens` = 지금 게임 화면, `style` = 화풍 기준 그림 (제미나이에 같이 올리면 톤이 맞는다) | — |

분류 이름은 게임 3D 모델 폴더·에셋 보드 분류와 같다. 그래서 원화 ↔ 3D 모델 ↔ 보드가 1:1로 이어진다.

## 규칙
1. **대상 하나 = 폴더 하나**: `<분류>\<영문이름>\` (예: `creatures\velociraptor\`). 영문이름은 소문자·밑줄. 게임에 이미 있는 모델이면 에셋 보드의 이름(id 뒷부분)과 같게 한다.
2. **폴더 안 파일 이름**
   ```
   creatures\velociraptor\
     velociraptor_front.png   ← 확정 3면도 (정면)
     velociraptor_side.png    ← 옆
     velociraptor_back.png    ← 뒤
     velociraptor_top.png     ← 위 (공룡·동물만)
     velociraptor.txt         ← 제미나이 정리 메모 (이름·분류·크기·색·주의점)
     drafts\                  ← 시안: velociraptor_draft1.png, _draft2 …
     3d\                      ← 그림→3D 변환 결과(다듬기 전 원본). 게임에 넣는 최종 모델은 Horango 쪽
   ```
3. **확정 표시 = `_front/_side/_back` 파일이 있으면 확정.** 시안은 전부 `drafts\`에. 버린 시안은 지워도 된다.
4. **색·옷만 바꾼 버전**(스킨·지역별 색 등)은 원래 대상 폴더 안에 `<영문이름>_<설명>_front.png` (예: `velociraptor_desert_front.png`). 따로 폴더를 만들지 않는다.
5. **원화가 확정되면 에셋 보드에 적는다**: 해당 줄의 '원화' 칸에 폴더 경로를 넣고 '원화' 체크. Claude에게 말해도 된다.
6. 이 폴더는 Horango 저장소(git)에 들어간다(2026-12-03~). 확정 그림·메모(`.txt`)·`manifest.json`·참고 자료만 올라가고, 자주 바뀌는 `_inbox\`·`drafts\`·`3d\`는 git에서 뺀다(`.gitignore`). 게임 빌드에는 들어가지 않는다.
