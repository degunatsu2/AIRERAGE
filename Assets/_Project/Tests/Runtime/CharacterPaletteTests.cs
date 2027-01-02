using System;
using System.IO;
using System.Linq;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Airerage.Runtime.Tests
{
    /// <summary>
    /// キャラクターの色違い（V-14。docs/23 T10-28b）:
    /// - 色は衣装の部品の色を HSV で替える（透明度はそのまま。いつもの色は何も変えない。対の色は白と黒を入れ替える）。
    /// - 0・1 番は初めから、2〜5 番はショップで交換する（鍵 "color.キャラクター.番号"）。選んだ色はキャラクターごとにプロフィールに残す。
    /// - 同じキャラクターで同じ色の人がいたら、後ろの人を 対の色 → いつもの色 → 2〜5 番 の順で空いている色にする。
    /// - 衣装の部品だけを MaterialPropertyBlock で塗る（材質は共有のまま）。THIEF の分身の写しにも塗る。
    /// </summary>
    public sealed class CharacterPaletteTests
    {
        private string _folder;
        private readonly System.Collections.Generic.List<Object> _created = new System.Collections.Generic.List<Object>();

        [SetUp]
        public void SetUp()
        {
            _folder = Path.Combine(Path.GetTempPath(), "airerage-colors-" + Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_folder))
            {
                Directory.Delete(_folder, true);
            }
            foreach (Object created in _created)
            {
                if (created != null)
                {
                    Object.DestroyImmediate(created);
                }
            }
            _created.Clear();
        }

        private static void AssertColor(Color actual, Color expected, string message)
        {
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.002f), message + " (r)");
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.002f), message + " (g)");
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.002f), message + " (b)");
            Assert.That(actual.a, Is.EqualTo(expected.a).Within(0.002f), message + " (a)");
        }

        [Test]
        public void Palettes_AreTwentyWithNames_AndTheFirstTwoAreFree()
        {
            Assert.That(CharacterPalettes.Count, Is.EqualTo(20));
            Assert.That(CharacterPalettes.All.Length, Is.EqualTo(CharacterPalettes.Count));
            Assert.That(CharacterLooks.All.Length, Is.EqualTo(CharacterPalettes.Count));
            for (int p = 0; p < CharacterPalettes.Count; p++)
            {
                Assert.That(CharacterPalettes.All[p].NameEn, Is.Not.Empty);
                Assert.That(CharacterPalettes.All[p].NameJa, Is.Not.Empty);
                Assert.That(CharacterPalettes.IsFree(p), Is.EqualTo(p < 2));
            }
            Assert.That(CharacterPalettes.Clamp(-1), Is.Zero);
            Assert.That(CharacterPalettes.Clamp(CharacterPalettes.Count), Is.Zero);
            Assert.That(CharacterPalettes.HasColors(CharacterCostume.Standard), Is.False, "STANDARD は衣装がない");
            Assert.That(CharacterPalettes.HasColors(CharacterCostume.Thief), Is.True);
        }

        [Test]
        public void Apply_KeepsTheDefaultAndAlpha_AndEachPaletteChangesTheColors()
        {
            var gold = new Color(1f, 0.78f, 0.16f, 0.5f);
            AssertColor(CharacterPalettes.Apply(gold, 0), gold, "いつもの色は変えない");
            for (int p = 1; p < CharacterPalettes.Count; p++)
            {
                Color changed = CharacterPalettes.Apply(gold, p);
                Assert.That(changed.a, Is.EqualTo(0.5f).Within(1e-5f), $"{CharacterPalettes.All[p].NameEn} の透明度");
                Assert.That(Mathf.Abs(changed.r - gold.r) + Mathf.Abs(changed.g - gold.g) + Mathf.Abs(changed.b - gold.b), Is.GreaterThan(0.1f),
                    $"{CharacterPalettes.All[p].NameEn} で色が変わっていない");
            }
            // 対の色は白と黒を入れ替え、色相を反対へ回す。
            Assert.That(CharacterPalettes.Apply(Color.white, 1).maxColorComponent, Is.LessThan(0.3f), "白は暗く");
            Assert.That(CharacterPalettes.Apply(new Color(0.05f, 0.05f, 0.05f), 1).maxColorComponent, Is.GreaterThan(0.7f), "黒は明るく");
            Color.RGBToHSV(CharacterPalettes.Apply(Color.red, 1), out float rivalHue, out _, out _);
            Assert.That(rivalHue, Is.EqualTo(0.5f).Within(0.01f), "赤の対は水色");
            // 真夜中は鮮やかな色をみな青へ寄せる（目標の色相）。
            Color.RGBToHSV(CharacterPalettes.Apply(gold, 2), out float midnightHue, out _, out _);
            Assert.That(midnightHue, Is.EqualTo(0.63f).Within(0.01f));
        }

        // 20 色の、服の主な色・差し色・髪・目・肌の組み合わせが重ならない（OKLab の差の合計が離れている）。
        [Test]
        public void Looks_DoNotRepeatTheSameCombination()
        {
            var roles = new[] { ColorRole.Main, ColorRole.Accent, ColorRole.Sub, ColorRole.Hair, ColorRole.Eye, ColorRole.Skin };
            for (int a = 0; a < CharacterPalettes.Count; a++)
            {
                for (int b = 0; b < a; b++)
                {
                    float[] far = roles.Select(r => Vector3.Distance(OkLab.From(CharacterLooks.All[a][r]), OkLab.From(CharacterLooks.All[b][r]))).ToArray();
                    string pair = $"{CharacterPalettes.All[a].NameEn} と {CharacterPalettes.All[b].NameEn}";
                    Assert.That(far.Sum(), Is.GreaterThan(0.6f), $"{pair} の組み合わせが似ている");
                    Assert.That(far.Count(d => d > 0.08f), Is.GreaterThanOrEqualTo(4), $"{pair} は同じ色の所が多い");
                    Assert.That(far[0] + far[3], Is.GreaterThan(0.14f), $"{pair} は上着も髪も似ている");
                }
            }
        }

        [Test]
        public void OkLab_RoundTrips_AndShadesAreDarkerAndTurnCool()
        {
            foreach (CharacterLook look in CharacterLooks.All)
            {
                for (int i = 0; i < CharacterLook.Roles; i++)
                {
                    Color color = look[(ColorRole)i];
                    AssertColor(OkLab.ToColor(OkLab.From(color)), color, $"{(ColorRole)i}");
                    Vector3 shade = OkLab.From(CharacterLooks.ShadeOf(color, (ColorRole)i));
                    Assert.That(shade.x, Is.LessThan(OkLab.From(color).x), $"{(ColorRole)i} の影が明るい");
                }
            }
        }

        [Test]
        public void Keys_ParseOnlyTheShopColors()
        {
            Assert.That(CharacterPalettes.Key("Thief", 3), Is.EqualTo("color.Thief.3"));
            Assert.That(CharacterPalettes.TryParseKey("color.Thief.3", out string character, out int palette), Is.True);
            Assert.That(character, Is.EqualTo("Thief"));
            Assert.That(palette, Is.EqualTo(3));
            Assert.That(CharacterPalettes.TryParseKey("color.Thief.1", out _, out _), Is.False, "初めから使える色は品ではない");
            Assert.That(CharacterPalettes.TryParseKey("color.Thief.20", out _, out _), Is.False);
            Assert.That(CharacterPalettes.TryParseKey("color..3", out _, out _), Is.False);
            Assert.That(CharacterPalettes.TryParseKey("music.menu.Stage_Kitchen", out _, out _), Is.False);
            Assert.That(CharacterPalettes.TryParseKey(null, out _, out _), Is.False);
        }

        [Test]
        public void Resolve_GivesMirrorMatchesDifferentColors_InTheSameWayEverywhere()
        {
            string[] characters = { "Thief", "Thief", "Solderer", "Thief", "Solderer" };
            int[] wanted = { 0, 0, 3, 0, 3 };
            int[] resolved = CharacterPalettes.Resolve(characters, wanted);
            Assert.That(resolved, Is.EqualTo(new[] { 0, 1, 3, 2, 1 }), "2 人目は対の色、3 人目は空いている色");
            Assert.That(CharacterPalettes.Resolve(characters, wanted), Is.EqualTo(resolved), "同じ入力なら同じ結果");
            Assert.That(CharacterPalettes.Resolve(new[] { "Thief", "Solderer" }, null), Is.EqualTo(new[] { 0, 0 }), "違うキャラクターは替えない");
            Assert.That(CharacterPalettes.Resolve(new[] { "Thief" }, new[] { 99 }), Is.EqualTo(new[] { 0 }), "範囲の外は いつもの色");
            Assert.That(CharacterPalettes.Resolve(null, null), Is.Empty);
        }

        [Test]
        public void Step_CyclesThroughTheColorsYouCanUse()
        {
            var profile = new PlayerProfile();
            Assert.That(CharacterPalettes.Step(profile, "Thief", 0, 1), Is.EqualTo(1));
            Assert.That(CharacterPalettes.Step(profile, "Thief", 1, 1), Is.EqualTo(0), "持っていない色は飛ばして回る");
            Assert.That(CharacterPalettes.Step(profile, "Thief", 0, -1), Is.EqualTo(1));
            profile.Owned.Add(CharacterPalettes.Key("Thief", 4));
            Assert.That(CharacterPalettes.Step(profile, "Thief", 1, 1), Is.EqualTo(4));
            Assert.That(CharacterPalettes.Step(profile, "Thief", 4, 1), Is.EqualTo(0));
            Assert.That(CharacterPalettes.Step(profile, "Solderer", 1, 1), Is.EqualTo(0), "色はキャラクターごと");
            Assert.That(CharacterPalettes.Step(null, "Thief", 0, 1), Is.EqualTo(1), "プロフィールがなくても初めの 2 色");
        }

        [Test]
        public void Shop_SellsColors_AndTheChoiceIsKeptPerCharacter()
        {
            string key = CharacterPalettes.Key("Thief", 2);
            Assert.That(ShopCatalog.TryPrice(key, out ShopKind kind, out int price), Is.True);
            Assert.That(kind, Is.EqualTo(ShopKind.Color));
            Assert.That(price, Is.EqualTo(ShopCatalog.ColorPrice));
            Assert.That(ProfileRewards.SourceText(key, false), Does.Contain(price.ToString()));
            Assert.That(ShopCatalog.TryPrice(CharacterPalettes.Key("Thief", 1), out _, out _), Is.False);

            var store = new ProfileStore(_folder);
            PlayerProfile profile = store.Load();
            Assert.That(profile.ChooseColor("Thief", 2), Is.False, "交換していない色は選べない");
            Assert.That(profile.ChooseColor("Thief", 1), Is.True, "対の色はいつでも");
            Assert.That(profile.ColorOf("Thief"), Is.EqualTo(1));
            Assert.That(profile.ColorOf("Solderer"), Is.Zero);
            profile.AddPoints(ShopCatalog.ColorPrice + 5);
            Assert.That(ShopCatalog.TryBuy(profile, key), Is.True);
            Assert.That(profile.Points, Is.EqualTo(5));
            Assert.That(ShopCatalog.TryBuy(profile, key), Is.False, "2 回は交換しない");
            Assert.That(profile.ChooseColor("Thief", 2), Is.True);
            Assert.That(store.Save(profile), Is.True);

            PlayerProfile loaded = store.Load();
            Assert.That(loaded.ColorOf("Thief"), Is.EqualTo(2), "保存して読み直しても残る");
            Assert.That(loaded.ChooseColor("Thief", 0), Is.True);
            Assert.That(loaded.Colors, Is.Empty, "いつもの色は記録を消す");

            // 手で書き換えたファイル: 持っていない色・同じキャラクターの 2 件目・空の名前は外す。
            loaded.Colors.Add(new ColorChoice { Character = "Thief", Palette = 2 });
            loaded.Colors.Add(new ColorChoice { Character = "Thief", Palette = 1 });
            loaded.Colors.Add(new ColorChoice { Character = "Solderer", Palette = 5 });
            loaded.Colors.Add(new ColorChoice { Character = string.Empty, Palette = 1 });
            loaded.Colors.Add(null);
            store.Save(loaded);
            PlayerProfile fixedUp = store.Load();
            Assert.That(fixedUp.Colors.Count, Is.EqualTo(1));
            Assert.That(fixedUp.ColorOf("Thief"), Is.EqualTo(2));
            Assert.That(fixedUp.ColorOf("Solderer"), Is.Zero);
        }

        // 衣装の部品 1 つ（URP の Lit の材質）と、それを持つ衣装の表示。
        private CostumeView CreateCostume(out Renderer part, out Material material, out Renderer body)
        {
            var root = new GameObject("Body");
            _created.Add(root);
            body = root.AddComponent<MeshRenderer>();
            var sets = new GameObject[(int)CharacterCostume.Juggernaut + 1];
            var set = new GameObject("CostumeThief");
            set.transform.SetParent(root.transform, false);
            sets[(int)CharacterCostume.Thief] = set;
            var partGo = new GameObject("Scarf");
            partGo.transform.SetParent(set.transform, false);
            part = partGo.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Assert.That(shader, Is.Not.Null, "URP の Lit が見つからない");
            material = new Material(shader);
            _created.Add(material);
            material.SetColor("_BaseColor", new Color(0.72f, 0.12f, 0.12f, 1f));
            part.sharedMaterial = material;
            var costume = root.AddComponent<CostumeView>();
            costume.Configure(sets, new GameObject[sets.Length], body);
            return costume;
        }

        private CharacterConfigAsset Character(CharacterCostume costume)
        {
            var character = ScriptableObject.CreateInstance<CharacterConfigAsset>();
            character.name = costume.ToString();
            character.SetCostume(costume);
            _created.Add(character);
            return character;
        }

        private static Color BlockColor(Renderer renderer, out bool empty)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            empty = block.isEmpty;
            return block.GetColor("_BaseColor");
        }

        [Test]
        public void CostumeView_PaintsOnlyTheCostumeParts_AndClearsForTheDefault()
        {
            CostumeView costume = CreateCostume(out Renderer part, out Material material, out Renderer body);
            Color original = material.GetColor("_BaseColor");
            costume.Show(Character(CharacterCostume.Thief), 2);
            Assert.That(costume.Current, Is.EqualTo(CharacterCostume.Thief));
            Assert.That(costume.Palette, Is.EqualTo(2));
            AssertColor(BlockColor(part, out bool empty), CharacterPalettes.Apply(original, 2), "部品の色");
            Assert.That(empty, Is.False);
            AssertColor(material.GetColor("_BaseColor"), original, "共有の材質は変えない");
            Assert.That(costume.PaintedParts, Has.No.Member(body), "体の箱（プレイヤーの色）は塗らない");
            BlockColor(body, out bool bodyEmpty);
            Assert.That(bodyEmpty, Is.True);

            costume.Show(Character(CharacterCostume.Thief), 0);
            BlockColor(part, out bool cleared);
            Assert.That(cleared, Is.True, "いつもの色に戻したら塗りを外す");

            // STANDARD（衣装なし）は色違いを持たない。
            costume.Show(Character(CharacterCostume.Standard), 4);
            Assert.That(costume.Palette, Is.Zero);
        }

        [Test]
        public void CostumeView_PaintsTheCopyOfTheBody()
        {
            CostumeView costume = CreateCostume(out Renderer part, out Material material, out _);
            costume.Show(Character(CharacterCostume.Thief), 5);
            GameObject copy = Object.Instantiate(costume.gameObject);
            _created.Add(copy);
            Renderer[] originals = costume.GetComponentsInChildren<Renderer>(true);
            Renderer[] copies = copy.GetComponentsInChildren<Renderer>(true);
            BlockColor(copies[1], out bool before);
            Assert.That(before, Is.True, "複製には塗りが写らない（だから塗り直す）");
            costume.PaintCopy(originals, copies);
            AssertColor(BlockColor(copies[1], out _), CharacterPalettes.Apply(material.GetColor("_BaseColor"), 5), "分身の部品の色");
            BlockColor(copies[0], out bool copyBody);
            Assert.That(copyBody, Is.True, "分身の体の箱は塗らない");
        }
    }
}
