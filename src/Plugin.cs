using System;
using System.IO;
using System.Runtime.InteropServices;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.Rendering;

namespace AiShoujoXeSS
{
    public enum Quality { Off, UltraQuality, Quality, Balanced, Performance }

    [StructLayout(LayoutKind.Sequential)]
    struct Frame
    {
        public IntPtr color, velocity, depth, output;
        public float jx, jy, mvx, mvy;
        public uint w, h, outW, outH, quality, reset;
    }

    static class Native
    {
        const string Dll = "AiShoujoXeSSBridge.dll";
        [DllImport("kernel32", CharSet = CharSet.Unicode)] public static extern IntPtr LoadLibrary(string path);
        [DllImport(Dll)] public static extern void SetFrame(int id, ref Frame f);
        [DllImport(Dll)] public static extern IntPtr GetRenderEvent();
        [DllImport(Dll)] public static extern int GetStatus();
    }

    [BepInPlugin("local.hs2.xess", "HS2 XeSS", "0.1.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ConfigEntry<Quality> Mode;
        internal static ConfigEntry<bool> FlipJitter, FlipMotion;
        internal static ManualLogSource Log;
        Presenter presenter;
        bool ready;

        void Awake()
        {
            Log = Logger;
            Mode = Config.Bind("XeSS", "Mode", Quality.Quality, "Resolusi render 3D");
            FlipJitter = Config.Bind("Debug", "FlipJitter", false, "Coba jika gambar diam tampak bergetar/buram");
            FlipMotion = Config.Bind("Debug", "FlipMotion", false, "Coba jika objek bergerak meninggalkan bayangan");
            var path = Path.Combine(Path.GetDirectoryName(Info.Location), "AiShoujoXeSSBridge.dll");
            ready = Native.LoadLibrary(path) != IntPtr.Zero;
            if (!ready) Logger.LogError("Gagal memuat " + path);
        }

        void Update()
        {
            if (!ready) return;
            var cam = Camera.main;
            if (presenter != null && presenter.Source != null && presenter.Source.cam == cam) return;
            if (presenter != null) Destroy(presenter.gameObject);
            if (cam == null) return;

            var go = new GameObject("XeSS Presenter");
            DontDestroyOnLoad(go);
            var output = go.AddComponent<Camera>();
            output.cullingMask = 0;
            output.clearFlags = CameraClearFlags.Nothing;
            output.allowHDR = false;
            output.allowMSAA = false;
            output.depth = cam.depth + 0.5f;
            presenter = go.AddComponent<Presenter>();
            presenter.Source = cam.gameObject.AddComponent<LowRes>();
        }
    }

    class LowRes : MonoBehaviour
    {
        internal Camera cam;
        internal RenderTexture color, depth, motion;
        internal bool Active, Reset;
        internal float jx, jy;
        CommandBuffer copy;
        int index;

        void Awake() { cam = GetComponent<Camera>(); }

        static float Halton(int i, int b)
        {
            float f = 1f, r = 0f;
            for (; i > 0; i /= b) { f /= b; r += f * (i % b); }
            return r;
        }

        static RenderTexture Make(int w, int h, int bits, RenderTextureFormat fmt)
        {
            var rt = new RenderTexture(w, h, bits, fmt);
            rt.Create();
            return rt;
        }

        void OnPreCull()
        {
            Active = false;
            if (Plugin.Mode.Value == Quality.Off || cam.targetTexture != null) { Release(); return; }

            float[] scale = { 1f, 1.3f, 1.5f, 1.7f, 2f };
            float s = scale[(int)Plugin.Mode.Value];
            int w = Mathf.RoundToInt(Screen.width / s), h = Mathf.RoundToInt(Screen.height / s);
            if (color == null || color.width != w || color.height != h)
            {
                Release();
                color = Make(w, h, 24, RenderTextureFormat.ARGB32);
                depth = Make(w, h, 0, RenderTextureFormat.RFloat);
                motion = Make(w, h, 0, RenderTextureFormat.RGHalf);
                copy = new CommandBuffer();
                copy.Blit(BuiltinRenderTextureType.Depth, depth);
                copy.Blit(BuiltinRenderTextureType.MotionVectors, motion);
                cam.AddCommandBuffer(CameraEvent.BeforeImageEffects, copy);
                Reset = true;
            }
            cam.depthTextureMode |= DepthTextureMode.Depth | DepthTextureMode.MotionVectors;
            cam.targetTexture = color;

            index = index % 32 + 1;
            jx = Halton(index, 2) - 0.5f;
            jy = Halton(index, 3) - 0.5f;
            cam.ResetProjectionMatrix();
            var p = cam.projectionMatrix;
            cam.nonJitteredProjectionMatrix = p;
            p.m02 -= 2f * jx / w;
            p.m12 -= 2f * jy / h;
            cam.projectionMatrix = p;
            Active = true;
        }

        internal void Restore()
        {
            if (cam == null || color == null || cam.targetTexture != color) return;
            cam.targetTexture = null;
            cam.ResetProjectionMatrix();
        }

        void Release()
        {
            if (color == null) return;
            Restore();
            if (cam != null) cam.RemoveCommandBuffer(CameraEvent.BeforeImageEffects, copy);
            foreach (var rt in new[] { color, depth, motion }) { rt.Release(); Destroy(rt); }
            color = depth = motion = null;
        }

        void OnDestroy() { Release(); }
    }

    class Presenter : MonoBehaviour
    {
        internal LowRes Source;
        RenderTexture output;
        int id, lastStatus;

        void OnPreCull() { if (Source != null) Source.Restore(); }

        void OnRenderImage(RenderTexture src, RenderTexture dst)
        {
            if (Source == null || !Source.Active) { Graphics.Blit(src, dst); return; }

            if (output == null || output.width != Screen.width || output.height != Screen.height)
            {
                if (output != null) { output.Release(); Destroy(output); }
                output = new RenderTexture(Screen.width, Screen.height, 0, RenderTextureFormat.ARGB32);
                output.enableRandomWrite = true;
                output.Create();
                Source.Reset = true;
            }

            int w = Source.color.width, h = Source.color.height;
            float js = Plugin.FlipJitter.Value ? -1f : 1f, ms = Plugin.FlipMotion.Value ? 1f : -1f;
            uint[] quality = { 0, 104, 103, 102, 101 };
            var f = new Frame
            {
                color = Source.color.GetNativeTexturePtr(), velocity = Source.motion.GetNativeTexturePtr(),
                depth = Source.depth.GetNativeTexturePtr(), output = output.GetNativeTexturePtr(),
                jx = Source.jx * js, jy = Source.jy * js, mvx = w * ms, mvy = h * ms,
                w = (uint)w, h = (uint)h, outW = (uint)Screen.width, outH = (uint)Screen.height,
                quality = quality[(int)Plugin.Mode.Value], reset = Source.Reset ? 1u : 0u
            };
            Source.Reset = false;
            id = (id + 1) & 3;
            Native.SetFrame(id, ref f);
            GL.IssuePluginEvent(Native.GetRenderEvent(), id);

            // Status tertinggal satu frame karena dikerjakan render thread.
            int status = Native.GetStatus();
            if (status != lastStatus) { lastStatus = status; Plugin.Log.LogInfo("Status XeSS: " + status); }
            Graphics.Blit(status < 0 ? Source.color : output, dst);
        }

        void OnDestroy()
        {
            if (output != null) { output.Release(); Destroy(output); }
            if (Source != null) Destroy(Source);
        }
    }
}
