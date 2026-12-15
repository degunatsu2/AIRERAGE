using System;
using System.Collections.Generic;
using Airerage.Core.Preview;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace Airerage.Editor
{
    /// <summary>
    /// キャラクター選択の技の見本（SkillPreview。docs/23 T10-13）の部屋を、メニューのシーンに作る: 画面の外（SkillPreview.Origin）の床・壁・
    /// 天井、見本を絵に写すカメラと光、技を出す人と的の表示（試合と同じ CharacterView・WireView）、技の効果の表示（試合と同じ部品。
    /// 画面に描く札・HUD は入れない）。部屋はふだん隠しておき、見本を出すときだけ SkillPreview が出す。
    /// </summary>
    internal static class SkillPreviewBuilder
    {
        // 部屋の色（暗い紺の床と壁に、床の手前の縁だけ光る線）。
        private static readonly Color FloorColor = new Color(0.2f, 0.23f, 0.3f);
        private static readonly Color WallColor = new Color(0.1f, 0.12f, 0.17f);
        private static readonly Color EdgeColor = new Color(0.35f, 0.85f, 1f);
        private static readonly Color Background = new Color(0.035f, 0.045f, 0.07f);

        internal static SkillPreview Create(CharacterConfigAsset target)
        {
            Scene scene = SceneManager.GetActiveScene();
            var before = new HashSet<GameObject>(scene.GetRootGameObjects());
            var root = new GameObject("SkillPreview");
            var preview = root.AddComponent<SkillPreview>();
            var rig = new GameObject("Rig");
            rig.transform.SetParent(root.transform, false);

            Camera camera = CreateCamera(rig.transform);
            CreateRoom(rig.transform);
            CreateLights(rig.transform);

            var views = new Object[2];
            var wires = new Object[2];
            var colors = new Color[2];
            Material wireMaterial = SandboxWireSceneBuilder.LoadOrCreateMaterial("Wire", new Color(0.6f, 0.2f, 0.85f), unlit: true);
            Material anchorMaterial = SandboxWireSceneBuilder.LoadOrCreateMaterial("WireAnchor", new Color(1f, 0.5f, 0f), unlit: true);
            var players = new GameObject("Players").transform;
            players.SetParent(rig.transform, false);
            for (int p = 0; p < 2; p++)
            {
                bool performer = p == SkillDemo.Performer;
                Material material = performer
                    ? SandboxWireSceneBuilder.LoadOrCreateMaterial(SandboxOnlineSceneBuilder.PlayerColors[0].Material, SandboxOnlineSceneBuilder.PlayerColors[0].Color)
                    : SandboxWireSceneBuilder.LoadDummyMaterial();
                Color color = material.GetColor("_BaseColor");
                colors[p] = color;
                string name = performer ? "Performer" : "Target";
                GameObject body = SandboxWireSceneBuilder.CreateVisual(PrimitiveType.Cube, name, material, Vector3.one);
                body.transform.SetParent(players, false);
                var view = body.AddComponent<CharacterView>();
                SandboxWireSceneBuilder.AddFacingMarker(view);
                SandboxWireSceneBuilder.SetReference(view, "_hitboxLine", SandboxWireSceneBuilder.CreateHitboxLine(name + "Hitbox"));
                SandboxWireSceneBuilder.SetReference(view, "_chargeEffect", SandboxWireSceneBuilder.CreateChargeEffect(name + "Charge"));
                SandboxWireSceneBuilder.AddCombatIndicators(view, name, players, color);
                views[p] = view;
                wires[p] = SandboxWireSceneBuilder.CreateWireView(name + "Wire", players, wireMaterial, anchorMaterial);
            }

            // 技の効果の表示（置かれた物・ためる光・各キャラクターの技・照準の矢印・ルーレット）。効果音はない（audio は null）。
            SandboxWireSceneBuilder.CreateSkillEffects(preview, null, holdDeposit: false, items: false);

            SandboxWireSceneBuilder.SetReference(preview, "_rig", rig);
            SandboxWireSceneBuilder.SetReference(preview, "_camera", camera);
            SandboxWireSceneBuilder.SetReference(preview, "_target", target);
            SandboxWireSceneBuilder.SetReferenceArray(preview, "_characterViews", views);
            SandboxWireSceneBuilder.SetReferenceArray(preview, "_wireViews", wires);
            SandboxOnlineSceneBuilder.SetColors(preview, "_colors", colors);

            // 作る途中でシーンの一番上に置かれた物（線の見本・ゲージなど）を、部屋の下に集める。
            foreach (GameObject added in scene.GetRootGameObjects())
            {
                if (!before.Contains(added) && added != root)
                {
                    added.transform.SetParent(rig.transform, false);
                }
            }
            RetargetSceneReferences(root, camera);
            rig.SetActive(false);
            return preview;
        }

        // 見本を絵に写すカメラ（画面処理・影なし。霧は SkillPreview が写す間だけ切る）。絵は SkillPreview が作って渡す。
        private static Camera CreateCamera(Transform parent)
        {
            var go = new GameObject("PreviewCamera");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(SkillPreview.Origin.X, SkillPreview.Origin.Y + 3f, -14f);
            var camera = go.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Background;
            camera.fieldOfView = 34f;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 80f;
            camera.depth = -10f;
            camera.allowHDR = false;
            UniversalAdditionalCameraData data = camera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.antialiasing = AntialiasingMode.None;
            return camera;
        }

        // 部屋（Core の SkillDemo.Room と同じ形）: 床（上面が Origin）、左右の壁、天井、奥の壁。見た目だけ（当たりは Core が持つ）。
        private static void CreateRoom(Transform parent)
        {
            var room = new GameObject("Room").transform;
            room.SetParent(parent, false);
            Material floor = SandboxWireSceneBuilder.LoadOrCreateMaterial("SkillPreviewFloor", FloorColor);
            Material wall = SandboxWireSceneBuilder.LoadOrCreateMaterial("SkillPreviewWall", WallColor);
            Material edge = SandboxWireSceneBuilder.LoadOrCreateMaterial("SkillPreviewEdge", EdgeColor, unlit: true);
            float x = SkillPreview.Origin.X;
            float y = SkillPreview.Origin.Y;
            float half = SkillDemo.RoomHalfWidth;
            float height = SkillDemo.RoomHeight;
            void Box(string name, Material material, Vector3 center, Vector3 size)
            {
                GameObject go = SandboxWireSceneBuilder.CreateVisual(PrimitiveType.Cube, name, material, size);
                go.transform.SetParent(room, false);
                go.transform.position = center;
                var renderer = go.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
            }
            Box("Floor", floor, new Vector3(x, y - 1f, 1.5f), new Vector3(half * 2f + 2f, 2f, 5f));
            Box("FloorEdge", edge, new Vector3(x, y - 0.04f, -1.02f), new Vector3(half * 2f + 2f, 0.08f, 0.04f));
            Box("WallLeft", wall, new Vector3(x - half - 0.5f, y + (height + 1f) * 0.5f, 1.5f), new Vector3(1f, height + 1f, 5f));
            Box("WallRight", wall, new Vector3(x + half + 0.5f, y + (height + 1f) * 0.5f, 1.5f), new Vector3(1f, height + 1f, 5f));
            Box("Ceiling", wall, new Vector3(x, y + height + 0.5f, 1.5f), new Vector3(half * 2f + 2f, 1f, 5f));
            Box("Back", wall, new Vector3(x, y + height * 0.5f, 4.2f), new Vector3(half * 2f + 2f, height + 2f, 0.4f));
            // 奥の壁の、床から少し上の光る線（奥行きの手がかり）。
            Box("BackLine", edge, new Vector3(x, y + 0.6f, 3.98f), new Vector3(half * 2f, 0.05f, 0.02f));
        }

        // 部屋だけを照らす点の光（メニューの背景のステージには届かない）。
        private static void CreateLights(Transform parent)
        {
            void Point(string name, Vector3 offset, float intensity, Color color)
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                go.transform.position = new Vector3(SkillPreview.Origin.X + offset.x, SkillPreview.Origin.Y + offset.y, offset.z);
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 40f;
                light.intensity = intensity;
                light.color = color;
                light.shadows = LightShadows.None;
            }
            Point("KeyLight", new Vector3(-6f, 8f, -9f), 3.2f, new Color(1f, 0.97f, 0.92f));
            Point("FillLight", new Vector3(8f, 4f, -8f), 1.6f, new Color(0.75f, 0.85f, 1f));
        }

        // 部品を作る道具はシーンの最初のカメラを渡すので、部屋の外を指す参照を直す: カメラは見本のカメラに、ほかのシーンの物は外す。
        private static void RetargetSceneReferences(GameObject root, Camera camera)
        {
            foreach (Component component in root.GetComponentsInChildren<Component>(true))
            {
                if (component == null || component is Transform)
                {
                    continue;
                }
                var serialized = new SerializedObject(component);
                SerializedProperty property = serialized.GetIterator();
                bool changed = false;
                while (property.Next(true))
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference || property.objectReferenceValue == null)
                    {
                        continue;
                    }
                    Object value = property.objectReferenceValue;
                    if (EditorUtility.IsPersistent(value) || Within(value, root))
                    {
                        continue;
                    }
                    if (value is Camera)
                    {
                        property.objectReferenceValue = camera;
                    }
                    else
                    {
                        Debug.Log($"技の見本: {component.GetType().Name}.{property.propertyPath} の部屋の外への参照（{value.name}）を外した");
                        property.objectReferenceValue = null;
                    }
                    changed = true;
                }
                if (changed)
                {
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        private static bool Within(Object value, GameObject root)
        {
            Transform transform = value is GameObject go ? go.transform : value is Component component ? component.transform : null;
            return transform != null && transform.IsChildOf(root.transform);
        }
    }
}
