using Horango.Core;
using NUnit.Framework;

namespace Horango.Tests
{
    /// <summary>
    /// 설정 값의 규칙 (GameSettings): 범위 맞추기, 음량 한 칸씩, 읽기·쓰기, 해상도 목록, 타이틀을 건너뛰는 실행.
    /// 실제 적용(소리·그림자)은 자동 시연의 메뉴 구간(DemoMenuSteps)이 본다.
    /// </summary>
    public class SettingsTests
    {
        [Test]
        public void Defaults_WhenNothingStored()
        {
            var s = GameSettings.Load(new MemorySettingsStore());
            Assert.AreEqual(1f, s.Master);
            Assert.AreEqual(0.8f, s.Sfx, "효과음 기본 크기는 설정이 생기기 전과 같아야 함");
            Assert.AreEqual(GameSettings.QualityHigh, s.Quality);
            Assert.IsTrue(s.Shake);
            Assert.IsFalse(s.HasScreen, "고른 적 없으면 창을 건드리지 않음");
            Assert.AreEqual(1f, GameSettings.Load(null).Master, "저장소가 없어도 기본값");
        }

        [Test]
        public void SaveThenLoad_RoundTrips()
        {
            var store = new MemorySettingsStore();
            var a = new GameSettings { Master = 0.4f, Sfx = 0.1f, Quality = GameSettings.QualityLow, Shake = false, Fullscreen = true, Width = 1920, Height = 1080 };
            a.Save(store);
            Assert.AreEqual(1, store.Flushes, "저장하면 바로 디스크에");
            var b = GameSettings.Load(store);
            Assert.AreEqual(0.4f, b.Master);
            Assert.AreEqual(0.1f, b.Sfx);
            Assert.AreEqual(GameSettings.QualityLow, b.Quality);
            Assert.IsFalse(b.Shake);
            Assert.IsTrue(b.Fullscreen);
            Assert.AreEqual((1920, 1080), (b.Width, b.Height));
        }

        [Test]
        public void Save_WithoutScreenChoice_LeavesScreenKeysAlone()
        {
            var store = new MemorySettingsStore();
            new GameSettings().Save(store);
            Assert.IsFalse(store.Has(GameSettings.KeyWidth) || store.Has(GameSettings.KeyHeight) || store.Has(GameSettings.KeyFullscreen));
        }

        [Test]
        public void Load_ClampsBrokenValues()
        {
            var store = new MemorySettingsStore();
            store.SetFloat(GameSettings.KeyMaster, 7f);
            store.SetFloat(GameSettings.KeySfx, float.NaN);
            store.SetInt(GameSettings.KeyQuality, 99);
            store.SetInt(GameSettings.KeyWidth, -5);
            var s = GameSettings.Load(store);
            Assert.AreEqual(1f, s.Master);
            Assert.AreEqual(0.8f, s.Sfx, "숫자가 아니면 기본값");
            Assert.AreEqual(GameSettings.QualityHigh, s.Quality, "모르는 품질 값은 높음");
            Assert.IsFalse(s.HasScreen);
        }

        [Test]
        public void StepVolume_MovesByTenPercent_AndStaysInRange()
        {
            Assert.AreEqual(0.7f, GameSettings.StepVolume(0.8f, -1), 1e-5f);
            Assert.AreEqual(0.9f, GameSettings.StepVolume(0.8f, +1), 1e-5f);
            Assert.AreEqual(1f, GameSettings.StepVolume(1f, +1), 1e-5f);
            Assert.AreEqual(0f, GameSettings.StepVolume(0f, -1), 1e-5f);
            Assert.AreEqual(0.8f, GameSettings.StepVolume(0.74f, +1), 1e-5f, "눈금에서 벗어난 값은 가까운 눈금에서 한 칸");
            // 1.0 에서 열 번 내리면 정확히 0, 다시 열 번 올리면 1 (소수 오차가 쌓이지 않음)
            float v = 1f;
            for (int i = 0; i < 10; i++) v = GameSettings.StepVolume(v, -1);
            Assert.AreEqual(0f, v);
            for (int i = 0; i < 10; i++) v = GameSettings.StepVolume(v, +1);
            Assert.AreEqual(1f, v, 1e-5f);
            Assert.AreEqual(70, GameSettings.Percent(0.7f));
            Assert.AreEqual(100, GameSettings.Percent(3f));
        }

        [Test]
        public void ResolutionChoices_FitTheDisplay_AndIncludeCurrent()
        {
            var list = GameSettings.ResolutionChoices(1920, 1080, 1600, 900);
            CollectionAssert.AreEqual(new[] { (1280, 720), (1366, 768), (1600, 900), (1920, 1080) }, list);
            // 16:10 노트북: 모니터 크기와 지금 창 크기(흔한 크기가 아님)도 목록에
            list = GameSettings.ResolutionChoices(1920, 1200, 1500, 800);
            CollectionAssert.Contains(list, (1920, 1200));
            CollectionAssert.Contains(list, (1500, 800));
            CollectionAssert.DoesNotContain(list, (2560, 1440));
            for (int i = 1; i < list.Count; i++) Assert.LessOrEqual(list[i - 1].w, list[i].w, "작은 것부터");
        }

        [Test]
        public void NextResolution_CyclesBothWays()
        {
            var list = GameSettings.ResolutionChoices(1920, 1080);
            Assert.AreEqual((1920, 1080), GameSettings.NextResolution(list, 1600, 900, +1));
            Assert.AreEqual((1280, 720), GameSettings.NextResolution(list, 1920, 1080, +1), "끝 다음은 처음");
            Assert.AreEqual((1920, 1080), GameSettings.NextResolution(list, 1280, 720, -1), "처음 이전은 끝");
            Assert.AreEqual((1600, 900), GameSettings.NextResolution(list, 1610, 905, +1), "목록에 없는 크기면 가장 가까운 것부터");
        }

        [Test]
        public void WindowedDefault_IsSmallerThanDisplay()
        {
            Assert.AreEqual((1600, 900), GameSettings.WindowedDefault(1920, 1080));
            Assert.AreEqual((1920, 1080), GameSettings.WindowedDefault(2560, 1440));
            Assert.AreEqual((1280, 720), GameSettings.WindowedDefault(1280, 720), "더 작은 게 없으면 가장 작은 것");
        }

        [Test]
        public void Title_IsSkipped_ForDemoBatchAndSaveLessRuns()
        {
            Assert.IsTrue(StartRules.ShowTitle(new[] { "Horango.exe" }, false, true), "보통 실행은 타이틀부터");
            Assert.IsTrue(StartRules.ShowTitle(null, false, true));
            Assert.IsFalse(StartRules.ShowTitle(new[] { "Horango.exe", "-demo", "out" }, false, true), "자동 시연");
            Assert.IsFalse(StartRules.ShowTitle(new[] { "Horango.exe", "-highlight" }, false, true), "하이라이트 영상");
            Assert.IsFalse(StartRules.ShowTitle(new[] { "Horango.exe", "-notitle" }, false, true));
            Assert.IsFalse(StartRules.ShowTitle(new[] { "Unity.exe" }, true, true), "배치 실행");
            Assert.IsFalse(StartRules.ShowTitle(new[] { "Unity.exe" }, false, false), "저장을 안 쓰는 실행(PlayMode 테스트)");
        }
    }
}
