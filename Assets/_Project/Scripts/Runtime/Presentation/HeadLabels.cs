using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 頭の上に短く出す言葉（PARRY!・FATAL!・技が使えるようになった知らせなど）の画面の位置（docs/15 6.80）。頭の上には、番号の札
    /// （PlayerTagHud）か所持コインの数と、その上に連鎖（CoinHud）が、画素で決まった大きさで並ぶ。ステージ全体を映すカメラでは 1m が 30 画素も
    /// ないので、m で決めた高さのままだと、言葉がこれらに隠れる。m で決めた高さと、並んでいる物の上の端の、高いほうに出す。
    /// 番号の札が出ている間は、札の場所の取り合いもここで決める（<see cref="Take"/>・<see cref="TryTake"/>）: 番号・所持コイン・連鎖が先で、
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

        private static int s_tagsFrame = -10;

        // 番号の札（所持コインと連鎖を含む）の四角と、ゲージの名前が取っている場所（どちらも GUI の座標）。
        private static readonly List<Rect> s_heads = new List<Rect>();
        private static readonly List<Name> s_names = new List<Name>();

        private struct Name
        {
            public object Owner;
            public Rect Box;
            public int Frame;
        }

        /// <summary>番号の札を出していることを知らせる（PlayerTagHud が、出しているフレームごとに呼ぶ）。札の場所は、ここから取り直す。</summary>
        public static void MarkTags()
        {
            s_tagsFrame = Time.frameCount;
            s_heads.Clear();
        }

        /// <summary>1 人分の番号の札（右の所持コインと上の連鎖を含む四角。GUI の座標）の場所を取る（PlayerTagHud。MarkTags の後）。</summary>
        public static void Take(Rect label)
        {
            s_heads.Add(label);
        }

        /// <summary>
        /// owner（ゲージ）の名前の場所を取って true。番号の札か、ほかの持ち主が先に取った名前に重なるなら false（出さない）。取った場所は、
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
            if (free)
            {
                s_names.Add(new Name { Owner = owner, Box = label, Frame = Time.frameCount });
            }
            return free;
        }

        /// <summary>今、番号の札が出ているか。</summary>
        public static bool TagsShown => Time.frameCount - s_tagsFrame <= 1;

        /// <summary>
        /// 体の真ん中 center の lift m 上に出す言葉の、画面の真ん中（GUI の座標）。half は言葉の高さの半分（画素）。カメラの後ろか、
        /// 画面を横切る帯の中（<see cref="HudFade.ShowsLabelAt"/>）なら false（出さない）。
        /// </summary>
        public static bool TryPlace(Camera camera, Vector3 center, float lift, float half, out Vector2 at)
        {
            at = default;
            Vector3 wanted = camera.WorldToScreenPoint(center + Vector3.up * lift);
            if (wanted.z <= 0f)
            {
                return false;
            }
            at = new Vector2(wanted.x, Screen.height - Mathf.Max(wanted.y, TopOf(camera, center) + ChainHeight + half));
            return HudFade.ShowsLabelAt(at);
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
