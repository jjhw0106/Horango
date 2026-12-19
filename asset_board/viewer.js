// Horango Dev Board — '3D 모델' 탭
// 게임을 빌드하지 않고, 모델이 게임 안에서 어떻게 보이고 움직이는지 브라우저에서 확인한다.
//
// 게임(유니티)이 모델을 세우는 방식을 그대로 옮겼다 — 고칠 때는 짝이 되는 게임 코드를 같이 본다:
//   크기 맞춤·바닥 붙이기·재질 손질  → World/Models.cs  (Place, FixMaterials, FindClip)
//   툰 명암·외곽선                    → Resources/Shaders/HorangoToon.shader, World/Toon.cs
//   카메라                            → World/CameraRig.cs      해·주변광·안개 → World/Look.cs
//   야외 지역별 해·주변광·안개·땅색·풀나무돌 색 → World/RegionLook.cs (표 값은 서버가 읽음, 입자·채도·색온도는 안 옮김)
//   손에 든 무기·방패·입는 방어구·구르기·주인공 팔 내리기 → World/CharacterView.cs
//   공룡·사람형 몬스터                → World/CreatureView.cs, Core/Systems/CreatureBrain.cs
// 숫자(카메라 각도, 툰 값, 종별 속도 등)는 서버(modelview.py)가 게임 파일에서 읽어 보내 준다.
//
// 좌표: 유니티는 glTF 를 읽을 때 X 를 뒤집는다(왼손 좌표). 여기서는 glTF 좌표 그대로 쓰고 유니티 X 만 부호를 바꾼다
// (유니티 (x, y, z) = 여기 (−x, y, z), 유니티 yaw = 여기 −yaw). 화면에 보이는 모습은 같다.
import * as THREE from "three";
import { GLTFLoader } from "/vendor/three/loaders/GLTFLoader.js";
import { OrbitControls } from "/vendor/three/controls/OrbitControls.js";
import { clone as cloneSkinned } from "/vendor/three/utils/SkeletonUtils.js";

const D2R = Math.PI / 180;
const esc = s => String(s ?? "").replace(/[&<>"']/g, c => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" }[c]));
const $ = (s, el = document) => el.querySelector(s);
const orig = o => (o.userData && o.userData.name) || o.name;   // glTF 에 적힌 원래 이름 (three 는 점·공백을 지움)
const fmt = (n, d = 2) => Number(n).toFixed(d).replace(/\.?0+$/, "");
const fmtBytes = b => b > 1048576 ? fmt(b / 1048576, 1) + "MB" : Math.max(1, Math.round(b / 1024)) + "KB";
const srgb = (r, g, b) => new THREE.Color().setRGB(r, g, b, THREE.SRGBColorSpace);
const hex = h => new THREE.Color(h.startsWith("#") ? h : "#" + h);
const hexRgb = h => { const n = parseInt(h.replace("#", ""), 16); return [(n >> 16 & 255) / 255, (n >> 8 & 255) / 255, (n & 255) / 255]; };

// ───────────────────────── 게임 화면 기본값 (World/Look.cs — 서버가 읽어 오지 않는다. 야외 지역은 RegionLook 표 값이 이걸 덮어쓴다)
const LOOK = {
  fog: "#C7DCE3", fogStart: 34, fogEnd: 95,
  ambSky: hex("A9C3D6").multiplyScalar(1.05), ambEquator: hex("9DAA8C"), ambGround: hex("6B6450"),
  sunColor: "#FFE9CC", sunIntensity: 1.35, sunPitch: 47, sunYaw: -38, shadowStrength: 0.78,
  exposureEV: 0.35, vignette: 0.22,
  grass: "#6F8D2B",   // 게임 화면 사진의 풀밭 색에 맞춘 값 (지형은 자체 셰이더·꼭짓점 색이라 TerrainView.Grass #7C9C4A 그대로는 안 맞음)
};
const DEFAULT_VIEWS = [{ name: "A", pitch: 50, distance: 21 }, { name: "B", pitch: 40, distance: 17 }, { name: "C", pitch: 35, distance: 15 }];
const ASPECTS = { pc: { label: "PC 16:9", w: 16, h: 9 }, phoneL: { label: "휴대폰 가로", w: 19.5, h: 9 }, phoneP: { label: "휴대폰 세로", w: 9, h: 19.5 } };
const CAT_KO = { characters: "캐릭터", creatures: "공룡·몬스터", environment: "배경(자연)", buildings: "건물·설치물", equipment: "무기·방어구", props: "소품·아이템" };
// 모바일까지 생각한 삼각형 수 어림 기준 (horango 길잡이 '모바일 체크')
const TRI_HINT = { characters: 20000, creatures: 20000, equipment: 4000, props: 4000, environment: 8000, buildings: 12000 };

// ───────────────────────── 툰 셰이더 (HorangoToon.shader 를 옮김)
const TOON = {   // 모든 툰 재질이 같이 쓰는 값 — 서버가 셰이더 파일에서 읽은 값으로 덮어쓴다
  shadeStep: { value: -0.1 }, shadeSoft: { value: 0.05 }, shadeColor: { value: srgb(0.78, 0.74, 0.92) }, shadeLight: { value: 0.5 },
  litStrength: { value: 1 }, rimStrength: { value: 0.2 }, rimPower: { value: 4 },
  outlineWidth: { value: 2 }, outlineColor: { value: srgb(0.1, 0.07, 0.06) }, outlineFromBase: { value: 0.55 },
  ambSky: { value: LOOK.ambSky.clone() }, ambEquator: { value: LOOK.ambEquator.clone() }, ambGround: { value: LOOK.ambGround.clone() },
  resolution: { value: new THREE.Vector2(1920, 1080) },
};
function loadToonValues(t) {
  if (!t) return;
  const num = (k, u) => { if (typeof t[k] === "number") u.value = t[k]; };
  const col = (k, u) => { if (Array.isArray(t[k])) u.value = srgb(t[k][0], t[k][1], t[k][2]); };
  num("_ShadeStep", TOON.shadeStep); num("_ShadeSoft", TOON.shadeSoft); col("_ShadeColor", TOON.shadeColor); num("_ShadeLight", TOON.shadeLight);
  num("_LitStrength", TOON.litStrength); num("_RimStrength", TOON.rimStrength); num("_RimPower", TOON.rimPower);
  num("_OutlineWidth", TOON.outlineWidth); col("_OutlineColor", TOON.outlineColor); num("_OutlineFromBase", TOON.outlineFromBase);
}

const TOON_VERT = /* glsl */`
#include <common>
#include <skinning_pars_vertex>
#include <shadowmap_pars_vertex>
#include <fog_pars_vertex>
uniform mat3 uvT;
varying vec3 vN; varying vec3 vP; varying vec2 vUv0;
void main() {
  vUv0 = (uvT * vec3(uv, 1.0)).xy;
  #include <beginnormal_vertex>
  #include <skinbase_vertex>
  #include <skinnormal_vertex>
  #include <defaultnormal_vertex>
  #include <begin_vertex>
  #include <skinning_vertex>
  #include <project_vertex>
  #include <worldpos_vertex>
  #include <shadowmap_vertex>
  #include <fog_vertex>
  vN = normalize(transformedNormal);
  vP = mvPosition.xyz;
}`;
const TOON_FRAG = /* glsl */`
uniform vec3 baseColor; uniform sampler2D map; uniform float useMap; uniform float alphaCut;
uniform vec3 emissive; uniform sampler2D emissiveMap; uniform float useEmissiveMap;
uniform float shadeStep, shadeSoft, shadeLight, litStrength, rimStrength, rimPower;
uniform vec3 shadeColor, ambSky, ambEquator, ambGround;
varying vec3 vN; varying vec3 vP; varying vec2 vUv0;
#include <common>
#include <packing>
#include <fog_pars_fragment>
#include <bsdfs>
#include <lights_pars_begin>
#include <shadowmap_pars_fragment>
#include <shadowmask_pars_fragment>
void main() {
  vec4 base = vec4(baseColor, 1.0);
  if (useMap > 0.5) base *= texture2D(map, vUv0);
  #ifdef HZ_CUTOUT
    if (base.a < alphaCut) discard;
  #endif
  vec3 n = normalize(vN);
  if (!gl_FrontFacing) n = -n;
  vec3 viewDir = normalize(-vP);
  vec3 lightDir = vec3(0.0, 1.0, 0.0), sun = vec3(0.0);
  #if NUM_DIR_LIGHTS > 0
    lightDir = directionalLights[0].direction;
    sun = directionalLights[0].color * RECIPROCAL_PI;   // three 의 빛 세기는 π 를 곱해 넣었다 (유니티 Lambert 에는 1/π 가 없음)
  #endif
  float shadow = smoothstep(0.35, 0.65, getShadowMask());
  float lit = smoothstep(shadeStep - shadeSoft, shadeStep + shadeSoft, dot(n, lightDir)) * shadow;
  vec3 lightCol = sun * litStrength;
  vec3 nW = inverseTransformDirection(n, viewMatrix);
  vec3 ambient = nW.y >= 0.0 ? mix(ambEquator, ambSky, nW.y) : mix(ambEquator, ambGround, -nW.y);
  vec3 col = base.rgb * mix(ambient + lightCol * shadeColor * shadeLight, ambient + lightCol, lit);
  float rim = pow(1.0 - clamp(dot(n, viewDir), 0.0, 1.0), rimPower) * rimStrength;
  col += rim * (sun * (0.35 + 0.65 * lit)) * (0.5 + base.rgb);
  vec3 em = emissive;
  if (useEmissiveMap > 0.5) em *= texture2D(emissiveMap, vUv0).rgb;
  col += em;
  gl_FragColor = vec4(col, 1.0);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
  #include <fog_fragment>
}`;
const OUTLINE_VERT = /* glsl */`
#include <common>
#include <skinning_pars_vertex>
#include <fog_pars_vertex>
uniform mat3 uvT; uniform float outlineWidth; uniform vec2 resolution;
varying vec2 vUv0;
void main() {
  vUv0 = (uvT * vec3(uv, 1.0)).xy;
  #include <beginnormal_vertex>
  #include <skinbase_vertex>
  #include <skinnormal_vertex>
  #include <begin_vertex>
  #include <skinning_vertex>
  #include <project_vertex>
  // 뒷면을 법선 쪽으로 화면 픽셀만큼 부풀린다. 두께 = 1080p 기준 픽셀 수 × (화면 짧은 변 / 1080)
  vec3 nView = normalize(normalMatrix * objectNormal);
  vec2 dir = (projectionMatrix * vec4(nView, 0.0)).xy;
  float len = length(dir);
  dir = len > 1e-5 ? dir / len : vec2(0.0);
  float px = outlineWidth * min(resolution.x, resolution.y) / 1080.0;
  gl_Position.xy += dir * (px * 2.0 / resolution) * gl_Position.w;
  #include <fog_vertex>
}`;
const OUTLINE_FRAG = /* glsl */`
uniform vec3 baseColor; uniform sampler2D map; uniform float useMap;
uniform vec3 outlineColor; uniform float outlineFromBase;
varying vec2 vUv0;
#include <common>
#include <fog_pars_fragment>
void main() {
  vec3 base = baseColor;
  if (useMap > 0.5) base *= texture2D(map, vUv0).rgb;
  gl_FragColor = vec4(mix(outlineColor, base * 0.28, outlineFromBase), 1.0);
  #include <tonemapping_fragment>
  #include <colorspace_fragment>
  #include <fog_fragment>
}`;

const IDENTITY3 = new THREE.Matrix3();
/** 보통 재질(std) → [툰 재질, 외곽선 재질]. 반투명은 그대로 둔다(null). 잘라낸 판(잎·풀)은 외곽선 없음. — Toon.ToToon */
function makeToon(std) {
  if (!std || std.transparent || std.isShaderMaterial) return null;
  const map = std.map || null;
  if (map && map.matrixAutoUpdate) map.updateMatrix();
  const em = std.emissive ? std.emissive.clone().multiplyScalar(std.emissiveIntensity ?? 1) : new THREE.Color(0);
  const own = {
    baseColor: { value: std.color ? std.color.clone() : new THREE.Color(1, 1, 1) },
    map: { value: null }, useMap: { value: map ? 1 : 0 }, uvT: { value: map ? map.matrix : IDENTITY3 },
    alphaCut: { value: std.alphaTest || 0.5 },
    emissive: { value: em }, emissiveMap: { value: null }, useEmissiveMap: { value: std.emissiveMap ? 1 : 0 },
  };
  const cutout = (std.alphaTest || 0) > 0;
  const toon = new THREE.ShaderMaterial({
    name: std.name, vertexShader: TOON_VERT, fragmentShader: TOON_FRAG, lights: true, fog: true, side: std.side,
    defines: cutout ? { HZ_CUTOUT: "" } : {},
    uniforms: THREE.UniformsUtils.merge([THREE.UniformsLib.lights, THREE.UniformsLib.fog, own]),
  });
  toon.uniforms.map.value = map;
  toon.uniforms.emissiveMap.value = std.emissiveMap || null;
  for (const k of ["shadeStep", "shadeSoft", "shadeColor", "shadeLight", "litStrength", "rimStrength", "rimPower", "ambSky", "ambEquator", "ambGround"])
    toon.uniforms[k] = TOON[k];
  let outline = null;
  if (!cutout) {
    outline = new THREE.ShaderMaterial({
      name: std.name + " (외곽선)", vertexShader: OUTLINE_VERT, fragmentShader: OUTLINE_FRAG, fog: true, side: THREE.BackSide,
      uniforms: THREE.UniformsUtils.merge([THREE.UniformsLib.fog, {}]),
    });
    Object.assign(outline.uniforms, {
      baseColor: toon.uniforms.baseColor, map: toon.uniforms.map, useMap: toon.uniforms.useMap, uvT: toon.uniforms.uvT,
      outlineWidth: TOON.outlineWidth, outlineColor: TOON.outlineColor, outlineFromBase: TOON.outlineFromBase, resolution: TOON.resolution,
    });
  }
  return [toon, outline];
}

