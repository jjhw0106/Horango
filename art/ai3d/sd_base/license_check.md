# 5단계 1단계 — SD 베이스 바디 라이선스·대안 원문 확인

> 확인 일시: 2026-12-14 (agy)  
> 기준: 공식 페이지를 직접 열어(HTTP 200) 확인한 원문만 따옴표로 인용하고 URL을 기재했습니다. 봇 차단(Cloudflare 챌린지 HTTP 403) 등으로 직접 열람하지 못한 항목은 **"확인 못 함"**으로 표기했습니다.

---

## 요약 표

| 항목 | 결론 | 핵심 근거 / 주의사항 |
| :--- | :---: | :--- |
| **1-1. VRoid Studio — 판매 게임 배포** | **O (조건부)** | 약관 제12·13조상 모든 목적 이용 허용. 단, **3D 모델 제작/출력 기능 앱 제작 금지**(제7·13조). 가이드라인 페이지(`vroid.com`)는 Cloudflare 403으로 미열람. |
| **1-2. VRoid Studio — 개조(비율·뼈대·감면·GLB)** | **O** | 약관 제13조 제1항에 제공 콘텐츠의 `modify`(`改変`)·`any use` 명시 허용(개별 제한 표시 항목 제외). |
| **1-3. VRoid Studio — 기본 제공 헤어·옷·얼굴 텍스처** | **O (개별 표시 확인 필요)** | 약관 제2조 `"Provided Content"`에 소체 메시·외관 텍스처 포함, 제13조 동일 적용. 단, 앱 내 개별 항목에 별도 조건 표시가 있으면 그 조건 준수. |
| **1-4. VRoid Studio — 크레딧(표기) 의무** | **약관상 없음 / 가이드라인 확인 못 함** | `policies.pixiv.net` 개별규약 전문(제1~15조)에 크레딧 의무 조항 없음. 단, `vroid.com/en/studio/guidelines`는 Cloudflare 403으로 직접 확인 못 함. |
| **1-5. VRoid Studio — 내장 샘플 모델 내부 시험** | **확인 못 함** | 샘플 모델 개별 안내 페이지(`vroid.pixiv.help`, `vroid.com/en/studio/guidelines`)가 Cloudflare 403으로 차단되어 원문 미확인 → **2단계에서 임의 사용 비권장**(브라우저 직접 확인 또는 사용자 제작 `.vrm` 사용 권장). |
| **2. VRM Add-on for Blender** | **O** | **MIT OR GPL-3.0-or-later** 듀얼 라이선스. 공식 배포처(Blender Extensions / GitHub), **Blender 2.93 ~ 5.3** 지원(`4.5.17 LTS` 및 `5.3.1` 모두 지원). |
| **3. 대안 SD 베이스 바디 (4종 조사)** | **O (조건별 선택)** | 무료 CC0 1종(Blendkit), 무료 Unity EULA 모듈형 1종(Cookii Studio), 무료 데모/유료 $8.99 1종(Itch.io 2/3/4등신), 유료 $77.99 모듈형 1종(Unity Asset Store). |

---

## 1. VRoid Studio 이용약관·가이드라인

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

> ※ `VRoid Studio個別規約` 제1조 제3항은 `"本個別規約において定めのない事項については、本個別規約で適用を除外することを定めている場合をのぞいて「共通規約」の他、本個別サービス上で当社が規定するガイドライン等の諸規定（以下「諸規定」といいます。）が適用されます。"`(영문: `"the Master Terms of Use or other suggested guidelines or terms and conditions by individual services ... shall be applied"`)로 가이드라인 적용을 규정하고 있으므로, 실제 게임 배포 전 사용자가 브라우저에서 위 3개 페이지를 한 번 직접 확인해야 합니다.

### 세부 항목별 확인 결과

