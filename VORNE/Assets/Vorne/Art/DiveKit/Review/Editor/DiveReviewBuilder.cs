#if !UNITY_SERVER
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vorne.Visual;

namespace Vorne.EditorTools.Diving
{
    // Review player only. Unity passes a transient copy of Coast to IProcessSceneWithReport.
    public sealed class DiveReviewBuilder : IProcessSceneWithReport
    {
        const string Switch = "VORNE_A01D_REVIEW_BUILD";
        public int callbackOrder => 150;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null || scene.path != Project.ClientScene ||
                Environment.GetEnvironmentVariable(Switch) != "1") return;
            var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<HarborAssets>()).Single();
            var view = stage.gameObject.AddComponent<DiveCapture>();
            view.Stage = stage;
            view.Models = new[] { "Tank", "FinL", "FinR", "Mask", "Lamp" }.Select(key =>
                AssetDatabase.LoadAssetAtPath<GameObject>(DiveKit.Root + "DIVE_" + key + ".prefab")).ToArray();
            if (view.Models.Any(m => !m)) throw new BuildFailedException("Incomplete review kit");
            Debug.Log("A01-D REVIEW injected into build only");
        }

        public static void Build()
        {
            DiveKit.Verify();
            string folder = Environment.GetEnvironmentVariable("VORNE_A01D_OUTPUT");
            if (string.IsNullOrEmpty(folder)) throw new BuildFailedException("Use Review.ps1");
            Directory.CreateDirectory(folder);
            var prior = Environment.GetEnvironmentVariable(Switch);
            try
            {
                Environment.SetEnvironmentVariable(Switch, "1");
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { Project.ClientScene },
                    locationPathName = Path.Combine(folder, "DiveReview.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    subtarget = (int)StandaloneBuildSubtarget.Player,
                    extraScriptingDefines = new[] { "VORNE_DIVE_REVIEW" },
                    options = BuildOptions.CompressWithLz4
                };
                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("Review failed");
                Debug.Log($"A01-D REVIEW built {report.summary.totalSize} bytes errors={report.summary.totalErrors} warnings={report.summary.totalWarnings}");
            }
            finally { Environment.SetEnvironmentVariable(Switch, prior); }
        }
    }
}
#endif
