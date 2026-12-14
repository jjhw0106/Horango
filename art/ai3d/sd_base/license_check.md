# 5단계 1단계 — SD 베이스 바디 라이선스·대안 원문 확인 (보충 포함)

> 최초 확인: 2026-12-14 17:58 / 보충 조사: 2026-12-14 18:15 (agy)  
> 기준: 공식 페이지를 직접 열어(HTTP 200) 확인한 원문만 따옴표로 인용하고 URL을 기재했습니다. 봇 차단(Cloudflare 챌린지 HTTP 403) 등으로 직접 열람하지 못한 항목은 **"확인 못 함"**으로 표기했습니다.  
> **중요 판단 기준(보충 반영)**: Horango는 **GitHub 공개 저장소**이며, VRoid Studio는 약관 제7조·제13조 제3항(메시·텍스처 변형/조합 앱 금지) 리스크로 **2단계 보류**됨에 따라 **원본 파일을 공개 저장소에 넣을 수 있는 라이선스(CC0 우선, CC-BY 포함)** 기준으로 대안을 재정리·추가했습니다.

---

## 요약 표

| 항목 | 결론 | 공개 GitHub 저장소 포함 | 핵심 근거 / 주의사항 |
| :--- | :---: | :---: | :--- |
| **1. VRoid Studio (보류)** | **보류 (리스크)** | **X** (`_src/` 제외) | 제7조·제13조 제3항: 메시·텍스처 변형·조합으로 3D 모델 제작/출력 기능 앱 제작 금지 → 장비/파츠 교체 구조 충돌 우려. 가이드라인·샘플 모델 페이지는 Cloudflare 403(확인 못 함). |
| **2. VRM Add-on for Blender** | **O** | **O** (도구) | **MIT OR GPL-3.0-or-later** 듀얼 라이선스. 공식 배포처(Blender Extensions / GitHub), **Blender 2.93 ~ 5.3** 지원. |
| **3-1. [기존] Blendkit `Chibi Base`** | **O (CC0)** | **O** (모델 본체) / **X** (웹 썸네일) | 페이지 라이선스 칸 **`Creative commons zero`** 확인(`blenderkit.com`→`blendkit.com` 리다이렉트). 모델 본체는 CC0로 공개 저장소 가능(단, 다운로드 회원가입 여부 확인 못 함, 웹 프리뷰 이미지는 Art. 7 금지). |
| **3-2. [기존] Unity Asset Store `Cookii Studio`** | **공개 저장소 X** | **X** | `Standard Unity Asset Store EULA` (`Extension Asset`). 단독 재배포·저장소 업로드 금지. (2026-04-24 등록) |
| **3-3. [기존] Itch.io `DanielBeltrans2`** | **공개 저장소 X** | **X** | 유료판(\$8.99)·무료 데모 모두 `"Upload the assets to ... repositories ... as standalone files"` 등 재배포 금지 명시. |
| **3-4. [기존] Unity Asset Store `Rosyaev`** | **공개 저장소 X** | **X** | \$77.99 `Standard Unity Asset Store EULA`. 단독 재배포 금지 + 폴리곤(11k~21k) 예산 초과. |
| **4-A. [신규 ★1순위] OGA `Tiby 3D rigged model`** | **O (CC0)** | **O** | **CC0 (Public Domain)**, 회원가입 없이 직접 다운로드. **약 2.8~3등신 남·여 + 분리 헤어**, **2,410 tris**(`1,794+616`), 리깅(IK) O, 2D 텍스처용 민얼굴. |
| **4-B. [신규] OGA `Little Knight`** | **O (CC0)** | **O** | **CC0 (Public Domain)**, 회원가입 없이 직접 다운로드. **약 3등신**, **1,952 tris**, 리깅 O, UV 완료 민얼굴, **몸·투구·방패 분리**. |
| **4-C. [신규] OGA `Chibi 3DM Collection`** | **O (CC-BY 3.0)** | **O** *(출처 표기)* | 다중 라이선스 중 **`CC-BY 3.0`** 선택 가능(표기: `KIIRA`). **약 2.5~3등신**, 리깅 O, **파츠 분리**, 삼각형 수 페이지 미기재(확인 못 함). *(모바일 App Store DRM 충돌 가능성 주의)* |
| **4-D. [신규] Sketchfab `Chibi v1`** | **O (CC-BY 4.0)** | **O** *(출처 표기)* | **`CC-BY 4.0`** (`NoAI` 없음). **약 2.5~2.8등신 애니 SD**, **1,434 tris**, 리깅+애니 1종 O, **2D 애니 텍스처 얼굴**. *(Sketchfab 다운로드 계정 필요 · 모바일 DRM 주의)* |
| **4-E. [신규] Sketchfab `AniméTors Male/Female`** | **O (CC-BY 4.0)** | **O** *(출처 표기)* | **`CC-BY 4.0`** (`NoAI` 없음). **약 3~3.2등신 남·여 페어**, 각 **18,690 tris**(감면 필요), 리깅 O, 메시 조형 얼굴. *(다운로드 계정 필요 · 모바일 DRM 주의)* |

