using System;
using System.Collections.Generic;
using Airerage.Runtime.Data;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 舞台（SelectModelStage）で見せる 3D モデルの一覧（docs/15 6.85）。キャラクター選択・メインメニュー・ショップ・試合の結果が、同じ一覧を使う。
    /// 新しいキャラクターの 3D モデルができたら、エディタの SelectModelStageBuilder の表に 1 行足す（この資産はビルダーが作る）。
    /// </summary>
    public sealed class CharacterModelSet : ScriptableObject
    {
        /// <summary>モデル 1 体（見た目の番号と、試合と同じプレハブ）。</summary>
        [Serializable]
        public struct Entry
        {
            public CharacterCostume Costume;
            public CharacterModelView Prefab;

            [Tooltip("体の正面をカメラの側へ向ける角度（度。0 = 右向き、90 = 正面）。人型は、カーソルを合わせている間だけ")]
            public float Turn;

            [Tooltip("絵の中での大きさ（1 で、試合の大きさ）")]
            public float Scale;
        }

        public const string ResourcePath = "CharacterModels";

        [SerializeField] private Entry[] _entries = Array.Empty<Entry>();
        [Tooltip("舞台の絵を OnGUI（結果の画面）に描く材質")]
        [SerializeField] private Material _hudPicture;

        private static CharacterModelSet _loaded;

        public IReadOnlyList<Entry> Entries => _entries;
        public Material HudPicture => _hudPicture;

        /// <summary>設定する（エディタのビルダー用）。</summary>
        public void Configure(Entry[] entries, Material hudPicture)
        {
            _entries = entries;
            _hudPicture = hudPicture;
        }

        /// <summary>この見た目の 3D モデルの番号（なければ -1）。</summary>
        public int IndexOf(CharacterCostume costume) => Array.FindIndex(_entries, e => e.Costume == costume && e.Prefab != null);

        /// <summary>一覧（最初に使うときに読み込む。VfxKit と同じ形）。</summary>
        public static CharacterModelSet Load()
        {
            if (_loaded == null)
            {
                _loaded = Resources.Load<CharacterModelSet>(ResourcePath);
                if (_loaded == null)
                {
                    throw new InvalidOperationException($"3D モデルの一覧 Resources/{ResourcePath} がない（メニューの Airerage > Characters > Build Model Set で作る）");
                }
            }
            return _loaded;
        }
    }
}