// ───────────────────────── 모델 읽기
const gltfLoader = new GLTFLoader();
const texLoader = new THREE.TextureLoader();
const gltfCache = new Map();
function loadGltf(url) {
  if (!gltfCache.has(url)) {
    const p = gltfLoader.loadAsync(url);
    p.catch(() => gltfCache.delete(url));
    gltfCache.set(url, p);
  }
  return gltfCache.get(url);
}
const _v1 = new THREE.Vector3(), _v2 = new THREE.Vector3(), _v3 = new THREE.Vector3(), _v4 = new THREE.Vector3(), _v5 = new THREE.Vector3(),
  _v6 = new THREE.Vector3(), _v7 = new THREE.Vector3(), _v8 = new THREE.Vector3(), _q1 = new THREE.Quaternion(), _q2 = new THREE.Quaternion(), _q3 = new THREE.Quaternion();
function findNode(root, name) {   // CharacterView.Find — 이름이 같은 첫 노드 (깊이 먼저)
  let hit = null;
  root.traverse(o => { if (!hit && orig(o) === name) hit = o; });
  return hit;
}
/** 이름이 정확히 같은 동작 → 없으면 이름에 들어간 동작. — Models.FindClip */
function findClip(clips, keyword) {
  const key = String(keyword).toLowerCase();
  let partial = null;
  for (const c of clips) {
    const n = c.name.toLowerCase(), bare = n.slice(n.lastIndexOf("|") + 1);
    if (bare === key) return c;
    if (!partial && n.includes(key)) partial = c;
  }
  return partial;
}
function rgbToHsv(r, g, b) {
  const max = Math.max(r, g, b), min = Math.min(r, g, b), d = max - min;
  let h = 0;
  if (d > 0) h = max === r ? ((g - b) / d + 6) % 6 : max === g ? (b - r) / d + 2 : (r - g) / d + 4;
  return [h / 6, max > 0 ? d / max : 0, max];
}
function hsvToRgb(h, s, v) {
  const i = Math.floor(h * 6), f = h * 6 - i, p = v * (1 - s), q = v * (1 - f * s), t = v * (1 - (1 - f) * s);
  return [[v, t, p], [q, v, p], [p, v, t], [p, q, v], [t, p, v], [v, p, q]][i % 6];
}

/** 한 번 읽어 온 모델의 숫자들 (삼각형·뼈·동작·텍스처). */
function statsOf(gltf) {
  let tris = 0, verts = 0, meshes = 0, skinned = 0, noNormals = 0;
  const mats = new Set(), texs = new Map(), bones = new Set();
  gltf.scene.traverse(o => {
    if (o.isBone) bones.add(orig(o));
    if (!o.isMesh) return;
    meshes++;
    if (o.isSkinnedMesh) skinned++;
    const g = o.geometry;
    const count = g.index ? g.index.count : g.attributes.position.count;
    tris += count / 3; verts += g.attributes.position.count;
    if (!g.attributes.normal) noNormals++;
    for (const m of Array.isArray(o.material) ? o.material : [o.material]) {
      if (!m) continue;
      mats.add(m);
      for (const k of ["map", "normalMap", "emissiveMap", "roughnessMap", "metalnessMap", "aoMap"]) {
        const t = m[k];
        if (t && t.image) texs.set(t.source ? t.source.uuid : t.uuid, [t.image.width || 0, t.image.height || 0]);
      }
    }
  });
  let maxTex = 0;
  for (const [w, h] of texs.values()) maxTex = Math.max(maxTex, w, h);
  gltf.scene.updateMatrixWorld(true);
  const raw = new THREE.Box3().setFromObject(gltf.scene).getSize(new THREE.Vector3());   // 파일 속 크기 (기본 자세)
  return { raw, tris: Math.round(tris), verts, meshes, skinned, noNormals, materials: mats.size, textures: texs.size, maxTex,
    bones: [...bones], clips: gltf.animations.map(c => ({ name: c.name, duration: c.duration })) };
}

// ───────────────────────── 화면에 세운 모델 하나
class Actor {
  constructor(view, entry) {
    this.view = view;
    this.entry = entry;
    this.holder = new THREE.Group();   // 발밑 가운데 (위치·방향·종 크기 배수)
    this.model = null;
    this.clips = [];
    this.mixer = null;
    this.current = null;      // 지금 틀고 있는 동작
    this.loopName = null;
    this.t = 0;
    this.oneShotUntil = 0;
    this.tint = null;         // 종 색 [r, g, b] (sRGB 값에 곱함)
    this.toonable = [];       // 툰으로 바꿔 끼울 수 있는 메시들
    this.equip = { weapon: null, shield: null, head: null, body: null };
    this.parts = {};
    this.weaponScale = 1;
    this.roll = null;
    this.armRelax = 0;        // 이동 동작에서 위팔을 내리는 각도(도) — 주인공 몸만 (CharacterView.ArmRelax)
    this.armWeight = 0;
    this.arms = null;
    this.placed = null;       // 세운 결과 (배율·잰 크기)
    this.messages = [];
  }

  /** 모델을 읽어 게임과 같은 방식으로 세운다. — Models.Place */
  async load(pose) {
    const e = this.entry;
    const gltf = await loadGltf(e.url);
    this.gltf = gltf;
    this.clips = gltf.animations;
    const model = cloneSkinned(gltf.scene);
    this.model = model;
    this.holder.add(model);
    this.prepare(model, e.category, this.view.isActorCategory(e.category));
    this.mixer = new THREE.AnimationMixer(model);
    // 크기를 재기 전에 선 자세를 잡는다 (기본 자세가 T자이기도 함) — 재는 동안만 그 동작의 첫 순간에 멈춰 둠
    const poseClip = pose ? findClip(this.clips, pose) : null;
    const posing = poseClip ? this.mixer.clipAction(poseClip) : null;
    if (posing) { posing.play(); this.mixer.setTime(0); }
    model.updateMatrixWorld(true);
    const box = new THREE.Box3().setFromObject(model, true);   // 뼈대 있는 모델도 지금 자세의 꼭짓점으로 잼
    if (posing) posing.stop();
    let k = e.mul || 1;
    const size = box.getSize(new THREE.Vector3()), center = box.getCenter(new THREE.Vector3());
    if (!box.isEmpty()) {
      if (e.native) k = 1;   // 손잡이 원점으로 만든 장비 — 크기·원점을 그대로 (Models.Spawn)
      else if (e.width > 0) k = e.width * (e.mul || 1) / Math.max(1e-5, Math.max(size.x, size.z));
      else if (e.height > 0) k = e.height * (e.mul || 1) / Math.max(1e-5, size.y);
      model.scale.multiplyScalar(k);
      if (e.native) model.position.set(0, -box.min.y, 0);   // 단독으로 볼 때만: 바닥에 닿게
      else model.position.set(-center.x * k, -box.min.y * k, -center.z * k);
    }
    this.placed = { k, size: size.clone().multiplyScalar(k), raw: size.clone() };
    return this;
  }

  /** 재질 손질 + 툰 준비. — Models.FixMaterials, Toon.Apply */
  prepare(root, category, actor) {
    const view = this.view;
    root.traverse(o => {
      if (!o.isMesh) return;
      o.castShadow = true; o.receiveShadow = true; o.frustumCulled = false;
      const src = Array.isArray(o.material) ? o.material[0] : o.material;
      if (!src) return;
      const m = src.clone();
      if ("metalness" in m) m.metalness = 0;        // glTF 기본값이 금속이면 검게 나옴
      if ("roughness" in m) m.roughness = 0.92;
      if (category === "environment" && m.name.includes("TwistedTree") && m.name.includes("Leaves")) {
        // 굽은 나무·덤불의 빨간 단풍 잎 → 흰 바탕 잎 텍스처에 짙은 초록
        const t = view.leafTexture();
        if (t) { if (m.map) { t.wrapS = m.map.wrapS; t.wrapT = m.map.wrapT; } m.map = t; }
        m.color.copy(srgb(0.36, 0.55, 0.24));
      }
      if (m.name.startsWith("HairMat") && !m.map) {   // 새 기본 몸 머리카락: 꼭짓점 색이라 툰에선 흰색 → 갈색
        const c = m.color.getRGB({}, THREE.SRGBColorSpace);
        if (c.r > 0.9) m.color.copy(srgb(0.29, 0.19, 0.13));
      }
      if (category === "creatures" && m.color && !/^Beast_/.test(m.name || "")) {      // 회색에 가까운 색을 섬 분위기에 맞게 채도·밝기 올림 (들짐승 Beast_* 재질은 제 색 그대로)
        const c = m.color.getRGB({}, THREE.SRGBColorSpace);
        const [h, s, v] = rgbToHsv(c.r, c.g, c.b);
        if (v > 0.1 && v < 0.8) {
          const [r, g, b] = hsvToRgb(h, Math.min(1, Math.max(0, s * 2.2 + 0.1)), Math.min(1, v * 1.4));
          m.color.copy(srgb(r, g, b));
        }
      }
      if (this.tint && m.color) {   // 종 색: 유니티는 화면에 보이는 값(sRGB)끼리 곱한다 (Toon.Tint)
        const c = m.color.getRGB({}, THREE.SRGBColorSpace);
        m.color.copy(srgb(c.r * this.tint[0], c.g * this.tint[1], c.b * this.tint[2]));
      }
      const g = o.geometry;
      if (!g.attributes.normal) g.computeVertexNormals();
      if (!g.userData.hzGroups) {   // 같은 면을 [툰, 외곽선] 두 재질로 두 번 그리기 위한 묶음 (재질이 하나일 땐 무시됨)
        const n = g.index ? g.index.count : g.attributes.position.count;
        g.clearGroups(); g.addGroup(0, n, 0); g.addGroup(0, n, 1);
        g.userData.hzGroups = true;
      }
      const toon = makeToon(m);
      o.userData.std = m;
      o.userData.toon = toon;
      o.userData.actor = actor;
      this.toonable.push(o);
      view.applyToonTo(o);
    });
  }

  dispose() {
    if (this.mixer) this.mixer.stopAllAction();
    this.holder.removeFromParent();
    for (const o of this.toonable) {
      o.userData.std?.dispose();
      if (o.userData.toon) for (const m of o.userData.toon) m?.dispose();
    }
  }

  // ───── 동작 (유니티 Legacy Animation 의 CrossFade 를 흉내)
  action(clip) { return this.mixer.clipAction(clip); }
  isPlaying(name) { return !!this.current && this.current.getClip().name === name && this.current.isRunning(); }
  crossFade(clip, fade, { once = false, clamp = false, speed = 1, restart = false } = {}) {
    const a = this.action(clip);
    a.setLoop(once || clamp ? THREE.LoopOnce : THREE.LoopRepeat, Infinity);
    a.clampWhenFinished = true;
    a.timeScale = speed;
    if (this.current === a && a.isRunning() && !restart) return a;
    if (this.current && this.current !== a) this.current.fadeOut(fade);
    a.reset(); a.setEffectiveWeight(1); a.fadeIn(fade); a.play();
    this.current = a;
    return a;
  }
  /** 반복 동작 (한 번 동작이 끝나면 이걸로 돌아감). — CharacterView.Loop */
  loop(name, speed = 1) {
    const clip = findClip(this.clips, name);
    if (!clip) return false;
    this.action(clip).timeScale = speed;
    if (this.loopName === clip.name && this.t < this.oneShotUntil) return true;
    if (this.loopName !== clip.name || !this.isPlaying(clip.name)) {
      this.loopName = clip.name;
      if (this.t >= this.oneShotUntil) this.crossFade(clip, 0.15, { speed });
    }
    return true;
  }
  /** 한 번 동작. 걸리는 시간(초). — CharacterView.OneShot */
  oneShot(name, speed = 1, clamp = false) {
    const clip = findClip(this.clips, name);
    if (!clip) return 0;
    this.crossFade(clip, 0.06, { once: true, clamp, speed, restart: true });
    const dur = clip.duration / Math.max(0.01, speed);
    this.oneShotUntil = clamp ? Infinity : this.t + dur * 0.92;
    return dur;
  }
  get busy() { return this.t < this.oneShotUntil; }
  /** 고른 동작 하나를 그대로 되풀이해서 본다 (동작 둘러보기). */
  preview(clip, speed = 1, loop = true) {
    this.loopName = null; this.oneShotUntil = 0; this.previewing = true;
    this.crossFade(clip, 0.1, { once: !loop, speed, restart: true });
  }

