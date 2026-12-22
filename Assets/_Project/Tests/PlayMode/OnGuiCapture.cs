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

        /// <summary>シーンの中で有効な、OnGUI を持つゲームの部品をすべて重ねて保存する（遊んでいるときの画面と同じ見え方）。</summary>
        public static void SaveAll(string path, Camera camera)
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
            Save(path, camera, Color.black, huds.ToArray());
        }

        private static void Paint(MonoBehaviour behaviour, int width, int height)
        {
            MethodInfo onGui = behaviour.GetType().GetMethod("OnGUI", Any);
            if (onGui == null)
            {
                throw new InvalidOperationException($"{behaviour.GetType().Name} に OnGUI がない");
            }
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
                push.Invoke(null, new object[] { new Rect(0f, 0f, width, height), Vector2.zero, Vector2.zero, true });
                try
                {
                    onGui.Invoke(behaviour, null);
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
