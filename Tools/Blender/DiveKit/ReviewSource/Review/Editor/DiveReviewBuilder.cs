#if !UNITY_SERVER
using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using Vorne.Visual;

namespace Vorne.EditorTools.Diving
{
    // Review.ps1 stages this file and the recording component only during its batch build.
    public static class DiveReviewBuilder
    {
        public static void Build()
        {
            string folder = Environment.GetEnvironmentVariable("VORNE_A01D_OUTPUT");
            if (!Application.isBatchMode || string.IsNullOrEmpty(folder))
                throw new BuildFailedException("Use Review.ps1 with the project closed");
            DiveKit.Verify();
            Directory.CreateDirectory(folder);
            // Give the player a distinct scene dependency. A build callback alone can be skipped
            // when Unity reuses player data produced by the previous ordinary Coast build.
            string path = "Assets/Vorne/Art/DiveKit/Review/Capture_" + Guid.NewGuid().ToString("N") + ".unity";
            if (!AssetDatabase.CopyAsset(Project.ClientScene, path))
                throw new BuildFailedException("Could not copy the Coast scene for inspection");
            try
            {
                var scene = EditorSceneManager.OpenScene(path);
                var stage = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<HarborAssets>()).Single();
                var capture = stage.gameObject.AddComponent<DiveCapture>();
                string[] keys = { "Tank", "FinL", "FinR", "Mask", "Lamp" };
                capture.Stage = stage;
                capture.Models = keys.Select(key =>
                    AssetDatabase.LoadAssetAtPath<GameObject>(DiveKit.Root + "DIVE_" + key + ".prefab")).ToArray();
                if (capture.Models.Any(m => !m) || scene.path != path || !EditorSceneManager.SaveScene(scene, path))
                    throw new BuildFailedException("Could not stage all five prefabs");
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { path },
                    locationPathName = Path.Combine(folder, "DiveReview.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    subtarget = (int)StandaloneBuildSubtarget.Player,
                    extraScriptingDefines = new[] { "VORNE_DIVE_REVIEW" },
                    options = BuildOptions.CompressWithLz4 | BuildOptions.DetailedBuildReport
                };
                var report = BuildPipeline.BuildPlayer(options);
                if (report.summary.result != BuildResult.Succeeded) throw new BuildFailedException("Review failed");
                var used = report.packedAssets.SelectMany(a => a.contents).Select(c => c.sourceAssetPath).ToHashSet();
                var files = keys.Select(key => "DIVE_" + key + ".fbx")
                    .Concat(new[] { "Dive_Base.png", "Dive_Mask.png", "Dive_Normal.png", "M_DiveKit.mat" });
                foreach (string file in files)
                    if (!used.Contains(DiveKit.Root + file))
                        throw new BuildFailedException("Review did not include " + file);
                Debug.Log($"A01-D REVIEW built {report.summary.totalSize} bytes errors={report.summary.totalErrors} warnings={report.summary.totalWarnings}");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (!AssetDatabase.DeleteAsset(path))
                    throw new BuildFailedException("Could not remove review copy " + path);
            }
        }
    }
}
#endif