#### (1) VRoid Studio로 만든 모델을 판매하는 게임에 넣어 배포해도 되는지
- **결론**: **O (조건부 — 약관 원문상 허용; 가이드라인 페이지 원문은 미열람)**
- **URL**: https://policies.pixiv.net/en.html / https://policies.pixiv.net/
- **원문 인용**:
  - 제2조(정의): `"User" means individuals and corporations that have agreed to the Terms etc. and installed Software on Client PCs.` / `"Output Item" means items outputted of data related to avatars, items, and other 3D models created using the Software with agreement to these Individual Terms of Use.`
  - 제12조 제1항(출력물 이용 범위): `"Users will be licensed to use Output Items for any purpose, as long as they do not breach the license conditions specified for any Provided Content used in 3D models created using Software."`  
    (일본어 정본: `"本ソフトウェアを用いて作成した3Dモデルにおいて利用されている提供コンテンツごとに定められたライセンス条件に反しない限り、ユーザーはあらゆる目的で出力物を利用することができます。"`)
  - 제13조 제1항(제공 콘텐츠 라이선스): `"The Company will grant Users a non-exclusive, perpetual, worldwide, non-transferable, non-sublicensable license to use, duplicate, archive, modify, and display Provided Content, subject to restrictions common to all licenses, for (1) any purpose and (2) any use, except where different license conditions are specified and displayed for individual items of Provided Content."`
- **필수 주의 조항 (제7조 금지행위 · 제13조 제3항)**:
  - 영문(제13조 제3항): `"Notwithstanding the provisions of the preceding two paragraphs, Users are not licensed to use Provided Content, or 3D models or Output Items containing Provided Content, to create applications having functions that allow avatars, items, or other 3D models to be created by deforming meshes or combining meshes or textures. When a User wishes to create an application containing such a function, they must receive a separate license from the Company; provided, however, that this does not apply when the User is creating the application for personal use."`
  - 일본어 정본(제7조): `"提供コンテンツ、提供コンテンツを含む3Dモデル又は出力物を利用して、メッシュの変形およびメッシュまたはテクスチャを組み合わせることによるアバター、アイテムその他の3Dモデルの制作機能や、出力機能を有するアプリケーションを制作すること。"`
  - **해석 메모**: 완성된 고정 캐릭터를 상업 게임(Horango)에 넣어 배포하는 용도는 제12·13조의 `"for (1) any purpose and (2) any use"`에 해당합니다. 다만 **게임 안에 플레이어가 메시를 변형하거나 메시/텍스처를 조합해 새 3D 모델·아바타를 제작/출력하는 기능**을 넣는 것은 별도 라이선스 없이 금지됩니다(고정 캐릭터 + 별도 제작 장비 소켓 부착과 구분해 설계 유지 필요).

#### (2) 개조(비율 변경, 뼈대 교체, 면 줄이기, 다른 형식 GLB로 변환)해도 되는지
- **결론**: **O (약관 원문상 허용; 개별 제한 표시 없는 제공 콘텐츠 기준)**
- **URL**: https://policies.pixiv.net/en.html / https://policies.pixiv.net/
- **원문 인용**:
  - 제13조 제1항(영문): `"The Company will grant Users a non-exclusive, perpetual, worldwide, non-transferable, non-sublicensable license to use, duplicate, archive, modify, and display Provided Content, subject to restrictions common to all licenses, for (1) any purpose and (2) any use, except where different license conditions are specified and displayed for individual items of Provided Content."`
  - 제13조 제1항(일본어 정본): `"提供コンテンツに関して、（1）あらゆる目的において、（2）あらゆる使用のために、全ライセンスに共通の制限のもと、提供コンテンツを、使用、複製、アーカイブ、改変および表示する、非独占、永久的、全世界的、譲渡不能、サブライセンス不可のライセンスを付与します。"`
  - 제12조 제1~2항: `"Users will be licensed to use Output Items for any purpose..."` / `"Users will be licensed to set licenses freely for VRM data constituting Output Items..."`
- **메모**: 제7조에서 개조(`Modifying`)·역공학을 금지하는 대상은 `"Individual Services or Software"`(VRoid Studio 프로그램 본체)이며, 내보낸 `Output Item`과 포함된 `Provided Content`의 `modify`(`改変`)는 제13조에서 명시적으로 허락됩니다. 단, 제13조 제1항에 `"non-sublicensable"`(재라이선스 불가)·`"non-transferable"`이 있으므로, 원시 `.vrm`/`.vroid`나 제공 콘텐츠 자체를 단독 재배포하지 않고(지시서 1-5대로 `_src/`는 git 제외) 게임 내 리소스로만 사용해야 합니다.

