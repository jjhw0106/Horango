# 장비 17종 원화 프롬프트 (나노바나나 / 제미나이 웹)

3D(모델링PC TRELLIS)에 그대로 넣을 설계 그림을 뽑기 위한 프롬프트다. 돌도끼(`stone_axe`)·가죽 두건(`hide_helmet`)은 3D가 이미 있어서 빠졌다.

## 쓰는 법
1. 제미나이 새 대화에 **① 시작 프롬프트**를 붙여 넣는다.
   - 마음에 드는 그림이 하나 나오면, 다음 장부터 그 그림을 같이 올리고 "같은 화풍으로"라고 덧붙이면 톤이 맞는다.
2. **② 장비별 프롬프트**를 한 줄씩 넣는다.
   - 무기는 한 장(옆모습)이면 된다.
   - 방어구는 앞·옆·뒤 세 장을 그린다. 처음엔 앞만 그리고, 마음에 들면 "확정, 옆과 뒤" 줄을 넣는다.
3. 저장: 받은 그림은 `conceptArt\_inbox\`에 던져 두고 Claude에게 "inbox 정리해 줘"라고 한다.
   - 직접 정리하려면 `conceptArt\equipment\<id>\<id>_front.png`(방어구는 `_side`·`_back`도 같이)에 넣는다.
4. 오른쪽 아래 ✦ 표시는 지우지 않아도 된다. Claude가 정리하면서 처리한다.

## ① 시작 프롬프트 (대화 처음에 한 번)

```
You are the concept artist for my 3D action-survival game. Every image you make is a design sheet that will be fed directly into an image-to-3D AI, so shape readability matters more than mood.

STYLE
- Stylized 3D game asset render, like a hand-painted low-to-mid poly model: chunky, rounded, slightly exaggerated proportions, clean large shapes, Norse-mythic heroic fantasy flavor (carved wood, leather wraps, bone, rough stone, iron rivets). NOT a flat 2D cartoon, NOT photoreal, NOT pixel art, NOT anime.
- Big readable forms, few small details. No tiny engravings, no fur strands, no text, letters, runes that look like text, logos or signatures. No blood.
- Mostly flat color per material with soft gradients. Palette: wood #8A5A36, leather #9C6B43, bone #EDE3CC, stone #7D7F80, scale teal #3FA7A0, amber #E8A33D, obsidian #3B2F4A, lava #FF7A1A.
- Tier feel: tier 1 (stone/wood/leather) humble and rough; tier 2 (bone/fang/scale/obsidian) sharper with a little ornament; tier 3 (lava) the most impressive, with a softly glowing core.

3D-READY RULES (most important)
1. One object per image, centered, fully visible with generous margin. Nothing else in the frame.
2. Plain flat light grey background #D9D9D9. No floor, no cast shadow, no scenery.
3. Orthographic view (no perspective), camera straight at the object.
4. Even, flat studio lighting. No strong shadows, no specular highlights, no rim light, no reflections (they would get baked into the 3D color).
5. WEAPONS: shown standing vertically, handle at the bottom, head/blade/tip at the top, straight side profile. Axe, pickaxe and hammer heads point to the RIGHT. The grip area is wrapped in leather.
6. ARMOR: shown floating by itself on no body and no mannequin, as if worn by an invisible chunky stylized human (head-to-body ratio about 1:4). Helmets must leave the eyes and mouth open and must not cover the neck. Body armor = chest plate (front+back), two shoulder pads and a thin belt only; it must NOT cover the neck, armpits, elbows or thighs.
7. Any glowing part (amber gem, lava core) must be a clearly separate piece with a clean edge.