---

## 1. VRoid Studio 이용약관·가이드라인 (보류 사유 포함)

### 직접 열람에 성공한 공식 페이지
- **일본어 정본(우선 효력)**: https://policies.pixiv.net/ (`VRoid Studio個別規約`, 최종 개정 `2026年6月24日`)
- **영문 공식 번역본**: https://policies.pixiv.net/en.html (`“VRoid Studio” Terms of Use`, 최종 개정 `June 24th, 2026`)
  - 우선 효력 조항: `"The original version is written in the Japanese language. In the case of any discrepancy between the original Japanese version and this English translation, the original Japanese version shall prevail."`
- **Steam 공식 스토어 페이지**: https://store.steampowered.com/app/1486350/VRoid_Studio_v1290/

### 직접 열람하지 못한 공식 페이지 (Cloudflare 봇 차단)
아래 공식 페이지들은 HTTP 요청 시 `HTTP 403` (`server: cloudflare`, `cf-mitigated: challenge`)가 반환되어 원문을 직접 열람하지 못했습니다(봇 차단 우회는 시도하지 않음):
- https://vroid.com/en/studio/guidelines
- https://vroid.pixiv.help/hc/en-us/articles/4405813333657-Can-I-use-the-models-created-with-VRoid-Studio-Stable-Ver-for-commercial-purposes
- https://vroid.pixiv.help/hc/en-us/articles/31627266179865-How-to-use-sample-models

### 세부 항목별 확인 결과
1. **판매 게임 배포**: **보류(리스크) — 약관 제7조·제13조 제3항**
   - 제12조 제1항: `"Users will be licensed to use Output Items for any purpose, as long as they do not breach the license conditions specified for any Provided Content used in 3D models created using Software."`
   - **보류 사유 원문 인용 (제13조 제3항 영문 / 제7조 일본어 정본)**:  
     `"Notwithstanding the provisions of the preceding two paragraphs, Users are not licensed to use Provided Content, or 3D models or Output Items containing Provided Content, to create applications having functions that allow avatars, items, or other 3D models to be created by deforming meshes or combining meshes or textures. When a User wishes to create an application containing such a function, they must receive a separate license from the Company; provided, however, that this does not apply when the User is creating the application for personal use."`  
     `"提供コンテンツ、提供コンテンツを含む3Dモデル又は出力物を利用して、メッシュの変形およびメッシュまたはテクスチャを組み合わせることによるアバター、アイテムその他の3Dモデルの制作機能や、出力機能を有するアプリケーションを制作すること。"`
   - Horango는 몸에 투구·갑옷·무기 파츠를 바꿔 끼우는 구조이므로 이 조항에 걸릴 소지가 있어 2단계 시험 보류.
2. **개조(비율·뼈대·면 줄이기·GLB 변환)**: **O (약관 제13조 제1항)**
   - `"The Company will grant Users a non-exclusive, perpetual, worldwide, non-transferable, non-sublicensable license to use, duplicate, archive, modify, and display Provided Content, subject to restrictions common to all licenses, for (1) any purpose and (2) any use, except where different license conditions are specified and displayed for individual items of Provided Content."`
   - 일본어 정본: `"提供コンテンツを、使用、複製、アーカイブ、改変および表示する、非独占、永久的、全世界的、譲渡不能、サブライセンス不可のライセンスを付与します。"`
3. **기본 제공 머리카락·옷·얼굴 텍스처**: **O (개별 제한 표시 없는 항목 한정, 제2조·제11조·제13조)**
   - 제2조: `"Provided Content" means content provided by the Company on VRoid Studio, including provided meshes such as model bodies (shapes of 3D models), and provided textures (images used for outer appearance of 3D models).`
   - 제13조 제2항: `"Where the Company has specified and displayed license conditions for individual items of Provided Content, Users will use such Provided Content in accordance therewith."`