  update(dt) {
    this.t += dt;
    this.tickRoll();
    if (this.mixer) this.mixer.update(dt);
    if (!this.previewing && this.loopName && this.t >= this.oneShotUntil && !this.isPlaying(this.loopName)) {
      const clip = this.clips.find(c => c.name === this.loopName);
      if (clip) this.crossFade(clip, 0.12, { speed: this.action(clip).timeScale });
    }
    this.relaxArms(dt);
    this.placeShield(dt);
  }

  /**
   * 팔 내리기 — CharacterView.LateUpdate·Lower.
   * 동작은 어깨가 넓은 몸에 맞춰 팔을 옆으로 벌리고 있어서, 서기·걷기·달리기일 때만 위팔을 아래로 armRelax 도까지 내린다.
   */
  relaxArms(dt) {
    if (!(this.armRelax > 0) || !this.mixer || !this.model) return;
    if (this.arms === null) {
      const f = n => findNode(this.model, n);
      const l = f("upperarm.l"), fl = f("lowerarm.l"), r = f("upperarm.r"), fr = f("lowerarm.r");
      this.arms = l && r && fl && fr ? [{ upper: l, fore: fl, anim: new THREE.Quaternion(), out: null }, { upper: r, fore: fr, anim: new THREE.Quaternion(), out: null }] : false;
    }
    if (!this.arms) return;
    const name = this.previewing ? (this.current ? this.current.getClip().name : "") : (this.loopName || "");
    const loco = (this.previewing || this.t >= this.oneShotUntil) && !this.roll && /Idle|Walking|Running/.test(name);
    const step = dt * 7, goalW = loco ? 1 : 0;
    this.armWeight += Math.max(-step, Math.min(step, goalW - this.armWeight));
    for (const a of this.arms) {
      // 동작이 이번 장에 뼈를 다시 쓰지 않았으면(멈춤) 지난번에 내린 값이 남아 있다 — 내리기 전 값으로 되돌리고 시작
      if (a.out && a.upper.quaternion.equals(a.out)) a.upper.quaternion.copy(a.anim); else a.anim.copy(a.upper.quaternion);
    }
    if (this.armWeight <= 0.001) { for (const a of this.arms) a.out = null; return; }
    this.holder.updateMatrixWorld(true);
    const root = _v1.setFromMatrixPosition(this.holder.matrixWorld);
    const right = _v2.setFromMatrixColumn(this.holder.matrixWorld, 0).normalize(), up = _v3.setFromMatrixColumn(this.holder.matrixWorld, 1).normalize();
    for (const a of this.arms) {
      const pu = _v4.setFromMatrixPosition(a.upper.matrixWorld), dir = _v5.setFromMatrixPosition(a.fore.matrixWorld).sub(pu);
      if (dir.lengthSq() < 1e-6) continue;
      dir.normalize();
      // 목표: 거의 아래, 몸을 파고들지 않게 살짝 바깥 (바깥 = 그 어깨가 있는 쪽)
      const side = Math.sign(_v6.copy(pu).sub(root).dot(right)) || 1;
      const goal = _v6.copy(up).multiplyScalar(-1).addScaledVector(right, side * 0.22).normalize();
      const max = this.armRelax * D2R * this.armWeight, ang = dir.angleTo(goal);
      const to = ang <= max ? goal : _v7.copy(dir).applyAxisAngle(_v8.crossVectors(dir, goal).normalize(), max);
      const turn = _q1.setFromUnitVectors(dir, to);
      const world = a.upper.getWorldQuaternion(_q2).premultiply(turn);
      const parent = a.upper.parent.getWorldQuaternion(_q3).invert();
      a.upper.quaternion.copy(parent.multiply(world));
      a.out = (a.out || new THREE.Quaternion()).copy(a.upper.quaternion);
    }
  }

  /**
   * 보이는 왼팔이 뼈에서 어디에 있나 — CharacterView.MeasureArm.
   * 아래팔 뼈·손 뼈에 주로 묶인 몸 꼭짓점의 가운데(아래팔 뼈 기준, 묶은 자세)와 팔뚝 굵기. 입은 방어구는 세지 않는다.
   */
  measureArm(fore) {
    const pts = [], foreMid = new THREE.Vector3(), handMid = new THREE.Vector3(), v = new THREE.Vector3(), m = new THREE.Matrix4();
    let hands = 0;
    const worn = o => { for (const k of ["head", "body"]) { const part = this.parts[k]; for (let q = o; part && q; q = q.parent) if (q === part) return true; } return false; };
    this.model.traverse(o => {
      if (!o.isSkinnedMesh || worn(o)) return;
      const bones = o.skeleton.bones, fi = bones.indexOf(fore), hi = bones.findIndex(b => b && orig(b) === "hand.l");
      const g = o.geometry, pos = g.attributes.position, si = g.attributes.skinIndex, sw = g.attributes.skinWeight;
      if (fi < 0 || !pos || !si || !sw) return;
      m.multiplyMatrices(o.skeleton.boneInverses[fi], o.bindMatrix);
      for (let i = 0; i < pos.count; i++) {
        let best = 0, bone = -1;
        for (let k = 0; k < 4; k++) { const w = sw.getComponent(i, k); if (w > best) { best = w; bone = si.getComponent(i, k); } }
        if (best < 0.5 || (bone !== fi && bone !== hi)) continue;
        v.fromBufferAttribute(pos, i).applyMatrix4(m);
        if (bone === fi) { pts.push(v.clone()); foreMid.add(v); } else { handMid.add(v); hands++; }
      }
    });
    if (pts.length < 8 || hands < 4) return null;
    foreMid.divideScalar(pts.length); handMid.divideScalar(hands);
    let radius = 0;
    for (const q of pts) radius += Math.hypot(q.x - foreMid.x, q.z - foreMid.z);
    return { fore: foreMid, radius: radius / pts.length, hand: handMid };
  }
  /** 방패를 팔뚝 자리 ↔ 막기 자리 사이에 놓는다 (막는 동작 Block* 에서는 주먹 앞으로) — CharacterView.PlaceShield */
  placeShield(dt) {
    const made = this.parts.shield, f = this.shieldFit;
    if (!made || !f) return;
    const name = this.current ? this.current.getClip().name : "";
    const goal = !this.roll && /^Block/.test(name) ? 1 : 0, step = dt > 0 ? dt * 9 : 1;
    this.raise = (this.raise || 0) + Math.max(-step, Math.min(step, goal - (this.raise || 0)));
    const e = this.raise * this.raise * (3 - 2 * this.raise);
    made.position.lerpVectors(f.strapPos, f.raisePos, e);
    made.quaternion.slerpQuaternions(f.strapRot, f.raiseRot, e);
  }

  // ───── 사람형 몸: 손에 든 무기·방패·입는 방어구 (CharacterView)
  /** 원래 붙어 있는 방패·술잔·도끼를 숨기고 오른손 무기 자리를 만든다. — Init, BuildMount */
  initCharacter(hiddenParts) {
    for (const p of hiddenParts) { const n = findNode(this.model, p); if (n) n.visible = false; }
    const axe = findNode(this.model, "1H_Axe");
    if (axe) {
      this.mount = new THREE.Group();
      this.mount.name = "WeaponMount";
      this.mount.position.copy(axe.position); this.mount.quaternion.copy(axe.quaternion); this.mount.scale.copy(axe.scale);
      axe.parent.add(this.mount);
      axe.visible = false;
    }
    this.isCharacter = true;
  }
  async spawnPart(id, parent) {   // Models.Spawn — 모양 그대로(원점·크기 안 바꿈)
    const e = this.view.entryOf("equipment." + id);
    if (!e || !e.url) return null;
    const gltf = await loadGltf(e.url);
    const made = cloneSkinned(gltf.scene);
    parent.add(made);
    this.prepare(made, "equipment", true);
    return made;
  }
  dropPart(slot) {
    const old = this.parts[slot];
    if (!old) return;
    old.traverse(o => { const i = this.toonable.indexOf(o); if (i >= 0) this.toonable.splice(i, 1); });
    old.removeFromParent();
    this.parts[slot] = null;
  }
  async setEquip(slot, id) {
    id = id || null;
    this.equip[slot] = id;
    this.dropPart(slot);
    this.messages = this.messages.filter(m => m.slot !== slot);
    if (slot === "head") this.showHair(true);
    if (!id) return;
    const say = text => { this.messages.push({ slot, text }); };
    if (slot === "weapon") {
      if (!this.mount) return say("이 몸에는 무기 자리(1H_Axe)가 없어 게임에서도 무기가 안 보여요");
      const made = await this.spawnPart(id, this.mount);
      if (!made) return say(`'${id}' 3D 모델이 없어요 — 게임에서는 임시 도형으로 나옵니다(여기엔 안 나옴)`);
      if (this.equip.weapon !== id) return void made.removeFromParent();
      made.rotation.set(0, Math.PI, 0);   // 원화 3D 장비는 날이 +X, KayKit 도끼는 −X → Y축 180°
      made.scale.setScalar(this.weaponScale);
      this.parts.weapon = made;
    } else if (slot === "shield") {
      // 방패는 팔뚝에 붙인다 (보드 w17) — CharacterView.ShowShield·MeasureArm 과 같은 방법
      const fore = findNode(this.model, "lowerarm.l");
      if (!fore) return say("이 몸에는 왼쪽 아래팔 뼈(lowerarm.l)가 없어 방패가 안 보여요");
      const made = await this.spawnPart(id, fore);
      if (!made) return say(`'${id}' 3D 모델이 없어요 — 게임에서는 임시 도형으로 나옵니다(여기엔 안 나옴)`);
      if (this.equip.shield !== id) return void made.removeFromParent();
      this.holder.updateMatrixWorld(true);
      const kit = findNode(this.model, "Barbarian_Round_Shield"), hand = findNode(this.model, "handslot.l");
      const foreScale = Math.max(1e-4, fore.getWorldScale(_v1).y);
      made.scale.setScalar((kit || hand || fore).getWorldScale(_v2).y / foreScale);
      const perMeter = Math.max(1e-4, this.holder.getWorldScale(_v2).y) / foreScale;   // 아래팔 뼈 기준 길이 ← 몸 크기 1일 때의 m
      const wrist = findNode(fore, "wrist.l");
      const foreLen = wrist ? wrist.position.length() : 0.27 * perMeter;
      let fit = this.measureArm(fore);
      if (!fit) fit = { fore: new THREE.Vector3(0, foreLen * 0.6, 0), radius: 0.045 * perMeter, hand: new THREE.Vector3(0, foreLen + 0.12 * perMeter, 0) };
      // 유니티는 glTF 를 X 를 뒤집어 들여온다 → 뼈 기준 방향 (0.59, 0, 0.81) 은 여기서 (−0.59, 0, 0.81)
      const out = new THREE.Vector3(-0.59, 0, 0.81).normalize();
      const basis = (z, y) => {   // 방패 앞면(+Z) → z, 그림의 위(+Y) → y
        const x = new THREE.Vector3().crossVectors(y, z).normalize(), yy = new THREE.Vector3().crossVectors(z, x);
        return new THREE.Quaternion().setFromRotationMatrix(new THREE.Matrix4().makeBasis(x, yy, z));
      };
      this.shieldFit = {
        strapPos: fit.fore.clone().addScaledVector(out, fit.radius + 0.01 * perMeter), strapRot: basis(out, new THREE.Vector3(0, -1, 0)),
        raisePos: fit.hand.clone().add(new THREE.Vector3(0, 0.03 * perMeter, 0)), raiseRot: basis(new THREE.Vector3(0, 1, 0), new THREE.Vector3(0, 0, 1)),
      };
      this.parts.shield = made;
      this.placeShield(0);
    } else {
      // 입는 방어구: 메시가 가리키는 뼈를 이름으로 내 몸 뼈에 다시 묶는다 → 몸과 똑같이 움직인다 (Wear)
      const e = this.view.entryOf("equipment." + id);
      if (!e || !e.url) return say(`'${id}' 3D 모델이 없어요 — 게임에서는 맨몸(능력치만 적용)`);
      const gltf = await loadGltf(e.url);
      if (this.equip[slot] !== id) return;
      const bones = new Map();
      this.model.traverse(o => { if (!bones.has(orig(o))) bones.set(orig(o), o); });
      const made = cloneSkinned(gltf.scene);
      const holder = new THREE.Group();
      holder.name = (slot === "head" ? "Helmet_" : "Armor_") + id;
      made.updateMatrixWorld(true);
      const skins = [];
      made.traverse(o => { if (o.isSkinnedMesh) skins.push(o); });
      for (const sm of skins) {
        const dst = sm.skeleton.bones.map(b => bones.get(orig(b)));
        const missing = sm.skeleton.bones.filter((b, i) => !dst[i]).map(orig);
        if (missing.length) { say(`${id}/${orig(sm)}: 몸에 없는 뼈(${missing.slice(0, 4).join(", ")}${missing.length > 4 ? "…" : ""})가 있어 입히지 못함 — 게임에서도 안 보여요`); continue; }
        sm.bind(new THREE.Skeleton(dst, sm.skeleton.boneInverses.map(m => m.clone())), new THREE.Matrix4());
        holder.add(sm);
      }
      if (!holder.children.length) { if (!skins.length) say(`${id}: 뼈대에 묶인 메시가 없어 입히지 못함`); return; }
      this.model.add(holder);
      this.prepare(holder, "equipment", true);
      this.parts[slot] = holder;
      if (slot === "head") this.showHair(false);   // 투구를 쓰면 머리카락이 뚫고 나오지 않게
    }
  }
  showHair(on) { const h = findNode(this.model, "Hair"); if (h) h.visible = on; }

