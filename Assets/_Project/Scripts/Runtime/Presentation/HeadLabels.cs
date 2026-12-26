using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 頭の上に短く出す言葉（PARRY!・FATAL!・技が使えるようになった知らせなど）の画面の位置（docs/15 6.80）。頭の上には、番号の札
    /// （PlayerTagHud）か所持コインの数と、その上に連鎖（CoinHud）が、画素で決まった大きさで並ぶ。ステージ全体を映すカメラでは 1m が 30 画素も
    /// ないので、m で決めた高さのままだと、言葉がこれらに隠れる。m で決めた高さと、並んでいる物の上の端の、高いほうに出す。
    /// 近くの人の番号の札や、先に出ているほかの言葉に重なるときは、さらにその上へ上げる（<see cref="RiseOver"/>）。
    /// 番号の札が出ている間は、札の場所の取り合いもここで決める（<see cref="Take"/>・<see cref="TryTake"/>）: 番号・所持コイン・連鎖と言葉が先で、
    /// 体の周りの円形ゲージの名前（RingGaugeView）は、空いている所にだけ出す。
    /// </summary>
    public static class HeadLabels
    {
        // 体の真ん中から、番号の札の下の端までの高さ（m。大きいキャラクターも入る高さ）と、札の高さ（画素）。
        private const float TagBottom = 1.5f;
        private const float TagHeight = 30f;

        // 番号の札がないときの、所持コインの数の真ん中の高さ（m）と、その高さの半分（画素）。
        private const float CountCenter = 1.6f;
        private const float CountHalf = 14f;

        // 連鎖の「CHAIN ×k」と残りの時間の線の高さ（画素）。
        private const float ChainHeight = 34f;

        // 言葉の 1 文字の幅（文字の大きさに対する割合。字体は Orbitron の太字）。
        private const float LetterWidth = 0.72f;

        // 言葉を上げ下げする速さ（1 秒あたり。大きいほど速い。札を積む LabelStack と同じ）。
        private const float RiseRate = 16f;

        private static int s_tagsFrame = -10;
        private static int s_headsFrame = -10;

        // 番号の札（所持コインと連鎖を含む。番号の札が出ない遊び方では、所持コインと連鎖だけ）の四角と、ゲージの名前が取っている場所
        // （どちらも GUI の座標）。
        private static readonly List<Rect> s_heads = new List<Rect>();
        private static readonly List<Name> s_names = new List<Name>();

        // 頭の上に出ている言葉（出た順）。Box は上げた後の四角、Rise は上げた画素。
        private static readonly List<Word> s_words = new List<Word>();

        private struct Name
        {
            public object Owner;
            public Rect Box;
            public int Frame;
        }

        private struct Word
        {
            public object Owner;
            public int Part;
            public Rect Box;
            public float Rise;
            public int Frame;
        }

        /// <summary>番号の札を出していることを知らせる（PlayerTagHud が、出しているフレームごとに呼ぶ）。札の場所は、ここから取り直す。</summary>
        public static void MarkTags()
        {
            s_tagsFrame = Time.frameCount;
            MarkCounts();
        }

        /// <summary>番号の札が出ない遊び方で、頭の上の所持コインの場所を取り直す（CoinHud が描くたびに呼ぶ）。</summary>
        public static void MarkCounts()
        {
            s_headsFrame = Time.frameCount;
            s_heads.Clear();
        }

        /// <summary>1 人分の番号の札（右の所持コインと上の連鎖を含む四角。GUI の座標）の場所を取る（MarkTags か MarkCounts の後）。</summary>
        public static void Take(Rect label)
        {
            s_heads.Add(label);
        }

        /// <summary>
        /// owner（ゲージ）の名前の場所を取って true。番号の札・言葉か、ほかの持ち主が先に取った名前に重なるなら false（出さない）。取った場所は、
        /// 描くたびに呼び直す限り持ち続ける（同じフレームに 2 回描いても、次のフレームに描いても同じ答えになる）。
        /// </summary>
        public static bool TryTake(object owner, Rect label)
        {
            bool free = true;
            for (int i = s_names.Count - 1; i >= 0; i--)
            {
                Name name = s_names[i];
                if (ReferenceEquals(name.Owner, owner) || Time.frameCount - name.Frame > 1)
                {
                    s_names.RemoveAt(i);
                }
                else
                {
                    free &= !name.Box.Overlaps(label);
                }
            }
            foreach (Rect head in s_heads)
            {
                free &= !head.Overlaps(label);
            }
            foreach (Word word in s_words)
            {
                free &= Time.frameCount - word.Frame > 1 || !word.Box.Overlaps(label);
            }
            if (free)
            {
                s_names.Add(new Name { Owner = owner, Box = label, Frame = Time.frameCount });
            }
            return free;
        }

        /// <summary>今、番号の札が出ているか。</summary>
        public static bool TagsShown => Time.frameCount - s_tagsFrame <= 1;

        /// <summary>大きさ fontSize の言葉 text の、およその幅と高さ（画素）。</summary>
        public static Vector2 SizeOf(string text, float fontSize) => new Vector2(text.Length * fontSize * LetterWidth, fontSize);

        /// <summary>
        /// 体の真ん中 center の lift m 上に出す言葉の、画面の真ん中（GUI の座標）。size は言葉の大きさ（画素。<see cref="SizeOf"/>）、owner と part は
        /// 言葉の持ち主（同じ言葉を出し続けている間は同じ値にする）。カメラの後ろか、画面を横切る帯の中（<see cref="HudFade.ShowsLabelAt"/>）なら
        /// false（出さない）。
        /// </summary>
        public static bool TryPlace(Camera camera, Vector3 center, float lift, Vector2 size, object owner, out Vector2 at, int part = 0)
        {
            at = default;
            Vector3 wanted = camera.WorldToScreenPoint(center + Vector3.up * lift);
            if (wanted.z <= 0f)
            {
                return false;
            }
            float half = size.y * 0.5f;
            at = new Vector2(wanted.x, Screen.height - Mathf.Max(wanted.y, TopOf(camera, center) + ChainHeight + half));
            at.y -= RiseOver(owner, part, new Rect(at.x - size.x * 0.5f, at.y - half, size.x, size.y));
            return HudFade.ShowsLabelAt(at);
        }

        /// <summary>
        /// owner の part 番目の言葉を box（GUI の座標）に出すとき、番号の札と、先に出ているほかの言葉に重ならない所まで上げる画素。後から出た言葉が、
        /// 先に出ている言葉の上に積まれる。出ている間は、描くたびに呼ぶ（上げ下げはなめらかに動く）。
        /// </summary>
        public static float RiseOver(object owner, int part, Rect box)
        {
            int mine = -1;
            for (int i = 0; i < s_words.Count; i++)
            {
                if (Time.frameCount - s_words[i].Frame > 1)
                {
                    s_words.RemoveAt(i--);
                }
                else if (ReferenceEquals(s_words[i].Owner, owner) && s_words[i].Part == part)
                {
                    mine = i;
                }
            }
            bool added = mine < 0;
            if (added)
            {
                mine = s_words.Count;
                s_words.Add(new Word { Owner = owner, Part = part, Frame = -10 });
            }
            float needed = ClearOf(box, mine);
            Word word = s_words[mine];
            if (word.Frame != Time.frameCount)
            {
                word.Rise = added ? needed : Mathf.Lerp(needed, word.Rise, Mathf.Exp(-RiseRate * Time.deltaTime));
                word.Frame = Time.frameCount;
            }
            word.Box = new Rect(box.x, box.y - word.Rise, box.width, box.height);
            s_words[mine] = word;
            return word.Rise;
        }

        /// <summary>
        /// いつも同じ所に出ている案内の字（「BANK」など）を、近くの人の番号の札・所持コインに重ならない所まで上げる画素。rise は前のフレームの値で、
        /// なめらかに動かす（1 フレームに 1 回呼ぶ）。
        /// </summary>
        public static float RiseOverTags(float rise, Rect box) => Mathf.Lerp(ClearOf(box, 0), rise, Mathf.Exp(-RiseRate * Time.deltaTime));

        /// <summary>box（GUI の座標）に、頭の上の言葉が重なっているか。</summary>
        public static bool WordsOver(Rect box)
        {
            foreach (Word word in s_words)
            {
                if (Time.frameCount - word.Frame <= 1 && word.Box.Overlaps(box))
                {
                    return true;
                }
            }
            return false;
        }

        // box が、番号の札と、先頭から words 個の言葉に重ならなくなるまで上げる画素。
        private static float ClearOf(Rect box, int words)
        {
            Rect free = box;
            int heads = Time.frameCount - s_headsFrame <= 1 ? s_heads.Count : 0;
            // 上げた先でまた別の物に重なることがあるので、重ならなくなるまで見直す（1 回で少なくとも 1 つの上に出る）。
            for (int pass = 0; pass <= heads + words; pass++)
            {
                float before = free.y;
                for (int i = 0; i < heads; i++)
                {
                    free.y = free.Overlaps(s_heads[i]) ? s_heads[i].y - free.height : free.y;
                }
                for (int i = 0; i < words; i++)
                {
                    free.y = free.Overlaps(s_words[i].Box) ? s_words[i].Box.y - free.height : free.y;
                }
                if (free.y == before)
                {
                    break;
                }
            }
            return box.y - free.y;
        }

        /// <summary>体の真ん中 center の人の、番号の札か所持コインの数の上の端（画面の下からの画素。連鎖は含まない）。</summary>
        public static float TopOf(Camera camera, Vector3 center)
        {
            return TagsShown
                ? camera.WorldToScreenPoint(center + Vector3.up * TagBottom).y + TagHeight
                : camera.WorldToScreenPoint(center + Vector3.up * CountCenter).y + CountHalf;
        }

        /// <summary>体の真ん中 center の人の、番号の札の下の端（GUI の座標。画面の上からの画素）。</summary>
        public static float TagBottomOf(Camera camera, Vector3 center)
        {
            return Screen.height - camera.WorldToScreenPoint(center + Vector3.up * TagBottom).y;
        }
    }
}
