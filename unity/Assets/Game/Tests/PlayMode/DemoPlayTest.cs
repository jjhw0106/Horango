using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Horango.Tests
{
    /// <summary>
    /// 실제 게임을 띄워 자동 시연으로 한 바퀴를 돌린다 (Update·AI·UI·입력 경로 포함). 사진은 unity/Build/demo/.
    /// </summary>
    public class DemoPlayTest
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator OneFullLoop()
        {
#if UNITY_EDITOR
            // 에디터는 셰이더를 처음 쓸 때 뒤에서 컴파일하고 그동안 임시 셰이더(검정·하늘색)로 그린다 —
            // 툰 셰이더가 기본으로 켜진 뒤 첫 사진의 캐릭터가 새까맣게 나와서, 시연 동안은 바로 컴파일하게 한다(빌드엔 없는 일).
            bool wasAsync = UnityEditor.EditorSettings.asyncShaderCompilation;
            UnityEditor.EditorSettings.asyncShaderCompilation = false;
            try
            {
#endif
            var go = new GameObject("Game");
            var app = go.AddComponent<GameApp>();
            app.UseSave = false;
            var demo = go.AddComponent<DemoDirector>();
            demo.OutDir = Path.GetFullPath("Build/demo");
            demo.QuitWhenDone = false;
            float end = Time.realtimeSinceStartup + 540f;
            while (!demo.Done && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsTrue(demo.Done, "시연이 시간 안에 끝나지 않음");
            foreach (var line in demo.Report) Debug.Log("[demo] " + line);
            Assert.IsEmpty(demo.Failures, string.Join("\n", demo.Failures));
            Object.Destroy(go);
#if UNITY_EDITOR
            }
            finally { UnityEditor.EditorSettings.asyncShaderCompilation = wasAsync; }
#endif
        }
    }
}
