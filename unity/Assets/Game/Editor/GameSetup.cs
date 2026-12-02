using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Horango.EditorTools
{
    /// <summary>
    /// 프로젝트 설정을 코드로 맞춘다 (에디터 클릭 대신). 여러 번 실행해도 결과가 같다.
    ///   메뉴: Horango ▸ Setup
    ///   명령줄: tools/unity.sh setup
    /// </summary>
    public static class GameSetup
    {
        public const string ScenePath = "Assets/Game/Scenes/Main.unity";
        const string MatDir = "Assets/Game/Resources/Materials";

        [MenuItem("Horango/Setup")]
        public static void Run()
        {
            EnsureMaterials();
            ConfigureTextures();
            ConfigureModels();
            EnsureScene();
            ConfigurePlayer();
            ConfigurePipeline();
            AssetDatabase.SaveAssets();
            Debug.Log("[horango] Setup 완료");
        }

        static Material Upsert(string name, string shaderName)
        {
            Directory.CreateDirectory(MatDir);
            string path = $"{MatDir}/{name}.mat";
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception("셰이더 없음: " + shaderName);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            return mat;
        }

        static void EnsureMaterials()
        {
            // 땅: 반사·반짝임 없는 무광
            var ground = Upsert("Ground", "Universal Render Pipeline/Lit");
            ground.SetColor("_BaseColor", Color.white);
            ground.SetFloat("_Smoothness", 0f);
            ground.SetFloat("_SpecularHighlights", 0f);
            ground.SetFloat("_EnvironmentReflections", 0f);
            ground.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            ground.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            EditorUtility.SetDirty(ground);

            // 물: 반투명 + 햇빛 반짝임
            var water = Upsert("Water", "Universal Render Pipeline/Lit");
            water.SetFloat("_Surface", 1f);
            water.SetFloat("_Blend", 0f);
            water.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            water.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            water.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            water.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            water.SetFloat("_ZWrite", 0f);
            water.SetFloat("_ReceiveShadows", 1f);
            water.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            water.SetOverrideTag("RenderType", "Transparent");
            water.renderQueue = (int)RenderQueue.Transparent;
            water.SetShaderPassEnabled("DepthOnly", false);
            water.SetShaderPassEnabled("ShadowCaster", false);
            water.SetColor("_BaseColor", new Color(0.20f, 0.56f, 0.66f, 0.58f));
            water.SetFloat("_Smoothness", 0.93f);
            water.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(water);

            // 불꽃 덩어리: 빛 안 받는 밝은 색 (HDR 색이라 빛 번짐이 생김)
            var flame = Upsert("Flame", "Universal Render Pipeline/Unlit");
            flame.SetColor("_BaseColor", new Color(3.2f, 1.1f, 0.25f));
            EditorUtility.SetDirty(flame);

            // 건축 미리보기: 반투명 단색
            var ghost = Upsert("Ghost", "Universal Render Pipeline/Unlit");
            ghost.SetFloat("_Surface", 1f);
            ghost.SetFloat("_Blend", 0f);
            ghost.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            ghost.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            ghost.SetFloat("_ZWrite", 0f);
            ghost.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            ghost.SetOverrideTag("RenderType", "Transparent");
            ghost.renderQueue = (int)RenderQueue.Transparent;
            ghost.SetColor("_BaseColor", new Color(0.45f, 1f, 0.5f, 0.45f));
            EditorUtility.SetDirty(ghost);

            // 걷어낸 나뭇잎: 반투명 (캐릭터 앞 나무)
            var leafFade = Upsert("LeafFade", "Universal Render Pipeline/Lit");
            leafFade.SetFloat("_Surface", 1f);
            leafFade.SetFloat("_Blend", 0f);
            leafFade.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            leafFade.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            leafFade.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            leafFade.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            leafFade.SetFloat("_ZWrite", 0f);
            leafFade.SetFloat("_Cull", 0f);
            leafFade.SetFloat("_Smoothness", 0f);
            leafFade.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            leafFade.SetOverrideTag("RenderType", "Transparent");
            leafFade.renderQueue = (int)RenderQueue.Transparent;
            leafFade.SetShaderPassEnabled("ShadowCaster", false);
            leafFade.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(leafFade);

            // 파편 입자: 불투명 단색 (색은 입자마다)
            var chip = Upsert("Chip", "Universal Render Pipeline/Particles/Unlit");
            chip.SetFloat("_Surface", 0f);
            chip.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(chip);

            // 불꽃 입자: 더하기 섞기
            var fire = Upsert("Fire", "Universal Render Pipeline/Particles/Unlit");
            fire.SetFloat("_Surface", 1f);
            fire.SetFloat("_Blend", 2f); // Additive
            fire.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            fire.SetFloat("_DstBlend", (float)BlendMode.One);
            fire.SetFloat("_ZWrite", 0f);
            fire.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            fire.SetOverrideTag("RenderType", "Transparent");
            fire.renderQueue = (int)RenderQueue.Transparent;
            fire.SetColor("_BaseColor", new Color(1.6f, 1.1f, 0.7f, 1f));
            var particleTex = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (particleTex != null) fire.SetTexture("_BaseMap", particleTex);
            EditorUtility.SetDirty(fire);
        }

        /// <summary>
        /// 잎·풀처럼 구멍 뚫린(알파) 텍스처는 멀리서 볼 때 잎이 숭숭 빠져 보이지 않게 밉맵 덮임 보존을 켠다.
        /// </summary>
        public static void ConfigureTextures()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { ModelFiles.Root + "/environment" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) continue;
                if (!ti.DoesSourceTextureHaveAlpha() || path.Contains("_Normal")) continue;
                if (ti.mipMapsPreserveCoverage && Mathf.Approximately(ti.alphaTestReferenceValue, 0.35f)) continue;
                ti.mipMapsPreserveCoverage = true;
                ti.alphaTestReferenceValue = 0.35f;
                ti.SaveAndReimport();
            }
        }

        /// <summary>
        /// 뼈대 있는 모델(모델 목록에서 rigged: true — 사람·공룡)은 Legacy 애니메이션으로 가져와야
        /// 컨트롤러 없이 Animation 컴포넌트로 바로 재생된다. glTF(glTFast)와 FBX 둘 다.
        /// </summary>
        public static void ConfigureModels()
        {
            foreach (var e in ModelFiles.LoadCatalog().Models)
            {
                if (e == null || !e.Rigged) continue;
                var path = ModelFiles.AssetPath(e);
                if (path == null) continue;
                var importer = AssetImporter.GetAtPath(path);
                if (importer == null) continue;
                if (importer is ModelImporter fbx)
                {
                    if (fbx.animationType == ModelImporterAnimationType.Legacy) continue;
                    fbx.animationType = ModelImporterAnimationType.Legacy;
                    fbx.SaveAndReimport();
                    continue;
                }
                var so = new SerializedObject(importer);
                var prop = so.FindProperty("importSettings.animationMethod");
                if (prop == null) { Debug.LogWarning("[horango] glTF 가져오기 설정(animationMethod)을 못 찾음: " + path); continue; }
                if (prop.intValue == 1) continue; // 1 = Legacy
                prop.intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
                importer.SaveAndReimport();
            }
        }

        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                new GameObject("Game").AddComponent<GameApp>();
                Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Horango";
            PlayerSettings.productName = "Horango";
            PlayerSettings.runInBackground = true;
            PlayerSettings.defaultScreenWidth = 1600;
            PlayerSettings.defaultScreenHeight = 900;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
        }

        static void ConfigurePipeline()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset", new[] { "Assets/Settings" }))
            {
                var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (urp == null || !urp.name.StartsWith("PC")) continue;
                urp.msaaSampleCount = 4;
                urp.shadowDistance = 60f;
                EditorUtility.SetDirty(urp);
            }
        }
    }
}