  /** 구르기: 웅크린 자세로 몸을 조금 작게 말고 몸 한가운데를 축으로 앞으로 한 바퀴. — PlayRoll, TickRoll */
  playRoll(duration) {
    const body = this.model;
    if (!this.rollBase) {
      let top = 0;
      const box = new THREE.Box3();
      body.traverse(o => { if (o.isSkinnedMesh && o.visible) { box.setFromObject(o, true); top = Math.max(top, box.max.y - this.holder.getWorldPosition(new THREE.Vector3()).y); } });
      const sy = this.holder.getWorldScale(new THREE.Vector3()).y;
      this.rollBase = { pos: body.position.clone(), quat: body.quaternion.clone(), scale: body.scale.clone(), height: top > 0.1 ? top / Math.max(1e-4, sy) : 1.9 };
    }
    this.roll = { start: this.t, dur: Math.max(0.1, duration) };
    const clip = findClip(this.clips, "Jump_Idle");
    if (clip) this.crossFade(clip, 0.05, { speed: 1 });
    this.oneShotUntil = this.t + this.roll.dur;
  }
  tickRoll() {
    if (!this.roll) return;
    const b = this.rollBase, body = this.model, t = (this.t - this.roll.start) / this.roll.dur;
    if (t >= 1) { this.roll = null; body.position.copy(b.pos); body.quaternion.copy(b.quat); body.scale.copy(b.scale); return; }
    const e = t * t * (3 - 2 * t), tuck = 1 - 0.25 * Math.sin(Math.PI * t);
    const spin = new THREE.Quaternion().setFromAxisAngle(new THREE.Vector3(1, 0, 0), 2 * Math.PI * e);
    const pivot = new THREE.Vector3(0, b.height * 0.5 * tuck, 0);
    body.scale.copy(b.scale).multiplyScalar(tuck);
    body.position.copy(b.pos).multiplyScalar(tuck).sub(pivot).applyQuaternion(spin).add(pivot);
    body.quaternion.copy(spin).multiply(b.quat);
  }
}

// ───────────────────────── 탭 전체
export function mount(host, ctx) { return new Viewer(host, ctx); }

class Viewer {
  constructor(host, ctx) {
    this.host = host;
    this.ctx = ctx || {};
    this.opt = Object.assign({ mode: "game", view: -1, aspect: "pc", toon: "actors", hero: false, grid: false, src: "self", sel: "" },
      this.store("pi-mv-opt") || {});
    this.info = null; this.entries = new Map(); this.drops = new Map();
    this.actor = null; this.heroRef = null; this.solo = false;
    this.keys = new Set(); this.control = false; this.yaw = 160; this.combo = 0;
    this.speed = 1; this.paused = false; this.visible = false; this.loadSeq = 0; this.infoSeq = 0;
    this.focus = new THREE.Vector3(); this.pos = new THREE.Vector3();
    this.buildDom();
    this.buildScene();
    this.bind();
    this.reload(true);
  }
  store(key, val) { try { if (val === undefined) return JSON.parse(localStorage.getItem(key) || "null"); localStorage.setItem(key, JSON.stringify(val)); } catch (e) { return null; } }
  saveOpt() { this.store("pi-mv-opt", this.opt); }
  isActorCategory(c) { return c === "characters" || c === "creatures" || c === "equipment"; }   // Toon.IsActorCategory

  // ───── 화면 뼈대
  buildDom() {
    const seg = (id, items) => `<span class="seg" id="${id}">${items.map(([v, t, tip]) => `<button type="button" data-v="${v}"${tip ? ` title="${esc(tip)}"` : ""}>${t}</button>`).join("")}</span>`;
    this.host.innerHTML = `
<div class="mv">
  <aside class="mv-list">
    <div class="mv-src">
      <label for="mvSrc">모델을 읽는 폴더</label>
      <div class="mv-srcrow"><select id="mvSrc"></select><button type="button" class="btn" id="mvReload" title="목록·파일 다시 읽기">↻</button></div>
    </div>
    <input type="search" id="mvQ" placeholder="이름·id 검색" autocomplete="off">
    <div class="mv-items" id="mvItems"></div>
    <div class="mv-drop" id="mvDrop">방금 뽑은 <b>.glb</b> 파일을 여기에 끌어다 놓거나 <button type="button" class="btn" id="mvPick">파일 고르기</button><input type="file" id="mvFile" accept=".glb" hidden>
      <small>목록에 넣기 전에 먼저 볼 수 있어요. 파일은 이 브라우저에서만 열립니다.</small></div>
  </aside>
  <section class="mv-main">
    <div class="mv-bar">
      <label>보기 ${seg("mvMode", [["game", "게임 화면", "게임과 같은 카메라 각도·거리"], ["orbit", "가까이", "끌어서 돌리고 휠로 당겨 자세히 보기"]])}</label>
      <label id="mvViewWrap">카메라 ${seg("mvView", [])}</label>
      <label>화면 ${seg("mvAspect", Object.entries(ASPECTS).map(([k, a]) => [k, a.label]))}</label>
      <label>툰 ${seg("mvToon", [["off", "끔"], ["actors", "게임 기본", "캐릭터·몬스터·장비만 툰 + 외곽선 (게임 기본값)"], ["all", "전부", "배경·건물까지 툰 (비교 실험용)"]])}</label>
      <label>지역 <select id="mvRegion" title="지역마다 다른 밝기·안개색 (game_data.json 의 Regions)"></select></label>
      <label class="chk"><input type="checkbox" id="mvHero"> 주인공 옆에 세우기</label>
      <label class="chk"><input type="checkbox" id="mvGrid"> 1m 눈금</label>
    </div>
    <div class="mv-stagewrap" id="mvWrap">
      <div class="mv-stage" id="mvStage" tabindex="0">
        <div class="mv-vig"></div>
        <div class="mv-hud" id="mvHud"></div>
        <div class="mv-msg" id="mvMsg" hidden></div>
      </div>
    </div>
    <div class="mv-panel" id="mvPlay"></div>
    <div class="mv-panel" id="mvEquip" hidden></div>
    <p class="mv-note">게임의 크기 맞춤·카메라·해·툰 공식을 옮겨 그린 화면입니다. 빛 번짐·색 보정 같은 후처리는 간단히만 흉내 내서 실제 게임과 색감이 조금 다를 수 있어요.</p>
  </section>
  <aside class="mv-info" id="mvInfo"></aside>
</div>`;
    this.stage = $("#mvStage", this.host);
  }

  buildScene() {
    const r = this.renderer = new THREE.WebGLRenderer({ antialias: true, preserveDrawingBuffer: true });
    r.outputColorSpace = THREE.SRGBColorSpace;
    r.toneMapping = THREE.ACESFilmicToneMapping;
    r.toneMappingExposure = 0.6 * Math.pow(2, LOOK.exposureEV);   // three 의 ACES 는 1/0.6 을 미리 곱한다 — 그만큼 되돌리고 게임의 노출 +0.35
    r.shadowMap.enabled = true;
    r.shadowMap.type = THREE.PCFSoftShadowMap;
    r.setPixelRatio(Math.min(2, window.devicePixelRatio || 1));
    this.stage.prepend(r.domElement);
    $(".mv-vig", this.host).style.background = `radial-gradient(ellipse at center, transparent 55%, rgba(0,0,0,${LOOK.vignette}) 100%)`;

    const scene = this.scene = new THREE.Scene();
    scene.background = new THREE.Color(LOOK.fog);
    scene.fog = new THREE.Fog(LOOK.fog, LOOK.fogStart, LOOK.fogEnd);
    // 주변광: 유니티 3색(하늘·수평·땅). 보통 재질에는 반구광(하늘·땅)으로, 툰 재질은 셰이더가 3색을 직접 씀
    this.hemi = new THREE.HemisphereLight(LOOK.ambSky, LOOK.ambGround, Math.PI);
    scene.add(this.hemi);
    const sun = this.sun = new THREE.DirectionalLight(LOOK.sunColor, LOOK.sunIntensity * Math.PI);
    sun.castShadow = true;
    sun.shadow.mapSize.set(2048, 2048);
    sun.shadow.intensity = LOOK.shadowStrength;
    sun.shadow.bias = -0.0004; sun.shadow.normalBias = 0.03;
    scene.add(sun, sun.target);
    // 해 방향: 유니티 Euler(47, −38, 0) 의 앞쪽, X 부호만 바꿈
    const p = LOOK.sunPitch * D2R, y = LOOK.sunYaw * D2R;
    this.sunDir = new THREE.Vector3(-Math.cos(p) * Math.sin(y), -Math.sin(p), Math.cos(p) * Math.cos(y));

    const ground = new THREE.Mesh(new THREE.CircleGeometry(140, 64), new THREE.MeshStandardMaterial({ color: LOOK.grass, roughness: 1, metalness: 0 }));
    ground.rotation.x = -Math.PI / 2; ground.receiveShadow = true;
    scene.add(ground);
    this.ground = ground;
    this.grid = new THREE.GridHelper(40, 40, 0x24301a, 0x4a6030);
    this.grid.position.y = 0.01; this.grid.material.transparent = true; this.grid.material.opacity = 0.3; this.grid.visible = false;
    scene.add(this.grid);

    this.camera = new THREE.PerspectiveCamera(30, 16 / 9, 0.5, 260);
    this.orbit = new OrbitControls(this.camera, r.domElement);
    this.orbit.enabled = false; this.orbit.enableDamping = true; this.orbit.maxPolarAngle = Math.PI * 0.495;
    this.clock = new THREE.Clock();
    this.ro = new ResizeObserver(() => this.resize());
    this.ro.observe($("#mvWrap", this.host));
    const tick = () => { this.raf = requestAnimationFrame(tick); if (this.visible) this.frame(); };
    tick();
  }

  leafTexture() {
    if (this.leafTex === undefined) {
      this.leafTex = texLoader.load(this.fileUrl("models/environment/textures/Leaves_TwistedTree.png"));
      this.leafTex.flipY = false; this.leafTex.colorSpace = THREE.SRGBColorSpace;
    }
    return this.leafTex;
  }

  // ───── 자료 읽기
  fileUrl(rel) { return `/mv/file/${encodeURIComponent(this.opt.src)}/${rel.split("/").map(encodeURIComponent).join("/")}`; }
  async reload(first) {
    try {
      const s = await (await fetch("/api/mv/sources")).json();
      this.sources = s.sources || [];
      if (!this.sources.some(x => x.key === this.opt.src)) this.opt.src = "self";
      const sel = $("#mvSrc", this.host);
      sel.innerHTML = this.sources.map(x => `<option value="${esc(x.key)}">${esc(x.label)}</option>`).join("");
      sel.value = this.opt.src;
      const res = await fetch("/api/mv/info?src=" + encodeURIComponent(this.opt.src));
      const info = await res.json();
      if (!info.ok) throw new Error(info.error || "모델 목록을 못 읽었어요");
      this.info = info; this.sig = info.sig;
      gltfCache.clear(); this.leafTex = undefined;
      loadToonValues(info.game.toon);
      this.views = (info.game.camera.views && info.game.camera.views.length) ? info.game.camera.views : DEFAULT_VIEWS;
      if (this.opt.view < 0 || this.opt.view >= this.views.length) this.opt.view = Math.min(this.views.length - 1, info.game.camera.default ?? 1);
      this.buildEntries();
      this.renderBar(); this.renderList();
      const want = this.entries.has(this.opt.sel) ? this.opt.sel : this.entries.has(info.game.player_model) ? info.game.player_model : [...this.entries.keys()][0];
      if (first && this.pendingShow) { const id = this.pendingShow; this.pendingShow = null; this.select(this.entries.has(id) ? id : want); }
      else this.select(want);
    } catch (e) {
      this.message("3D 모델 탭을 열지 못했어요: " + e.message + " — 보드를 닫고 open_board.bat 으로 다시 열어 보세요.");
    }
  }
  /** 목록 한 줄 → 화면에 세우는 데 필요한 것. role = 게임에서 어떻게 쓰이는가. */
  buildEntries() {
    const g = this.info.game, entries = this.entries = new Map();
    this.items = new Map((g.items || []).map(i => [i.Id, i]));
    const speciesOfModel = new Map();
    for (const [name, sp] of Object.entries(g.species || {})) speciesOfModel.set(sp.model, Object.assign({ name }, sp));
    for (const m of this.info.models) {
      const tail = m.id.slice(m.id.indexOf(".") + 1);
      const e = { key: m.id, id: m.id, tail, name: m.name_ko || tail, category: m.category, sub: m.sub || "", catalog: m, kind: "catalog",
        url: m.file ? this.fileUrl(m.file) + "?v=" + m.mtime : null, width: m.size_m?.width || 0, height: m.size_m?.height || 0, bytes: m.bytes, mtime: m.mtime };
      if (m.category === "characters") e.role = "character";
      else if (m.category === "creatures") {
        const sp = speciesOfModel.get(m.id);
        e.species = sp || null;
        e.role = sp && sp.humanoid ? "humanoid" : (m.rigged ? "creature" : "static");
        // 같은 모델을 쓰는 종들 (크기 배수·색이 다른 변종)
        e.variants = (g.creatures || []).filter(c => sp && (c.Model || c.Species) === sp.name)
          .map(c => ({ name: c.Name || c.Species, scale: c.Scale || 1, tint: c.Tint || "", speed: c.Speed || 0 }));
      } else if (m.category === "equipment") {
        const it = this.items.get(tail);
        const slot = it?.Slot || (it?.Kind === "Tool" ? "Weapon" : "");
        e.role = slot === "Head" ? "head" : slot === "Body" ? "body" : slot === "Offhand" || tail.endsWith("_shield") ? "shield"
          : m.rigged ? (/helmet|hood|hat|cap/.test(tail) ? "head" : "body") : "weapon";
        e.itemName = it?.Name || "";
      } else e.role = "static";
      entries.set(e.key, e);
    }
    for (const f of this.info.loose || []) {
      const e = this.looseEntry("file:" + f.file, f.file.split("/").pop(), this.fileUrl(f.file) + "?v=" + f.mtime, f.file);
      e.bytes = f.bytes; e.mtime = f.mtime; e.kind = "loose";
      entries.set(e.key, e);
    }
    for (const e of this.drops.values()) entries.set(e.key, e);
  }
  looseEntry(key, name, url, path) {
    const seg = path.toLowerCase().split("/");
    const cat = ["characters", "creatures", "environment", "buildings", "equipment", "props"].find(c => seg.includes(c)) || (seg.includes("rigged") ? "characters" : "props");
    return { key, id: "", tail: name.replace(/\.(glb|gltf)$/i, ""), name, category: cat, sub: "", url, width: 0, height: 0, role: "auto", path, kind: "loose" };
  }
  entryOf(id) { return this.entries.get(id) || null; }

