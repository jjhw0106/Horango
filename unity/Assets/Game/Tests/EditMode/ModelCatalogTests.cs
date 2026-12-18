using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Horango.Core;
using Horango.EditorTools;
using Horango.World;
using UnityEngine;

namespace Horango.Tests
{
    /// <summary>
    /// 모델 목록(model_catalog.json)이 실제 파일·코드와 맞는지 — 모델을 바꾸거나 옮긴 뒤 이 테스트가 깨지면 목록을 고친다.
    /// </summary>
    public class ModelCatalogTests
    {
        static ModelCatalog catalog;
        static ModelCatalog Catalog => catalog ??= ModelFiles.LoadCatalog();

        [Test]
        public void CatalogIsValidAndIdsAreUnique()
        {
            Assert.Greater(Catalog.Models.Count, 0, "모델 목록이 비어 있음");
            var errors = Catalog.Validate();
            Assert.IsEmpty(errors, "모델 목록 오류:\n" + string.Join("\n", errors));
        }

        [Test]
        public void EveryCatalogModelLoads()
        {
            var bad = new List<string>();
            foreach (var e in Catalog.Models)
            {
                if (ModelFiles.AssetPath(e) == null) { bad.Add($"{e.Id}: 파일 없음 (Models/{e.Path}.glb/.gltf/.fbx)"); continue; }
                if (Resources.Load<GameObject>("Models/" + e.Path) == null) bad.Add($"{e.Id}: 불러오기 실패 (Models/{e.Path})");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        /// <summary>
        /// 동작이 있다고 적힌 모델은 실제로 동작(Legacy Animation)이 붙어 나와야 한다.
        /// 새 glb를 넣으면 가져오기 설정이 기본값(Mecanim)으로 잡혀 캐릭터가 팔 벌린 채 굳는다(2026-12-18 주인공 사고) —
        /// 실패하면 `tools/unity.sh setup`을 돌리거나 .meta의 animationMethod를 1로.
        /// </summary>
        [Test]
        public void AnimatedModelsImportAsLegacy()
        {
            var bad = new List<string>();
            foreach (var e in Catalog.Models)
            {
                if (!e.Rigged || e.Anims == null || e.Anims.Count == 0) continue;
                var go = Resources.Load<GameObject>("Models/" + e.Path);
                if (go == null) continue;
                var anim = go.GetComponentInChildren<Animation>(true);
                if (anim == null || anim.GetClipCount() == 0) bad.Add($"{e.Id}: 동작이 안 붙음 (Models/{e.Path}) — 가져오기 방식이 Legacy가 아님");
            }
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void EveryModelFileIsInCatalog()
        {
            var known = new HashSet<string>(Catalog.Models.Select(m => m.Path));
            var orphans = ModelFiles.AllModelFiles().Where(f => !known.Contains(f.path)).Select(f => f.file).ToList();
            Assert.IsEmpty(orphans, "모델 목록에 없는 파일 (항목을 추가할 것):\n" + string.Join("\n", orphans));
        }

        /// <summary>코드·데이터에 적힌 모델 id는 모두 목록에 있어야 하고, 모델 파일 경로를 직접 적으면 안 된다.</summary>
        [Test]
        public void CodeAndDataUseOnlyCatalogIds()
        {
            var cats = string.Join("|", Catalog.Categories.Keys.Select(Regex.Escape));
            var idLiteral = new Regex($"\"((?:{cats})\\.[A-Za-z0-9_]+)\"");
            var pathLiteral = new Regex("\"(?:Models/)?([A-Za-z]+/[^\"\\s]+)\"");
            var modelPaths = new HashSet<string>(Catalog.Models.Select(m => m.Path));
            foreach (var f in ModelFiles.AllModelFiles()) modelPaths.Add(f.path);
            string[] oldFolders = { "nature/", "dinos/", "chars/", "gear/", "build/" };

            var files = new List<string>();
            foreach (var dir in new[] { "Assets/Game/Scripts", "Assets/Game/Editor" })
                files.AddRange(Directory.GetFiles(dir, "*.cs", SearchOption.AllDirectories));
            files.AddRange(Directory.GetFiles("Assets/Game/Resources/Data", "*.json").Where(f => !f.Replace('\\', '/').EndsWith("model_catalog.json")));

            var bad = new List<string>();
            int ids = 0;
            foreach (var file in files)
            {
                var name = file.Replace('\\', '/');
                var lines = File.ReadAllLines(file);
                for (int i = 0; i < lines.Length; i++)
                {
                    foreach (Match m in idLiteral.Matches(lines[i]))
                    {
                        ids++;
                        if (!Catalog.Has(m.Groups[1].Value)) bad.Add($"{name}:{i + 1} 목록에 없는 모델 id \"{m.Groups[1].Value}\"");
                    }
                    if (!name.EndsWith(".cs")) continue;
                    foreach (Match m in pathLiteral.Matches(lines[i]))
                    {
                        var p = m.Groups[1].Value;
                        if (modelPaths.Contains(p) || oldFolders.Any(o => p.StartsWith(o, System.StringComparison.Ordinal)))
                            bad.Add($"{name}:{i + 1} 모델 경로를 직접 적음 \"{p}\" — 목록 id를 쓸 것");
                    }
                }
            }
            Assert.Greater(ids, 0, "코드에서 모델 id를 하나도 못 찾음 (검사 방식 확인)");
            Assert.IsEmpty(bad, string.Join("\n", bad));
        }

        [Test]
        public void CodeOnlyTexturesExist()
        {
            Assert.IsNotNull(Resources.Load<Texture2D>(Models.LeafGreyTexture), "굽은 나무 잎 칠하기용 텍스처 없음: " + Models.LeafGreyTexture);
        }
    }
}