4. **크레딧 의무**: **약관 전문상 없음 / 가이드라인 확인 못 함**
   - `policies.pixiv.net` 제1~15조에 크레딧 의무 조항 없음. Steam 공식 페이지: `"You can set your own terms of use for the data of every model, texture, item, etc you create on VRoid Studio, specifying if you give permission for commercial use, credits, etc."` (`vroid.com/en/studio/guidelines`는 403 미열람).
5. **내장 샘플 모델 내부 시험**: **확인 못 함**
   - 샘플 모델 안내 페이지(`31627266179865-How-to-use-sample-models`) 및 `guidelines`가 Cloudflare 403으로 직접 열람 불가.

---

## 2. VRM Add-on for Blender

- **결론**: **O**
- **라이선스**: **`MIT OR GPL-3.0-or-later`** (듀얼 라이선스 — MIT 선택 가능)
  - https://raw.githubusercontent.com/saturday06/VRM-Addon-for-Blender/main/LICENSE_MAIN.txt : `"MIT OR GPL-3.0-or-later"`
  - https://raw.githubusercontent.com/saturday06/VRM-Addon-for-Blender/main/LICENSE_(OPTION1)_MIT.txt : `"MIT License"` / `"Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction..."`
  - https://raw.githubusercontent.com/saturday06/VRM-Addon-for-Blender/main/src/io_scene_vrm/blender_manifest.toml : `license = ["SPDX:MIT", "SPDX:GPL-3.0-or-later"]`
  - https://extensions.blender.org/add-ons/vrm/ : `"Licenses"` → `"GNU General Public License v3.0 or later"`, `"MIT License"`
- **공식 배포처**:
  - Blender Extensions (4.2+): https://extensions.blender.org/add-ons/vrm/ (`v4.10.5`, 2026-11-11, 1.6 MB)
  - GitHub: https://github.com/saturday06/VRM-Addon-for-Blender / https://github.com/saturday06/VRM-Addon-for-Blender/releases/tag/v4.10.5
  - 공식 문서: https://vrm-addon-for-blender.info/en-us/
- **지원 Blender 버전**: **Blender 2.93 ~ 5.3** (`vrm-addon-for-blender.info/en-us/`: `"It supports Blender versions 2.93 to 5.3."`; `blender_manifest.toml`: `blender_version_min = "4.2.0"`, `blender_version_max = "5.4.0"` → `4.5.17 LTS`·`5.3.1` 모두 공식 지원).

---

## 3. 기존 대안 4종 — 페이지 URL · 원문 라이선스 재확인 (공개 저장소 기준)