  // ───── 위쪽 단추 줄
  renderBar() {
    $("#mvView", this.host).innerHTML = this.views.map((v, i) => `<button type="button" data-v="${i}" title="${v.pitch}° · ${v.distance}m">${esc(v.name)}</button>`).join("");
    const mark = (id, val) => { for (const b of this.host.querySelectorAll(`#${id} button`)) b.classList.toggle("on", b.dataset.v === String(val)); };
    mark("mvMode", this.opt.mode); mark("mvView", this.opt.view); mark("mvAspect", this.opt.aspect); mark("mvToon", this.opt.toon);
    $("#mvViewWrap", this.host).classList.toggle("off", this.opt.mode !== "game");
    $("#mvHero", this.host).checked = !!this.opt.hero; $("#mvGrid", this.host).checked = !!this.opt.grid;
    this.grid.visible = !!this.opt.grid;
    const regions = this.info?.game.regions || [], rs = $("#mvRegion", this.host);
    rs.innerHTML = regions.map(r => `<option value="${esc(r.Id)}">${esc(r.Name || r.Id)}</option>`).join("") || `<option value="">기본</option>`;
    if (!regions.some(r => r.Id === this.opt.region)) this.opt.region = regions[0]?.Id || "";
    rs.value = this.opt.region;
    this.applyRegion();
  }
  /** 지금 고른 지역의 화면 값 표(야외 지역만). 던전·표에 없는 지역·옛 브랜치는 null. — RegionLook.For */
  regionLook() {
    const g = this.info?.game, r = (g?.regions || []).find(x => x.Id === this.opt.region);
    const looks = g?.region_looks;
    if (!r || r.Dungeon || !looks || !looks.table[r.Id]) return null;
    return Object.assign({}, looks.default, looks.table[r.Id]);
  }
  /** 풀·나무·돌 모델에 곱하는 지역 색 [r, g, b] (없으면 null). — RegionLook.TintOf */
  regionTint(e) {
    const look = this.regionLook();
    if (!look || !e || e.category !== "environment") return null;
    const m = e.id || e.tail || "";
    if (/vent|lava/.test(m)) return null;
    const c = /tree/.test(m) ? look.trees : /pebble|rock|boulder|ore/.test(m) ? look.stones : look.plants;
    return c && c[0].toUpperCase() !== "FFFFFF" ? hexRgb(c[0]).map(x => x * c[1]) : null;
  }
  /** 지역 밝기·안개·해·주변광·노출. — Look.Setup(region) + RegionLook.Apply */
  applyRegion() {
    const r = (this.info?.game.regions || []).find(x => x.Id === this.opt.region) || {};
    const look = this.look = this.regionLook();
    const col = (c, d) => c ? hex(c[0]).multiplyScalar(c[1]) : d.clone();
    let light = r.Light > 0 ? r.Light : 1, amb = r.Light > 0 ? r.Light + (1 - r.Light) * 0.3 : 1;
    let fog = hex(r.Fog || LOOK.fog), sky = LOOK.ambSky, eq = LOOK.ambEquator, gr = LOOK.ambGround;
    let sunColor = new THREE.Color(LOOK.sunColor), sunI = LOOK.sunIntensity * light, shadow = LOOK.shadowStrength, ev = LOOK.exposureEV;
    let ground = new THREE.Color(r.Dungeon ? "#5a5957" : LOOK.grass);   // 던전 바닥은 게임 타일 대신 회색으로만
    if (look) {   // 야외 지역: 표 값으로 덮어씀 (지역의 Light·Fog 는 안 씀)
      amb = 1;
      fog = col(look.fog, hex(LOOK.fog)); sky = col(look.amb_sky, LOOK.ambSky); eq = col(look.amb_equator, LOOK.ambEquator); gr = col(look.amb_ground, LOOK.ambGround);
      sunColor = col(look.sun, sunColor); sunI = look.sun_intensity ?? LOOK.sunIntensity; shadow = look.shadow ?? shadow; ev = look.exposure ?? ev;
      // 땅: 게임 사진에 맞춘 풀밭 색에, 이 지역 풀 색이 기준 풀 색과 다른 만큼을 곱한다
      const base = this.info.game.region_looks.default.grass, mine = look.grass;
      if (base && mine) { const a = hexRgb(base[0]), b = hexRgb(mine[0]), c = hexRgb(LOOK.grass.slice(1)); ground = srgb(c[0] * b[0] / a[0], c[1] * b[1] / a[1], c[2] * b[2] / a[2]); }
    }
    this.scene.background.copy(fog); this.scene.fog.color.copy(fog);
    if (!look) { this.scene.fog.near = LOOK.fogStart; this.scene.fog.far = LOOK.fogEnd; }
    this.sun.color.copy(sunColor); this.sun.intensity = sunI * Math.PI; this.sun.shadow.intensity = shadow;
    this.hemi.color.copy(sky); this.hemi.groundColor.copy(gr); this.hemi.intensity = Math.PI * amb;
    TOON.ambSky.value.copy(sky).multiplyScalar(amb); TOON.ambEquator.value.copy(eq).multiplyScalar(amb); TOON.ambGround.value.copy(gr).multiplyScalar(amb);
    this.renderer.toneMappingExposure = 0.6 * Math.pow(2, ev);
    this.ground.material.color.copy(ground);
  }
  bind() {
    const h = this.host;
    const segClick = (id, fn) => $("#" + id, h).addEventListener("click", ev => { const b = ev.target.closest("button[data-v]"); if (b) { fn(b.dataset.v); this.saveOpt(); this.renderBar(); } });
    segClick("mvMode", v => { this.opt.mode = v; this.setMode(); });
    segClick("mvView", v => { this.opt.view = Number(v); });
    segClick("mvAspect", v => { this.opt.aspect = v; this.resize(); });
    segClick("mvToon", v => { this.opt.toon = v; for (const a of this.actors()) for (const o of a.toonable) this.applyToonTo(o); });
    $("#mvHero", h).addEventListener("change", ev => { this.opt.hero = ev.target.checked; this.saveOpt(); this.updateHeroRef(); });
    $("#mvGrid", h).addEventListener("change", ev => { this.opt.grid = ev.target.checked; this.saveOpt(); this.renderBar(); });
    $("#mvRegion", h).addEventListener("change", ev => {
      const before = JSON.stringify(this.regionTint(this.sel));
      this.opt.region = ev.target.value; this.saveOpt(); this.applyRegion();
      if (this.sel && JSON.stringify(this.regionTint(this.sel)) !== before) this.select(this.opt.sel);   // 풀·나무·돌은 지역 색이 곱해진다 — 다시 세움
    });
    $("#mvSrc", h).addEventListener("change", ev => { this.opt.src = ev.target.value; this.saveOpt(); this.reload(); });
    $("#mvReload", h).addEventListener("click", () => this.reload());
    $("#mvQ", h).addEventListener("input", () => this.renderList());
    $("#mvItems", h).addEventListener("click", ev => {
      const head = ev.target.closest(".mv-cat > button");
      if (head) { head.parentElement.classList.toggle("closed"); return; }
      const it = ev.target.closest("[data-key]");
      if (it) this.select(it.dataset.key);
    });
    // 파일 끌어다 놓기
    const drop = $("#mvDrop", h), file = $("#mvFile", h);
    $("#mvPick", h).addEventListener("click", () => file.click());
    file.addEventListener("change", () => { this.addDrops(file.files); file.value = ""; });
    for (const el of [drop, this.stage]) {
      el.addEventListener("dragover", ev => { ev.preventDefault(); el.classList.add("over"); });
      el.addEventListener("dragleave", () => el.classList.remove("over"));
      el.addEventListener("drop", ev => { ev.preventDefault(); el.classList.remove("over"); this.addDrops(ev.dataTransfer.files); });
    }
    // 게임 화면에서 끌면 모델을 돌린다 (게임은 카메라가 고정이고 캐릭터가 돈다)
    let drag = null;
    this.stage.addEventListener("pointerdown", ev => { this.stage.focus(); if (this.opt.mode === "game" && !this.control) drag = { x: ev.clientX, yaw: this.yaw }; });
    window.addEventListener("pointermove", ev => { if (drag) { this.yaw = drag.yaw - (ev.clientX - drag.x) * 0.6; } });
    window.addEventListener("pointerup", () => { drag = null; });
    // 직접 조종
    this.stage.addEventListener("keydown", ev => {
      if (!this.control) return;
      const k = ev.key.toLowerCase();
      if (["w", "a", "s", "d", "arrowup", "arrowdown", "arrowleft", "arrowright", "shift", " ", "j", "k"].includes(k)) ev.preventDefault();
      if (!ev.repeat) { if (k === " ") this.act("roll"); if (k === "j") this.act("attack"); }
      this.keys.add(k);
    });
    this.stage.addEventListener("keyup", ev => this.keys.delete(ev.key.toLowerCase()));
    this.stage.addEventListener("blur", () => this.keys.clear());
    $("#mvPlay", h).addEventListener("click", ev => {
      const b = ev.target.closest("button[data-act]");
      if (!b) return;
      if (b.dataset.act === "@pause") { this.paused = !this.paused; b.textContent = this.paused ? "계속" : "일시정지"; b.classList.toggle("on", this.paused); }
      else this.act(b.dataset.act);
    });
    $("#mvPlay", h).addEventListener("input", ev => this.onPlayInput(ev));
    $("#mvPlay", h).addEventListener("change", ev => this.onPlayInput(ev));
    $("#mvEquip", h).addEventListener("change", ev => this.onEquipInput(ev));
    $("#mvInfo", h).addEventListener("change", ev => this.onInfoInput(ev));
    $("#mvInfo", h).addEventListener("click", ev => { const b = ev.target.closest("button[data-go]"); if (b) this.select(b.dataset.go); });
  }
  addDrops(files) {
    let last = null;
    for (const f of files || []) {
      if (!/\.glb$/i.test(f.name)) { this.message(".glb 파일만 볼 수 있어요 (.gltf 는 딸린 파일이 필요해 폴더에 넣은 뒤 '다시 읽기')"); continue; }
      const key = "drop:" + f.name;
      const old = this.drops.get(key);
      if (old) URL.revokeObjectURL(old.url);
      const e = this.looseEntry(key, f.name, URL.createObjectURL(f), f.name);
      e.kind = "drop"; e.bytes = f.size; e.mtime = f.lastModified;
      this.drops.set(key, e); this.entries.set(key, e);
      last = key;
    }
    if (last) { this.renderList(); this.select(last); }
  }

