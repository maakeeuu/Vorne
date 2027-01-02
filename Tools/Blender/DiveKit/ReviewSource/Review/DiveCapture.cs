#if (UNITY_EDITOR || VORNE_DIVE_REVIEW) && !UNITY_SERVER
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.HighDefinition;
using UnityEngine.Profiling;
using Unity.Profiling;
using UnityEngine.Experimental.Rendering;
using Vorne.Runtime;
using Vorne.Domain;

namespace Vorne.Visual
{
    // Only staged in an isolated art review player.
    public sealed class DiveCapture : MonoBehaviour
    {
        public HarborAssets Stage;
        public GameObject[] Models;
#pragma warning disable 0649
        [Serializable]
        sealed class Take
        {
            public string key, show;
            public float[] eye, target;
            public float fov;
            public int force;
            public bool studio, empty;
        }
        [Serializable] sealed class Placement { public float[] pose; }
        [Serializable]
        sealed class Plan
        {
            public Placement[] deck, studio;
            public Take[] shots;
            public int frames;
        }
#pragma warning restore 0649
        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static Vector3 Point(float[] p) => new Vector3(p[0], p[1], p[2]);
        // Counters cover the complete submitted frame. A count of −1 means unavailable on this player.
        sealed class Counter : IDisposable
        {
            ProfilerRecorder recorder;
            readonly List<long> values = new List<long>(1024);

            internal Counter(ProfilerCategory category, string name)
            {
                recorder = ProfilerRecorder.StartNew(category, name, 1);
            }

            internal void Reset() => values.Clear();
            internal void Sample()
            {
                if (recorder.Valid && recorder.Count > 0) values.Add(recorder.LastValue);
            }
            internal long Median()
            {
                if (values.Count == 0) return -1;
                values.Sort();
                return values[(values.Count - 1) / 2];
            }
            public void Dispose()
            {
                if (recorder.Valid) recorder.Dispose();
            }
        }

