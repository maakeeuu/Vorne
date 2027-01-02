using System;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vorne.Visual;

namespace Vorne.EditorTools
{
    // Only the build copy of the QA client receives the overlay readback shader.
    internal sealed class ScreenProof:IProcessSceneWithReport
    {
        public int callbackOrder=>400;
        public void OnProcessScene(Scene scene,BuildReport report)
        {
            if(report==null||scene.path!=Project.ClientScene||Environment.GetEnvironmentVariable("VORNE_QA")!="1")return;
            var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/Vorne/Visual/CanvasCapture.shader");
            if(!shader)throw new BuildFailedException("Missing CanvasCapture");
            foreach(var root in scene.GetRootGameObjects())
            foreach(var a in root.GetComponentsInChildren<HarborAssets>(true))a.Capture=shader;
        }
    }
}