  // ───── 왼쪽 목록
  renderList() {
    const q = $("#mvQ", this.host).value.trim().toLowerCase();
    const thumbs = (this.ctx.thumbs && this.ctx.thumbs()) || {};
    const cats = Object.assign({}, CAT_KO, this.info?.categories || {});
    const groups = new Map();
    const push = (k, e) => { if (!groups.has(k)) groups.set(k, []); groups.get(k).push(e); };
    for (const e of this.entries.values()) {
      if (e.hidden) continue;
      if (q && !(e.name + " " + e.key + " " + (e.itemName || "")).toLowerCase().includes(q)) continue;
      push(e.kind === "drop" ? "@drop" : e.kind === "loose" ? "@loose" : e.category, e);
    }
    const order = ["@drop", ...Object.keys(cats), "@loose"];
    const title = k => k === "@drop" ? "끌어다 놓은 파일" : k === "@loose" ? "목록에 없는 파일 (납품·시안)" : cats[k] || k;
    let html = "";
    for (const k of [...order, ...[...groups.keys()].filter(k => !order.includes(k))]) {
      const list = groups.get(k);
      if (!list) continue;
      const closed = !q && (k === "@loose" || k === "environment") && !list.some(e => e.key === this.opt.sel);
      html += `<section class="mv-cat${closed ? " closed" : ""}"><button type="button">${esc(title(k))} <span>${list.length}</span></button><div>` +
        list.map(e => {
          const th = e.id && thumbs[e.id] ? `<img src="/thumbs/${encodeURIComponent(e.id)}.png?v=${thumbs[e.id]}" alt="" loading="lazy">` : `<i></i>`;
          const sub = e.kind === "catalog" ? e.tail : (e.path || "").replace(/^ai3d\//, "art/ai3d/").replace(/^models\//, "Resources/Models/");
          return `<a class="mv-item${e.key === this.opt.sel ? " on" : ""}${e.url ? "" : " missing"}" data-key="${esc(e.key)}" title="${esc(e.key)}">${th}<span><b>${esc(e.name)}</b><small>${esc(sub)}</small></span></a>`;
        }).join("") + `</div></section>`;
    }
    $("#mvItems", this.host).innerHTML = html || `<p class="mv-empty">맞는 모델이 없어요</p>`;
  }

  // ───── 고르기 → 화면에 세우기
  message(text) { const m = $("#mvMsg", this.host); m.hidden = !text; m.textContent = text || ""; }
  actors() { return [this.actor, this.heroRef].filter(Boolean); }
  applyToonTo(o) {
    const on = this.opt.toon === "all" || (this.opt.toon === "actors" && o.userData.actor);
    const t = o.userData.toon;
    o.material = on && t ? (t[1] ? [t[0], t[1]] : [t[0]]) : o.userData.std;
  }
  show(id) { if (!this.info) { this.pendingShow = id; return; } if (this.entries.has(id)) this.select(id); }
  async select(key) {
    const e = this.entries.get(key);
    if (!e) return;
    this.opt.sel = key; this.saveOpt();
    for (const el of this.host.querySelectorAll(".mv-item")) el.classList.toggle("on", el.dataset.key === key);
    const on = this.host.querySelector(".mv-item.on");
    if (on) { on.closest(".mv-cat")?.classList.remove("closed"); on.scrollIntoView({ block: "nearest" }); }
    this.sel = e; this.solo = false; this.variant = 0; this.combo = 0;
    await this.build();
  }
  /** 고른 것을 게임에서 쓰이는 모습으로 세운다: 몸이면 그 몸, 장비면 주인공이 들거나 입은 모습. */
  async build() {
    const e = this.sel, seq = ++this.loadSeq, g = this.info.game;
    this.message(e.url ? "불러오는 중…" : "이 모델은 목록에는 있는데 파일이 없어요: " + (e.catalog?.path || ""));
    this.setControl(false);
    if (this.actor) { this.actor.dispose(); this.actor = null; }
    this.selStats = null; this.bodyEntry = null;
    this.renderPlay(); this.renderEquip(); this.renderInfo();
    if (!e.url) return;
    try {
      const gltf = await loadGltf(e.url);
      if (seq !== this.loadSeq) return;
      this.selStats = statsOf(gltf);
      let role = e.roleOverride || e.role;
      if (role === "auto") role = e.role = this.guessRole(e, this.selStats);
      const equipRole = ["weapon", "shield", "head", "body"].includes(role);
      let actor;
      if (equipRole && !this.solo) {
        // 장비: 주인공 몸에 들리거나 입힌 모습
        const body = this.entryOf(this.bodyKey && this.entries.has(this.bodyKey) ? this.bodyKey : g.player_model);
        if (!body || !body.url) throw new Error("주인공 몸(" + g.player_model + ") 파일이 없어 장비만 따로 보여 줍니다 — '장비만 보기'를 켜세요");
        this.bodyEntry = body;
        actor = await this.makeBody(body, "character");
        if (seq !== this.loadSeq) return actor.dispose();
        this.equipSel = Object.assign({ weapon: null, shield: null, head: null, body: null }, { [role]: e.tail });
        if (e.kind !== "catalog") this.entries.set("equipment." + e.tail, Object.assign({}, e, { key: "equipment." + e.tail, hidden: true }));
        await actor.setEquip(role, e.tail);
      } else if (role === "character" || role === "humanoid") {
        actor = await this.makeBody(e, role);
        if (seq !== this.loadSeq) return actor.dispose();
        const merc = (g.mercs || []).find(m => m.Model === e.id);
        const weapon = role === "humanoid" ? e.species?.weapon : merc?.Weapon;
        this.equipSel = { weapon: weapon || null, shield: null, head: null, body: null };
        if (weapon) await actor.setEquip("weapon", weapon);
      } else {
        const v = e.variants && e.variants[this.variant];
        const ent = Object.assign({}, e, { native: equipRole, width: e.sizeOverride || e.width, height: e.sizeOverride ? 0 : e.height });
        actor = new Actor(this, ent);
        if (v && v.tint) actor.tint = hexRgb(v.tint);
        else if (role === "static") actor.tint = this.regionTint(e);   // 야외 지역의 풀·나무·돌 색
        await actor.load(role === "creature" ? "idle" : null);
        if (v && v.scale !== 1) actor.holder.scale.multiplyScalar(v.scale);
      }
      if (seq !== this.loadSeq) return actor.dispose();
      this.actor = actor; this.role = role; this.equipRole = equipRole;
      this.scene.add(actor.holder);
      this.pos.set(0, 0, 0); this.focus.set(0, 0, 0); this.yaw = 160;
      this.act("idle");
      this.message("");
      this.frameOrbit();
      this.updateHeroRef();
      this.renderPlay(); this.renderEquip(); this.renderInfo();
    } catch (err) {
      if (seq !== this.loadSeq) return;
      console.error(err);
      this.message("모델을 열지 못했어요: " + (err.message || err));
    }
  }
  async makeBody(e, role) {
    const g = this.info.game, v = e.variants && e.variants[this.variant], sp = e.species;
    const actor = new Actor(this, Object.assign({}, e, { height: e.height || (e.width ? 0 : (e.sizeOverride || (e.kind === "catalog" ? 0 : 1.9))) }));
    // 사람형 몬스터: 어두운 던전에서도 보이게 몸 색을 밝힘(Lift) 또는 종 색(Tint) — 손에 든 무기에도 같이 걸림
    if (v && v.tint) actor.tint = hexRgb(v.tint);
    else if (role === "humanoid" && sp?.lift > 0) actor.tint = [sp.lift, sp.lift, sp.lift * 1.04];
    if (sp?.weapon_scale > 0) actor.weaponScale = sp.weapon_scale;
    await actor.load("Idle");
    actor.initCharacter(g.hidden_parts || []);
    if (e.id === g.player_model) actor.armRelax = g.arm_relax || 0;
    if (e.id === g.player_model) for (const p of ["Barbarian_Hat", "Barbarian_Cape"]) { const n = findNode(actor.model, p); if (n) n.visible = false; }
    if (v && v.scale !== 1) actor.holder.scale.multiplyScalar(v.scale);
    return actor;
  }
  guessRole(e, st) {
    const bones = new Set(st.bones);
    if (st.skinned && st.clips.length >= 10 && bones.has("handslot.r")) return "character";
    if (st.skinned && !st.clips.length && bones.has("hips")) return /helmet|hood|hat|cap/i.test(e.tail) ? "head" : "body";
    if (st.skinned && st.clips.length) return "creature";
    // 뼈대 없는 파일: 폴더(equipment)나 이름으로 손에 드는 장비인지 어림 — 틀리면 오른쪽 '어떻게 볼까'에서 바꾼다
    if (/shield/i.test(e.tail)) return "shield";
    if (e.category === "equipment" || /(sword|axe|spear|hammer|bow|staff|dagger|club)(_|\b|$)/i.test(e.tail)) return "weapon";
    return "static";
  }
  async updateHeroRef() {
    if (this.heroRef) { this.heroRef.dispose(); this.heroRef = null; }
    const a = this.actor, g = this.info?.game;
    if (!this.opt.hero || !a || !g || a.entry.id === g.player_model || this.bodyEntry) return;
    const body = this.entryOf(g.player_model);
    if (!body || !body.url) return;
    const seq = this.loadSeq;
    const ref = await this.makeBody(body, "character");
    if (seq !== this.loadSeq || !this.opt.hero) return ref.dispose();
    const half = a.placed ? Math.max(a.placed.size.x, a.placed.size.z) * a.holder.scale.x / 2 : 1;
    ref.holder.position.set(-(half + 0.9), 0, 0);   // 화면 오른쪽에
    ref.holder.rotation.y = 160 * -D2R;
    ref.loop("Idle");
    this.heroRef = ref;
    this.scene.add(ref.holder);
  }

  // ───── 동작
  /** 게임이 그 상황에 트는 동작을 같은 속도로 튼다. */
  act(name) {
    const a = this.actor;
    if (!a) return;
    a.previewing = false;
    const g = this.info.game, e = a.entry;
    const mark = n => { this.lastAct = n; for (const b of this.host.querySelectorAll("#mvPlay button[data-act]")) if (b.dataset.act !== "@pause") b.classList.toggle("on", b.dataset.act === n); };
    if (this.role === "creature" || this.role === "humanoid") {
      // CreatureBrain 이 고르는 열쇠말(idle·walk·run·attack·death)과 속도
      const sp = e.species || {}, map = sp.anims || {};
      const key = map[name] || name;
      const speed = name === "walk" ? (sp.walk_anim || 1) : name === "run" ? 1.1 : name === "attack" ? 1.2 : 1;
      const clip = findClip(a.clips, key);
      if (!clip) return this.flash(`'${key}' 동작이 모델에 없어요`);
      const n = clip.name.toLowerCase();
      if (name === "death") { a.loopName = null; a.oneShotUntil = Infinity; a.crossFade(clip, 0.2, { clamp: true, speed, restart: true }); }
      else if (n.includes("attack") || n.includes("jump")) { a.loopName = a.loopName || (findClip(a.clips, map.idle || "idle") || clip).name; a.oneShotUntil = 0; a.oneShot(key, speed); }
      else { a.oneShotUntil = 0; a.loopName = clip.name; a.crossFade(clip, 0.2, { speed }); }
      if (name !== "attack") mark(name);
      return;
    }
    if (this.role === "character" || this.equipRole && !this.solo) {
      const weapon = this.items.get(a.equip.weapon || "");
      switch (name) {
        case "idle": a.oneShotUntil = Math.min(a.oneShotUntil, a.t); a.loop("Idle"); mark(name); break;
        case "run": a.oneShotUntil = Math.min(a.oneShotUntil, a.t); a.loop("Running_A"); mark(name); break;
        case "sprint": a.oneShotUntil = Math.min(a.oneShotUntil, a.t); a.loop("Running_B"); mark(name); break;
        case "block": a.oneShotUntil = Math.min(a.oneShotUntil, a.t); a.loop("Blocking"); mark(name); break;
        case "attack": {
          const id = a.equip.weapon || "";
          let clip, speed;
          if (id.endsWith("_bow")) { clip = "2H_Ranged_Shoot"; speed = 1.8; }
          else if (id.endsWith("_staff")) { clip = "Spellcast_Shoot"; speed = 1.6; }
          else { clip = meleeClip(id, this.combo++); speed = 1.5 * (weapon?.Speed || 1); }
          if (!a.oneShot(clip, speed)) this.flash(`'${clip}' 동작이 모델에 없어요`);
          break;
        }
        case "roll": if (!a.roll) a.playRoll(g.roll_time || 0.5); break;
        case "hit": a.oneShot("Hit_A", 1.4); break;
        case "death": a.oneShot("Death_A", 1, true); a.loopName = null; mark(name); break;
        case "pickup": a.oneShot("PickUp", 1.5); break;
        case "gather": a.oneShot("1H_Melee_Attack_Chop", 1.5); break;
        case "use": a.oneShot("Use_Item", 1.8); break;
      }
      return;
    }
    // 그 밖(건물 상자 등): 동작이 있으면 첫 동작
    if (name === "idle" && a.clips.length && this.role !== "static") a.preview(a.clips[0]);
  }
  flash(text) { this.message(text); clearTimeout(this.flashT); this.flashT = setTimeout(() => this.message(""), 2600); }
  setControl(on) {
    this.control = !!on && !!this.actor;
    this.keys.clear();
    const b = $("#mvControl", this.host);
    if (b) b.checked = this.control;
    if (this.control) { this.opt.mode = "game"; this.setMode(); this.renderBar(); this.stage.focus(); }
    else if (this.actor) { this.pos.set(0, 0, 0); if (this.lastAct === "run" || this.lastAct === "sprint" || this.lastAct === "walk") this.act("idle"); }
    this.stage.classList.toggle("control", this.control);
  }
  /** 직접 조종: 게임과 같은 속도로 움직인다 (주인공 PlayerSpeed × 달리기 배수, 몬스터 걷는 속도·종 속도). */
  tickControl(dt) {
    const a = this.actor, g = this.info.game, k = this.keys;
    let x = 0, z = 0;
    if (k.has("w") || k.has("arrowup")) z += 1;
    if (k.has("s") || k.has("arrowdown")) z -= 1;
    if (k.has("d") || k.has("arrowright")) x -= 1;   // 화면 오른쪽 = 유니티 +X = 여기 −X
    if (k.has("a") || k.has("arrowleft")) x += 1;
    const run = k.has("shift");
    const creature = this.role === "creature" || this.role === "humanoid";
    if (a.roll) {
      const d = (g.player?.RollDistance || 3.2) / (g.roll_time || 0.5) * dt, yr = this.yaw * -D2R;
      this.pos.x += Math.sin(yr) * d; this.pos.z += Math.cos(yr) * d;
      return;
    }
    const moving = (x || z) && a.oneShotUntil !== Infinity;
    if (moving) {
      const len = Math.hypot(x, z); x /= len; z /= len;
      const v = e => e.variants && e.variants[this.variant];
      const speed = creature ? (run ? (v(a.entry)?.speed || 4) : (a.entry.species?.walk_speed || 1.5))
        : (g.player_speed || 4.6) * (run ? (g.player?.RunSpeed || 1.6) : 1);
      const blocked = !creature && a.busy;   // 공격 중에는 제자리 (게임도 휘두르는 동안 멈춤)
      if (!blocked) { this.pos.x += x * speed * dt; this.pos.z += z * speed * dt; }
      const want = Math.atan2(x, z) / -D2R;
      let diff = ((want - this.yaw + 540) % 360) - 180;
      this.yaw += diff * Math.min(1, dt * 14);
      const r = Math.hypot(this.pos.x, this.pos.z);
      if (r > 60) { this.pos.x *= 60 / r; this.pos.z *= 60 / r; }
    }
    const want = creature ? (moving ? (run ? "run" : "walk") : "idle") : (moving ? (run ? "sprint" : "run") : "idle");
    if (want !== this.lastAct && !a.busy && a.oneShotUntil !== Infinity) this.act(want);
  }

  renderPlay() {
    const box = $("#mvPlay", this.host), a = this.actor;
    if (!a) { box.innerHTML = ""; return; }
    const charLike = this.role === "character" || (this.equipRole && !this.solo);
    const creature = this.role === "creature" || this.role === "humanoid";
    const btn = (act, label, tip) => `<button type="button" class="btn" data-act="${act}"${tip ? ` title="${esc(tip)}"` : ""}>${label}</button>`;
    let acts = "";
    if (charLike) acts = [["idle", "서기"], ["run", "달리기", "Running_A — 평소 이동"], ["sprint", "전력 달리기", "Running_B — Shift"], ["attack", "공격", "든 무기 계열에 맞는 동작을 이어서 (게임과 같은 속도)"],
      ["roll", "구르기", "웅크린 자세로 앞으로 한 바퀴 (코드로 돌림)"], ["block", "막기"], ["hit", "맞음"], ["gather", "캐기·베기"], ["pickup", "줍기"], ["use", "먹기"], ["death", "쓰러짐"]].map(x => btn(...x)).join("");
    else if (creature) acts = [["idle", "서기"], ["walk", "걷기"], ["run", "달리기"], ["attack", "공격"], ["death", "쓰러짐"]].map(x => btn(...x)).join("");
    const used = new Set(this.info.game.used_anims || []);
    const clips = a.clips.map((c, i) => {
      const bare = c.name.slice(c.name.lastIndexOf("|") + 1);
      const inGame = creature && this.role !== "humanoid" ? /idle|walk|run|attack|death/i.test(bare) : used.has(bare);
      return { i, name: c.name, bare, inGame, dur: c.duration };
    });
    const opt = c => `<option value="${c.i}">${c.inGame ? "● " : ""}${esc(c.bare)} (${fmt(c.dur, 1)}초)</option>`;
    const canControl = charLike || creature;
    box.innerHTML = a.clips.length ? `
      ${acts ? `<div class="mv-row"><span class="mv-lab">게임 동작</span><div class="mv-acts">${acts}</div></div>` : ""}
      <div class="mv-row"><span class="mv-lab">전체 동작</span>
        <select id="mvClip"><option value="">— 동작 ${clips.length}개 중 골라 보기 (● = 게임이 쓰는 동작) —</option>${clips.filter(c => c.inGame).map(opt).join("")}${clips.filter(c => !c.inGame).map(opt).join("")}</select>
        <label class="chk"><input type="checkbox" id="mvLoop" checked> 되풀이</label>
        <button type="button" class="btn" data-act="@pause" id="mvPause">일시정지</button>
        <label class="mv-speed">빠르기 <input type="range" id="mvSpeed" min="0.1" max="2" step="0.1" value="${this.speed}"><b id="mvSpeedV">${fmt(this.speed, 1)}×</b></label>
      </div>
      ${canControl ? `<div class="mv-row"><span class="mv-lab">직접 조종</span><label class="chk"><input type="checkbox" id="mvControl"> 켜기</label>
        <small>${charLike ? "WASD·방향키 이동 · Shift 달리기 · Space 구르기 · J 공격 — 게임과 같은 속도로 움직여요" : "WASD·방향키 이동(걷기) · Shift 달리기 · J 공격 — 종의 걷는 속도·달리는 속도 그대로"}</small></div>` : ""}`
      : `<div class="mv-row"><span class="mv-lab">동작</span><small>움직임(뼈대 동작)이 없는 모델이에요. 끌어서 돌려 보세요.</small></div>`;
  }
  onPlayInput(ev) {
    const a = this.actor, t = ev.target;
    if (!a) return;
    if (t.id === "mvClip" && ev.type === "change") {
      if (t.value === "") return this.act("idle");
      for (const b of this.host.querySelectorAll("#mvPlay button[data-act]")) if (b.dataset.act !== "@pause") b.classList.remove("on");
      this.lastAct = null;
      a.preview(a.clips[Number(t.value)], 1, $("#mvLoop", this.host).checked);
    } else if (t.id === "mvLoop" && ev.type === "change") {
      const c = $("#mvClip", this.host);
      if (c.value !== "") a.preview(a.clips[Number(c.value)], 1, t.checked);
    } else if (t.id === "mvSpeed") {
      this.speed = Number(t.value); $("#mvSpeedV", this.host).textContent = fmt(this.speed, 1) + "×";
    } else if (t.id === "mvControl" && ev.type === "change") this.setControl(t.checked);
  }

  // ───── 장비 입혀 보기
  renderEquip() {
    const box = $("#mvEquip", this.host), a = this.actor;
    const charLike = a && a.isCharacter;
    box.hidden = !charLike && !(this.equipRole && this.solo);
    if (box.hidden) { box.innerHTML = ""; return; }
    const byRole = r => [...this.entries.values()].filter(e => e.category === "equipment" && e.role === r && e.kind === "catalog" && e.url);
    const extra = slot => { const id = this.equipSel?.[slot]; return id && !byRole(slot).some(e => e.tail === id) ? id : null; };
    const sel = (slot, label, role) => `<label>${label} <select data-slot="${slot}"><option value="">없음</option>${byRole(role).map(e =>
      `<option value="${esc(e.tail)}"${this.equipSel?.[slot] === e.tail ? " selected" : ""}>${esc(e.itemName || e.name)}</option>`).join("")}${
      extra(slot) ? `<option value="${esc(extra(slot))}" selected>${esc(this.items.get(extra(slot))?.Name || extra(slot))}${a?.parts[slot] ? "" : " (3D 없음)"}</option>` : ""}</select></label>`;
    let html = `<div class="mv-row"><span class="mv-lab">장비</span>`;
    if (this.equipRole) html += `<label class="chk"><input type="checkbox" id="mvSolo"${this.solo ? " checked" : ""}> 장비만 보기</label>`;
    if (charLike) {
      html += sel("weapon", "오른손", "weapon") + sel("shield", "왼손", "shield") + sel("head", "머리", "head") + sel("body", "몸", "body");
      if (this.equipRole) {
        const bodies = [...this.entries.values()].filter(e => e.kind === "catalog" && e.url && (e.role === "character" || e.role === "humanoid"));
        html += `<label>입는 몸 <select id="mvBody">${bodies.map(e => `<option value="${esc(e.key)}"${this.bodyEntry?.key === e.key ? " selected" : ""}>${esc(e.name)}</option>`).join("")}</select></label>`;
      }
    }
    html += `</div>`;
    const notes = [];
    for (const m of (a?.messages || [])) notes.push(m.text);
    if (notes.length) html += `<ul class="mv-warn">${[...new Set(notes)].map(n => `<li>${esc(n)}</li>`).join("")}</ul>`;
    box.innerHTML = html;
  }
  async onEquipInput(ev) {
    const t = ev.target;
    if (t.id === "mvSolo") { this.solo = t.checked; return this.build(); }
    if (t.id === "mvBody") { this.bodyKey = t.value; return this.build(); }
    const slot = t.dataset.slot;
    if (!slot || !this.actor) return;
    this.equipSel[slot] = t.value || null;
    await this.actor.setEquip(slot, t.value);
    this.renderEquip();
  }

  // ───── 오른쪽 정보
  renderInfo() {
    const box = $("#mvInfo", this.host), e = this.sel, a = this.actor, st = this.selStats;
    if (!e) { box.innerHTML = ""; return; }
    const m = e.catalog, g = this.info.game;
    const rows = [], row = (k, v) => { if (v !== "" && v != null) rows.push(`<dt>${k}</dt><dd>${v}</dd>`); };
    const roleKo = { character: "사람형 몸 (주인공·용병)", humanoid: "사람형 몬스터", creature: "공룡·동물", weapon: "오른손에 드는 장비", shield: "왼팔 방패", head: "머리에 쓰는 방어구", body: "몸에 입는 방어구", static: "세워 두는 모델" };
    let html = `<h3>${esc(e.name)}${e.itemName && e.itemName !== e.name ? ` <small>${esc(e.itemName)}</small>` : ""}</h3>`;
    html += `<p class="mv-id">${esc(e.id || e.path || "")}${e.kind !== "catalog" ? ` <span class="mv-tag">${e.kind === "drop" ? "끌어다 놓은 파일" : "목록에 없음"}</span>` : ""}</p>`;
    const concept = this.ctx.conceptOf && e.id ? this.ctx.conceptOf(e.id) : null;
    if (concept) html += `<a class="mv-concept" href="${esc(concept)}" target="_blank" rel="noopener"><img src="${esc(concept)}" alt="원화"><span>원화</span></a>`;
    if (e.kind !== "catalog") {
      const role = e.roleOverride || e.role;
      html += `<div class="mv-adhoc"><label>어떻게 볼까 <select id="mvRole">${Object.entries(roleKo).map(([k, v]) => `<option value="${k}"${role === k ? " selected" : ""}>${v}</option>`).join("")}</select></label>
        <label>크기 맞춤(m) <input type="number" id="mvSize" min="0" step="0.05" value="${e.sizeOverride || ""}" placeholder="${["character", "humanoid"].includes(role) ? "1.9 (키)" : "원래 크기"}"></label>
        <small>목록에 없는 파일이라 종류와 크기를 여기서 정해 봅니다. 몸은 키, 그 밖은 가장 긴 수평 변 기준.</small></div>`;
    }
    if (e.variants && e.variants.length > 1) html += `<label class="mv-variant">게임 속 종 <select id="mvVariant">${e.variants.map((v, i) =>
      `<option value="${i}"${i === this.variant ? " selected" : ""}>${esc(v.name)}${v.scale !== 1 ? ` · ${fmt(v.scale)}배` : ""}${v.tint ? " · 색 " + esc(v.tint) : ""}</option>`).join("")}</select></label>`;
    if (st) {
      const role = e.roleOverride || e.role;
      row("게임에서", roleKo[role] || role);
      if (a && a.placed && !(this.equipRole && !this.solo)) {
        const s = a.placed.size, sc = a.holder.scale.x;
        const rule = a.entry.native ? "원래 크기 그대로" : a.entry.width ? `긴 변 ${fmt(a.entry.width)}m에 맞춤` : a.entry.height ? `키 ${fmt(a.entry.height)}m에 맞춤` : "크기 지정 없음(원래 크기)";
        row("게임 속 크기", `너비 ${fmt(s.x * sc)} × 높이 ${fmt(s.y * sc)} × 깊이 ${fmt(s.z * sc)} m<br><small>${rule} · 파일 크기의 ${fmt(a.placed.k, 3)}배${sc !== 1 ? ` · 종 배수 ${fmt(sc)}` : ""}</small>`);
      }
      if (a && a.placed && this.equipRole && !this.solo && (role === "weapon" || role === "shield")) {
        // 손에 든 장비는 몸의 배율을 그대로 따라간다 (무기 자리가 몸 안에 있음)
        const k = a.placed.k * a.holder.scale.x * (role === "weapon" ? a.weaponScale : 1), long = Math.max(st.raw.x, st.raw.y, st.raw.z);
        row("게임 속 크기", `긴 쪽 ${fmt(long * k)} m<br><small>파일 속 ${fmt(long)}m × 든 몸의 배율 ${fmt(k, 3)}</small>`);
      }
      const hint = TRI_HINT[e.category];
      row("삼각형", `${st.tris.toLocaleString()}개${hint && st.tris > hint ? ` <span class="mv-tag warn" title="모바일까지 생각한 어림 기준 ${hint.toLocaleString()}개를 넘어요">무거움</span>` : ""}<br><small>꼭짓점 ${st.verts.toLocaleString()} · 메시 ${st.meshes} · 재질 ${st.materials}</small>`);
      row("텍스처", st.textures ? `${st.textures}장 · 가장 큰 것 ${st.maxTex}px` : "없음 (재질 색만)");
      row("뼈대·동작", st.bones.length ? `뼈 ${st.bones.length}개 · 동작 ${st.clips.length}개` : "없음");
      row("파일", `${esc((m?.path ? m.path.split("/").pop() : e.name))} · ${fmtBytes(e.bytes || 0)}${e.mtime ? ` · ${new Date(e.mtime).toLocaleString("ko-KR", { month: "numeric", day: "numeric", hour: "2-digit", minute: "2-digit" })}` : ""}`);
    }
    if (m) {
      row("쓰는 곳", (m.used_by || []).length ? esc(m.used_by.join(", ")) : `<span class="mv-tag">게임에서 아직 안 씀</span>`);
      row("출처", esc(m.source || ""));
      row("메모", esc(m.notes || ""));
    }
    html += `<dl>${rows.join("")}</dl>`;
    const checks = st ? this.checks(e, st) : [];
    if (checks.length) html += `<h4>게임에 넣어도 되는지 점검</h4><ul class="mv-checks">${checks.map(c => `<li class="${c.ok ? "ok" : "bad"}">${c.ok ? "✓" : "⚠"} ${c.text}</li>`).join("")}</ul>`;
    if (this.info.warnings?.length) html += `<ul class="mv-warn">${this.info.warnings.map(w => `<li>${esc(w)}</li>`).join("")}</ul>`;
    box.innerHTML = html;
    this.checkAgainstHero(e, st, ++this.infoSeq);
  }
  /** 게임 코드가 이름으로 찾는 것들이 모델에 있는지. */
  checks(e, st) {
    const out = [], role = e.roleOverride || e.role, bones = new Set(st.bones), g = this.info.game;
    const names = new Set();
    this.actor?.gltf?.scene.traverse(o => names.add(orig(o)));
    if (role === "character" || role === "humanoid") {
      out.push({ ok: names.has("1H_Axe"), text: names.has("1H_Axe") ? "오른손 무기 자리(1H_Axe) 있음" : "오른손 무기 자리(1H_Axe)가 없어요 — 무기가 손에 안 보입니다" });
      out.push({ ok: bones.has("lowerarm.l"), text: bones.has("lowerarm.l") ? "왼팔 방패 자리(lowerarm.l) 있음" : "왼쪽 아래팔 뼈(lowerarm.l)가 없어요 — 방패가 안 보입니다" });
      const need = role === "humanoid" ? Object.values(e.species?.anims || {}) : (g.used_anims || []).filter(n => !["open", "close"].includes(n));
      const missing = need.filter(n => !findClip(this.actor?.clips || [], n));
      out.push({ ok: !missing.length, text: missing.length ? `게임이 부르는 동작 ${need.length}개 중 없는 것: ${esc(missing.join(", "))}` : `게임이 부르는 동작 ${need.length}개 모두 있음` });
    } else if (role === "creature") {
      for (const k of ["idle", "walk", "run", "attack", "death"]) {
        const c = findClip(this.actor?.clips || [], k);
        out.push({ ok: !!c, text: c ? `${k} → ${esc(c.name.slice(c.name.lastIndexOf("|") + 1))}` : `'${k}' 가 이름에 들어간 동작이 없어요` });
      }
    } else if (role === "head" || role === "body") {
      out.push({ ok: st.skinned > 0, text: st.skinned > 0 ? `뼈대에 묶인 메시 ${st.skinned}개` : "뼈대에 묶인 메시가 없어 몸에 입힐 수 없어요" });
    }
    if (st.noNormals) out.push({ ok: false, text: `법선이 없는 메시 ${st.noNormals}개 — 명암·외곽선이 이상하게 나올 수 있어요` });
    return out;
  }
  /** 몸·입는 방어구의 뼈 이름을 주인공 뼈대와 견준다 (이름으로 묶기 때문에 하나라도 다르면 안 움직임). */
  async checkAgainstHero(e, st, token) {
    const role = e.roleOverride || e.role, g = this.info.game;
    if (!st || !st.bones.length || !["character", "humanoid", "head", "body"].includes(role) || e.id === g.player_model) return;
    const hero = this.entryOf(g.player_model);
    if (!hero || !hero.url) return;
    const heroBones = new Set(statsOf(await loadGltf(hero.url)).bones);
    if (token !== this.infoSeq) return;
    const mine = new Set(st.bones);
    const list = $(".mv-checks", this.host) || (() => { const ul = document.createElement("ul"); ul.className = "mv-checks"; $("#mvInfo", this.host).append(ul); return ul; })();
    const li = document.createElement("li");
    if (role === "head" || role === "body") {
      const extra = st.bones.filter(b => !heroBones.has(b));
      li.className = extra.length ? "bad" : "ok";
      li.textContent = extra.length ? `⚠ 주인공 몸에 없는 뼈 ${extra.length}개 (${extra.slice(0, 5).join(", ")}) — 이 뼈에 묶인 메시는 못 입힙니다` : `✓ 뼈 ${st.bones.length}개가 모두 주인공 몸에 있음`;
    } else {
      const missing = [...heroBones].filter(b => !mine.has(b));
      li.className = missing.length ? "bad" : "ok";
      li.textContent = missing.length ? `⚠ 주인공 뼈대(${heroBones.size}개)에 있는데 여기 없는 뼈: ${missing.slice(0, 6).join(", ")}${missing.length > 6 ? ` 외 ${missing.length - 6}개` : ""}` : `✓ 주인공 뼈대 ${heroBones.size}개와 이름이 모두 같음 — 방어구를 그대로 입힐 수 있음`;
    }
    list.append(li);
  }
  onInfoInput(ev) {
    const t = ev.target, e = this.sel;
    if (!e) return;
    if (t.id === "mvVariant") { this.variant = Number(t.value); this.build(); }
    else if (t.id === "mvRole") { e.roleOverride = t.value; e.role = t.value; this.build(); }
    else if (t.id === "mvSize") { e.sizeOverride = Math.max(0, Number(t.value) || 0); this.build(); }
  }

  // ───── 카메라·그리기
  setMode() {
    const orbit = this.opt.mode === "orbit";
    this.orbit.enabled = orbit;
    if (orbit) { this.setControl(false); this.frameOrbit(); }
  }
  frameOrbit() {
    const a = this.actor;
    if (!a) return;
    a.holder.updateMatrixWorld(true);
    const box = new THREE.Box3().setFromObject(a.holder, true);
    if (box.isEmpty()) return;
    const c = box.getCenter(new THREE.Vector3()), r = box.getSize(new THREE.Vector3()).length() / 2;
    this.radius = r;
    const d = r / Math.sin(15 * D2R) * 1.05;
    this.orbit.target.copy(c);
    if (this.opt.mode === "orbit") {
      this.camera.position.set(c.x - d * 0.35, c.y + d * 0.3, c.z - d * 0.88);
      this.orbit.minDistance = Math.max(0.25, r * 0.4); this.orbit.maxDistance = Math.max(8, d * 4);
      this.orbit.update();
    }
  }
  resize() {
    const wrap = $("#mvWrap", this.host), asp = ASPECTS[this.opt.aspect] || ASPECTS.pc;
    const maxW = wrap.clientWidth, maxH = Math.max(320, Math.min(window.innerHeight - 330, 760));
    if (maxW < 10) return;
    let w = maxW, h = w * asp.h / asp.w;
    if (h > maxH) { h = maxH; w = h * asp.w / asp.h; }
    w = Math.round(w); h = Math.round(h);
    this.stage.style.width = w + "px"; this.stage.style.height = h + "px";
    this.renderer.setSize(w, h, false);
    this.renderer.domElement.style.width = w + "px"; this.renderer.domElement.style.height = h + "px";
    this.camera.aspect = w / h;
    this.renderer.getDrawingBufferSize(TOON.resolution.value);
  }
  frame() {
    const raw = Math.min(0.1, this.clock.getDelta());
    const dt = this.paused ? 0 : raw * this.speed;
    const a = this.actor, cam = this.camera, game = this.opt.mode === "game";
    if (a) {
      if (this.control && dt > 0) this.tickControl(dt);
      a.holder.position.copy(this.pos);
      a.holder.rotation.y = this.yaw * -D2R;
      a.update(dt);
    }
    if (this.heroRef) this.heroRef.update(dt);
    const asp = cam.aspect, fov = (this.info?.game.camera.fov || 30) * (asp < 1 ? 1.35 : 1);   // 세로 화면은 화각을 넓힘 (CameraRig.Apply)
    if (cam.fov !== fov) cam.fov = fov;
    if (game) {
      // 쿼터뷰: 북쪽(+Z)을 보고 비스듬히 내려다보며 대상을 부드럽게 따라감 (CameraRig)
      const v = (this.views || DEFAULT_VIEWS)[this.opt.view] || DEFAULT_VIEWS[1], p = v.pitch * D2R;
      const follow = this.info?.game.camera.follow || 6;
      if (this.control) this.focus.lerp(this.pos, 1 - Math.exp(-follow * raw)); else this.focus.copy(this.pos);
      cam.position.set(this.focus.x, this.focus.y + 1 + v.distance * Math.sin(p), this.focus.z - v.distance * Math.cos(p));
      cam.lookAt(this.focus.x, this.focus.y + 1, this.focus.z);
    } else this.orbit.update();
    cam.updateProjectionMatrix();
    if (this.look) {   // 야외 지역의 안개는 보는 곳보다 몇 m 뒤에서 시작한다 (Look.Follow)
      const d = game ? ((this.views || DEFAULT_VIEWS)[this.opt.view] || DEFAULT_VIEWS[1]).distance : cam.position.distanceTo(this.orbit.target);
      this.scene.fog.near = d + (this.look.fog_near ?? 17); this.scene.fog.far = d + (this.look.fog_far ?? 78);
    }
    // 해: 보는 곳을 따라다니며 그림자 범위를 모델 크기에 맞춤
    const target = game ? this.focus : this.orbit.target, reach = Math.max(9, (this.radius || 2) * 3);
    this.sun.target.position.copy(target);
    this.sun.position.copy(target).addScaledVector(this.sunDir, -80);
    const sc = this.sun.shadow.camera;
    if (sc.right !== reach) { sc.left = -reach; sc.right = reach; sc.top = reach; sc.bottom = -reach; sc.near = 1; sc.far = 200; sc.updateProjectionMatrix(); }
    this.renderer.render(this.scene, cam);
    this.hud(game);
  }
  hud(game) {
    const el = $("#mvHud", this.host);
    const v = (this.views || DEFAULT_VIEWS)[this.opt.view] || {};
    const text = game ? `카메라 ${v.name} · ${v.pitch}° · ${v.distance}m${this.control ? " · 직접 조종 중" : " · 끌어서 돌리기"}` : "가까이 보기 · 끌어서 돌리기 · 휠로 당기기";
    if (el.textContent !== text) el.textContent = text;
  }
  onShow() {
    this.visible = true; this.clock.getDelta(); this.resize();
    this.checkChanged();
  }
  onHide() { this.visible = false; this.keys.clear(); }
  /** 모델 파일·목록이 바뀌었으면(새 납품, import) 다시 읽는다. */
  async checkChanged() {
    if (!this.info) return;
    try {
      const r = await (await fetch(`/api/mv/info?sig=1&src=${encodeURIComponent(this.opt.src)}`)).json();
      if (r.ok && r.sig !== this.sig) this.reload();
    } catch (e) { /* 서버가 잠깐 안 떠 있어도 화면은 그대로 */ }
  }
}

/** 무기 계열별 근접 동작. combo = 이어 친 횟수. — PlayerCombat.MeleeClip, ItemDef.FamilyOf */
function meleeClip(id, combo) {
  if (!id) return combo % 2 === 0 ? "Unarmed_Melee_Attack_Punch_A" : "Unarmed_Melee_Attack_Punch_B";
  if (id.endsWith("_sword") || id.endsWith("_dagger")) return ["1H_Melee_Attack_Slice_Diagonal", "1H_Melee_Attack_Slice_Horizontal", "1H_Melee_Attack_Chop"][combo % 3];
  if (id.endsWith("_spear")) return combo % 2 === 0 ? "1H_Melee_Attack_Stab" : "2H_Melee_Attack_Stab";
  if (id.endsWith("_hammer") || id.endsWith("_club")) return combo % 2 === 0 ? "2H_Melee_Attack_Chop" : "2H_Melee_Attack_Slice";
  return "1H_Melee_Attack_Slice_Diagonal";
}