#### (3) 기본 제공 머리카락·옷·얼굴(눈·눈썹) 텍스처도 같은 조건인지
- **결론**: **O (단, 앱 내에서 개별 아이템별 별도 라이선스 표시가 없는 기본 제공 콘텐츠 한정)**
- **URL**: https://policies.pixiv.net/en.html / https://policies.pixiv.net/
- **원문 인용**:
  - 제2조(정의, 영문): `"Provided Content" means content provided by the Company on VRoid Studio, including provided meshes such as model bodies (shapes of 3D models), and provided textures (images used for outer appearance of 3D models).`
  - 제2조(정의, 일본어 정본): `"「提供コンテンツ」とは、素体等提供メッシュ（3Dモデルの形状）、提供テクスチャ（3Dモデルの外観に用いる画像）を含む、当社がVRoid Studioにおいて提供するコンテンツをいいます。"`
  - 제11조 제2항(지식재산권 귀속): `"All Intellectual Property Rights and other rights to avatars, items, and other 3D models created using Software will belong to the Users that created such models; provided, however, that when such a model includes copyrighted works or other intellectual property etc. of the Company or third parties, such copyrighted works or other intellectual property etc. will belong to the Company or such third parties."`
  - 제13조 제2항(개별 조건 우선): `"Where the Company has specified and displayed license conditions for individual items of Provided Content, Users will use such Provided Content in accordance therewith."`
- **메모**: 기본 제공 메시(몸체·옷·헤어 등)와 기본 제공 텍스처(눈·눈썹 등 외관 이미지)는 모두 `"Provided Content"`에 해당해 제13조 제1항이 동일하게 적용됩니다. 다만 저작권 자체는 pixiv(또는 제3자)에 남으며, **개별 프리셋/콜라보 아이템에 별도 조건이 표시된 항목**이 있을 수 있으므로 VRM 제작 시 앱 내 개별 조건 표시를 반드시 확인해야 합니다.

#### (4) 표기(크레딧) 의무가 있는지
- **결론**: **약관 원문상 의무 조항 없음 / 가이드라인 페이지 추가 조건 유무는 확인 못 함**
- **URL**:
  - https://policies.pixiv.net/en.html (제1~15조 전문 확인)
  - https://store.steampowered.com/app/1486350/VRoid_Studio_v1290/
  - (미열람 403) https://vroid.com/en/studio/guidelines
- **원문 인용**:
  - `policies.pixiv.net/en.html` 및 `policies.pixiv.net/`의 VRoid Studio 개별규약 제1~15조 전문에 크레딧/저작자 표기를 의무화하는 문구 없음.
  - Steam 공식 페이지(`store.steampowered.com/app/1486350/VRoid_Studio_v1290/`): `"You can set your own terms of use for the data of every model, texture, item, etc you create on VRoid Studio, specifying if you give permission for commercial use, credits, etc. * When using the data for models created by pixiv or third parties, please be sure to follow the terms of use and licensing conditions."`
- **메모**: `vroid.com/en/studio/guidelines`가 Cloudflare 403으로 차단되어 가이드라인 내 크레딧 관련 별도 안내 문구 유무는 **확인 못 함**.

#### (5) VRoid Studio에 들어 있는 샘플 모델을 내부 시험(게임에 넣지 않음)에 써도 되는지
- **결론**: **확인 못 함**
- **URL**:
  - https://policies.pixiv.net/en.html (제13조 제2항)
  - (미열람 403) https://vroid.pixiv.help/hc/en-us/articles/31627266179865-How-to-use-sample-models
  - (미열람 403) https://vroid.com/en/studio/guidelines
- **원문 인용**:
  - `policies.pixiv.net/en.html` 제13조 제2항: `"Where the Company has specified and displayed license conditions for individual items of Provided Content, Users will use such Provided Content in accordance therewith."`
  - `store.steampowered.com/app/1486350/VRoid_Studio_v1290/`: `"* When using the data for models created by pixiv or third parties, please be sure to follow the terms of use and licensing conditions."`
