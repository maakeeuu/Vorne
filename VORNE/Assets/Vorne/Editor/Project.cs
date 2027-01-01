using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace Vorne.EditorTools
{
    public static class Project
    {
        public const string ClientScene="Assets/Vorne/Scenes/Coast.unity";
        public const string ServerScene="Assets/Vorne/Scenes/Server.unity";
        const string ProfilePath="Assets/Vorne/Scenes/Horizon.asset";

        public static void Configure()
        {
            EditorSettings.serializationMode=SerializationMode.ForceText;
            PlayerSettings.companyName="Vorne";
            PlayerSettings.productName="VORNE";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"com.vorne.archipelago");
            PlayerSettings.bundleVersion="0.1.0";
            PlayerSettings.colorSpace=ColorSpace.Linear;
            PlayerSettings.runInBackground=true;
            PlayerSettings.defaultScreenWidth=1920;
            PlayerSettings.defaultScreenHeight=1080;
            PlayerSettings.fullScreenMode=FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow=true;
            PlayerSettings.enableFrameTimingStats=true;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,new[]{GraphicsDeviceType.Direct3D12,GraphicsDeviceType.Direct3D11});
            // Only untouched starter content produced by this project's Unity template.
            foreach (string path in new[]{"Assets/Readme.asset","Assets/TutorialInfo","Assets/Scenes/SampleScene.unity",
                         "Assets/InputSystem_Actions.inputactions","Assets/Resources/BillingMode.json"})
                if(AssetDatabase.LoadMainAssetAtPath(path)!=null) AssetDatabase.DeleteAsset(path);
            if(!AssetDatabase.IsValidFolder("Assets/Vorne/Scenes")) AssetDatabase.CreateFolder("Assets/Vorne","Scenes");

            HDRenderPipelineAsset balanced=null;
            foreach(string guid in AssetDatabase.FindAssets("t:HDRenderPipelineAsset",new[]{"Assets/Settings"}))
            {
                var asset=AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (!asset) continue;
                var s=asset.currentPlatformRenderPipelineSettings;
                s.supportWater=true;
                s.supportWaterDecals=false;
                s.supportRayTracing=false;
                s.supportSSGI=false;
                s.supportSSR=asset.name.Contains("High Fidelity");
                s.supportSSRTransparent=s.supportSSR;
                s.supportVolumetricClouds=false;
                s.supportSubsurfaceScattering=false;
                s.supportDecals=true;
                s.supportLightLayers=false;
                s.supportedLitShaderMode=RenderPipelineSettings.SupportedLitShaderMode.DeferredOnly;
                asset.currentPlatformRenderPipelineSettings=s;
                if(asset.name.Contains("Balanced")) balanced=asset;
                EditorUtility.SetDirty(asset);
            }
            if(!balanced) throw new InvalidOperationException("Missing Balanced HDRP asset.");
            GraphicsSettings.defaultRenderPipeline=balanced;
            var qualities=new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            qualities.FindProperty("m_CurrentQuality").intValue=1;
            var standalone=qualities.FindProperty("m_PerPlatformDefaultQuality")?.FindPropertyRelative("Standalone");
            if(standalone!=null) standalone.intValue=1;
            qualities.ApplyModifiedPropertiesWithoutUndo();
            QualitySettings.SetQualityLevel(1,true);
            if(!File.Exists(ServerScene)) {
                Scene server=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                new GameObject("VORNE Server");
                EditorSceneManager.SaveScene(server,ServerScene);
            }
            if(!File.Exists(ClientScene)) MakeCoast();
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ClientScene,true)};
            AssetDatabase.SaveAssets();
            Validate();
        }

        static T Add<T>(VolumeProfile p) where T:VolumeComponent
        {
            var c=p.Add<T>(false);
            c.name=typeof(T).Name;
            c.hideFlags=HideFlags.HideInHierarchy|HideFlags.HideInInspector;
            AssetDatabase.AddObjectToAsset(c,p);
            return c;
        }
        static void MakeCoast()
        {
            Scene coast=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            var view=new GameObject("First person",typeof(Camera),typeof(HDAdditionalCameraData),typeof(AudioListener));
            view.tag="MainCamera";
            view.transform.position=new Vector3(0,3,-125);
            var camera=view.GetComponent<Camera>();
            camera.nearClipPlane=.045f; camera.farClipPlane=1850; camera.fieldOfView=73;
            camera.allowHDR=true;
            var extra=view.GetComponent<HDAdditionalCameraData>();
            extra.clearColorMode=HDAdditionalCameraData.ClearColorMode.Sky;
            extra.volumeLayerMask=1;
            extra.antialiasing=HDAdditionalCameraData.AntialiasingMode.TemporalAntialiasing;
            var light=new GameObject("Southwest sun",typeof(Light),typeof(HDAdditionalLightData)).GetComponent<Light>();
            light.type=LightType.Directional;
            light.color=new Color(1f,.93f,.81f);
            light.intensity=79000;
            light.shadows=LightShadows.Soft;
            light.transform.rotation=Quaternion.Euler(38,118,0);
            RenderSettings.sun=light;
            var volume=new GameObject("Marine air",typeof(Volume)).GetComponent<Volume>();
            volume.isGlobal=true;
            var profile=ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile,ProfilePath);
            volume.sharedProfile=profile;
            var sky=Add<VisualEnvironment>(profile);
            sky.skyType.Override((int)SkyType.PhysicallyBased);
            sky.skyAmbientMode.Override(SkyAmbientMode.Dynamic);
            var physics=Add<PhysicallyBasedSky>(profile);
            physics.groundTint.Override(new Color(.15f,.2f,.17f));
            physics.horizonTint.Override(new Color(.94f,.99f,1));
            physics.zenithTint.Override(new Color(.66f,.84f,1));
            var exp=Add<Exposure>(profile);
            exp.mode.Override(ExposureMode.Fixed);
            exp.fixedExposure.Override(14.1f);
            var fog=Add<Fog>(profile);
            fog.enabled.Override(true);
            fog.meanFreePath.Override(532);
            fog.baseHeight.Override(2);
            fog.maximumHeight.Override(195);
            fog.enableVolumetricFog.Override(false);
            fog.tint.Override(new Color(.82f,.95f,1));
            var tm=Add<Tonemapping>(profile);
            tm.mode.Override(TonemappingMode.ACES);
            var bloom=Add<Bloom>(profile);
            bloom.intensity.Override(.11f); bloom.threshold.Override(1.25f);
            Add<HDShadowSettings>(profile).maxShadowDistance.Override(106);
            Add<WaterRendering>(profile).enable.Override(true);
            var water=new GameObject("Ocean",typeof(WaterSurface)).GetComponent<WaterSurface>();
            water.surfaceType=WaterSurfaceType.OceanSeaLake;
            water.geometryType=WaterGeometryType.Infinite;
            water.largeWindSpeed=14; water.largeBand0Multiplier=.18f; water.largeBand1Multiplier=.32f;
            water.ripples=true; water.ripplesWindSpeed=8;
            water.refractionColor=new Color(.085f,.73f,.75f);
            water.scatteringColor=new Color(.03f,.39f,.39f);
            water.maxRefractionDistance=2.8f; water.absorptionDistance=11.6f;
            water.ambientScattering=.2f; water.caustics=true; water.causticsIntensity=.64f;
            water.underWater=true; water.volumeDepth=90;
            water.absorptionDistanceMultiplier=1.6f;
            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(coast,ClientScene);
        }
        public static void Validate()
        {
            var server=EditorSceneManager.OpenScene(ServerScene);
            if(server.GetRootGameObjects().Any(go=>go.GetComponentInChildren<Camera>() || go.GetComponentInChildren<Renderer>()||
                go.GetComponentInChildren<AudioListener>()|| go.GetComponentInChildren<AudioSource>()||go.GetComponentInChildren<Canvas>()))
                throw new BuildFailedException("Visual reference in server scene");
            var coast=EditorSceneManager.OpenScene(ClientScene);
            foreach(var root in coast.GetRootGameObjects())
                foreach(var t in root.GetComponentsInChildren<Transform>(true))
                    if(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)>0)
                        throw new BuildFailedException("Missing script "+t.name);
            var p=Object.FindAnyObjectByType<Volume>().sharedProfile;
            if(!p || !p.TryGet<WaterRendering>(out var water) || !water.enable.value ||
               !Object.FindAnyObjectByType<WaterSurface>().underWater || !Camera.main)
                throw new BuildFailedException("Camera or ocean setup");
            foreach(string guid in AssetDatabase.FindAssets("t:HDRenderPipelineAsset",new[]{"Assets/Settings"}))
                if(!AssetDatabase.LoadAssetAtPath<HDRenderPipelineAsset>(AssetDatabase.GUIDToAssetPath(guid)).currentPlatformRenderPipelineSettings.supportWater)
                    throw new BuildFailedException("Water unavailable in quality tier");
            Debug.Log($"VORNE validated HDRP {GraphicsSettings.defaultRenderPipeline.name}, {QualitySettings.names.Length} presets, {p.components.Count} overrides, separate server scene");
        }
        public static void Client() => Build(false);
        public static void Server() => Build(true);
        public static void Identity(string folder)
        {
            string compiler=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "Microsoft.NET","Framework64","v4.0.30319","csc.exe");
            string helper=Path.GetFullPath(Path.Combine(folder,"VorneIdentity.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(helper));
            var info=new System.Diagnostics.ProcessStartInfo(compiler,
                "/nologo /optimize+ /out:\""+helper+"\" ServerCertificate.cs") {
                UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=Path.GetFullPath("../Tools/Identity")
            };
            using var proc=System.Diagnostics.Process.Start(info);
            if(!proc.WaitForExit(30000)||proc.ExitCode!=0||!File.Exists(helper))
                throw new BuildFailedException("Certificate helper could not be compiled with .NET Framework 4.8");
        }
        static void Build(bool server)
        {
            string root=Environment.GetEnvironmentVariable("VORNE_BUILD_ROOT");
            if(string.IsNullOrEmpty(root)) root=Path.GetFullPath("../Build");
            string output=Path.Combine(root,server ? "Server/VorneServer.exe":"Client/Vorne.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            BuildPlayerOptions options=new BuildPlayerOptions {
                extraScriptingDefines=Environment.GetEnvironmentVariable("VORNE_QA")=="1"
                    ? new[]{"VORNE_QA"} : Array.Empty<string>(),
                scenes=new[]{server?ServerScene:ClientScene},
                locationPathName=output, target=BuildTarget.StandaloneWindows64,
                subtarget=(int)(server?StandaloneBuildSubtarget.Server:StandaloneBuildSubtarget.Player),
                options=BuildOptions.CompressWithLz4
            };
            var report=BuildPipeline.BuildPlayer(options);
            Debug.Log($"VORNE {report.summary.result} {report.summary.totalTime} {report.summary.totalSize} bytes errors={report.summary.totalErrors} warnings={report.summary.totalWarnings}");
            if(report.summary.result!=BuildResult.Succeeded) throw new BuildFailedException("VORNE build failed");
            Identity(Path.GetDirectoryName(output));
        }
    }
}
