using Airerage.Core.Common;
using Airerage.Core.Items;
using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI.Shapes;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ゲームパッドで ITEM MENU（X）を押している間に、操作しているキャラクターの頭上に出すアイテムバッグ（ユーザーの指定、2026-11-05。
    /// docs/20_item_plan.md）。SkillHud が持ち、SkillHudFront（ほかの表示より前）で描く。
    /// - 押すとフェードインし、何も選ばずに離すとそのまま全体がフェードアウトする。
    /// - 十字キーで使える枠を選ぶと、ほかの枠は即座に消え、選んだアイテムが光って上昇しながらフェードアウトする。捨てる操作では演出を出さず、
    ///   バッグを出したまま枠が空になる（落ちていく絵を、実際に落としたアイテムと見間違えるため。2026-11-06）。
    /// - 空の枠・パッシブアイテム・クールタイム中のアイテムを選ぶと、その枠に赤いバツ印が付いてバッグ全体が震える。空の枠で足もとの
    ///   アイテムを拾ったとき（少し後に拾った数が増える）は、拾ったアイテムが光って上昇する。
    /// - 捨てるボタン（A）も押している間は、バッグの左にゴミ箱の印を出す（捨てる入力だと分かるように。2026-11-06）。
    /// - 枠の上の三角は、その枠の十字キーの向き（左・上・右）を指す。
    /// 状態を読むだけで、書き換えない。
    /// </summary>
    public sealed class ItemWheel
    {
        // 大きさは高さ 1080 の画面の点（HudScale.World で大きくする）。
        private const float HeadGap = 40f;
        private const float FadeInSeconds = 0.12f;
        private const float FadeOutSeconds = 0.22f;
        private const float ConfirmSeconds = 0.55f;
        private const float RiseHeight = 46f;
        private const float DenySeconds = 0.4f;
        private const float ShakeAmplitude = 7f;
        // 空の枠を選んだとき、拾ったかどうかを待つ長さ（拾うのはシミュレーションの次のティック）。
        private const float PickupWaitSeconds = 0.15f;

        private static readonly ItemTuning ItemValues = new ItemTuning();

        private enum Choice
        {
            None,
            Confirm,
            Deny,
            Pending,
        }

        private int _character = -1;
        private int _choicesSeen;
        private bool _held;
        private bool _dropHeld;
        private float _alpha;
        private Choice _choice;
        private int _slot;
        private ItemId _item;
        private float _choiceAt = -10f;
        private int _pickupsBefore;
        private Sprite _glow;

        /// <summary>選んだ回数と、赤いバツ印を出した回数（テスト用）。</summary>
        public int ConfirmCount { get; private set; }
        public int DenyCount { get; private set; }

        /// <summary>ゴミ箱の印を出しているか（テスト用）。</summary>
        public bool TrashShown => _dropHeld && Shown;

        /// <summary>バッグを出しているか（テスト用）。</summary>
        public bool Shown => _alpha > 0.01f || _choice == Choice.Confirm;

        /// <summary>作った光の絵を消す（SkillHud の OnDestroy から）。</summary>
        public void Release()
        {
            SoftSprites.Release(_glow);
            _glow = null;
        }

        /// <summary>毎フレーム呼ぶ（index は表示するキャラクター。いなければ -1）。</summary>
        public void Update(ISimulationFeed feed, int index)
        {
            float now = Time.time;
            if (index < 0 || !(feed is ILocalItemMenu source) || !source.TryGetItemMenu(index, out LocalItemMenu menu))
            {
                _held = false;
                _dropHeld = false;
                _character = -1;
                Fade(false);
                return;
            }
            CharacterState state = feed.GetState(index);
            if (index != _character)
            {
                _character = index;
                _choicesSeen = menu.Choices;
                _choice = Choice.None;
            }
            _held = menu.Held;
            _dropHeld = menu.Held && menu.DropHeld;
            if (menu.Choices != _choicesSeen)
            {
                _choicesSeen = menu.Choices;
                Choose(state.Items, menu.Slot, menu.Drop, now);
            }
            if (_choice == Choice.Pending)
            {
                // 空の枠: 拾えたら拾ったアイテムを光らせる。拾えなければ赤いバツ印。
                if (state.Items.PickupCount != _pickupsBefore && ItemCatalog.IsValid(state.Items.Get(_slot)))
                {
                    _item = state.Items.Get(_slot);
                    Confirm(now);
                }
                else if (now - _choiceAt >= PickupWaitSeconds)
                {
                    Deny(now);
                }
            }
            if (_choice == Choice.Confirm && now - _choiceAt >= ConfirmSeconds)
            {
                // 演出が終わったら、まだ押していればもう一度出す。
                _choice = Choice.None;
                _alpha = 0f;
            }
            if (_choice == Choice.Deny && now - _choiceAt >= DenySeconds)
            {
                _choice = Choice.None;
            }
            Fade(_held && _choice != Choice.Confirm);
        }

        private void Fade(bool shown)
        {
            float step = Time.deltaTime / (shown ? FadeInSeconds : FadeOutSeconds);
            _alpha = Mathf.Clamp01(_alpha + (shown ? step : -step));
        }

        private void Choose(in ItemBag bag, int slot, bool drop, float now)
        {
            if (slot < 0 || slot >= ItemCatalog.BagSlots)
            {
                return;
            }
            _slot = slot;
            _choiceAt = now;
            ItemId id = bag.Get(slot);
            _item = id;
            if (id == ItemId.None)
            {
                if (drop)
                {
                    Deny(now);
                    return;
                }
                _choice = Choice.Pending;
                _pickupsBefore = bag.PickupCount;
                return;
            }
            if (drop)
            {
                // 捨てるときは演出を出さない（バッグはそのまま。落ちたアイテムは地面に出る）。
                _choice = Choice.None;
                ConfirmCount++;
                return;
            }
            bool usable = ItemCatalog.IsActive(id)
                && (ItemRules.ChargesLeft(bag, slot, ItemValues) > 0 || ItemRules.CanRecall(bag, id) || ItemRules.CanDetonate(bag, slot));
            if (usable)
            {
                Confirm(now);
            }
            else
            {
                Deny(now);
            }
        }

        private void Confirm(float now)
        {
            _choice = Choice.Confirm;
            _choiceAt = now;
            ConfirmCount++;
        }

        private void Deny(float now)
        {
            _choice = Choice.Deny;
            _choiceAt = now;
            DenyCount++;
        }

        /// <summary>頭上のバッグを描く（OnGUI から）。</summary>
        public void Draw(ISimulationFeed feed, Camera camera)
        {
            if (_character < 0 || camera == null || feed == null || _character >= feed.CharacterCount || !Shown)
            {
                return;
            }
            CharacterState state = feed.GetState(_character);
            float top = state.Position.Y + feed.GetConfig(_character).Movement.HalfHeight;
            Vector3 p = camera.WorldToScreenPoint(new Vector3(state.Position.X, top, 0f));
            if (p.z <= 0f)
            {
                return;
            }
            float now = Time.time;
            float since = now - _choiceAt;
            if (!HudCanvas.Painting)
            {
                return;
            }
            float scale = HudScale.World;
            float shake = _choice == Choice.Deny ? Mathf.Sin(since * 70f) * ShakeAmplitude * (1f - Mathf.Clamp01(since / DenySeconds)) : 0f;
            var center = new Vector2(p.x + shake * scale, Screen.height - p.y - (HeadGap + BagBlade.Cell * 0.5f) * scale);
            Color previous = GUI.color;
            ItemBag bag = state.Items;
            if (_choice == Choice.Confirm)
            {
                DrawChosen(center, since, scale);
                GUI.color = previous;
                return;
            }
            float a = _alpha;
            ShapeBrush b = HudCanvas.Begin(center);
            b.Scale(scale);
            b.Alpha *= a;
            BagBlade.Plate(b, _dropHeld);
            HudCanvas.End();
            for (int i = 0; i < ItemCatalog.BagSlots; i++)
            {
                Texture2D icon = ItemIcons.Get(bag.Get(i));
                if (icon != null)
                {
                    GUI.color = new Color(1f, 1f, 1f, (ItemCatalog.IsPassive(bag.Get(i)) ? 0.55f : 1f) * a);
                    GUI.DrawTexture(CellAt(center, i, 1f, scale), icon, ScaleMode.ScaleToFit);
                }
            }
            GUI.color = previous;
            // 絵の上に、クールタイムの残りと、使えない枠の赤いバツ印。
            b = HudCanvas.Begin(center);
            b.Scale(scale);
            b.Alpha *= a;
            for (int i = 0; i < ItemCatalog.BagSlots; i++)
            {
                ItemId id = bag.Get(i);
                int cooldown = bag.GetCooldown(i);
                if (ItemCatalog.IsActive(id) && cooldown != 0 && ItemRules.ChargesLeft(bag, i, ItemValues) == 0)
                {
                    int full = Mathf.Max(1, ItemValues.CooldownOf(id));
                    BagBlade.Cooldown(b, i, cooldown < 0 ? 1f : cooldown / (float)full,
                        cooldown > 0 ? HudCanvas.Number(Mathf.CeilToInt(cooldown / (float)SimTime.TicksPerSecond)) : null);
                }
                if (_choice == Choice.Deny && i == _slot)
                {
                    BagBlade.Cross(b, i, 1f - Mathf.Clamp01((since - DenySeconds * 0.6f) / (DenySeconds * 0.4f)));
                }
            }
            HudCanvas.End();
        }

        // ほかの枠は即座に消え、選んだアイテムは光って上昇しながら消える。
        private void DrawChosen(Vector2 center, float since, float scale)
        {
            float t = Mathf.Clamp01(since / ConfirmSeconds);
            float alpha = 1f - t * t;
            float offset = RiseHeight * (1f - (1f - t) * (1f - t)) * scale;
            Rect cell = CellAt(center - new Vector2(0f, offset), _slot, 1f, scale);
            Color accent = ItemIcons.Accent(_item);
            if (_glow == null)
            {
                _glow = SoftSprites.CreateGlow("ItemWheelGlow");
            }
            Texture2D halo = _glow != null ? _glow.texture : null;
            if (halo != null)
            {
                GUI.color = new Color(accent.r, accent.g, accent.b, 0.55f * alpha);
                float size = cell.width * 2.2f * (1f + 0.6f * (1f - t));
                GUI.DrawTexture(new Rect(cell.center.x - size * 0.5f, cell.center.y - size * 0.5f, size, size), halo);
            }
            Texture2D icon = ItemIcons.Get(_item);
            if (icon != null)
            {
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.DrawTexture(cell, icon, ScaleMode.ScaleToFit);
                // 白く光る（はじめだけ）。
                GUI.color = new Color(1f, 1f, 1f, 0.6f * (1f - Mathf.Clamp01(t * 3f)));
                GUI.DrawTexture(cell, icon, ScaleMode.ScaleToFit);
            }
        }

        // 枠 slot のアイテムの絵の場所。
        private static Rect CellAt(Vector2 center, int slot, float size, float scale)
        {
            float side = BagBlade.Cell * size * scale;
            return new Rect(center.x + BagBlade.CellX(slot) * scale - side * 0.5f, center.y - side * 0.5f, side, side);
        }
    }
}