After each image, add a short note: Korean name / file id / size in meters / 3-5 main HEX colors / one line of 3D caution.
Reply "OK" if you understand. I will send the items one by one.
```

## ② 장비별 프롬프트 (한 번에 한 줄)

### 무기 12종 — 한 장씩
| id | 이름 | 붙여 넣을 줄 |
|---|---|---|
| stone_pickaxe | 돌곡괭이 | `Item: stone_pickaxe (돌곡괭이). Tier 1. 0.65 m. Wooden haft, a pointed grey stone pick head lashed on with leather cord, pick points right.` |
| stone_spear | 돌창 | `Item: stone_spear (돌창). Tier 1. 1.5 m. Long straight wooden shaft, chipped leaf-shaped grey stone tip bound with cord, leather grip one third from the bottom.` |
| bone_club | 뼈 몽둥이 | `Item: bone_club (뼈 몽둥이). Tier 2. 0.7 m. A thick heavy beast thigh bone as a club, knobby rounded top, leather-wrapped handle.` |
| wood_bow | 나무 활 | `Item: wood_bow (나무 활). Tier 1. 1.2 m. Simple curved wooden longbow standing vertical, leather grip in the middle. Draw the bowstring only as a very thin straight line.` |
| arrow | 화살 | `Item: arrow (화살). Tier 1. 0.7 m. One wooden arrow standing vertical, small stone arrowhead on top, three simple feather fins at the bottom.` |
| bone_spear | 뼈창 | `Item: bone_spear (뼈창). Tier 2. 1.5 m. Wooden shaft with a large curved beast fang as the spear tip, bone ring collars, leather grip one third from the bottom.` |
| fang_dagger | 이빨 단검 | `Item: fang_dagger (이빨 단검). Tier 2. 0.35 m. Short dagger: a single large curved ivory fang as the blade, small bone crossguard, leather-wrapped grip.` |
| bone_bow | 뼈 활 | `Item: bone_bow (뼈 활). Tier 2. 1.2 m. Recurve bow made of two curved bone limbs joined at a leather grip, small fang tips at both ends. Bowstring only as a very thin straight line.` |
| amber_staff | 호박 지팡이 | `Item: amber_staff (호박 지팡이). Tier 2. 1.5 m. Gnarled wooden staff, the top splits into three twisted wooden claws holding a big round orange amber gem. The gem is a clearly separate piece.` |
| obsidian_axe | 흑요석 도끼 | `Item: obsidian_axe (흑요석 도끼). Tier 2. 0.75 m. Dark wooden haft with a sharp matte deep purple-black obsidian blade pointing right, bound with leather and small bone studs.` |
| obsidian_spear | 흑요석 창 | `Item: obsidian_spear (흑요석 창). Tier 2. 1.6 m. Dark wooden shaft, long narrow faceted deep purple-black obsidian tip, leather wraps, grip one third from the bottom.` |
| lava_hammer | 용암 망치 | `Item: lava_hammer (용암 망치). Tier 3, the final weapon. 0.85 m. Heavy two-sided dark stone hammer head with iron bands, a glowing orange lava core set into the middle of the head as a separate piece, sturdy wooden haft with leather grip.` |

### 방어구 5종 — 앞 한 장 → 확정되면 옆·뒤
| id | 이름 | 붙여 넣을 줄 |
|---|---|---|
| bone_helmet | 뼈 투구 | `Item: bone_helmet (뼈 투구). Tier 2. Helmet made from a beast skull cap and bone plates over a leather cap, two short horns, face fully open. Front view.` |
| scale_helmet | 비늘 투구 | `Item: scale_helmet (비늘 투구). Tier 2, best helmet. Rounded helmet of overlapping teal scales with a bone rim and a small crest on top, face fully open. Front view.` |
| hide_armor | 가죽옷 | `Item: hide_armor (가죽옷). Tier 1. Stitched brown leather chest piece, two simple leather shoulder pads, thin leather belt. Front view.` |
| bone_armor | 뼈 갑옷 | `Item: bone_armor (뼈 갑옷). Tier 2. Leather chest piece reinforced with rib-like bone plates, shoulder pads made of bone plates, thin belt with a bone buckle. Front view.` |
| scale_armor | 비늘 갑옷 | `Item: scale_armor (비늘 갑옷). Tier 2, best armor. Chest plate of overlapping teal scales with bone edging, scale shoulder pads, thin leather belt. Front view.` |

방어구 그림이 마음에 들면 다음 줄을 넣는다.
```
Confirmed. Now draw the exact same item from the SIDE view, then a separate image from the BACK view. Keep the design identical, same size and height, same background and lighting.
```

## 고칠 때 쓰는 줄
- 너무 납작한 만화풍일 때: `Make it look like a rendered 3D game model with soft volume, not a flat 2D illustration.`
- 그림자·반짝임이 강할 때: `Flatter, even lighting. Remove shadows and shiny highlights.`
- 디테일이 너무 많을 때: `Simplify: bigger shapes, fewer small details.`
