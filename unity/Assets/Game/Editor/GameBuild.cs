using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Horango.EditorTools
{
    /// <summary>
    /// 빌드. 결과는 unity/Build/&lt;대상&gt;/ (git 제외).
    ///   PC: tools/unity.sh build-win → unity/Build/Windows/Horango.exe
    /// </summary>
    public static class GameBuild
    {
        [MenuItem("Horango/Build Windows")]
        public static void Windows() => Build(BuildTarget.StandaloneWindows64, "Build/Windows/Horango.exe");

        [MenuItem("Horango/Build WebGL")]
        public static void WebGL() => Build(BuildTarget.WebGL, "Build/WebGL");

        static void Build(BuildTarget target, string output)
        {
            GameSetup.Run();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output,
                target = target,
                options = BuildOptions.None,
            });
            var s = report.summary;
            Debug.Log($"[horango] 빌드 {s.result}: {output} ({s.totalSize / 1024 / 1024} MB, {s.totalTime.TotalSeconds:F0}초, 오류 {s.totalErrors})");
            if (Application.isBatchMode) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