- **판정 및 권고**: 샘플 모델(`AvatarSample_*` 등)은 개별 라이선스 조건이 별도 지정되어 있을 수 있는데, 공식 안내 페이지(`How-to-use-sample-models` 및 `guidelines`)가 Cloudflare 봇 챌린지(`HTTP 403`)로 차단되어 원문을 직접 확인하지 못했습니다. 따라서 지시서 규칙에 따라 **샘플 모델 내부 시험 허용 여부는 "확인 못 함"**으로 기록하며, 2단계에서는 샘플 모델을 임의로 쓰지 말고 ① 사용자가 브라우저/VRoid Studio 앱에서 샘플 모델 개별 조건을 직접 확인하거나, ② 사용자가 직접 생성한 `art/ai3d/sd_base/_src/survivor_male_sd.vrm`으로 진행하는 것을 권장합니다.

---

## 2. VRM Add-on for Blender

- **결론**: **O (상업 이용·수정·배포 완전 자유, 공식 배포처 및 Blender 4.5 / 5.3 모두 지원 확인)**
- **라이선스**: **MIT OR GPL-3.0-or-later** (듀얼 라이선스 — MIT 선택 가능)
  - https://raw.githubusercontent.com/saturday06/VRM-Addon-for-Blender/main/LICENSE_MAIN.txt  
    `"MIT OR GPL-3.0-or-later"`
  - https://raw.githubusercontent.com/saturday06/VRM-Addon-for-Blender/main/LICENSE_(OPTION1)_MIT.txt  
    `"MIT License"` / `"Copyright (c) 2018 iCyP"` / `"Copyright (c) 2022 saturday06"` / `"Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software"`
  - https://raw.githubusercontent.com/saturday06/VRM-Addon-for-Blender/main/src/io_scene_vrm/blender_manifest.toml  
    `license = ["SPDX:MIT", "SPDX:GPL-3.0-or-later"]`
  - https://extensions.blender.org/add-ons/vrm/  
    `"Licenses"` → `"GNU General Public License v3.0 or later"`, `"MIT License"`
- **공식 배포처**:
  - Blender 공식 Extensions 플랫폼 (Blender 4.2+): https://extensions.blender.org/add-ons/vrm/ (`v4.10.5`, 1.6 MB, 2026-11-11 배포)
  - 공식 GitHub 저장소 & 릴리스: https://github.com/saturday06/VRM-Addon-for-Blender / https://github.com/saturday06/VRM-Addon-for-Blender/releases/tag/v4.10.5 (`VRM_Addon_for_Blender-Extension-4_10_5.zip` for Blender 4.2 or later, `VRM_Addon_for_Blender-4_10_5.zip` for Blender 2.93 - 4.1)
  - 공식 문서 사이트: https://vrm-addon-for-blender.info/en-us/
  - PyPI 패키지: `https://pypi.org/project/bpy-vrm-format/` (`README.md`·`pyproject.toml`에 기재)
- **지원 Blender 버전**:
  - 전체 지원 범위: **Blender 2.93 ~ 5.3**
    - https://vrm-addon-for-blender.info/en-us/ : `"VRM Add-on for Blender adds VRM import, export, and editing capabilities to Blender. It supports Blender versions 2.93 to 5.3. It also provides an API for automation via Python scripts ."`
    - https://api.github.com/repos/saturday06/VRM-Addon-for-Blender : `"description": "VRM Importer, Exporter and Utilities for Blender 2.93 to 5.3"`
  - Extension 패키지(`v4.10.5`) 기준: **Blender 4.2.0 이상 ~ 5.4.0 미만** (`4.5.17 LTS` 및 `5.3.1` 모두 공식 지원)
    - `blender_manifest.toml`: `blender_version_min = "4.2.0"`, `blender_version_max = "5.4.0"`
    - https://extensions.blender.org/add-ons/vrm/ : `"4.10.5 November 11th, 2026 ... support blender 5.3"`, `"Compatibility: Blender 4.2 LTS / Unsupported 5.4 and above"`

---

## 3. 대안 SD 베이스 바디 조사 (2.5~3.5등신)

아래 4종은 모두 **공식 상품 페이지와 썸네일 이미지를 직접 열어 확인**했습니다(유료 항목은 결제·다운로드 없이 조사만 수행).

