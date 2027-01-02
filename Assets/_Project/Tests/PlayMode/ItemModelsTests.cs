using System.Collections;
using Airerage.Core.Items;
using Airerage.Core.Objects;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// アイテムの 3D モデルとアイコン（docs/20 10 章）: 40 個すべてにモデル（大きさ 1・真ん中が原点）・材質・焼いたアイコンがあり、
    /// 落ちているアイテムが板の絵ではなくモデルで出る。
    /// </summary>
    public sealed class ItemModelsTests
    {
        [Test]
        public void EveryItem_HasModelMaterialsAndBakedIcon()
        {
            Assert.That(ItemModels.Lit, Is.Not.Null, "Resources/ItemModels/ItemLit.mat がない");
            Assert.That(ItemModels.Glass, Is.Not.Null, "Resources/ItemModels/ItemGlass.mat がない");
            Assert.That(ItemModels.Lit.shader.name, Is.EqualTo("Airerage/ItemLit"));
            Assert.That(ItemModels.Glass.shader.name, Is.EqualTo("Airerage/ItemGlass"));
            for (int i = 1; i <= ItemCatalog.Count; i++)
            {
                var id = (ItemId)i;
                Mesh mesh = ItemModels.MeshOf(id);
                Assert.That(mesh, Is.Not.Null, $"{id} のモデル（Resources/ItemModels/{id}.fbx）がない");
                Assert.That(mesh.subMeshCount, Is.InRange(1, 2), $"{id} の網の部分の数（0 が不透明・1 がガラス）");
                Bounds bounds = mesh.bounds;
                float longest = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                Assert.That(longest, Is.InRange(0.95f, 1.05f), $"{id} のいちばん長い辺が 1 でない");
                Assert.That(bounds.center.magnitude, Is.LessThan(0.05f), $"{id} の真ん中が原点でない");
                Assert.That(mesh.HasVertexAttribute(UnityEngine.Rendering.VertexAttribute.Color), Is.True, $"{id} の頂点の色（材質の色と光）がない");
                Texture2D icon = Resources.Load<Texture2D>(ItemIcons.BakedFolder + id);
                Assert.That(icon, Is.Not.Null, $"{id} のアイコン（Resources/ItemIcons/{id}.png）がない");
                Assert.That(icon.width, Is.EqualTo(256), $"{id} のアイコンの大きさ");
                Assert.That(ItemIcons.Get(id), Is.SameAs(icon), $"{id} のアイコンが焼いた絵でない");
            }
        }

        [Test]
        public void GlassItems_PutGlassInSecondSubmesh()
        {
            // ガラスのあるモデルは、ガラスが 1 番（不透明の部分を必ず持たせ、面を材質の順に並べて書き出す）。
            foreach (ItemId id in new[] { ItemId.BottledThunder, ItemId.BubbleBarrier, ItemId.Hourglass, ItemId.PhotonShield })
            {
                Mesh mesh = ItemModels.MeshOf(id);
                Assert.That(mesh.subMeshCount, Is.EqualTo(2), $"{id} にガラスの部分がない");
                Material[] materials = ItemModels.MaterialsFor(mesh);
                Assert.That(materials[0], Is.SameAs(ItemModels.Lit), $"{id} の 0 番が不透明でない");
                Assert.That(materials[1], Is.SameAs(ItemModels.Glass), $"{id} の 1 番がガラスでない");
            }
        }

        [UnityTest]
        public IEnumerator DroppedItem_IsShownAsModel()
        {
            SceneManager.LoadScene("Sandbox_Wire");
            yield return null;
            var runner = Object.FindFirstObjectByType<SimulationRunner>();
            var view = Object.FindFirstObjectByType<ItemEffectsView>();
            Assert.That(view, Is.Not.Null, "ItemEffectsView がない");
            var feed = (ISimulationFeed)runner;
            Airerage.Core.Simulation.CharacterState player = runner.PlayerState;
            feed.Objects.Add(new WorldObject
            {
                Kind = WorldObjectKind.DroppedItem, Owner = 0,
                Position = new System.Numerics.Vector2(player.Position.X + 3f, player.Position.Y + 2f),
                SpawnTick = feed.CurrentTick, ExpireTick = int.MaxValue, Variant = (byte)ItemId.GoldBell,
            });
            float start = Time.time;
            GameObject model = null;
            while (model == null && Time.time - start < 1f)
            {
                yield return null;
                model = GameObject.Find($"Model{ItemId.GoldBell}");
            }
            Assert.That(model, Is.Not.Null, "落ちているアイテムがモデルで出ない");
            var renderer = model.GetComponent<MeshRenderer>();
            Assert.That(renderer.enabled, Is.True);
            Assert.That(renderer.sharedMaterial, Is.SameAs(ItemModels.Lit));
            SpriteRenderer icon = model.transform.parent.GetComponent<SpriteRenderer>();
            Assert.That(icon == null || !icon.enabled, Is.True, "モデルがあるのに板の絵も出ている");
        }
    }
}
