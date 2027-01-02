using System.Collections.Generic;
using System.Globalization;
using Airerage.Core.Common;
using Airerage.Core.Items;
using Airerage.Core.Simulation;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
using Airerage.Runtime.UI;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 1 人分の情報の札（右上の表 ScoreboardHud と、結果の画面 MatchHud で同じ見た目にする）。2026-11-06 にユーザーが選んだ中身
    /// （案 A の 2 段 ＋ 案 C の印 ＋ 案 F の順位の金属の色と動き ＋ 案 B の短い書き方）を、演出と同じ平らな図形で描く（docs/15 6.84。
    /// 図形は PlayerBlade）:
    /// - 札は墨の刃。左の端に順位の面（1 位 金・2 位 銀・3 位 銅・4 位以下 鉄。確定コインが 0 なら鉄）と大きな順位、その右の帯と、左と下の
    ///   太い縁が、プレイヤーの色（チーム対戦はチームの色）。
    /// - 上の段: キャラクターのロゴ、プレイヤーネーム。アイテムのモードなら、右にアイテムバッグ（クールタイムの残りは暗い面と秒数）。
    /// - 下の段: 拠点の印と BANK（大きく、黄色）、コインの印と COIN、衝撃の印と K（撃破した数）、逆さまの人の印と F（撃破された数）。
    ///   数が欄に入らなければ横に縮める。10,000 以上は 12.4K、1,000,000 以上は 1.2M と短く書く（abbreviate。結果の画面は正確な数）。
    /// - 1 位の札は、LeaderPulseBeats 拍ごとに、画面の外の誘導表示（拠点の移動・ホットエリア。EdgeGuideLayer）と同じ光り方をする: 札が白く光り、
    ///   札の周りに縁の色の枠（札と同じ斜めの形）が広がって消える。BANK が増えたら数が数え上がり、上の段の右の端に「+増えた数」の緑の札が
    ///   開いて閉じる（Look.Gain）。
    /// 王冠は札の左に出す。WANTED（所持コインが 100 枚以上。2026-11-02）の人は、キャラクターのロゴの所に手配書の印を押す
    /// （その間はロゴを隠す）: 出るときは大きく傾いた印が印鑑を押すように落ちてきて、押した瞬間に朱色の輪が広がって札が揺れる。外れると、
    /// 光の粒になって散って消え、ロゴが戻る。WANTED の間は札が赤く脈打ち、斜めに大きな「WANTED!」の赤いスタンプを押す
    /// （Look.WantedEmphasis。1 秒たつか外れると、少しふくらみながら薄くなって消え、印だけが残る）。
    /// 撃破されたときの見た目（Look）: ひび割れ、灰色に暗く、下の段に文字（「RESPAWN n」）、白く光る。
    /// 図形は HudSheet に取っておき、出す値が変わったときだけ描き直す（動きのある演出だけは毎フレーム）。札の模様（L-2）だけは、形で切り抜いて
    /// 焼いた画像。OnGUI の中で描く。使い終わったら Dispose する。
    /// </summary>
    public sealed class PlayerStatusPlate
    {
        // ---------------------------------------------------------------- 形と配置（倍率 1 のときの画面の点）

        /// <summary>札の幅と高さ（倍率 1）。アイテムのモードでも幅は変わらない。</summary>
        public const float BaseWidth = PlayerBlade.Width;
        public const float BaseHeight = PlayerBlade.Height;

        /// <summary>斜めの辺の傾き（縦 1 に対する横）。辺は上ほど右へ寄る。</summary>
        public const float Slant = PlayerBlade.Lean;

        /// <summary>1 位の札が、曲の何拍ごとに光るか（2 小節。約 4 秒）。画面の外の誘導表示は 2 拍ごとだが、ずっと出ている札なので間を空ける【仮】。</summary>
        public const int LeaderPulseBeats = 8;

        private static readonly Color Gray = new Color(0.5f, 0.5f, 0.52f);

        // 「+増えた数」の札が開く時間と閉じる時間（出している時間に対する割合）。
        private const float GainOpen = 0.11f;
        private const float GainClose = 0.14f;

        /// <summary>撃破されたときなどの見た目（すべて 0 なら、ふつうの見た目）。</summary>
        public struct Look
        {
            /// <summary>灰色に暗くする割合（0〜1）。</summary>
            public float Gray;

            /// <summary>ひび割れの濃さ（0〜1）。</summary>
            public float Crack;

            /// <summary>白く光る強さ（0〜1）。</summary>
            public float Flash;

            /// <summary>揺れ（ピクセル）。</summary>
            public Vector2 Shake;

            /// <summary>暗くしたときに下の段に重ねる文字（なければ null）。</summary>
            public string Overlay;

            /// <summary>100 枚のコインを取ったときの虹色の光の強さ（0〜1）。縁が虹色になり、下の段に「JACKPOT!」。</summary>
            public float Jackpot;

            /// <summary>WANTED の手配書の印を出すか。</summary>
            public bool Wanted;

            /// <summary>WANTED になったばかりで、手配書（WantedAct）がまだ札に収まっていない（印と判はまだ押さず、ロゴのまま）。</summary>
            public bool WantedCalling;

            /// <summary>印を押す動きの進み（0〜1。1 で押し終わり）。</summary>
            public float WantedStamp;

            /// <summary>印が光の粒になって消える進み（0〜1。0 なら消えていない。1 で消え終わり）。</summary>
            public float WantedDissolve;

            /// <summary>
            /// WANTED の赤い強調の強さ（0〜1）: 札が赤く脈打ち、縁が赤くなり、斜めに大きな「WANTED!」の赤いスタンプ。WANTED になってから
            /// 1 秒は 1、その後と外れたときは 0 へ下がる（フェードアウト。印 Wanted は残る）。
            /// </summary>
            public float WantedEmphasis;

            /// <summary>数え上げている途中の BANK の数（HasShownBank のときだけ。なければ状態の確定コイン）。</summary>
            public bool HasShownBank;
            public int ShownBank;

            /// <summary>
            /// ミッションサバイバル（M-10）の札か: 大きな欄に、確定コインの代わりにミッションのポイント（ShownBank）を星の印と「PT」で出す。
            /// </summary>
            public bool Points;

            /// <summary>BANK が増えた数（0 なら出さない）と、「+増えた数」が浮かんで消える進み（0〜1）。</summary>
            public int Gain;
            public float GainAge;

            /// <summary>
            /// 確定コインの順位で人を抜いた（V-7。docs/23 T10-16）: 進み（0〜1。0 なら出さない）と、抜いた人（チーム）の数。札が白く光り、
            /// 緑の枠が広がり、札の左に上向きの山形（抜いた数だけ。3 つまで）が浮かんで消える。
            /// </summary>
            public float Overtake;
            public int OvertakeJump;

            /// <summary>確定コインの順位で抜かれた: 進み（0〜1。0 なら出さない）。札が一瞬だけ薄く赤くなる。</summary>
            public float Overtaken;
        }

        /// <summary>順位を上げた印の色（緑。F1 の中継の順位の上下の印と同じ考え方）と、抜かれた札に重ねる色（V-7）。</summary>
        public static readonly Color OvertakeColor = new Color(0.36f, 1f, 0.55f);
        public static readonly Color OvertakenColor = new Color(1f, 0.28f, 0.22f);

        /// <summary>WANTED の判が当たる時刻（押す動き Look.WantedStamp の割合。0.6 秒のうちの 0.1 秒。手配書が飛び込んだ瞬間）。</summary>
        public const float StampLand = 1f / 6f;

        /// <summary>札の模様を重ねる濃さ（模様の色の透明度）と、模様の 1 単位の大きさ（倍率 1 の座標）。</summary>
        public const float PatternAlpha = 0.3f;
        public const float PatternUnit = 12f;

        // 1 枚の札の図形（面と中身）。札ごとに取っておき、出す値が変わったときだけ描き直す。
        private sealed class Sheets
        {
            public readonly HudSheet Plate = new HudSheet();
            public readonly HudSheet Content = new HudSheet();
        }

        private readonly float _scale;
        private readonly List<Sheets> _sheets = new List<Sheets>();
        // プレイヤーの札の模様（L-2。上の段の形で切り抜いて焼く。初めて使うときに作る）。
        private readonly Dictionary<CardPatternShape, Texture2D> _patterns = new Dictionary<CardPatternShape, Texture2D>();

        /// <param name="scale">大きさの倍率（右上の表は 1、結果の画面は大きく）。</param>
        public PlayerStatusPlate(float scale = 1f)
        {
            _scale = Mathf.Max(0.25f, scale);
            Width = Mathf.RoundToInt(BaseWidth * _scale);
            Height = Mathf.RoundToInt(BaseHeight * _scale);
        }

        public int Width { get; }
        public int Height { get; }

        /// <summary>札の左に出す王冠の幅（ピクセル）。</summary>
        public float CrownWidth => Height * 0.62f + 4f;

        /// <summary>
        /// 数の書き方（案 B）: abbreviate なら 10,000 以上は 12.4K、100,000 以上は 124K、1,000,000 以上は 1.2M、10,000,000 以上は
        /// 12.4M のように短く書く（切り捨て。境目で上の単位に繰り上がらない）。それより小さい数と、abbreviate でないときは 3 桁ごとに
        /// カンマを入れる。
        /// </summary>
        public static string FormatCount(int value, bool abbreviate)
        {
            if (!abbreviate || value < 10000)
            {
                return value.ToString("N0", CultureInfo.InvariantCulture);
            }
            if (value < 100000)
            {
                return (value / 100 / 10f).ToString("0.0", CultureInfo.InvariantCulture) + "K";
            }
            if (value < 1000000)
            {
                return (value / 1000).ToString(CultureInfo.InvariantCulture) + "K";
            }
            if (value < 100000000)
            {
                return (value / 100000 / 10f).ToString("0.0", CultureInfo.InvariantCulture) + "M";
            }
            return (value / 1000000).ToString(CultureInfo.InvariantCulture) + "M";
        }

        // ---------------------------------------------------------------- 描く

        /// <summary>
        /// rank は順位の面に書く順位（1 から）、scored は確定コイン（チーム対戦はチームの合計）が 1 枚以上か（0 なら順位の面は鉄の色）、
        /// name はプレイヤーネーム、color はその人の色、bankColor は BANK の数の色。logo はキャラクターのロゴ（なければ null）。showBag は
        /// アイテムバッグを出すか、abbreviate は大きな数を短く書くか（結果の画面は正確な数）。slot は札の番号（同じ PlayerStatusPlate で何枚も
        /// 描くとき、図形を取っておく場所を分ける）。
        /// </summary>
        public void Draw(Rect rect, int rank, bool scored, string name, Color color, in CharacterState state, bool crown, Look look, Color bankColor,
            Texture2D logo = null, bool showBag = false, bool abbreviate = true, PatternDef pattern = null, int slot = 0)
        {
            if (!HudCanvas.Painting)
            {
                return;
            }
            while (_sheets.Count <= slot)
            {
                _sheets.Add(new Sheets());
            }
            Sheets sheets = _sheets[slot];
            rect.position += look.Shake;
            float scale = rect.width / BaseWidth;
            PlayerBlade.Layout layout = PlayerBlade.Of(showBag);
            int bank = look.HasShownBank ? look.ShownBank : state.Coins.Banked;
            var face = new PlayerBlade.Face
            {
                Rank = rank, Scored = scored, Color = color, BankColor = bankColor, Grey = Mathf.Round(look.Gray * 24f) / 24f, Points = look.Points, Bag = showBag, Crown = crown,
            };

            var plateKey = new HudKey().Add(rank).Add(scored).Add(color).Add(face.Grey).Add(showBag).Add(scale);
            if (HudCanvas.Begin(sheets.Plate, plateKey, rect.center, out ShapeBrush b))
            {
                b.Scale(scale);
                PlayerBlade.PaintPlate(b, face);
            }
            HudCanvas.End();
            // プレイヤーの札の模様（L-2。上の段に薄く。文字が読めるように）。
            Texture2D patternTexture = pattern != null ? PatternTexture(pattern.Shape) : null;
            if (patternTexture != null)
            {
                DrawTexture(rect, patternTexture, CardPatterns.ToColor(pattern.Ink, PatternAlpha * (1f - 0.7f * look.Gray)));
            }

            HudKey key = plateKey.Add(bank).Add(state.Coins.Held).Add(state.Combat.Knockouts).Add(state.Combat.Falls).Add(name).Add(bankColor).Add(crown).Add(look.Points).Add(abbreviate);
            if (HudCanvas.Begin(sheets.Content, key, rect.center, out b))
            {
                b.Scale(scale);
                face.Bank = look.Points ? bank.ToString(CultureInfo.InvariantCulture) + " PT" : FormatCount(bank, abbreviate);
                face.Coins = FormatCount(state.Coins.Held, abbreviate);
                face.Kills = HudCanvas.Number(state.Combat.Knockouts);
                face.Falls = HudCanvas.Number(state.Combat.Falls);
                PlayerBlade.PaintContent(b, face);
                HudCanvas.Text(name, PlayerBlade.X(layout.Name.xMin), PlayerBlade.Y(layout.Name.center.y) - 6f, 12f, 0f, Color.Lerp(Color.white, Gray, face.Grey), layout.Name.width, 0.03f);
            }
            HudCanvas.End();

            bool wantedMark = (look.Wanted && !look.WantedCalling) || look.WantedDissolve > 0f;
            // WANTED の間はロゴの代わりに手配書の印（消えていく間は、ロゴが戻ってくる）。
            float logoAlpha = look.Wanted && !look.WantedCalling ? 0f : look.WantedDissolve > 0f ? Mathf.Clamp01(look.WantedDissolve * 1.5f - 0.3f) : 1f;
            if (logo != null && logoAlpha > 0f)
            {
                Color logoColor = Color.Lerp(Color.white, Gray, look.Gray);
                logoColor.a = logoAlpha;
                DrawTexture(Map(rect, layout.Logo), logo, logoColor);
            }
            bool cooling = false;
            for (int i = 0; i < layout.Slots.Length; i++)
            {
                cooling |= DrawSlot(Map(rect, layout.Slots[i]), state.Items, i, look.Gray);
            }

            bool leader = rank == 1 && scored && look.Gray <= 0f;
            float pulse = leader ? LeaderPulse(MusicClock.Find().Since(LeaderPulseBeats)) : 1f;
            bool overtake = look.Overtake > 0f && look.Overtake < 1f;
            bool overtaken = look.Overtaken > 0f && look.Overtaken < 1f;
            bool gain = look.Gain > 0 && look.GainAge < 1f;
            if (!cooling && !wantedMark && pulse >= 1f && !overtake && !overtaken && !gain && look.Crack <= 0f && look.Gray <= 0f && look.Flash <= 0f && look.WantedEmphasis <= 0f
                && look.Jackpot <= 0f)
            {
                return;
            }

            // 動きのある演出（毎フレーム描く）。
            b = HudCanvas.Begin(rect.center);
            b.Scale(scale);
            for (int i = 0; cooling && i < layout.Slots.Length; i++)
            {
                PaintCooldown(b, layout.Slots[i], state.Items, i);
            }
            PlayerBlade.Crack(b, look.Crack * (1f - 0.55f * look.Gray));
            if (look.Gray > 0f && !string.IsNullOrEmpty(look.Overlay))
            {
                PlayerBlade.RowText(b, look.Overlay, Skin.Ink, Color.white, look.Gray);
            }
            if (look.Flash > 0f)
            {
                PlayerBlade.Veil(b, new Color(1f, 1f, 1f, 0.85f * look.Flash));
            }
            if (pulse < 1f)
            {
                PlayerBlade.Veil(b, new Color(1f, 1f, 1f, 0.55f * Mathf.Clamp01(1f - pulse / 0.5f)));
                PlayerBlade.Ripple(b, color, pulse);
            }
            if (overtaken)
            {
                // 抜かれた: 一瞬だけ薄く赤くなって戻る。
                PlayerBlade.Veil(b, ActParts.Fade(OvertakenColor, 0.32f * (1f - look.Overtaken) * (1f - look.Overtaken)));
            }
            if (overtake)
            {
                // 順位を上げた札（V-7）: 初めの 30% で白く光って戻り、緑の枠が広がって消え、札の左に上向きの山形（抜いた数だけ。3 つまで）。
                PlayerBlade.Veil(b, new Color(1f, 1f, 1f, 0.6f * Mathf.Clamp01(1f - look.Overtake / 0.3f)));
                PlayerBlade.Ripple(b, OvertakeColor, Mathf.Clamp01(look.Overtake / 0.6f));
                PlayerBlade.Overtake(b, OvertakeColor, Mathf.Clamp(look.OvertakeJump, 1, 3), look.Overtake, crown);
            }
            if (look.WantedEmphasis > 0f || wantedMark)
            {
                float stamp = Mathf.Clamp01(look.WantedStamp);
                float fall = look.Wanted ? Mathf.Clamp01(stamp / StampLand) : 1f;
                float landed = look.Wanted ? Mathf.Clamp01((stamp - StampLand) / (1f - StampLand)) : 1f;
                float strength = Mathf.Clamp01(look.WantedEmphasis);
                if (strength > 0f)
                {
                    PlayerBlade.Veil(b, new Color(0.95f, 0.12f, 0.08f, (0.18f + 0.16f * MusicClock.Find().Pulse(2.5f)) * strength));
                }
                if (wantedMark)
                {
                    PlayerBlade.Poster(b, showBag, fall, landed, look.WantedDissolve);
                }
                if (strength > 0f && !look.WantedCalling)
                {
                    PlayerBlade.Stamp(b, fall, landed, strength, AccessibilitySettings.Current.Flash01);
                }
            }
            if (look.Jackpot > 0f)
            {
                PlayerBlade.Rainbow(b, Time.time, look.Jackpot);
                PlayerBlade.RowText(b, "JACKPOT!", Skin.Ink, Color.HSVToRGB(Mathf.Repeat(Time.time / 0.9f, 1f), 0.45f, 1f), look.Jackpot);
            }
            if (gain)
            {
                PlayerBlade.Gain(b, "+" + FormatCount(look.Gain, abbreviate) + (look.Points ? " PT" : string.Empty), showBag, Mathf.Clamp01(look.GainAge), GainOpen, GainClose);
            }
            HudCanvas.End();
        }

        /// <summary>
        /// 1 位の札の光の進み（0〜1。光っていなければ 1）。LeaderPulseBeats 拍ごとに、画面の外の誘導表示と同じ長さ（EdgeGuideLayer.AppearSeconds）
        /// で白く光って枠が広がる。
        /// </summary>
        public static float LeaderPulse(float sinceBar)
        {
            return Mathf.Clamp01(sinceBar / EdgeGuideLayer.AppearSeconds);
        }

        // 倍率 1 の札の中の四角を、画面の四角へ。
        private static Rect Map(Rect plate, Rect local)
        {
            float scale = plate.width / BaseWidth;
            return new Rect(plate.x + local.x * scale, plate.y + local.y * scale, local.width * scale, local.height * scale);
        }

        private static void DrawTexture(Rect rect, Texture2D texture, Color color)
        {
            Color previous = GUI.color;
            GUI.color = HudFade.Apply(color);
            GUI.DrawTexture(rect, texture, ScaleMode.ScaleToFit);
            GUI.color = previous;
        }

        // 値は全員で同じ（ItemTuning の初めの値）。
        private static readonly ItemTuning ItemValues = new ItemTuning();

        // アイテムバッグの 1 枠に、入っているアイテムの絵を置く。クールタイムの残り（PaintCooldown）を重ねるなら true。
        private static bool DrawSlot(Rect cell, in ItemBag bag, int slot, float gray)
        {
            ItemId id = bag.Get(slot);
            Texture2D icon = ItemIcons.Get(id);
            if (icon == null)
            {
                return false;
            }
            DrawTexture(cell, icon, Color.Lerp(Color.white, Gray, gray));
            return ItemCatalog.IsActive(id) && bag.GetCooldown(slot) != 0 && ItemRules.ChargesLeft(bag, slot, ItemValues) == 0;
        }

        // アクティブアイテムのクールタイム: 残りの分だけ上から暗い面を掛け、真ん中に秒数（効果が終わるのを待つ間は、全部暗く）。
        private static void PaintCooldown(ShapeBrush b, Rect cell, in ItemBag bag, int slot)
        {
            ItemId id = bag.Get(slot);
            int cooldown = bag.GetCooldown(slot);
            if (!ItemCatalog.IsActive(id) || cooldown == 0 || ItemRules.ChargesLeft(bag, slot, ItemValues) != 0)
            {
                return;
            }
            float left = cooldown < 0 ? 1f : Mathf.Clamp01(cooldown / (float)Mathf.Max(1, ItemValues.CooldownOf(id)));
            float x = PlayerBlade.X(cell.center.x);
            float top = PlayerBlade.Y(cell.yMin);
            b.Rect(x, top - cell.height * left * 0.5f, cell.width, cell.height * left, ActParts.Fade(Skin.Ink, 0.74f));
            if (cooldown > 0)
            {
                string text = HudCanvas.Number(Mathf.CeilToInt(cooldown / (float)SimTime.TicksPerSecond));
                float y = PlayerBlade.Y(cell.center.y) - 6.5f;
                b.TextOutline(text, x, y, 13f, 0.5f, 4f, Skin.Ink);
                b.Text(text, x, y, 13f, 0.5f, Color.white);
            }
        }

        // ---------------------------------------------------------------- 札の模様

        // 模様 shape を、上の段（名前の段）の形で切り抜いて焼いた絵（無地は null）。
        private Texture2D PatternTexture(CardPatternShape shape)
        {
            if (shape == CardPatternShape.Plain)
            {
                return null;
            }
            if (_patterns.TryGetValue(shape, out Texture2D texture) && texture != null)
            {
                return texture;
            }
            float aa = 1f / (PatternUnit * _scale);
            const float side = PlayerBlade.RankWidth + PlayerBlade.StripWidth;
            texture = Bake($"StatusPlatePattern{shape}", (x, y) =>
            {
                float inside = Mathf.Min(x - PlayerBlade.LeftAt(y) - side, PlayerBlade.RightAt(y) - x) * _scale;
                float alpha = Mathf.Clamp01(inside + 0.5f) * Mathf.Clamp01((PlayerBlade.DividerY - y) * _scale + 0.5f);
                return new Color(1f, 1f, 1f, alpha * CardPatterns.Coverage(shape, x / PatternUnit, y / PatternUnit, aa));
            });
            _patterns[shape] = texture;
            return texture;
        }

        public void Dispose()
        {
            foreach (Texture2D texture in _patterns.Values)
            {
                Object.Destroy(texture);
            }
            _patterns.Clear();
            foreach (Sheets sheets in _sheets)
            {
                sheets.Plate.Dispose();
                sheets.Content.Dispose();
            }
            _sheets.Clear();
        }

        // 札の大きさの絵を焼く: テクスチャの点を、倍率 1 の座標（y は上から）にして color を呼ぶ。
        private Texture2D Bake(string name, System.Func<float, float, Color> color)
        {
            int width = Width;
            int height = Height;
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[width * height];
            for (int j = 0; j < height; j++)
            {
                float y = (j + 0.5f) * BaseHeight / height;
                int row = (height - 1 - j) * width;
                for (int i = 0; i < width; i++)
                {
                    pixels[row + i] = color((i + 0.5f) * BaseWidth / width, y);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