### 공통 약관 확인: Unity Asset Store Standard EULA (대안 2·4 적용)
- **URL**: https://unity.com/legal/as-terms (`Last updated: December 4, 2024`, Appendix 1 `Asset Store End User License Agreement`)
- **게임 배포·상업화·수정 허용 원문 인용 (Section 2.2.1 Non-Restricted Assets)**:
  - `"(a) to incorporate the Asset, together with substantial, original content not obtained through the Unity Asset Store, into an electronic application or digital media that has a purpose, features, and functions beyond the display, performance, distribution, or use of Assets (“ Licensed Product ”) as an embedded component of that Licensed Product, such that the Asset does not comprise a substantial portion of the Licensed Product;"`
  - `"(b) to reproduce, publicly display, publicly perform, transmit, and distribute the Asset as incorporated and embedded in that Licensed Product;"`
  - `"(d) monetize the Asset within and for use within a Licensed Product, including via in-app purchases; and"`
  - `"(e) except as set forth in 2.2.1.1 below, modify the Assets in connection with (a), (b), (c), and (d)."`
- **주요 제한 원문 인용**:
  - AI/ML 입력 금지(Section 2.2.1.1(g)): `"use the Unity Asset Store or Assets for purposes such as training an artificial intelligence or machine learning model without the express consent from the Provider and/or Unity. ... as well as using such Assets and/or the Unity Asset Store for data sets, in the creation process, or as inputs for artificial intelligence or machine learning model programs, whether for commercial or non-commercial purposes."`
  - Extension Asset 시트 제한(Section 2.3.2): `"END-USER is granted a single seat license to install and use any Asset categorized in the Asset Store as an "Editor Extension" “Scripting”, or “Services” (collectively, “ Extension Asset ”) only on a maximum of 2 computers."` *(※ 대안 2·4 모두 스토어 페이지에 `License type: Extension Asset`으로 표시되어 있어 PC 2대 제한·외주자 별도 라이선스 규정 2.4절 유의; 또한 원본 파일의 공개 git 저장소 업로드 불가)*

---

### 대안 비교표

| 항목 | 대안 1: Chibi Base (Blendkit) | 대안 2: 3D Low-Poly Modular Chibi Everyday Citizens (Unity Asset Store) | 대안 3: Chibi Base Meshes (Itch.io) | 대안 4 (유료 참고): Modular Chibi Characters Pack 1 (Unity Asset Store) |
| :--- | :--- | :--- | :--- | :--- |
| **제작자** | `diaverx miky` | `Cookii Studio` | `DanielBeltrans2` | `Rosyaev` |
| **가격 / 라이선스** | **무료 / CC0** | **무료 / Standard Unity Asset Store EULA** | **유료 $8.99 USD** (Simple 무료 데모 제공) / 상업 허용 자체 약관 | **유료 $77.99 USD** (Single Entity) / Standard Unity Asset Store EULA |
| **등신 비율 (썸네일 실확인)** | 약 2.5등신 SD | 약 2.5등신 SD | **2등신 / 3등신 / 4등신** 남·여 각 2종 (총 12종) | 약 3~3.5등신 SD 남·여 |
| **삼각형 수** | 페이지 기재 `Polygon count: 8,188` *(쿼드/트라이 단위 미명시 — 확인 못 함)* | **`~4k triangles`** *(8,000 예산 충족)* | **3등신 남 `1,344 / 1,904 Tris`, 여 `1,440 / 2,008 Tris`** *(예산 여유 충족)* | 조합 시 **여 `11,259~16,992`, 남 `11,798~21,643` polys** *(8,000 예산 초과 → 감면 필요)* |
| **뼈대 유무** | **있음** (`full rigging`) | **있음** (`Humanoid rig`, 애니메이션 없음) | **없음 / 확인 못 함** *(페이지에 리깅 기재 없음)* | **있음** (리깅 + 애니메이션 50종) |
| **얼굴 방식** | **텍스처** (`hand-painted textures`, 매끈한 두상에 애니 눈 페인팅) | **텍스처** (512×512 6장, 매끈한 얼굴에 눈·입 페인팅) | **선택 가능**: `Simple`(민얼굴 텍스처용) + `Face Rig Ready`(눈·입 메시 조형) | **입체 메시 + PBR 텍스처** (2048×2048 40장) |
| **파츠 분리 여부** | **미분리** (나체 베이스 바디 단품) | **분리됨(모듈형)**: 베이스 1 + 헤어 2 + 전신옷 2 + 상의 2 + 하의 2 + 신발 1 + 모자/헤드폰 2 | **미분리** (베이스 소체만; `.blend/.fbx/.obj/.glb`) | **분리됨(모듈형)**: 남 헤드 4 + 의상 5 + 손 / 여 헤드 4 + 의상 4 + 손 |
| **결론 (상업 게임 배포)** | **O** | **O** (단, 원본 비공개·AI 입력 금지) | **O** (단, 원본 비공개·재배포 금지) | **O** (단, 고가·폴리곤 감면 필요·원본 비공개) |

