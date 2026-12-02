using System.Collections.Generic;
using System.Text.RegularExpressions;
using Newtonsoft.Json;

namespace Horango.Core
{
    /// <summary>
    /// 3D 모델 목록(<c>Resources/Data/model_catalog.json</c>) — 게임이 쓰는 모델은 전부 여기 id로 부른다.
    /// 모델을 바꿀 때는 파일을 폴더에 넣고 이 목록의 항목(path·size_m 등)만 고친다. 코드에는 id만 적는다.
    /// </summary>
    public sealed class ModelCatalog
    {
        [JsonProperty("version")] public int Version;
        [JsonProperty("updated")] public string Updated;
        /// <summary>분류 영문 이름 → 한글 이름 (폴더 이름과 같다).</summary>
        [JsonProperty("categories")] public Dictionary<string, string> Categories = new Dictionary<string, string>();
        [JsonProperty("models")] public List<ModelEntry> Models = new List<ModelEntry>();

        [JsonIgnore] readonly Dictionary<string, ModelEntry> byId = new Dictionary<string, ModelEntry>();

        public static ModelCatalog Parse(string json)
        {
            var c = JsonConvert.DeserializeObject<ModelCatalog>(json) ?? new ModelCatalog();
            c.Categories ??= new Dictionary<string, string>();
            c.Models ??= new List<ModelEntry>();
            foreach (var m in c.Models)
                if (m?.Id != null && !c.byId.ContainsKey(m.Id)) c.byId[m.Id] = m;
            return c;
        }

        /// <summary>없는 id면 null.</summary>
        public ModelEntry Get(string id) => id != null && byId.TryGetValue(id, out var m) ? m : null;

        public bool Has(string id) => id != null && byId.ContainsKey(id);

        /// <summary>id 모양: 분류.소문자_밑줄 (예: creatures.velociraptor)</summary>
        public static readonly Regex IdPattern = new Regex(@"^[a-z]+\.[a-z0-9_]+$");

        /// <summary>목록 자체의 잘못(빈 칸·겹치는 id·분류와 맞지 않는 id나 경로)을 찾는다. 비어 있으면 정상.</summary>
        public List<string> Validate()
        {
            var errors = new List<string>();
            var ids = new HashSet<string>();
            var paths = new HashSet<string>();
            foreach (var m in Models)
            {
                if (m == null) { errors.Add("빈 항목이 있음"); continue; }
                string who = m.Id ?? "(id 없음)";
                if (string.IsNullOrEmpty(m.Id)) { errors.Add("id가 빈 항목: " + m.Path); continue; }
                if (!ids.Add(m.Id)) errors.Add($"{who}: id가 겹침");
                if (!IdPattern.IsMatch(m.Id)) errors.Add($"{who}: id는 '분류.소문자_밑줄' 모양이어야 함");
                if (string.IsNullOrEmpty(m.Category) || !Categories.ContainsKey(m.Category)) errors.Add($"{who}: 모르는 분류 '{m.Category}'");
                else if (!m.Id.StartsWith(m.Category + ".")) errors.Add($"{who}: id 앞부분이 분류({m.Category})와 다름");
                if (string.IsNullOrEmpty(m.Path)) errors.Add($"{who}: path가 비어 있음");
                else
                {
                    if (!paths.Add(m.Path)) errors.Add($"{who}: path가 다른 항목과 겹침 ({m.Path})");
                    if (m.Category != null && !m.Path.StartsWith(m.Category + "/")) errors.Add($"{who}: 파일이 분류 폴더({m.Category}/) 밖에 있음");
                    if (Regex.IsMatch(m.Path, @"\.(glb|gltf|fbx|obj)$")) errors.Add($"{who}: path에는 확장자를 빼고 적음");
                }
                if (string.IsNullOrEmpty(m.NameKo)) errors.Add($"{who}: name_ko가 비어 있음");
                if (m.Size != null && (m.Size.Width < 0 || m.Size.Height < 0)) errors.Add($"{who}: size_m이 음수");
                if (m.Size?.WidthValue != null && m.Size?.HeightValue != null) errors.Add($"{who}: size_m에는 width·height 중 하나만 적음");
            }
            return errors;
        }
    }

    public sealed class ModelEntry
    {
        [JsonProperty("id")] public string Id;
        [JsonProperty("category")] public string Category;
        /// <summary>하위 폴더·종류 (trees, weapons …) 또는 빈 값.</summary>
        [JsonProperty("sub")] public string Sub = "";
        /// <summary>변형끼리 묶는 이름 (나무 1~5 → common_tree) 또는 빈 값.</summary>
        [JsonProperty("group")] public string Group = "";
        [JsonProperty("name_ko")] public string NameKo;
        /// <summary>Resources/Models/ 아래 경로, 확장자 없이.</summary>
        [JsonProperty("path")] public string Path;
        /// <summary>게임에서 맞추는 크기(m). 둘 다 없으면 원래 크기.</summary>
        [JsonProperty("size_m")] public ModelSize Size = new ModelSize();
        [JsonProperty("rigged")] public bool Rigged;
        [JsonProperty("anims")] public List<string> Anims = new List<string>();
        [JsonProperty("attach")] public List<string> Attach = new List<string>();
        [JsonProperty("source")] public string Source = "";
        [JsonProperty("used_by")] public List<string> UsedBy = new List<string>();
        [JsonProperty("notes")] public string Notes = "";

        [JsonIgnore] public bool Used => UsedBy != null && UsedBy.Count > 0;
        [JsonIgnore] public float Width => Size?.Width ?? 0;
        [JsonIgnore] public float Height => Size?.Height ?? 0;
    }

    /// <summary>width = 가장 긴 수평 변(m), height = 키(m). 하나만 적는다.</summary>
    public sealed class ModelSize
    {
        [JsonProperty("width", NullValueHandling = NullValueHandling.Ignore)] public float? WidthValue;
        [JsonProperty("height", NullValueHandling = NullValueHandling.Ignore)] public float? HeightValue;

        [JsonIgnore] public float Width => WidthValue ?? 0;
        [JsonIgnore] public float Height => HeightValue ?? 0;
    }
}
