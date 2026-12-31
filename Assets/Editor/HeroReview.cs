using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Anathema.EditorTools
{
    public static class HeroReview
    {
        // Standalone review player. Launch with -reviewHeroes to capture every tooltip.
        public static void Build()
        {
            NetSceneBuilder.BuildHeroes();
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Menu.unity" },
                locationPathName = "Builds/Review/ArenaReview.exe",
                target = BuildTarget.StandaloneWindows64,
                extraScriptingDefines = new[] { "ARENA_REVIEW" }
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.InvalidOperationException("Arena review build failed");
        }
    }
}