---

### 대안별 상세 URL 및 원문 인용

#### 대안 1. Chibi Base (`diaverx miky` — Blendkit, 무료 · CC0)
- **에셋 URL**: https://www.blendkit.com/asset-gallery-detail/651f1b79-855d-4c59-a054-a8079fbe8af1/
- **라이선스 공식 URL**: https://www.blendkit.com/docs/licenses/
- **원문 인용**:
  - 에셋 설명: `"A stylized chibi body base mesh featuring full rigging, clean topology, and hand-painted textures. Designed with super-deformed proportions and a large head-to-body ratio, perfect for anime-style or cartoon projects. Fully UV-unwrapped and ready for animation, sculpting, or customization."`
  - 스펙: `"Free"`, `"Polygon count 8,188"`, `"license Creative commons zero"`, `"file size 8.7 MiB"`
  - CC0 약관(`blendkit.com/docs/licenses/`): `"CC0 enables creators and owners of copyright- or database-protected content to waive those interests in their works and thereby place them as completely as possible in the public domain, so that others may freely build upon, enhance and reuse the works for any purposes without restriction under copyright or database law."`
- **확인 못 함 / 메모**: `Polygon count 8,188`이 쿼드 기준인지 삼각형 기준인지 미명시(쿼드라면 삼각형 ~16,000으로 감면 필요). 또한 Blendkit에서 실제 파일 다운로드 시 계정 가입 필요 여부는 미실행으로 **확인 못 함**. 썸네일상 얼굴이 아스가르드/애니 SD 2D 텍스처 감성에 가까움.

#### 대안 2. 3D Low-Poly Modular Chibi Everyday Citizens (`Cookii Studio` — Unity Asset Store, 무료)
- **에셋 URL**: https://assetstore.unity.com/packages/3d/characters/humanoids/3d-low-poly-modular-chibi-everyday-citizens-372234
- **약관 URL**: https://unity.com/legal/as-terms
- **원문 인용**:
  - 가격·약관: `"FREE"`, `"License agreement Standard Unity Asset Store EULA"`, `"License type Extension Asset"`, `"File size 731.5 KB"`, `"6000.3.12f1 ... URP: Compatible"`
  - 구성: `"Low-poly chibi character"`, `"Customizable outfits"`, `"Humanoid rig"`, `"URP-ready material setup"`, `"No animations included"`, `"1 Base body type and rigs / 2 hairstyles / 2 full body outfits / 2 tops (T-shirt, Hoodie) / 2 bottoms (shorts, skirt) / 1 shoes/footwear / 2 headwear (hat, headphone)"`
  - 기술 상세: `"Number of textures: 6"`, `"Texture dimensions: 512x512"`, `"Polygon count: ~4k triangles"`, `"Rigging: Yes"`, `"UV mapping: Yes"`
- **메모**: 무료이면서 모듈형 파츠·4k 삼각형·512 텍스처·URP 호환·텍스처 얼굴로 모바일 예산에 바로 부합. 단, 현대 일상복 스타일이라 원시 의상/헤어 리텍스처링·커스텀 파츠 제작이 필요하며, Unity 계정(Asset Store)을 통해 받아야 함.

