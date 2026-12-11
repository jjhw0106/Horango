# agy 작업지시서: Horango 원화를 3D 모델로 (RTX 6000 로컬)

## 0. 이 작업은 GEMINI.md의 예외 (사용자 지시)
- 저장소 GEMINI.md는 agy를 "조사 담당, docs/research/에만 쓰기, 설치 금지"로 정해 두었지만, 이번 작업은 사용자가 직접 맡긴 예외다.
  - 설치·다운로드 허용: 무료이고 공식 출처인 것만.
  - 쓰기 허용 범위: 저장소의 art/ai3d/ 와 도구 설치 폴더 C:\workspace\00. tools\
- 그 밖의 GEMINI.md 규칙은 그대로 지킨다: 지어내지 않기, 페이지를 직접 열어 확인한 것만 쓰기, 확인 못 한 건 "확인 못 함"이라고 쓰기, 작업공간 최상위에 _tmp_* 파일 남기지 않기.
- git 작업(브랜치·커밋·push·PR)은 하지 않는다. 결과는 파일로 저장만 한다.

## 1. 배경
- 게임: Horango. 공룡 섬에서 살아남으며 짓고 사냥하는 쿼터뷰 게임이고, Unity 6.6으로 PC와 모바일을 같이 노린다.
- 원화: conceptArt/<분류>/<id>/<id>_front/_side/_back.png. 배경은 #D9D9D9 단색. 규칙은 conceptArt/README.md, 크기(size_m)·팔레트·modeling_note는 분류마다 있는 manifest.json에 있다.
- 무료 결론은 TRELLIS.2(MIT)인데, HF Space 무료가 하루 5분이라 거의 못 썼다. 그래서 이 PC에서 로컬로 제한 없이 돌린다.
- 먼저 읽을 것: docs/research/image_to_3d_free.md(조사·라이선스), docs/model_workflow.md(삼각형 수 기준, 게임에 필요한 동작 이름).

## 2. 지킬 것
- 돈이 드는 것 금지: 유료 API, 유료 플랜, 클라우드 GPU 모두 안 된다.
- Hunyuan3D 계열 금지(라이선스에 한국 제외 조항이 있음). Tripo·Meshy 무료 등급도 쓰지 않는다.
- TRELLIS.2 본체는 MIT다. 같이 받는 가중치와 라이브러리(이미지 인코더, nvdiffrast 등)의 라이선스는 페이지를 직접 열어 문구를 따옴표로 인용하고 URL을 붙인다. 상업 게임 결과물에 걸리는 조건이 있으면 그 자리에서 멈추고 report.md에 적는다.
- 받는 곳은 공식 출처(GitHub microsoft/TRELLIS.2, Hugging Face microsoft)만. 받은 파일은 Windows Defender로 검사하고 결과를 기록한다.
- 원화(conceptArt/), unity/, tools/, asset_board/, SPEC.md는 수정하지 않는다.
- 숫자(삼각형 수, 시간, VRAM)는 실제로 잰 값만 쓴다. 삼각형 수는 Blender 스크립트로 세고, VRAM은 nvidia-smi로 잰다. 추정치를 측정값처럼 쓰지 않는다.
- 단계마다 art/ai3d/progress.md 에 한 줄(시각, 한 일, 다음 할 일)을 쓰고, 결과는 art/ai3d/report.md 에 정리한다.

## 3. 1단계: 환경 준비
1. nvidia-smi로 GPU 모델, VRAM, 드라이버, CUDA 버전을 기록한다. Blackwell 세대(RTX PRO 6000)라면 확장 모듈을 CUDA 12.8 이상과 거기에 맞는 PyTorch로 빌드해야 한다.
2. TRELLIS.2를 공식 README대로 로컬에 설치한다. 리눅스 기준이면 WSL2 Ubuntu를 쓴다. 예제 그림 한 장으로 GLB가 나오는지 확인한다.
3. Blender를 확인하고, 없으면 포터블판을 C:\workspace\00. tools\ 아래에 설치한다.

