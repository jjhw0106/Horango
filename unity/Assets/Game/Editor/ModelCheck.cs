using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Horango.Core;
using Horango.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Horango.EditorTools
{
    /// <summary>
    /// 모델 점검: 모델 목록(model_catalog.json)의 모든 항목을 실제로 세워 보고
    /// 불러오기·게임 크기·삼각형 수·뼈대·동작 이름·텍스처·분홍 재질·목록에 없는 파일을 확인하고 썸네일을 찍는다.
    ///   tools/unity.sh check-models             점검 + 썸네일 + 기준 사진과 비교
    ///   tools/unity.sh check-models --baseline  지금 썸네일을 '기준 사진'으로 저장 (모델 바꾸기 전에)
    /// 결과: unity/Build/model_check/report.md · report.json · compare/(바뀐 모델 전·후) , 썸네일: asset_board/thumbs/&lt;id&gt;.png
    /// </summary>
    public static class ModelCheck
    {
        public const string OutDir = "Build/model_check";
        public const string BaselineArg = "-horangoBaseline";
        static string ThumbDir => Path.GetFullPath(Path.Combine("..", "asset_board", "thumbs"));
        static string BaselineDir => Path.Combine(OutDir, "baseline");
        static string CompareDir => Path.Combine(OutDir, "compare");

        /// <summary>분류별 삼각형 수 기준 (넘으면 경고). 저폴리 화풍·수천 개 흩뿌리기 기준.</summary>
        static readonly Dictionary<string, int> TriBudget = new Dictionary<string, int>
        {
            ["characters"] = 15000, ["creatures"] = 8000, ["environment"] = 12000,
            ["buildings"] = 5000, ["equipment"] = 2000, ["props"] = 2000,
        };

        /// <summary>게임이 부르는 동작 — 모델을 바꿔도 이 이름(정확히 같거나 이름에 들어간 것)이 있어야 한다.</summary>
        static readonly Dictionary<string, string[]> NeededAnims = new Dictionary<string, string[]>
        {
            // CreatureView: 서기·걷기·달리기·공격·죽기
            ["creatures"] = new[] { "idle", "walk", "run", "attack", "death" },
            // CharacterView·PlayerController
            ["characters"] = new[] { "Idle", "Running_A", "Hit_A", "Death_A", "Lie_StandUp", "Interact", "PickUp", "1H_Melee_Attack_Chop",
                "1H_Melee_Attack_Stab", "1H_Melee_Attack_Slice_Diagonal", "2H_Melee_Attack_Chop", "Unarmed_Melee_Attack_Punch_A" },
        };

        sealed class Result
        {
            public string id, category, sub, group, name_ko, path, file;
            public bool used, loads;
            public string fit = "";
            public float[] game_size, native_size;
            public float scale;
            public int triangles;
            public bool rigged;
            public List<string> clips = new List<string>();
            public List<string> problems = new List<string>();
            public List<string> warnings = new List<string>();
            public string thumb;
            public bool thumb_changed, thumb_new;
            public float thumb_diff;
        }

        [MenuItem("Horango/Check Models")]
        public static void Run() => Run(Environment.GetCommandLineArgs().Contains(BaselineArg));

        [MenuItem("Horango/Check Models (save baseline)")]
        public static void RunSaveBaseline() => Run(true);

        public static void Run(bool saveBaseline)
        {
            int problems = 0;
            try { problems = RunChecks(saveBaseline); }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }
            if (Application.isBatchMode) EditorApplication.Exit(problems > 0 ? 1 : 0);
        }

        static int RunChecks(bool saveBaseline)
        {
            AssetDatabase.Refresh();
            GameSetup.ConfigureTextures();
            GameSetup.ConfigureModels();
            ShaderUtil.allowAsyncCompilation = false; // 셰이더 준비 전에 찍히면 한 색으로 나온다
            Models.Reload();
            var catalog = ModelFiles.LoadCatalog();
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(ThumbDir);
            if (Directory.Exists(CompareDir)) Directory.Delete(CompareDir, true);
            Directory.CreateDirectory(CompareDir);
            bool hasBaseline = !saveBaseline && Directory.Exists(BaselineDir);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var results = new List<Result>();
            var catalogErrors = catalog.Validate();

            // 장비가 붙을 자리(attach)는 주인공 모델에 있어야 한다
            var playerBones = new HashSet<string>();
            var playerPrefab = Models.Load(CharacterView.PlayerModel);
            if (playerPrefab != null)
                foreach (var t in playerPrefab.GetComponentsInChildren<Transform>(true)) playerBones.Add(t.name);

            using (var studio = new ModelThumbnails())
            {
                // 첫 사진은 재질이 덜 들어간 채 나오기도 해서 한 번 버린다
                var first = catalog.Models.FirstOrDefault(m => m != null && ModelFiles.AssetPath(m) != null);
                if (first != null) WarmUp(studio, first.Id);
                foreach (var e in catalog.Models)
                    if (e != null) results.Add(CheckOne(e, studio, playerBones, hasBaseline));
            }

            // 목록에 없는 파일, 아무 모델도 안 쓰는 텍스처
            var known = new HashSet<string>(catalog.Models.Where(m => m != null).Select(m => m.Path));
            var files = ModelFiles.AllModelFiles();
            var orphans = files.Where(f => !known.Contains(f.path)).Select(f => f.file).ToList();
            var usedTex = new HashSet<string>();
            foreach (var f in files)
                foreach (var dep in AssetDatabase.GetDependencies(f.file, true)) usedTex.Add(dep);
            usedTex.Add("Assets/Game/Resources/" + Models.LeafGreyTexture + ".png");
            var unusedTex = Directory.GetFiles(ModelFiles.Root, "*", SearchOption.AllDirectories)
                .Select(f => f.Replace('\\', '/'))
                .Where(f => Regex.IsMatch(f, @"\.(png|jpg|jpeg|tga|psd)$", RegexOptions.IgnoreCase) && !usedTex.Contains(f))
                .OrderBy(f => f).ToList();

            if (saveBaseline) SaveBaseline(results);

            int nProblems = results.Sum(r => r.problems.Count) + orphans.Count + catalogErrors.Count;
            WriteJson(catalog, results, orphans, unusedTex, catalogErrors, saveBaseline, hasBaseline);
            WriteMarkdown(catalog, results, orphans, unusedTex, catalogErrors, saveBaseline, hasBaseline);
            Debug.Log($"[horango] 모델 점검: {results.Count}개 · 문제 {nProblems} · 경고 {results.Sum(r => r.warnings.Count)} · " +
                      $"목록에 없는 파일 {orphans.Count} · 사진 바뀜 {results.Count(r => r.thumb_changed)}" +
                      (saveBaseline ? " · 기준 사진 저장함" : hasBaseline ? "" : " · 기준 사진 없음(--baseline 으로 저장)"));
            Debug.Log("[horango] 결과: " + Path.GetFullPath(Path.Combine(OutDir, "report.md")));
            return nProblems;
        }

        static void WarmUp(ModelThumbnails studio, string id)
        {
            var root = new GameObject("WarmUp");
            var go = Models.Place(id, root.transform, Vector3.zero, 0f);
            var tex = studio.Render(go);
            if (tex != null) Object.DestroyImmediate(tex);
            Object.DestroyImmediate(root);
        }

        static Result CheckOne(ModelEntry e, ModelThumbnails studio, HashSet<string> playerBones, bool hasBaseline)
        {
            var r = new Result
            {
                id = e.Id, category = e.Category, sub = e.Sub, group = e.Group, name_ko = e.NameKo, path = e.Path,
                used = e.Used, file = ModelFiles.AssetPath(e),
            };
            if (r.file == null)
            {
                r.problems.Add($"파일 없음: Models/{e.Path} (.glb/.gltf/.fbx)");
                return r;
            }
            r.problems.AddRange(TextureFileProblems(r.file));
            r.problems.AddRange(ImportErrors(r.file));

            var prefab = Resources.Load<GameObject>("Models/" + e.Path);
            if (prefab == null)
            {
                r.problems.Add("불러오기 실패 (Resources.Load)");
                return r;
            }
            r.loads = true;
            r.clips = AssetDatabase.LoadAllAssetsAtPath(r.file).OfType<AnimationClip>()
                .Select(c => c.name).Where(n => !n.StartsWith("__preview__")).Distinct().ToList();

            var root = new GameObject("Check_" + e.Id);
            try
            {
                var go = Models.Place(e.Id, root.transform, Vector3.zero, 0f, pose: e.Rigged && e.Anims.Count > 0 ? "idle" : null);
                if (go == null) { r.problems.Add("세우기 실패 (Models.Place)"); return r; }
                var inst = go.transform.childCount > 0 ? go.transform.GetChild(0) : go.transform;
                r.scale = inst.localScale.x / Mathf.Max(1e-6f, prefab.transform.localScale.x);

                // 크기
                if (Models.MeasureBounds(go, out var b))
                {
                    r.game_size = new[] { Round(b.size.x), Round(b.size.y), Round(b.size.z) };
                    float s = Mathf.Max(1e-6f, r.scale);
                    r.native_size = new[] { Round(b.size.x / s), Round(b.size.y / s), Round(b.size.z / s) };
                    float horiz = Mathf.Max(b.size.x, b.size.z);
                    if (e.Width > 0)
                    {
                        r.fit = $"폭 {e.Width:0.##}m";
                        if (Mathf.Abs(horiz - e.Width) > e.Width * 0.03f) r.warnings.Add($"맞춘 폭이 다름 (목록 {e.Width:0.##}m, 실제 {horiz:0.##}m)");
                    }
                    else if (e.Height > 0)
                    {
                        r.fit = $"키 {e.Height:0.##}m";
                        if (Mathf.Abs(b.size.y - e.Height) > e.Height * 0.03f) r.warnings.Add($"맞춘 키가 다름 (목록 {e.Height:0.##}m, 실제 {b.size.y:0.##}m)");
                    }
                    else
                    {
                        r.fit = "원래 크기";
                        if (e.Used) r.warnings.Add("size_m이 비어 원래 크기로 나옴 (게임에서 쓰는 모델)");
                    }
                    if ((e.Width > 0 || e.Height > 0) && (r.scale < 0.02f || r.scale > 50f))
                        r.warnings.Add($"원본 크기 단위가 이상함 (게임에서 ×{r.scale:0.###}로 줄이거나 키움)");
                }
                else r.problems.Add("보이는 부분이 없음 (메시·렌더러 없음)");

                // 삼각형
                r.triangles = Triangles(go);
                if (TriBudget.TryGetValue(e.Category ?? "", out var budget) && r.triangles > budget)
                    r.warnings.Add($"삼각형 {r.triangles:N0}개 — {e.Category} 기준 {budget:N0} 넘음 (무거움)");

                // 뼈대·동작
                r.rigged = go.GetComponentInChildren<SkinnedMeshRenderer>(true) != null;
                if (r.rigged != e.Rigged) r.problems.Add($"rigged 칸이 실제와 다름 (실제: 뼈대 {(r.rigged ? "있음" : "없음")})");
                var listed = e.Anims ?? new List<string>();
                var missing = listed.Where(a => !r.clips.Contains(a)).ToList();
                var extra = r.clips.Where(c => !listed.Contains(c)).ToList();
                if (missing.Count > 0) r.problems.Add($"목록의 동작이 파일에 없음: {Short(missing)}");
                if (extra.Count > 0) r.warnings.Add($"목록에 안 적힌 동작 {extra.Count}개: {Short(extra)}");
                if (e.Used && NeededAnims.TryGetValue(e.Category ?? "", out var needed))
                {
                    var lacking = needed.Where(k => !HasClip(r.clips, k)).ToList();
                    if (lacking.Count > 0) r.problems.Add($"게임이 쓰는 동작이 없음: {Short(lacking)}");
                    if (go.GetComponentInChildren<Animation>() == null)
                        r.problems.Add("동작이 Legacy 방식으로 안 들어옴 (Animation 없음) — rigged 칸을 true로 하고 다시 점검");
                }

                // 붙는 자리(attach): 캐릭터는 자기 몸에, 장비는 주인공 몸에 그 이름이 있어야 함
                if (e.Attach != null && e.Attach.Count > 0)
                {
                    var names = e.Category == "characters"
                        ? new HashSet<string>(go.GetComponentsInChildren<Transform>(true).Select(t => t.name))
                        : playerBones;
                    var lack = e.Attach.Where(a => !names.Contains(a)).ToList();
                    if (lack.Count > 0)
                    {
                        var msg = e.Category == "characters" ? $"붙는 자리(뼈·부품) 없음: {Short(lack)}" : $"주인공 모델에 붙을 자리 없음: {Short(lack)}";
                        if (e.Used) r.problems.Add(msg); else r.warnings.Add(msg);
                    }
                }

                // 재질
                int noMat = 0, errMat = 0, defMat = 0;
                foreach (var rend in go.GetComponentsInChildren<Renderer>(true))
                foreach (var m in rend.sharedMaterials)
                {
                    if (m == null) noMat++;
                    else if (m.shader == null || m.shader.name == "Hidden/InternalErrorShader" || !m.shader.isSupported) errMat++;
                    else if (m.name.IndexOf("default", StringComparison.OrdinalIgnoreCase) >= 0) defMat++;
                }
                if (noMat > 0) r.problems.Add($"재질이 빈 칸 {noMat}개 (분홍으로 보임)");
                if (errMat > 0) r.problems.Add($"셰이더 오류 재질 {errMat}개 (분홍으로 보임)");
                if (defMat > 0) r.warnings.Add($"기본 재질 {defMat}개 (색·텍스처 없음)");

                // 썸네일
                var tex = studio.Render(go);
                if (tex == null) r.problems.Add("썸네일을 못 찍음");
                else
                {
                    var px = tex.GetPixels32();
                    int visible = 0, pink = 0;
                    foreach (var p in px)
                    {
                        if (p.a < 128) continue;
                        visible++;
                        if (p.r > 235 && p.g < 30 && p.b > 235) pink++; // 셰이더 오류 색(순수 분홍)
                    }
                    if (visible < px.Length * 0.005f) r.problems.Add("썸네일에 거의 안 보임 (투명하거나 너무 작음)");
                    else if (pink > visible * 0.02f) r.problems.Add("썸네일에 분홍색이 보임 (재질·텍스처 오류)");
                    var png = tex.EncodeToPNG();
                    File.WriteAllBytes(Path.Combine(ThumbDir, e.Id + ".png"), png);
                    r.thumb = "asset_board/thumbs/" + e.Id + ".png";
                    if (hasBaseline) CompareWithBaseline(r, tex);
                    Object.DestroyImmediate(tex);
                }
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
            return r;
        }

        static float Round(float v) => Mathf.Round(v * 100f) / 100f;

        static string Short(List<string> list) =>
            list.Count <= 6 ? string.Join(", ", list) : string.Join(", ", list.Take(6)) + $" 외 {list.Count - 6}개";

        /// <summary>Models.FindClip 과 같은 규칙: 이름('|' 뒤)이 같거나, 이름에 들어 있으면 있음.</summary>
        static bool HasClip(List<string> clips, string keyword)
        {
            var k = keyword.ToLowerInvariant();
            foreach (var c in clips)
            {
                var n = c.ToLowerInvariant();
                int bar = n.LastIndexOf('|');
                if ((bar >= 0 ? n.Substring(bar + 1) : n) == k || n.Contains(k)) return true;
            }
            return false;
        }

        static int Triangles(GameObject go)
        {
            int tris = 0;
            var meshes = new List<Mesh>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true)) if (mf.sharedMesh != null) meshes.Add(mf.sharedMesh);
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>(true)) if (smr.sharedMesh != null) meshes.Add(smr.sharedMesh);
            foreach (var m in meshes)
                for (int i = 0; i < m.subMeshCount; i++)
                    if (m.GetTopology(i) == MeshTopology.Triangles) tris += (int)(m.GetIndexCount(i) / 3);
            return tris;
        }

        /// <summary>glTF(.gltf/.glb)가 바깥 텍스처 파일을 가리키는데 그 파일이 없으면 알려 준다.</summary>
        static IEnumerable<string> TextureFileProblems(string file)
        {
            JObject json = null;
            try
            {
                if (file.EndsWith(".gltf", StringComparison.OrdinalIgnoreCase)) json = JObject.Parse(File.ReadAllText(file));
                else if (file.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
                {
                    var bytes = File.ReadAllBytes(file);
                    int len = BitConverter.ToInt32(bytes, 12);
                    json = JObject.Parse(Encoding.UTF8.GetString(bytes, 20, len));
                }
            }
            catch (Exception ex) { return new[] { "glTF 파일을 못 읽음: " + ex.Message }; }
            if (json == null) return Array.Empty<string>();
            var dir = Path.GetDirectoryName(file);
            var list = new List<string>();
            foreach (var key in new[] { "images", "buffers" })
            {
                if (!(json[key] is JArray arr)) continue;
                foreach (var item in arr)
                {
                    var uri = (string)item["uri"];
                    if (string.IsNullOrEmpty(uri) || uri.StartsWith("data:")) continue;
                    var p = Path.GetFullPath(Path.Combine(dir, Uri.UnescapeDataString(uri)));
                    if (!File.Exists(p)) list.Add($"{(key == "images" ? "텍스처" : "데이터(.bin)")} 파일 없음: {uri}");
                }
            }
            return list;
        }

        /// <summary>glTFast 가져오기 오류 (가져오기 창의 빨간 줄).</summary>
        static IEnumerable<string> ImportErrors(string file)
        {
            var importer = AssetImporter.GetAtPath(file);
            if (importer == null) return Array.Empty<string>();
            var items = new SerializedObject(importer).FindProperty("reportItems");
            if (items == null || !items.isArray) return Array.Empty<string>();
            var list = new List<string>();
            for (int i = 0; i < items.arraySize; i++)
            {
                var it = items.GetArrayElementAtIndex(i);
                var type = it.FindPropertyRelative("type");
                if (type == null || (type.intValue != (int)LogType.Error && type.intValue != (int)LogType.Exception)) continue;
                var code = it.FindPropertyRelative("code");
                string codeName = code != null && code.enumValueIndex >= 0 && code.enumValueIndex < code.enumNames.Length ? code.enumNames[code.enumValueIndex] : "?";
                var msgs = it.FindPropertyRelative("messages");
                var parts = new List<string>();
                if (msgs != null && msgs.isArray) for (int k = 0; k < msgs.arraySize; k++) parts.Add(msgs.GetArrayElementAtIndex(k).stringValue);
                list.Add($"가져오기 오류 {codeName} {string.Join(" ", parts)}".Trim());
            }
            return list;
        }

        // ───────────────────────── 기준 사진·비교

        static void CompareWithBaseline(Result r, Texture2D now)
        {
            var basePath = Path.Combine(BaselineDir, r.id + ".png");
            if (!File.Exists(basePath)) { r.thumb_new = true; return; }
            var before = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            before.LoadImage(File.ReadAllBytes(basePath));
            float diff = 1f;
            if (before.width == now.width && before.height == now.height)
            {
                var a = before.GetPixels32();
                var c = now.GetPixels32();
                int changed = 0;
                for (int i = 0; i < a.Length; i++)
                {
                    int d = Mathf.Max(Mathf.Max(Math.Abs(a[i].r - c[i].r), Math.Abs(a[i].g - c[i].g)), Mathf.Max(Math.Abs(a[i].b - c[i].b), Math.Abs(a[i].a - c[i].a)));
                    if (d > 24) changed++;
                }
                diff = (float)changed / a.Length;
            }
            r.thumb_diff = Round(diff * 100f) / 100f;
            if (diff > 0.003f)
            {
                r.thumb_changed = true;
                File.WriteAllBytes(Path.Combine(CompareDir, r.id + ".png"), SideBySide(before, now).EncodeToPNG());
            }
            Object.DestroyImmediate(before);
        }

        /// <summary>왼쪽 = 전, 오른쪽 = 후 (밝은 회색 바탕에 겹쳐서, 가운데 짙은 줄).</summary>
        static Texture2D SideBySide(Texture2D a, Texture2D b)
        {
            const int gap = 6;
            int h = Mathf.Max(a.height, b.height), w = a.width + gap + b.width;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var bg = new Color(0.9f, 0.9f, 0.9f, 1f);
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            for (int y = 0; y < h; y++) for (int x = a.width; x < a.width + gap; x++) px[y * w + x] = new Color(0.25f, 0.25f, 0.25f, 1f);
            void Blit(Texture2D src, int ox)
            {
                var sp = src.GetPixels();
                for (int y = 0; y < src.height; y++)
                for (int x = 0; x < src.width; x++)
                {
                    var c = sp[y * src.width + x];
                    px[y * w + ox + x] = Color.Lerp(bg, new Color(c.r, c.g, c.b, 1f), c.a);
                }
            }
            Blit(a, 0);
            Blit(b, a.width + gap);
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        static void SaveBaseline(List<Result> results)
        {
            if (Directory.Exists(BaselineDir)) Directory.Delete(BaselineDir, true);
            Directory.CreateDirectory(BaselineDir);
            foreach (var r in results)
            {
                var thumb = Path.Combine(ThumbDir, r.id + ".png");
                if (r.thumb != null && File.Exists(thumb)) File.Copy(thumb, Path.Combine(BaselineDir, r.id + ".png"), true);
            }
            File.WriteAllText(Path.Combine(BaselineDir, "saved_at.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        }

        static string BaselineTime()
        {
            var f = Path.Combine(BaselineDir, "saved_at.txt");
            return File.Exists(f) ? File.ReadAllText(f).Trim() : "";
        }

        // ───────────────────────── 결과 파일

        static void WriteJson(ModelCatalog catalog, List<Result> results, List<string> orphans, List<string> unusedTex,
            List<string> catalogErrors, bool savedBaseline, bool hasBaseline)
        {
            var o = new JObject
            {
                ["checked_at"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                ["catalog_updated"] = catalog.Updated ?? "",
                ["thumbs_dir"] = ThumbDir.Replace('\\', '/'),
                ["baseline"] = savedBaseline ? "saved" : hasBaseline ? BaselineTime() : "",
                ["summary"] = new JObject
                {
                    ["models"] = results.Count,
                    ["problems"] = results.Sum(r => r.problems.Count) + orphans.Count + catalogErrors.Count,
                    ["warnings"] = results.Sum(r => r.warnings.Count),
                    ["orphan_files"] = orphans.Count,
                    ["thumbs_changed"] = results.Count(r => r.thumb_changed),
                    ["thumbs_new"] = results.Count(r => r.thumb_new),
                },
                ["categories"] = JObject.FromObject(catalog.Categories),
                ["catalog_errors"] = new JArray(catalogErrors),
                ["orphan_files"] = new JArray(orphans),
                ["unused_textures"] = new JArray(unusedTex),
                ["models"] = JArray.FromObject(results),
            };
            File.WriteAllText(Path.Combine(OutDir, "report.json"), o.ToString(Formatting.Indented), new UTF8Encoding(false));
        }

        static void WriteMarkdown(ModelCatalog catalog, List<Result> results, List<string> orphans, List<string> unusedTex,
            List<string> catalogErrors, bool savedBaseline, bool hasBaseline)
        {
            var sb = new StringBuilder();
            int nProb = results.Sum(r => r.problems.Count) + orphans.Count + catalogErrors.Count;
            int nWarn = results.Sum(r => r.warnings.Count);
            var changed = results.Where(r => r.thumb_changed).ToList();
            sb.AppendLine("# 모델 점검 결과");
            sb.AppendLine();
            sb.AppendLine($"{DateTime.Now:yyyy-MM-dd HH:mm} · 목록 {results.Count}개 · **문제 {nProb}** · 경고 {nWarn} · 목록에 없는 파일 {orphans.Count} · 사진 바뀜 {changed.Count}");
            sb.AppendLine(savedBaseline ? "- 이번 썸네일을 **기준 사진**으로 저장함 (다음 점검부터 바뀐 모델을 비교)"
                : hasBaseline ? $"- 기준 사진: {BaselineTime()} 저장분과 비교"
                : "- 기준 사진 없음 — 모델을 바꾸기 전에 `tools/unity.sh check-models --baseline`");
            sb.AppendLine($"- 썸네일: `asset_board/thumbs/<id>.png` · 분류별 모아 보기: `sheet_<분류>.png`");
            sb.AppendLine();

            sb.AppendLine("## 문제 — 먼저 고칠 것");
            var probRows = new List<string>();
            foreach (var err in catalogErrors) probRows.Add($"| (목록) | | {err} |");
            foreach (var f in orphans) probRows.Add($"| (파일) | | 목록에 없는 모델 파일: `{f}` — 항목을 추가할 것 |");
            foreach (var r in results) foreach (var p in r.problems) probRows.Add($"| `{r.id}` | {r.name_ko} | {p} |");
            WriteRows(sb, "| id | 이름 | 내용 |", probRows);

            sb.AppendLine("## 경고");
            var warnRows = new List<string>();
            foreach (var r in results) foreach (var w in r.warnings) warnRows.Add($"| `{r.id}` | {r.name_ko} | {w} |");
            WriteRows(sb, "| id | 이름 | 내용 |", warnRows);

            if (hasBaseline)
            {
                sb.AppendLine("## 썸네일이 바뀐 모델 — `compare/<id>.png` (왼쪽 전, 오른쪽 후)");
                var rows = changed.Select(r => $"| `{r.id}` | {r.name_ko} | {r.thumb_diff:P0} |").ToList();
                rows.AddRange(results.Where(r => r.thumb_new).Select(r => $"| `{r.id}` | {r.name_ko} | 새 모델 (기준 사진 없음) |"));
                WriteRows(sb, "| id | 이름 | 바뀐 정도 |", rows);
            }

            sb.AppendLine("## 전체");
            foreach (var cat in catalog.Categories)
            {
                var list = results.Where(r => r.category == cat.Key).ToList();
                if (list.Count == 0) continue;
                sb.AppendLine($"### {cat.Value} ({cat.Key}) {list.Count}개");
                sb.AppendLine("| id | 이름 | 맞춤 | 게임 크기 폭×키×깊이(m) | 원본 배율 | 삼각형 | 뼈대·동작 | 상태 |");
                sb.AppendLine("|---|---|---|---|---|---|---|---|");
                foreach (var r in list)
                {
                    string size = r.game_size == null ? "-" : $"{r.game_size[0]:0.##}×{r.game_size[1]:0.##}×{r.game_size[2]:0.##}";
                    string rig = r.rigged ? $"있음·{r.clips.Count}" : r.clips.Count > 0 ? $"없음·{r.clips.Count}" : "-";
                    string state = r.problems.Count > 0 ? $"❌ {r.problems.Count}" : r.warnings.Count > 0 ? $"⚠️ {r.warnings.Count}" : "✅";
                    if (!r.used) state += " (안 씀)";
                    sb.AppendLine($"| `{r.id}` | {r.name_ko} | {r.fit} | {size} | ×{r.scale:0.###} | {r.triangles:N0} | {rig} | {state} |");
                }
                sb.AppendLine();
            }

            var unused = results.Where(r => !r.used).Select(r => $"`{r.id}`").ToList();
            sb.AppendLine($"## 게임에서 안 쓰는 모델 {unused.Count}개 (used_by 비어 있음 — 지우지 않고 둠)");
            sb.AppendLine(unused.Count == 0 ? "(없음)" : string.Join(" ", unused));
            sb.AppendLine();
            sb.AppendLine($"## 어느 모델도 안 쓰는 텍스처 {unusedTex.Count}개");
            sb.AppendLine(unusedTex.Count == 0 ? "(없음)" : string.Join("\n", unusedTex.Select(t => $"- `{t}`")));
            File.WriteAllText(Path.Combine(OutDir, "report.md"), sb.ToString(), new UTF8Encoding(false));
        }

        static void WriteRows(StringBuilder sb, string header, List<string> rows)
        {
            if (rows.Count == 0) { sb.AppendLine("(없음)"); sb.AppendLine(); return; }
            sb.AppendLine(header);
            sb.AppendLine(Regex.Replace(header, "[^|]+", "---"));
            foreach (var row in rows) sb.AppendLine(row);
            sb.AppendLine();
        }
    }
}