#### 대안 3. Chibi Base Meshes (`DanielBeltrans2` — Itch.io, 무료 데모 / 유료 $8.99)
- **에셋 URL**: https://danielbeltrans2.itch.io/chibi-base-meshes
- **원문 인용**:
  - 가격·구성: `"Buy Now $8.99 USD or more"`, `"Chibi Base Meshes (Free version).zip 913 kB"`, `"This pack includes 12 Chibi Base Meshes organized into three proportion styles: 2, 3, and 4 heads tall:"`
  - 삼각형 수(3등신 발췌): `"3-Head Height Male Chibi Base Mesh (Simple) - 1,344 Tris | 676 Verts"`, `"3-Head Height Female Chibi Base Mesh (Simple) - 1,440 Tris | 722 Verts"`, `"3-Head Height Male Chibi Base Mesh (Face Rig Ready) - 1,904 Tris | 1,039 Verts"`, `"3-Head Height Female Chibi Base Mesh (Face Rig Ready) - 2,008 Tris | 1,095 Verts"`
  - 포맷·얼굴: `".blend, .fbx, .obj and .glb files"`, `"UV Unwrapped base meshes"`, `"A free version is also available, which includes bases with simplified facial topology, ideal for texturing and static renders."`, `"No generative AI was used"`
  - 허용·금지 약관: `"Commercial projects (games, animations, illustrations, videos, etc.)"`, `"Modifying, adapting, and customizing the meshes for your own projects"`, `"You may use the assets in both free and paid projects , including commercial releases."` / `"You may NOT : Resell, redistribute, or share the assets as-is or modified , either for free or for sale"`, `"Upload the assets to marketplaces, repositories, or model-sharing websites as standalone files"` / `"The free version of this asset pack is provided for evaluation and limited use. Redistribution of the free assets is not allowed , except when included in a final project (game, render, animation, etc.)."`
- **확인 못 함 / 메모**: 페이지에 리깅(뼈대) 포함 기재가 없으므로 **뼈대 없음(또는 확인 못 함)**. 어차피 Horango는 Barbarian 41본을 새로 입혀야 하므로, 남·여 3등신 `Simple`(1,344~1,440 tris) 소체에 2D 얼굴 텍스처를 입히고 별도 헤어·옷을 얹는 대안으로는 가장 가볍고 직관적임.

#### 대안 4 (유료 참고). Modular Chibi Characters Pack 1 (`Rosyaev` — Unity Asset Store, 유료 $77.99)
- **에셋 URL**: https://assetstore.unity.com/packages/3d/characters/humanoids/modular-chibi-characters-pack-1-382398
- **약관 URL**: https://unity.com/legal/as-terms
- **원문 인용**:
  - 가격·약관: `"$77.99"`, `"License type: Single Entity"`, `"License agreement Standard Unity Asset Store EULA"`, `"License type Extension Asset"`, `"6000.1.14f1 ... URP: Compatible"`
  - 구성: `"Boy: Includes 4 heads, 5 outfit variations, hands and a large animation set."`, `"Girl: Includes 4 heads, 4 outfit variations, hands and a large animation set."`
  - 기술 상세: `"Number of textures: 40"`, `"Texture dimensions: 2048x2048"`, `"Polygon count Head1 Girl: 6,968 ... Head4 Girl: 3,571"`, `"Polygon count Clothes1 Girl: 6,407 ... Clothes4 Girl: 6,482"`, `"Polygon count Hands: 3,542"`, `"Polygon count Head1 Male: 4,245 ... Head4 Male: 3,472"`, `"Polygon count Clothes1 Male: 11,106 ... Clothes5 Male: 4,784"`, `"Number of meshes: 20"`, `"Rigging: Yes"`, `"Animation count: 50"`, `"Types of materials and texture maps: PBR"`
- **메모**: 남·여 3~3.5등신 완성형 모듈 팩이나, 가격이 $77.99로 높고 현대복 위주이며 조합 폴리곤(11k~21k)과 텍스처(2048×40장)가 1-4 모바일 예산을 크게 초과해 감면·리텍스처 공수가 큼.

---

## 4. 레퍼런스 저작권 준수 기록 (지시서 1-1)

- 아스가르드(다른 게임)의 이미지·스크린샷·에셋은 본 저장소(`Horango`)에 일절 포함하지 않았으며, 3D 입력·텍스처·트레이싱·비교 배경에 사용하지 않습니다.
- 사전 스타일 조사 단계에서 참고용으로 임시 내려받은 이미지는 git 저장소 외부 경로(`/home/user/.gemini/antigravity-cli/brain/e0649b97-075a-44c3-a8b6-38615f16d14d/scratch/asgard_ref/`)에만 보관되어 있습니다.

— 조사 완료 (agy, 2026-12-14)
