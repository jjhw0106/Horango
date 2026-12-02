using System.Collections.Generic;
using System.IO;
using Horango.Core;

namespace Horango.EditorTools
{
    /// <summary>모델 파일·모델 목록이 있는 곳 (에디터 도구·테스트가 같이 씀).</summary>
    public static class ModelFiles
    {
        public const string Root = "Assets/Game/Resources/Models";
        public const string CatalogFile = "Assets/Game/Resources/Data/model_catalog.json";

        /// <summary>모델로 치는 파일 (같은 이름이면 앞의 것이 먼저).</summary>
        public static readonly string[] Extensions = { ".glb", ".gltf", ".fbx", ".obj" };

        /// <summary>목록을 디스크에서 새로 읽는다 (방금 고친 내용 그대로).</summary>
        public static ModelCatalog LoadCatalog() =>
            ModelCatalog.Parse(File.Exists(CatalogFile) ? File.ReadAllText(CatalogFile) : "{}");

        /// <summary>목록 항목의 실제 파일 (Assets/… 경로). 없으면 null.</summary>
        public static string AssetPath(ModelEntry e)
        {
            if (string.IsNullOrEmpty(e?.Path)) return null;
            foreach (var ext in Extensions)
            {
                var p = $"{Root}/{e.Path}{ext}";
                if (File.Exists(p)) return p;
            }
            return null;
        }

        /// <summary>Models 폴더 안 모든 모델 파일 — (목록 path 모양(확장자 없이), Assets/… 경로).</summary>
        public static List<(string path, string file)> AllModelFiles()
        {
            var list = new List<(string, string)>();
            if (!Directory.Exists(Root)) return list;
            foreach (var f in Directory.GetFiles(Root, "*", SearchOption.AllDirectories))
            {
                var ext = Path.GetExtension(f).ToLowerInvariant();
                if (System.Array.IndexOf(Extensions, ext) < 0) continue;
                var file = f.Replace('\\', '/');
                var rel = file.Substring(Root.Length + 1);
                list.Add((rel.Substring(0, rel.Length - ext.Length), file));
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Item1, b.Item1));
            return list;
        }
    }
}
