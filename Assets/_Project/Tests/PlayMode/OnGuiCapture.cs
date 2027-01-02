using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// OnGUI で描く表示（結果の画面・右上の札など）を、画面のないクラウドのバッチモードでも画像に撮る（見た目の確認用。テストの中だけで使う）。
    /// バッチモードでは画面の描画（WaitForEndOfFrame）が来ないので、IMGUIContainer と同じ内部の手順（GUIUtility.BeginContainer）で
    /// OnGUI の中の状態を作り、Repaint のイベントで部品の OnGUI を直接呼んで、描き先のテクスチャに描かせる。グラフィックスは要る
    /// （-nographics では撮れない。xvfb と -force-glcore で動かす）。
    /// </summary>
    public static class OnGuiCapture
    {
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        /// <summary>試合の画面の大きさ（Screen.width・height）を変える（エディタの Game ビューの大きさ）。</summary>
        public static void SetScreen(int width, int height)
        {
            Type window = Type.GetType("UnityEditor.PlayModeWindow,UnityEditor", true);
            window.GetMethod("SetCustomRenderingResolution", Any).Invoke(null, new object[] { (uint)width, (uint)height, "Snapshot" });
        }

        /// <summary>camera（なければ背景は color）の絵の上に、behaviours の OnGUI を順に描いて PNG に保存する。</summary>
        public static void Save(string path, Camera camera, Color color, params MonoBehaviour[] behaviours)
        {
            Save(path, camera, color, null, behaviours);
        }

        // canvases を渡したら、3D の絵と OnGUI の間に重ねる（画面に重ねる uGUI。遊んでいるときと同じ順）。
        private static void Save(string path, Camera camera, Color color, Canvas[] canvases, MonoBehaviour[] behaviours)
        {
            int width = Screen.width;
            int height = Screen.height;
            // OnGUI は画面へ sRGB の値のまま描かれる（線形の変換をしない）ので、同じになるように変換のない（Linear の）テクスチャへ描く。
            var scene = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = scene;
            GL.Clear(true, true, color);
            if (camera != null)
            {
                RenderTexture before = camera.targetTexture;
                camera.targetTexture = scene;
                camera.Render();
                camera.targetTexture = before;
            }
            if (canvases != null && canvases.Length > 0)
            {
                PaintCanvases(scene, canvases, width, height);
            }
            Graphics.CopyTexture(scene, target);
            RenderTexture.active = target;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, height, 0f);
            GL.Viewport(new Rect(0f, 0f, width, height));
            try
            {
                foreach (MonoBehaviour behaviour in behaviours)
                {
                    Paint(behaviour, width, height);
                }
            }
            finally
            {
                GL.PopMatrix();
            }
            var image = new Texture2D(width, height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
            UnityEngine.Object.DestroyImmediate(target);
            UnityEngine.Object.DestroyImmediate(scene);
        }

        // 画面に重ねる uGUI の画面を、別の絵に描いてから 3D の絵に重ねる。カメラの途中の絵が濃さ（アルファ）を持たないことがあるので、黒い背景と
        // 白い背景で 2 回描き、その差から濃さを求める。
        private static void PaintCanvases(RenderTexture scene, Canvas[] canvases, int width, int height)
        {
            var cameraObject = new GameObject("CanvasSnapshotCamera");
            var layer = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var scalers = new List<UnityEngine.UI.CanvasScaler>();
            Color[] back = Read(scene, TextureFormat.RGBA32);
            try
            {
                var camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.orthographic = true;
                camera.nearClipPlane = 0.1f;
                camera.farClipPlane = 50f;
                camera.cullingMask = 0;
                camera.targetTexture = layer;
                cameraObject.transform.position = new Vector3(0f, 5000f, 0f);
                foreach (Canvas canvas in canvases)
                {
                    camera.cullingMask |= 1 << canvas.gameObject.layer;
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = 10f;
                    var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
                    if (scaler != null && scaler.enabled)
                    {
                        scaler.enabled = false;
                        scalers.Add(scaler);
                        Vector2 reference = scaler.referenceResolution;
                        canvas.scaleFactor = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(width / reference.x, 2f), Mathf.Log(height / reference.y, 2f), scaler.matchWidthOrHeight));
                    }
                }
                Canvas.ForceUpdateCanvases();
                Canvas.ForceUpdateCanvases();
                camera.backgroundColor = Color.black;
                camera.Render();
                Color[] front = Read(layer, TextureFormat.RGBA32);
                camera.backgroundColor = Color.white;
                camera.Render();
                Color[] onWhite = Read(layer, TextureFormat.RGBA32);
                for (int i = 0; i < back.Length; i++)
                {
                    Color over = front[i].linear;
                    Color under = back[i].linear * Mathf.Clamp01(onWhite[i].linear.g - over.g);
                    back[i] = new Color(under.r + over.r, under.g + over.g, under.b + over.b, 1f).gamma;
                }
                var mixed = new Texture2D(width, height, TextureFormat.RGBA32, false);
                mixed.SetPixels(back);
                mixed.Apply();
                Graphics.CopyTexture(mixed, 0, 0, scene, 0, 0);
                UnityEngine.Object.DestroyImmediate(mixed);
            }
            finally
            {
                foreach (Canvas canvas in canvases)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                }
                foreach (UnityEngine.UI.CanvasScaler scaler in scalers)
                {
                    scaler.enabled = true;
                }
                UnityEngine.Object.DestroyImmediate(cameraObject);
                UnityEngine.Object.DestroyImmediate(layer);
            }
        }

        private static Color[] Read(RenderTexture texture, TextureFormat format)
        {
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = texture;
            var image = new Texture2D(texture.width, texture.height, format, false);
            image.ReadPixels(new Rect(0f, 0f, texture.width, texture.height), 0, 0);
            image.Apply();
            RenderTexture.active = previous;
            Color[] pixels = image.GetPixels();
            UnityEngine.Object.DestroyImmediate(image);
            return pixels;
        }

        /// <summary>シーンの中で有効な、OnGUI を持つゲームの部品をすべて重ねて保存する（遊んでいるときの画面と同じ見え方）。canvases を true に
        /// すると、画面に重ねる uGUI の画面（結果の項目など）も重ねる。</summary>
        public static void SaveAll(string path, Camera camera, bool canvases = false)
        {
            Canvas[] overlays = null;
            if (canvases)
            {
                overlays = Array.FindAll(UnityEngine.Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None),
                    canvas => canvas.isActiveAndEnabled && canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay);
            }
            Save(path, camera, Color.black, overlays, Showing().ToArray());
        }

        /// <summary>
        /// 今出ている OnGUI の部品を 1 回ずつ描き、部品ごとの時間（ミリ秒）とメモリの確保の回数を costs に足す（重さを調べるとき。画面の描画と同じ
        /// 1 フレームに 1 回呼ぶ）。描いた絵は捨てる。
        /// </summary>
        public static void Measure(IDictionary<string, (double Milliseconds, int Allocations)> costs)
        {
            int width = Screen.width;
            int height = Screen.height;
            RenderTexture target = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = target;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, width, height, 0f);
            GL.Viewport(new Rect(0f, 0f, width, height));
            UnityEngine.Profiling.Recorder memory = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
            memory.FilterToCurrentThread();
            var clock = new System.Diagnostics.Stopwatch();
            try
            {
                foreach (MonoBehaviour behaviour in Showing())
                {
                    var repaint = (Action)Delegate.CreateDelegate(typeof(Action), behaviour, behaviour.GetType().GetMethod("OnGUI", Any));
                    Paint(() =>
                    {
                        memory.enabled = false;
                        memory.enabled = true;
                        clock.Restart();
                        repaint();
                        clock.Stop();
                        memory.enabled = false;
                    });
                    string name = behaviour.GetType().Name;
                    costs.TryGetValue(name, out (double Milliseconds, int Allocations) cost);
                    costs[name] = (cost.Milliseconds + clock.Elapsed.TotalMilliseconds, cost.Allocations + memory.sampleBlockCount);
                }
            }
            finally
            {
                GL.PopMatrix();
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }

        // シーンの中で有効な、OnGUI を持つゲームの部品。
        private static List<MonoBehaviour> Showing()
        {
            var huds = new List<MonoBehaviour>();
            foreach (MonoBehaviour behaviour in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                if (behaviour.isActiveAndEnabled && behaviour.GetType().Namespace != null && behaviour.GetType().Namespace.StartsWith("Airerage", StringComparison.Ordinal)
                    && behaviour.GetType().GetMethod("OnGUI", Any) != null)
                {
                    huds.Add(behaviour);
                }
            }
            return huds;
        }

        private static void Paint(MonoBehaviour behaviour, int width, int height)
        {
            MethodInfo onGui = behaviour.GetType().GetMethod("OnGUI", Any);
            if (onGui == null)
            {
                throw new InvalidOperationException($"{behaviour.GetType().Name} に OnGUI がない");
            }
            Paint(() => onGui.Invoke(behaviour, null));
        }

        private static void Paint(Action onGui)
        {
            Type utility = typeof(GUIUtility);
            Type stateType = typeof(GUI).Assembly.GetType("UnityEngine.ObjectGUIState", true);
            object state = Activator.CreateInstance(stateType, true);
            Event before = Event.current;
            utility.GetMethod("BeginContainer", Any).Invoke(null, new[] { state });
            try
            {
                Event.current = new Event { type = EventType.Repaint, mousePosition = new Vector2(-1000f, -1000f) };
                utility.GetMethod("ResetGlobalState", Any).Invoke(null, null);
                Type clip = typeof(GUI).Assembly.GetType("UnityEngine.GUIClip", true);
                MethodInfo push = clip.GetMethod("Internal_Push", Any, null, new[] { typeof(Rect), typeof(Vector2), typeof(Vector2), typeof(bool) }, null);
                // 切り取る範囲は、ゲームの OnGUI と同じ（とても広い）。画面の大きさにすると、行列で原点を動かして描いた物が、実際には出る所で切れる。
                push.Invoke(null, new object[] { new Rect(-10000f, -10000f, 40000f, 40000f), Vector2.zero, Vector2.zero, true });
                try
                {
                    onGui();
                }
                finally
                {
                    clip.GetMethod("Internal_Pop", Any).Invoke(null, null);
                }
            }
            finally
            {
                utility.GetMethod("Internal_EndContainer", Any).Invoke(null, null);
                Event.current = before;
            }
        }
    }
}