## 4. 2단계: 하나만 먼저 시험 (survivor_male_v1)
1. conceptArt/characters/survivor_male_v1/ 의 front로 GLB를 만든다. 여러 장 입력이 되면 side·back을 같이 넣은 결과도 만들어 비교한다. 배경 때문에 결과가 나쁘면 배경을 지우고 넣는다.
2. seed, 해상도, 텍스처 크기 같은 설정을 2~3가지로 바꿔 보고 원화에 가장 가까운 걸 고른다.
3. Blender로 다듬는다: 키 1.65m, 원점은 발바닥, 삼각형 3,000~5,000개(상한 15,000), Metallic/Roughness는 빼고 Base Color 텍스처 한 장(1024px, 512px로도 한 번), .glb로 내보내기.
4. 비교 그림 한 장: 원화 옆에 앞·옆·뒤·쿼터뷰 렌더를 나란히 놓는다. 쿼터뷰는 위에서 45° 내려다보는 각도.
5. report.md에 적을 것: 비교 그림 경로, 삼각형 수, 한 개 만드는 데 걸린 시간, VRAM 최대 사용량, 문제점(얼굴, 손, 뒷면), 라이선스 확인 결과.
6. 화면에 5줄 이내로 요약하고 반드시 멈춘다. 사용자가 OK하기 전에는 3단계를 시작하지 않는다.

## 5. 3단계: 전부 만들기 (사용자가 OK한 뒤)
- 캐릭터 13개(survivor 6개, mercenaries 7개)와 environment 중 3D인 19개.
  - 용병 원화는 이름이 _front/_back/_left/_right 이다(_side 없음). 곰 기수(merc_bear_rider)·늑대 기수(merc_wolf_rider)는 _concept_3q 가 한 장씩 더 있다. 용병의 키는 conceptArt/characters/mercenaries/manifest.json 의 height_m 을 따른다. ground_* 5개는 2D 바닥 타일이라 뺀다(manifest의 type 확인).
- 삼각형 목표: 캐릭터 3,000~5,000, 나무 1,500~3,000, 바위·광석·뼈 300~1,000, 풀·덤불·고사리 200~800. 크기는 manifest의 size_m.
- 다시 돌릴 수 있는 스크립트로 만들고(입력 목록과 설정은 파일로 뺀다), art/ai3d/tools/ 에 둔다.
- 끝나면 결과 표(id, 삼각형 수, 크기, 시간, 문제)를 report.md에 쓰고 멈춘다.

## 6. 4단계: 뼈대 붙이기 시험 (캐릭터만, 사용자가 OK한 뒤)
- 게임의 사람 캐릭터는 정해진 동작 이름(Idle, Running_A, 1H_Melee_Attack_Chop 등, model_workflow.md)과 장비가 붙는 자리(손·머리·등)를 쓴다.
- UniRig(MIT, GitHub VAST-AI-Research/UniRig)를 로컬로 돌려서 survivor_male_v1에 뼈대와 스킨이 붙는지 시험한다. 안 되면 Blender Rigify 자동 웨이트로 한다. 동작을 만들거나 옮기는 건 하지 않고, 뼈대가 쓸 만한지 렌더 몇 장과 함께 보고한다.

## 7. 결과 위치
- art/ai3d/<분류>/<id>/: 다듬은 <id>.glb와 렌더 PNG. 면 수가 많은 원본 GLB는 저장소에 넣지 말고 이 PC의 C:\workspace\00. tools\ 아래 작업 폴더에만 둔다.
- art/ai3d/report.md: 설정, seed, 측정값, 라이선스 인용과 URL, 문제점.
- art/ai3d/progress.md: 단계별 한 줄 기록.
- art/ai3d/tools/: 생성·정리 스크립트.
- 끝에 report.md 맨 아래에 "— 작업 완료 (agy, 날짜)" 한 줄을 적는다.