        Counter calls, triangles, gc;
        readonly RenderPipeline.StandardRequest request = new RenderPipeline.StandardRequest();
        readonly List<double> timings = new List<double>(1024);
        readonly List<double> gpu = new List<double>(1024);
        readonly FrameTiming[] timing = new FrameTiming[1];
        readonly StringBuilder csv = new StringBuilder(
            "shot,preset,seed,width,height,stage,forced_lod,vfov,rendered,iterations," +
            "interval_median_ms,interval_p95_ms,gpu_samples,gpu_median_ms,gpu_p95_ms," +
            "coast_instances,coast_batches,allocated_mib,draws_median,tris_median,gc_bytes_median\n");
        CoastWorld world;
        GameObject[] props;
        RenderTexture buffer;
        Transform kit;
        GameObject floor;
        Material grey;
        Camera view;
        Plan plan;
        string folder;
        Vector3 deck, studio;
        Quaternion orientation, sun;
        Color warm;
        ColorAdjustments grade;
        float contrast, saturation;
        double previous;
        int index, frames, drawn, errors;
        double started;
        bool ended;
        void Observe(string message, string trace, LogType severity)
        {
            if (severity == LogType.Error || severity == LogType.Assert || severity == LogType.Exception) errors++;
        }
        void PostFrame(ScriptableRenderContext context, Camera rendered)
        {
            if (rendered == view) drawn++;
        }
        void Start()
        {
            try
            {
                Application.logMessageReceived += Observe;
                Application.runInBackground = true;
                calls = new Counter(ProfilerCategory.Render, "Draw Calls Count");
                triangles = new Counter(ProfilerCategory.Render, "Triangles Count");
                gc = new Counter(ProfilerCategory.Memory, "GC Allocated In Frame");
                QualitySettings.SetQualityLevel(int.Parse(SessionPaths.Argument("preset", "1")), true);
                QualitySettings.vSyncCount = 0;
                folder = SessionPaths.Argument("vorneData");
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder) ||
                    File.Exists(Path.Combine(folder, "measurements.csv")))
                    throw new InvalidDataException("Expected a fresh review folder");
                plan = JsonUtility.FromJson<Plan>(File.ReadAllText(SessionPaths.Argument("plan")));
                started = Time.realtimeSinceStartupAsDouble;
                var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (plan.shots.Length < 1 || plan.frames < 64 || plan.frames > 1024 ||
                    plan.deck.Length != Models.Length || plan.studio.Length != Models.Length)
                    throw new InvalidDataException("Invalid placement or frame count");
                var allowed = new HashSet<string>(Models.Select(p => p.name.Substring(5)));
                foreach (var placement in plan.deck.Concat(plan.studio))
                    if (placement.pose?.Length != 8 || !placement.pose.All(Finite))
                        throw new InvalidDataException("Invalid placement data");
                foreach (var t in plan.shots)
                {
                    if (t.eye?.Length != 3 || t.target?.Length != 3 ||
                        !t.eye.All(Finite) || !t.target.All(Finite) || !Finite(t.fov) ||
                        (!string.IsNullOrEmpty(t.show) && t.show.Split(',').Any(m => !allowed.Contains(m))) ||
                        !Regex.IsMatch(t.key, @"^[A-Za-z0-9_-]{1,48}$") || !names.Add(t.key)
                        || t.fov < 5 || t.fov > 120 || t.force < -1 || t.force > 2 ||
                        (Point(t.eye) - Point(t.target)).sqrMagnitude < .01f ||
                        File.Exists(Path.Combine(folder, t.key + ".png")))
                        throw new InvalidDataException("Invalid or duplicate camera");
                }
                view = Stage.Camera;
                view.enabled = false;
                buffer = new RenderTexture(1920, 1080, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                if (!buffer.Create()) throw new InvalidOperationException("No HDRP capture target");
                view.targetTexture = buffer;
                request.destination = buffer;
                RenderPipelineManager.endCameraRendering += PostFrame;
                var map = WorldMap.Create(WorldSpec.Default(731));
                var ship = map.Sites.Single(site => site.Kind == SiteKind.Freighter);
                var pos = ship.Local(2, -3);
                deck = new Vector3(pos.X, ship.Surface, pos.Z);
                orientation = Quaternion.Euler(0, ship.Turn * 90, 0);
                studio = deck + Vector3.up * 400;
                world = new CoastWorld(Stage, map, new Obstacles(map), deck);
                sun = world.Sun.transform.rotation;
                warm = world.Sun.color;
                world.Profile.TryGet(out grade);
                contrast = grade.contrast.value;
                saturation = grade.saturation.value;
                kit = new GameObject("A01-D").transform;
                props = Models.Select(m => Instantiate(m, kit)).ToArray();
                var shared = props[0].GetComponentInChildren<MeshRenderer>().sharedMaterial;
                grey = new Material(shared.shader);
                grey.SetColor("_BaseColor", new Color(.14f, .14f, .14f, 1));
                grey.SetFloat("_Smoothness", .19f);
                grey.SetFloat("_Metallic", 0);
                HDMaterial.ValidateMaterial(grey);
                floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
                floor.transform.position = studio;
                floor.transform.localScale = Vector3.one * 30;
                floor.GetComponent<MeshRenderer>().sharedMaterial = grey;
                floor.GetComponent<Collider>().enabled = false;
                foreach (string id in new[] { "_BaseColorMap", "_MaskMap", "_NormalMap" })
                {
                    var t = (Texture2D)shared.GetTexture(id);
                    int estimate = 0;
                    for (int i = 0; i < t.mipmapCount; ++i)
                        estimate += (int)GraphicsFormatUtility.ComputeMipmapSize(Math.Max(1, t.width >> i), Math.Max(1, t.height >> i), t.graphicsFormat);
                    Debug.Log($"DIVE TEX {t.name} {t.format} {t.width}x{t.height} mips={t.mipmapCount} encodedBytes={estimate}");
                }
                Debug.Log($"DIVE SCENE preset={QualitySettings.names[QualitySettings.GetQualityLevel()]} lodBias={QualitySettings.lodBias} pipeline={GraphicsSettings.currentRenderPipeline.name} seed=731 ship={ship.Kind} turn={ship.Turn} surface={ship.Surface} graphics={SystemInfo.graphicsDeviceType}");
                Begin();
            }
            catch (Exception e) { Fail(e); }
        }
        void Begin()
        {
            Take t = plan.shots[index];
            floor.SetActive(t.studio);
            kit.SetPositionAndRotation(t.studio ? studio : deck, orientation);
            var positions = t.studio ? plan.studio : plan.deck;
            for (int i = 0; i < props.Length; i++)
            {
                var obj = props[i];
                var p = positions[i].pose;
                obj.SetActive(!t.empty && (string.IsNullOrEmpty(t.show) ||
                    t.show.Split(',').Contains(Models[i].name.Substring(5))));
                obj.transform.localPosition = Point(p);
                obj.transform.localRotation = Quaternion.Euler(0, p[3], 0) * new Quaternion(p[4], p[5], p[6], p[7]);
                if (obj.activeSelf) obj.GetComponent<LODGroup>().ForceLOD(t.force);
            }
            world.Sun.transform.rotation = t.studio ? Quaternion.Euler(51, -33, 0) : sun;
            world.Sun.color = t.studio ? Color.white : warm;
            grade.saturation.Override(t.studio ? 0 : saturation);
            grade.contrast.Override(t.studio ? 0 : contrast);
            view.fieldOfView = t.fov;
            var eye = kit.TransformPoint(Point(t.eye));
            var target = kit.TransformPoint(Point(t.target));
            view.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(target - eye, Vector3.up));
            frames = drawn = 0;
            timings.Clear();
            gpu.Clear();
            calls.Reset();
            triangles.Reset();
            gc.Reset();
        }
        static double Quantile(List<double> v, float q) => v.Count == 0 ? 0 : v[Mathf.FloorToInt((v.Count - 1) * q)];
        void Capture(Take t)
        {
            if (drawn != frames) throw new Exception($"Readback mismatch {drawn} vs {frames}");
            timings.Sort();
            gpu.Sort();
            string preset = QualitySettings.names[QualitySettings.GetQualityLevel()];
            string stage = t.studio ? "neutral" : "coast";
            long memory = Profiler.GetTotalAllocatedMemoryLong() / 1048576;
            // Allocate a row only after all sampling and before starting the next warm-up.
            string line = FormattableString.Invariant(
                $"{t.key},{preset},731,{buffer.width},{buffer.height},{stage},{t.force},{t.fov},{drawn},{timings.Count},")
                + FormattableString.Invariant($"{Quantile(timings, .5f):F3},{Quantile(timings, .95f):F3},")
                + FormattableString.Invariant($"{gpu.Count},{Quantile(gpu, .5f):F3},{Quantile(gpu, .95f):F3},")
                + FormattableString.Invariant($"{(t.studio ? 0 : world.Instances)},{(t.studio ? 0 : world.Batches)},{memory},")
                + FormattableString.Invariant($"{calls.Median()},{triangles.Median()},{gc.Median()}");
            Debug.Log("DIVE FRAME " + line);
            csv.AppendLine(line);
            var saved = RenderTexture.active;
            var pixels = new Texture2D(buffer.width, buffer.height, TextureFormat.RGB24, false, false);
            try
            {
                RenderTexture.active = buffer;
                pixels.ReadPixels(new Rect(0, 0, buffer.width, buffer.height), 0, 0, false);
                File.WriteAllBytes(Path.Combine(folder, t.key + ".png"), pixels.EncodeToPNG());
            }
            finally
            {
                RenderTexture.active = saved;
                Destroy(pixels);
            }
        }
        void LateUpdate()
        {
            if (ended || world == null) return;
            try
            {
                var shot = plan.shots[index];
                var now = Time.realtimeSinceStartupAsDouble;
                if (now - started > 750) throw new TimeoutException("Timed out during capture");
                var eye = shot.studio ? deck : view.transform.position;
                world.Update(eye);
                if (!world.Ready || world.Pending > 2) return;
                if (frames >= 48)
                {
                    calls.Sample();
                    triangles.Sample();
                    gc.Sample();
                    timings.Add((now - previous) * 1000);
                    if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0)
                        gpu.Add(timing[0].gpuFrameTime);
                }
                previous = now;
                FrameTimingManager.CaptureFrameTimings();
                if (!shot.studio) world.DrawFrame();
                RenderPipeline.SubmitRenderRequest(view, request);
                if (++frames < Math.Max(64, plan.frames)) return;
                Capture(shot);
                if (++index < plan.shots.Length) { Begin(); return; }
                ended = true;
                if (errors > 0) throw new Exception(errors + " rendering errors");
                File.WriteAllText(Path.Combine(folder, "measurements.csv"), csv.ToString());
                Debug.Log("DIVE PASS frames=" + index);
                Application.Quit(0);
            }
            catch (Exception e) { Fail(e); }
        }
        void Fail(Exception e)
        {
            ended = true;
            Debug.LogError("DIVE FAILED " + e);
            Application.Quit(2);
        }
        void OnDestroy()
        {
            Application.logMessageReceived -= Observe;
            RenderPipelineManager.endCameraRendering -= PostFrame;
            if (view) view.targetTexture = null;
            if (buffer) { buffer.Release(); Destroy(buffer); }
            if (floor) Destroy(floor);
            if (kit) Destroy(kit.gameObject);
            if (grey) Destroy(grey);
            calls?.Dispose();
            triangles?.Dispose();
            gc?.Dispose();
            world?.Dispose();
            world = null;
        }
    }
}
#endif
