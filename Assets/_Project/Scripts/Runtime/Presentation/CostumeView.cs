using System.Collections.Generic;
using Airerage.Runtime.Data;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// キャラクターの仮の見た目（衣装。表示だけ。ユーザーの要望、2026-10-20）。シーンのビルダーが、キャラクターの箱の子に衣装ごとの
    /// 部品を作っておき（向きで左右が変わらない部品は箱の子、変わる部品は向きの印の子）、選ばれているキャラクターの衣装だけを出す。
    /// 箱が隠れている間（復帰待ち・点滅）は、箱の子の部品も隠す（向きの印の子は CharacterView が隠す）。
    /// 3D モデル（CharacterModelView。JUGGERNAUT の戦車・STORM RUNNER）の衣装は、箱と向きの印を描かない（影も落とさない。箱の表示のオン・オフは、隠すか
    /// どうかの合図に使い続ける）。モデルの色は、モデルが自分で塗る。
    /// 色違い（V-14。CharacterPalettes）は、衣装の部品の色だけを MaterialPropertyBlock で替える（材質は共有のまま。体の箱はプレイヤーの色のまま）。
    /// </summary>
    public sealed class CostumeView : MonoBehaviour
    {
        [Tooltip("衣装ごとの、箱の子の部品の親（CharacterCostume の番号の順。STANDARD は空）")]
        [SerializeField] private GameObject[] _bodySets = new GameObject[0];
        [Tooltip("衣装ごとの、向きの印の子の部品の親（同じ順。なければ空）")]
        [SerializeField] private GameObject[] _facingSets = new GameObject[0];
        [Tooltip("箱の表示（これが隠れていたら衣装も隠す）")]
        [SerializeField] private Renderer _body;
        [Tooltip("衣装ごとに、箱そのものを描かないか（同じ順。なければ描く）")]
        [SerializeField] private bool[] _hidesBody = new bool[0];
        [Tooltip("向きの印（目の帯と、横へ突き出た印）。箱を描かない衣装では描かない")]
        [SerializeField] private Renderer[] _facingMarks = new Renderer[0];

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        private Renderer[] _bodyRenderers = new Renderer[0];
        // 色違いを塗った部品（今の衣装の、箱の子と向きの印の子の部品）。
        private readonly List<Renderer> _painted = new List<Renderer>();
        private MaterialPropertyBlock _block;
        private bool _shownVisible = true;

        /// <summary>今出している衣装（テスト用）。</summary>
        public CharacterCostume Current { get; private set; }

        /// <summary>今の衣装の 3D モデル（箱と部品だけの衣装なら null）。</summary>
        public CharacterModelView Model { get; private set; }

        /// <summary>今の色違い（CharacterPalettes の番号。0 はいつもの色）。</summary>
        public int Palette { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(GameObject[] bodySets, GameObject[] facingSets, Renderer body, bool[] hidesBody = null, Renderer[] facingMarks = null)
        {
            _bodySets = bodySets;
            _facingSets = facingSets;
            _body = body;
            _hidesBody = hidesBody ?? new bool[0];
            _facingMarks = facingMarks ?? new Renderer[0];
        }

        private void Awake()
        {
            // 命中の演出（ActBackdrop）を体の後ろに描くため、体と衣装の部品を後から描く。
            ActBackdrop.PutInFront(GetComponentsInChildren<Renderer>(true));
            Show(Current, force: true);
        }

        /// <summary>キャラクター character の衣装を出す（null なら箱のまま）。</summary>
        public void Show(CharacterConfigAsset character)
        {
            Show(character, 0);
        }

        /// <summary>キャラクター character の衣装を、色違い palette で出す（変わったときだけ入れ替えて塗り直す）。</summary>
        public void Show(CharacterConfigAsset character, int palette)
        {
            CharacterCostume costume = character != null ? character.Costume : CharacterCostume.Standard;
            palette = CharacterPalettes.HasColors(costume) ? CharacterPalettes.Clamp(palette) : 0;
            if (costume != Current)
            {
                // 入れ替えると、新しい衣装の部品を今の色違い（Palette）で塗る。
                Palette = palette;
                Show(costume);
            }
            else if (palette != Palette)
            {
                Paint(palette);
            }
        }

        public void Show(CharacterCostume costume, bool force = false)
        {
            if (costume == Current && !force)
            {
                return;
            }
            Current = costume;
            int index = (int)costume;
            for (int i = 0; i < _bodySets.Length; i++)
            {
                if (_bodySets[i] != null)
                {
                    _bodySets[i].SetActive(i == index);
                }
            }
            for (int i = 0; i < _facingSets.Length; i++)
            {
                if (_facingSets[i] != null)
                {
                    _facingSets[i].SetActive(i == index);
                }
            }
            _bodyRenderers = index < _bodySets.Length && _bodySets[index] != null
                ? _bodySets[index].GetComponentsInChildren<Renderer>(true)
                : new Renderer[0];
            Model = index < _bodySets.Length && _bodySets[index] != null ? _bodySets[index].GetComponentInChildren<CharacterModelView>(true) : null;
            bool hide = index < _hidesBody.Length && _hidesBody[index];
            if (_body != null)
            {
                _body.forceRenderingOff = hide;
            }
            foreach (Renderer mark in _facingMarks)
            {
                if (mark != null)
                {
                    mark.forceRenderingOff = hide;
                }
            }
            _shownVisible = !_shownVisible;
            SyncVisibility();
            Paint(Palette);
        }

        // 今の衣装の部品を色違い palette で塗る（0 ならいつもの色に戻す）。前の衣装で塗った部品は元に戻す。
        private void Paint(int palette)
        {
            foreach (Renderer part in _painted)
            {
                if (part != null)
                {
                    part.SetPropertyBlock(null);
                }
            }
            _painted.Clear();
            Palette = palette;
            int index = (int)Current;
            AddParts(_bodySets, index);
            AddParts(_facingSets, index);
            if (Model != null)
            {
                Model.Paint(palette);
            }
            if (palette == 0)
            {
                return;
            }
            foreach (Renderer part in _painted)
            {
                PaintPart(part, palette);
            }
        }

        private void AddParts(GameObject[] sets, int index)
        {
            if (index >= sets.Length || sets[index] == null)
            {
                return;
            }
            foreach (Renderer part in sets[index].GetComponentsInChildren<Renderer>(true))
            {
                // 3D モデルの部品は、モデルが塗る。
                if (Model == null || !part.transform.IsChildOf(Model.transform))
                {
                    _painted.Add(part);
                }
            }
        }

        private void PaintPart(Renderer part, int palette)
        {
            Material material = part != null ? part.sharedMaterial : null;
            if (material == null || !material.HasProperty(BaseColorId))
            {
                // 色を頂点の色で持つ部品（文字など）は塗らない。
                return;
            }
            if (_block == null)
            {
                _block = new MaterialPropertyBlock();
            }
            _block.Clear();
            _block.SetColor(BaseColorId, CharacterPalettes.Apply(material.GetColor(BaseColorId), palette));
            part.SetPropertyBlock(_block);
        }

        /// <summary>今の部品の色（色違いを当てた色。テスト用。塗らない部品は材質の色）。</summary>
        public Color ColorOf(Renderer part)
        {
            Material material = part != null ? part.sharedMaterial : null;
            if (material == null || !material.HasProperty(BaseColorId))
            {
                return Color.clear;
            }
            return Palette == 0 ? material.GetColor(BaseColorId) : CharacterPalettes.Apply(material.GetColor(BaseColorId), Palette);
        }

        /// <summary>色を塗っている部品（テスト用）。</summary>
        public IReadOnlyList<Renderer> PaintedParts => _painted;

        /// <summary>
        /// 体を写した複製（THIEF の分身）にも同じ色を塗る。originals は持ち主の体の部品、copies は複製した直後の体の部品
        /// （どちらも GetComponentsInChildren の同じ並び）。複製では MaterialPropertyBlock が写らないので、同じ番号の部品に塗り直す
        /// （分身が色で見破られないように）。
        /// </summary>
        public void PaintCopy(Renderer[] originals, Renderer[] copies)
        {
            if (Palette == 0 || originals == null || copies == null)
            {
                return;
            }
            var painted = new HashSet<Renderer>(_painted);
            int count = Mathf.Min(originals.Length, copies.Length);
            for (int i = 0; i < count; i++)
            {
                if (painted.Contains(originals[i]))
                {
                    PaintPart(copies[i], Palette);
                }
            }
        }

        private void LateUpdate()
        {
            SyncVisibility();
        }

        // 箱が隠れていたら、箱の子の部品も隠す。
        private void SyncVisibility()
        {
            bool visible = _body == null || _body.enabled;
            if (visible == _shownVisible)
            {
                return;
            }
            _shownVisible = visible;
            foreach (Renderer part in _bodyRenderers)
            {
                if (part != null)
                {
                    part.enabled = visible;
                }
            }
        }
    }
}