### 3-1. Blendkit (구 BlenderKit) — `Chibi Base` (`diaverx miky`)
- **정확한 페이지 URL**: https://www.blendkit.com/asset-gallery-detail/651f1b79-855d-4c59-a054-a8079fbe8af1/  
  *(구 도메인 https://www.blenderkit.com/asset-gallery-detail/651f1b79-855d-4c59-a054-a8079fbe8af1/ 접속 시 위 `blendkit.com`으로 리다이렉트되며 HTTP 200 확인 — 리브랜딩으로 도메인 변경)*
- **에셋 페이지 라이선스 칸 원문 인용**:
  - `"Free"`, `"model"`, `"Chibi Base"`, `"diaverx miky"`, `"Polygon count 8,188"`, `"license Creative commons zero"` (**Royalty Free가 아니라 CC0 확인**)
  - 설명: `"A stylized chibi body base mesh featuring full rigging, clean topology, and hand-painted textures. Designed with super-deformed proportions and a large head-to-body ratio, perfect for anime-style or cartoon projects. Fully UV-unwrapped and ready for animation, sculpting, or customization."`
- **Blendkit 공식 약관·FAQ 원문 인용**:
  - 이용약관(https://www.blendkit.com/terms-and-conditions-2026/, 2026-06-12 시행) Article 5:  
    `"Your rights and obligations related to the product depend on the licence type chosen by the creator for the particular product. The licence type can be either “ Royalty-free licence ” or “ CC0 licence ”."`  
    `"If the licence type for the specific product chosen by the creator is CC0 licence, it shall entitle you to use the product in any possible way which does not violate the applicable law, the Terms or good morals."`
  - Licensing FAQ(https://www.blendkit.com/docs/licenses/licensing-faq/):  
    `"These questions are related to Royalty Free license, since the CC0 license technically allows you to do anything with the assets."`
  - 라이선스 안내(https://www.blendkit.com/docs/licenses/):  
    `"CC0 enables creators and owners of copyright- or database-protected content to waive those interests in their works and thereby place them as completely as possible in the public domain, so that others may freely build upon, enhance and reuse the works for any purposes without restriction under copyright or database law."`
- **공개 GitHub 저장소 포함 가능 여부**: **O (3D 모델 본체 — CC0 허용)** *(단, 실제 파일 다운로드에 무료 계정 가입 필요 여부는 미실행으로 확인 못 함. `Polygon count 8,188`의 쿼드/트라이 단위도 미명시로 확인 못 함)*
- **스펙 요약**: 약 2.5등신 / 8,188 polys / 뼈대 있음(`full rigging`) / 텍스처 얼굴 / 파츠 미분리(나체 소체).
- **썸네일 저장 여부**: **X (URL만 기재)** — 이용약관 Article 7: `"The contents of the operator's interface, including the website and the Terms, are protected by operator’s copyright and may be protected by other rights of other persons. You may not modify, copy, reproduce, distribute or use the content for any purpose without our prior written consent. In particular, it is forbidden to make available, for a consideration or free of charge, photographs and texts placed in the interface."`
  - 썸네일 URL: https://public.blenderkit.com/thumbnails/assets/1dba44aba37c4a2197f2c19d11e403eb/files/thumbnail_2d5be038-022f-4108-9082-2ffbf12f9f39.png.512x512_q85.png

### 3-2. Unity Asset Store — `3D Low-Poly Modular Chibi Everyday Citizens` (`Cookii Studio`)
- **정확한 페이지 URL**: https://assetstore.unity.com/packages/3d/characters/humanoids/3d-low-poly-modular-chibi-everyday-citizens-372234 *(HTTP 200, `Latest release date: Apr 24, 2026`)*
- **에셋 페이지 라이선스 원문 인용**:
  - `"FREE"`, `"License agreement Standard Unity Asset Store EULA"`, `"License type Extension Asset"`, `"File size 731.5 KB"`, `"Original Unity version 6000.3.12"`
  - 기술 상세: `"Polygon count: ~4k triangles"`, `"Number of textures: 6"`, `"Texture dimensions: 512x512"`, `"Rigging: Yes"`, `"No Animation included"`, `"1 Base body type and rigs / 2 hairstyles / 2 full body outfits / 2 tops (T-shirt, Hoodie) / 2 bottoms (shorts, skirt) / 1 shoes/footwear / 2 headwear (hat, headphone)"`
- **Unity Standard EULA 원문 인용** (https://unity.com/legal/as-terms, Appendix 1):
  - Section 2.2.1: `"Licensor hereby grants to the END-USER a non-exclusive, non-transferable, worldwide, and perpetual license to the Asset solely: (a) to incorporate the Asset, together with substantial, original content not obtained through the Unity Asset Store, into an electronic application or digital media ... as an embedded component ... (b) to reproduce, publicly display, publicly perform, transmit, and distribute the Asset as incorporated and embedded in that Licensed Product ... (e) except as set forth in 2.2.1.1 below, modify the Assets in connection with (a), (b), (c), and (d)."`
  - Section 2.2.1.1(d): `"END-USER may not, and has no right to, ... (d) use, reproduce, duplicate, publicly display, publicly perform, copy, modify, adapt, translate, prepare derivative works of, distribute, transfer, license, sublicense, rent, lease, lend, sell, trade, resell, or otherwise commercialize or monetize any Asset except as expressly permitted in this EULA"`
  - Section 2.2.1.1(g): `"use the Unity Asset Store or Assets for purposes such as training an artificial intelligence or machine learning model ... or as inputs for artificial intelligence or machine learning model programs"`
- **공개 GitHub 저장소 포함 가능 여부**: **X (불가 — 빌드된 게임 내 내장 배포만 허용, 원본 파일 공개 저장소 업로드 불가)**
- **썸네일 저장 여부**: **X (URL만 기재)** — https://assetstorev1-prd-cdn.unity3d.com/key-image/4f914ae1-2396-43be-aa47-93826a2a4c9e.jpg

### 3-3. Itch.io — `Chibi Base Meshes` (`DanielBeltrans2`)
- **정확한 페이지 URL**: https://danielbeltrans2.itch.io/chibi-base-meshes *(HTTP 200)*
- **유료판(\$8.99 USD) 라이선스 원문 인용 (페이지 직접 인용)**:
  - 허용: `"Buy Now $8.99 USD or more"` / `"✅ Permitted Uses / By purchasing or downloading this asset pack, you are granted a non-exclusive, non-transferable license to use the included assets for: Personal projects / Commercial projects (games, animations, illustrations, videos, etc.) / Modifying, adapting, and customizing the meshes for your own projects / Using the assets as part of a larger work or final product / You may use the assets in both free and paid projects , including commercial releases."`
  - 금지: `"❌ Prohibited Uses / You may NOT : Resell, redistribute, or share the assets as-is or modified , either for free or for sale / Include the assets in asset packs, templates, base mesh collections, or similar products / Claim the original meshes as your own work / Upload the assets to marketplaces, repositories, or model-sharing websites as standalone files / This includes redistribution in formats such as .blend , .fbx , .obj , .glb , or any other 3D format."`
- **무료 데모(`Chibi Base Meshes (Free version).zip`) 라이선스 원문 인용 (페이지 직접 인용)**:
  - `"A free version is also available, which includes bases with simplified facial topology, ideal for texturing and static renders."`
  - `"📦 Free Version Notice / The free version of this asset pack is provided for evaluation and limited use. Redistribution of the free assets is not allowed , except when included in a final project (game, render, animation, etc.)."`
- **스펙 요약**: 2·3·4등신 남·여 12종(3등신 남 `1,344 / 1,904 Tris`, 여 `1,440 / 2,008 Tris`) / 뼈대 없음(페이지 기재 없음 — 확인 못 함) / Simple(텍스처용) + Face Rig Ready(메시 조형) / 파츠 미분리.
- **공개 GitHub 저장소 포함 가능 여부**: **X (유료판·무료 데모 모두 저장소 단독 업로드 및 재배포 명시적 금지)**
- **썸네일 저장 여부**: **X (URL만 기재)** — https://img.itch.zone/aW1hZ2UvNDE3OTkxNS8yNDkxMjQ1My5wbmc=/794x1000/BBrTn4.png

### 3-4. Unity Asset Store — `Modular Chibi Characters Pack 1` (`Rosyaev`)
- **정확한 페이지 URL**: https://assetstore.unity.com/packages/3d/characters/humanoids/modular-chibi-characters-pack-1-382398 *(HTTP 200)*
- **에셋 페이지 라이선스 원문 인용**:
  - `"$77.99"`, `"License type: Single Entity"`, `"License agreement Standard Unity Asset Store EULA"`, `"License type Extension Asset"`
  - 기술 상세: 남 `Head 3,472~6,995 + Clothes 4,784~11,106 + Hands 3,542`, 여 `Head 3,571~6,968 + Clothes 4,146~6,482 + Hands 3,542` (조합 시 11k~21k polys, 예산 초과), `"Rigging: Yes"`, `"Animation count: 50"`, `"Number of textures: 40"`, `"Texture dimensions: 2048x2048"`.
- **공개 GitHub 저장소 포함 가능 여부**: **X (불가 — 3-2와 동일한 Unity Standard EULA Section 2.2.1.1(d) 적용)**
- **썸네일 저장 여부**: **X (URL만 기재)** — https://assetstorev1-prd-cdn.unity3d.com/key-image/42d41309-20cc-469f-9943-faae8a7202dc.jpg

---

## 4. 신규 후보 — 공개 GitHub 저장소 포함 가능한 CC0 · CC-BY SD(2.5~3.5등신) 리깅 베이스

### 공통 라이선스 공식 원문 (직접 열람)
- **CC0 1.0 Universal** (https://creativecommons.org/publicdomain/zero/1.0/):  
  `"The person who associated a work with this deed has dedicated the work to the public domain by waiving all of his or her rights to the work worldwide under copyright law, including all related and neighboring rights, to the extent allowed by law. You can copy, modify, distribute and perform the work, even for commercial purposes, all without asking permission."`
- **CC BY 4.0 International** (https://creativecommons.org/licenses/by/4.0/):  
  `"Share — copy and redistribute the material in any medium or format for any purpose, even commercially. Adapt — remix, transform, and build upon the material for any purpose, even commercially."`  
  `"Attribution — You must give appropriate credit , provide a link to the license, and indicate if changes were made."`  
  `"No additional restrictions — You may not apply legal terms or technological measures that legally restrict others from doing anything the license permits."`
- **CC-BY 모바일 스토어(DRM) 주의사항** (OpenGameArt FAQ https://opengameart.org/content/faq 직접 인용):  
  `"Apple's App Store in particular has been found to have usage terms that conflict with the terms of the GNU GPL, the GNU LGPL, CC-BY-SA, and CC-BY."` → **PC+모바일 동시 출시 목표에서는 CC0가 가장 안전함.**

### 신규 후보 비교표

| 항목 | 4-A. Tiby 3D rigged model *(★1순위)* | 4-B. Little Knight (rigged, uv mapped) | 4-C. Chibi 3DM Collection [Redone] | 4-D. Chibi v1 | 4-E. (Rigged) Male/Female Chibi Anime Base |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **출처 / 제작자** | OpenGameArt / `PINKCANNON` | OpenGameArt / `Gtoknu` | OpenGameArt / `Chloe Wolfe` | Sketchfab / `Karis Chumworatayee` (`@Karis_Chu`) | Sketchfab / `AniméTors Studio 2026` |
| **라이선스** | **CC0** (Public Domain) | **CC0** (Public Domain) | **CC-BY 3.0** *(다중 라이선스 중 선택)* | **CC-BY 4.0** (`NoAI` 없음) | **CC-BY 4.0** (`NoAI` 없음) |
| **공개 GitHub 저장소 포함** | **O (크레딧 불필요)** | **O (크레딧 불필요)** | **O (출처 표기 · 모바일 DRM 주의)** | **O (출처·변경 표기 · 모바일 DRM 주의)** | **O (출처·변경 표기 · 모바일 DRM 주의)** |
| **등신 비율 (썸네일 실확인)** | **약 2.8~3등신 SD** | **약 3등신 SD** | **약 2.5~3등신 SD** | **약 2.5~2.8등신 애니 SD** | **약 3~3.2등신 슬림 SD 남·여** |
| **삼각형 수** | 몸 **`1,794`** + 헤어 **`616`** = **`2,410 Tris`** | **`1,952 Tris`** *(미러 적용, 뷰포트 `2,074`)* | **확인 못 함** *(페이지 미기재, `.blend` 924.8 KB)* | **`1,434 Tris`** (`1.4k`, API `faceCount: 1434`) | 각 **`18,690 Tris`** (`18.7k` → 감면 필요) |
| **뼈대 유무** | **있음** (Foot·Wrist IK 포함, `.blend`·`FBX`) | **있음** (`.blend`) | **있음** (제작자 커스텀 리그, `.blend`) | **있음** (`rigged=true`, 애니 1종) | **있음** (`rigged and ready for animation`) |
| **얼굴 방식** | **민얼굴 + 2D 텍스처용 UV** | **민얼굴 + UV 완료** *(텍스처 미포함)* | **민얼굴 + 2D 텍스처용** | **2D 핸드페인팅 애니 텍스처** | **눈구멍·입구멍 메시 조형** *(셰이프키용)* |
| **파츠 분리 여부** | **부분 분리**: 남·여 체형 + **삭제/교체 가능한 분리 헤어 메시(긴/짧은)** | **분리됨**: **몸체 + 투구 + 방패** | **분리됨**: 분리형 파츠 구조 (`"all seperated"`) | **확인 못 함** *(설명 없음)* | **미분리** (나체 소체 단품) |
| **다운로드 계정 필요** | **불필요** (직접 다운로드) | **불필요** (직접 다운로드) | **불필요** (직접 다운로드) | **필요** (Sketchfab 로그인) | **필요** (Sketchfab 로그인) |

---

### 신규 후보별 상세 URL · 원문 인용 · 썸네일 판정

#### 4-A. `Tiby 3D rigged model` (`PINKCANNON` — OpenGameArt.org, **CC0**)
- **URL**: https://opengameart.org/content/tiby-3d-rigged-model
- **라이선스 원문 인용**:
  - `"License(s): CC0"`
  - `"Copyright/Attribution Notice: Public domain, use as you wish, credits appreciated but really not mendatory"`
- **스펙 원문 인용**:
  - `"This cute little toon/manga avatar comes with / An easy to animate/pose rig / The possibility to remove mesh hair just by deleting it in blender / Foot & wrist IK added to the rig / New - Female version, long and short hair versions"`
  - `"File types: FBX / .blend"` (`Tiby_Character_MnF.zip 3.1 Mb`)
  - `"Avatar specs: Verts ' 894 / Edges ' 1800 / Faces ' 908 / Tris ' 1794"` / `"Hair specs: Verts ' 310 / Edges ' 621 / Faces ' 313 / Tris ' 616"`
  - `"UV map cut smartly (Just color parts (Shirt seperated from skin...))"`
- **썸네일 저장 여부**: **X (URL만 기재)** — OGA FAQ(https://opengameart.org/content/faq): `"A submission's preview images or preview audio clips may not fall under the same license as the submission's assets available for download. Previews are for demonstration purposes and may contain works or logos not intended as freely licensed content. Unless otherwise noted, assume the previews are 'All rights reserved'."`
  - 썸네일 URL: https://opengameart.org/sites/default/files/Display_Tiby.png / https://opengameart.org/sites/default/files/Rigs.png

#### 4-B. `Little Knight (rigged, uv mapped)` (`Gtoknu` — OpenGameArt.org, **CC0**)
- **URL**: https://opengameart.org/content/little-knight-rigged-uv-mapped
- **라이선스 원문 인용**:
  - `"License(s): CC0"`
  - `"Copyright/Attribution Notice: CC0, public domain, no need to attribute or re-share."`
- **스펙 원문 인용**:
  - `"This is a knight with chibi/normal proportions. It is rigged and have a uv map, though, unfortunately there's no textures. The model is in the .blend format / Comes with: body, helmet and shield"` (`littleknight.blend 735.9 Kb`)
  - 제작자 댓글: `"The character alone is 976 tris without mirror, and subsurf. 1952 tris with mirror applied and without subsurf."`
- **썸네일 저장 여부**: **X (URL만 기재)** — OGA FAQ 프리뷰 규정 동일 적용.
  - 썸네일 URL: https://opengameart.org/sites/default/files/prev2.png

#### 4-C. `Chibi 3DM Collection (Textured, Rigged) [Redone]` (`Chloe Wolfe` — OpenGameArt.org, **CC-BY 3.0**)
- **URL**: https://opengameart.org/content/chibi-3dm-collection-textured-rigged-redone
- **라이선스 원문 인용**:
  - `"License(s): CC-BY 3.0 / CC-BY-SA 3.0 / GPL 3.0 / GPL 2.0 / OGA-BY 3.0"` *(OGA FAQ: `"Some artists have multiple licenses listed. ... You must follow only one of the licenses."` → `CC-BY 3.0` 선택 가능)*
  - `"Copyright/Attribution Notice: KIIRA"`
- **스펙 원문 인용**:
  - `"Now they're all seperated, and perfectly prepared for custom rigs, animation, and new assets."`
  - `"File(s): Character Base.blend 924.8 Kb"` (삼각형 수 페이지 미기재 — **확인 못 함**)
- **썸네일 저장 여부**: **X (URL만 기재)** — OGA FAQ 프리뷰 규정 동일 적용.
  - 썸네일 URL: https://opengameart.org/sites/default/files/Base%20Picture.PNG

#### 4-D. `Chibi v1` (`Karis Chumworatayee` / `@Karis_Chu` — Sketchfab, **CC-BY 4.0**)
- **URL**: https://sketchfab.com/3d-models/chibi-v1-6e31f06c9cb04cc4b24804b9b5b78de5
- **라이선스 원문 인용**:
  - 페이지: `"License: CC Attribution Creative Commons Attribution"` (API `license.url`: `http://creativecommons.org/licenses/by/4.0/`)
  - Sketchfab 이용약관(https://sketchfab.com/terms) Section 4.2.2: `"Users may make User Content available to other users for download for free via either the License Agreement or one of several Creative Commons licenses."`
- **스펙 원문 인용**:
  - 페이지: `"Triangles: 1.4k"`, `"Vertices: 770"`, `"No description provided."` (Sketchfab API `faceCount: 1434`, `vertexCount: 770`, `animationCount: 1`, `rigged=true` 검색 일치; 파츠 분리 여부는 **확인 못 함**).
- **썸네일 저장 여부**: **X (URL만 기재)** — Sketchfab Terms(https://sketchfab.com/terms) Section 3.3 & Section 5(`"Except where explicitly allowed by this Agreement, collect, aggregate, mine, scrape, or otherwise use any Sketchfab Content or User Content for the purposes of publishing, selling, distributing or otherwise making the content available to others to use, download or copy"`)상 다운로드 모델 외 사이트 프리뷰 썸네일의 CC-BY 적용 여부가 명시되지 않아 저장하지 않음.
  - 썸네일 URL: https://media.sketchfab.com/models/6e31f06c9cb04cc4b24804b9b5b78de5/thumbnails/82c7fa47b3eb47e6be3d403ec7d88b69/576e711f2f294df0987821769f837437.jpeg

#### 4-E. `(Rigged) male chibi anime base` & `(Rigged) female chibi anime base` (`AniméTors Studio 2026` — Sketchfab, **CC-BY 4.0**)
- **URL**:
  - 남: https://sketchfab.com/3d-models/rigged-male-chibi-anime-base-26713013422f4e8d85503a90b0ba9d27
  - 여: https://sketchfab.com/3d-models/rigged-female-chibi-anime-base-f10e07060942496ea07df04a62aa8f1c
- **라이선스 원문 인용**:
  - 페이지: `"License: CC Attribution Creative Commons Attribution"` (API `license.url`: `http://creativecommons.org/licenses/by/4.0/`)
- **스펙 원문 인용**:
  - 페이지: `"Triangles: 18.7k"`, `"Vertices: 9.4k"` (API `faceCount: 18690`, `vertexCount: 9384`), `"A totally customizable Chibi Anatomy, rigged and ready for animation: Add your textures or paint on it. Add shape keys to pesonalize expressions. Modify anatomy to your liking to get the result you want!"`
- **썸네일 저장 여부**: **X (URL만 기재)** — Sketchfab Terms 동일 적용.
  - 썸네일 URL(남): https://media.sketchfab.com/models/26713013422f4e8d85503a90b0ba9d27/thumbnails/9308e6ea7f97494bad8754438419d5c0/55a11db503b34ccf95bebe8f021bb5f4.jpeg
  - 썸네일 URL(여): https://media.sketchfab.com/models/f10e07060942496ea07df04a62aa8f1c/thumbnails/2edec25568974b2d93a3adbf342433cb/5eae77eea1bc4c3b97368c34e7a608d9.jpeg

> *(참고 — CC-BY 4.0 + `NoAI` 태그 후보)* `Kawaii Avatar` (`Miaru3d`, Sketchfab, https://sketchfab.com/3d-models/kawaii-avatar-15eeea1f11b2461fa67140195736daea): 약 2.5~2.8등신 애니 여캐, `4,500 Tris`, 리깅 O, 2D 애니 텍스처 얼굴, `CC-BY 4.0`. 단, `"NoAI: This model may not be used in datasets for, in the development of, or as inputs to generative AI programs."` 태그가 붙어 있어 생성형 AI 입력 불가(순수 Blender/Unity 작업만 가능), 썸네일 URL만 기재: https://media.sketchfab.com/models/15eeea1f11b2461fa67140195736daea/thumbnails/b31731eb701c446d910fb53a0808866c/d65d63bf7c604d78a0a10b3cc974a4d3.jpeg

---

## 5. 썸네일 미저장 종합 사유 및 레퍼런스 저작권 기록

- **후보 썸네일 (`art/ai3d/sd_base/candidates/`)**: 조사한 모든 플랫폼(Blendkit 이용약관 Art. 7, OpenGameArt FAQ `"assume the previews are 'All rights reserved'"`, Sketchfab Terms Art. 3.3·5, Unity EULA, Itch.io)의 원문을 확인한 결과, **웹페이지 프리뷰 이미지 자체의 저장소 재배포가 명시적으로 허락된 항목이 없어** `candidates/`에 이미지를 저장하지 않고 모두 URL만 기재했습니다. *(추후 2단계에서 CC0 `.blend` 원본을 내려받으면 Blender로 직접 렌더해 저장 가능)*
- **아스가르드 레퍼런스(지시서 1-1)**: 아스가르드 이미지·에셋은 Horango 저장소에 일절 포함하지 않았으며, 사전 스타일 조사 참고용 임시 이미지는 git 외부 경로(`/home/user/.gemini/antigravity-cli/brain/e0649b97-075a-44c3-a8b6-38615f16d14d/scratch/asgard_ref/`)에만 있습니다.

— 보충 조사 완료 (agy, 2026-12-14)
