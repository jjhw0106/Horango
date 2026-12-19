using System.Collections;
using System.IO;
using Horango.Fx;
using Horango.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Horango.Tests
{
    /// <summary>
    /// 켜자마자 타이틀 화면이 뜨는 실제 시작 경로 (자동 시연은 타이틀을 건너뛰므로 따로 본다).
    /// 저장을 쓰지 않는 채로 타이틀만 강제로 띄워: 게임 멈춤·HUD 숨김 → 사진 unity/Build/demo/00_title_boot.png → [새 게임] → 게임 시작.
    /// </summary>
    public class TitlePlayTest
    {
        [UnityTest, Timeout(180000)]
        public IEnumerator BootsToTitle_ThenNewGameStarts()
        {
            // 앞선 시연이 남긴 HUD·카메라·메뉴를 치운다 (GameApp 은 장면을 다시 불러올 때만 지워짐)
            foreach (var name in new[] { "HUD", "Menus", "Main Camera", "Game" })
                foreach (var old in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include))
                    if (old != null && old.name == name && old.transform.parent == null) Object.Destroy(old);
            yield return null;
            GamePause.Set(false);
            Time.timeScale = 1f;

#if UNITY_EDITOR
            bool wasAsync = UnityEditor.EditorSettings.asyncShaderCompilation;
            UnityEditor.EditorSettings.asyncShaderCompilation = false;
            try
            {
#endif
            var go = new GameObject("Game");
            var app = go.AddComponent<GameApp>();
            app.UseSave = false;
            app.ForceTitle = true;
            float end = Time.realtimeSinceStartup + 120f;
            while ((app.Menus == null || app.Rig == null) && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsNotNull(app.Menus, "게임이 시간 안에 뜨지 않음");
            for (int i = 0; i < 20; i++) yield return null;
            // 멈춤은 장면이 자리 잡은 뒤(0.4초) 걸린다
            for (float giveUp = Time.realtimeSinceStartup + 5f; !GamePause.Paused && Time.realtimeSinceStartup < giveUp;) yield return null;

            var menus = app.Menus;
            var hudCanvas = app.Hud.GetComponent<Canvas>();
            Assert.IsTrue(menus.TitleOpen, "타이틀 화면이 떠 있어야 함");
            Assert.IsTrue(GamePause.Paused && Time.timeScale == 0f, "타이틀 동안 게임은 멈춤");
            Assert.IsFalse(hudCanvas.enabled, "타이틀 동안 HUD 숨김");
            Assert.IsTrue(app.Input.Blocked, "타이틀 동안 게임 입력 막힘");
            Assert.IsNull(menus.Top.Find("continue"), "저장이 없으면 [이어하기] 없음");
            double clock = app.State.Time;

            // 사진 (배치 모드엔 화면이 없어 카메라를 그림으로 뽑는다)
            app.Hud.UseCamera(app.Rig.Camera);
            yield return null;
            yield return null;
            var cam = app.Rig.Camera;
            var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            cam.targetTexture = rt;
            yield return null;
            yield return null;
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);
            tex.Apply();
            Directory.CreateDirectory("Build/demo");
            File.WriteAllBytes(Path.GetFullPath("Build/demo/00_title_boot.png"), tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.Destroy(rt);
            Object.Destroy(tex);
            Assert.AreEqual(clock, app.State.Time, "타이틀 동안 게임 시계는 흐르지 않음");

            // [새 게임] (저장 없음) → 바로 게임
            menus.Top.Select("new");
            menus.Top.Submit();
            for (int i = 0; i < 10; i++) yield return null;
            Assert.IsFalse(menus.AnyOpen, "새 게임을 고르면 타이틀이 닫힘");
            Assert.IsFalse(GamePause.Paused);
            Assert.AreEqual(1f, Time.timeScale, "게임이 다시 흐름");
            Assert.IsTrue(hudCanvas.enabled, "HUD 다시 보임");
            Assert.IsFalse(app.Input.Blocked, "게임 입력 다시 받음");
            double t0 = app.State.Time;
            float until = Time.realtimeSinceStartup + 5f;
            while (app.State.Time <= t0 && Time.realtimeSinceStartup < until) yield return null;
            Assert.Greater(app.State.Time, t0, "게임 시계가 다시 흐름");

            Object.Destroy(app.Hud.gameObject);
            Object.Destroy(app.Rig.gameObject);
            Object.Destroy(menus.gameObject);
            Object.Destroy(go);
            yield return null;
#if UNITY_EDITOR
            }
            finally { UnityEditor.EditorSettings.asyncShaderCompilation = wasAsync; }
#endif
        }
    }
}
