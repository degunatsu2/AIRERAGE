using System;
using UnityEngine;

namespace Airerage.Runtime.Presentation.Vfx
{
    /// <summary>
    /// 技・ワイヤー・ガードのエフェクトで使う材質とメッシュ（docs/28）。エディタの VfxKitBuilder が数式の形から作り、Resources に置く。
    /// 形は大きさ 1 で作ってあり、描く側（WindPainter・ResonancePainter）が大きさと向きを決める。
    /// </summary>
    public sealed class VfxKit : ScriptableObject
    {
        public const string ResourcePath = "Vfx/VfxKit";

        [Header("材質")]
        public Material Wind;
        public Material Veil;
        public Material Wings;
        public Material Shards;
        public Material Circle;
        public Material Wire;
        public Material Film;
        public Material Glow;
        [Tooltip("キャラクターのすぐ後ろに描く図形（ActBackdrop）")]
        public Material Behind;
        [Tooltip("速く振った手足が残す絵（LimbSmear）")]
        public Material Smear;
        [Tooltip("試合中の表示の図形（HudCanvas）")]
        public Material Hud;
        [Tooltip("円形ゲージ（SlantedRingGauge）。足場などに隠れた所も、薄く重ねて見せる")]
        public Material Gauge;

        [Header("風のメッシュ")]
        [Tooltip("太い三日月（半径 1。u = 弧に沿って 0 → 1、v = 内 → 外）")]
        public Mesh Crescent;
        [Tooltip("浅い弧の三日月（飛んでいく風の刃）")]
        public Mesh Blade;
        [Tooltip("細い三日月")]
        public Mesh ThinCrescent;
        [Tooltip("体に巻き付くらせんの帯（半径 1、高さ 1）")]
        public Mesh Coil;
        [Tooltip("上へ広がるらせんの帯（竜巻。上の半径 1、高さ 1）")]
        public Mesh RisingCoil;
        [Tooltip("上へ広がる筒（竜巻の壁）")]
        public Mesh Funnel;
        [Tooltip("前が丸く後ろへ開いた殻（風を切る先。先端が原点、+X が前、長さ 1、半径 1）")]
        public Mesh Bow;
        [Tooltip("平たい輪（外側の半径 1）")]
        public Mesh Ring;
        [Tooltip("板（1 × 1。u = +X が先）")]
        public Mesh Strip;
        [Tooltip("光の翼の羽 1 組（3 枚。真ん中の羽の付け根が原点、+X が先。TEXCOORD1 はたたんだ形。WingPainter）")]
        public Mesh Wing;
        [Tooltip("光の翼の骨組み（付け根が原点、+X が後ろ、+Y が上。羽は付いていない）")]
        public Mesh WingFrame;
        [Tooltip("舞う羽根 1 枚（長さ 1）")]
        public Mesh Plume;
        [Tooltip("散るかけら")]
        public Mesh Shards2D;

        [Header("共鳴（魔法陣・膜）のメッシュ")]
        [Tooltip("魔法陣の外の輪・真ん中の六角形・中の輪（半径 1）")]
        public Mesh[] CircleLayers = Array.Empty<Mesh>();
        [Tooltip("球（半径 1）")]
        public Mesh Ball;

        private static VfxKit _loaded;

        /// <summary>部品の一覧（最初に使うときに読み込む。GameFonts と同じ形）。</summary>
        public static VfxKit Load()
        {
            if (_loaded == null)
            {
                _loaded = Resources.Load<VfxKit>(ResourcePath);
                if (_loaded == null)
                {
                    throw new InvalidOperationException($"エフェクトの部品 Resources/{ResourcePath} がない（メニューの Airerage > Vfx > Build Vfx Kit で作る）");
                }
            }
            return _loaded;
        }
    }
}
