using System;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 人型のキャラクターの動きのデータ（HumanoidMotion）を持つアセット。同じキャラクターの全員が 1 つを使い、初めて使うときに 1 回だけ読む。
    /// </summary>
    public sealed class HumanoidMotionAsset : ScriptableObject
    {
        [Tooltip("tools/characters/kit/motion.py が書き出したファイル")]
        [SerializeField] private TextAsset _file;

        [NonSerialized] private HumanoidMotion _motion;

        public HumanoidMotion Motion
        {
            get
            {
                if (_motion == null)
                {
                    if (_file == null)
                    {
                        throw new InvalidOperationException($"{name}: 動きのデータのファイルがつながっていない");
                    }
                    _motion = HumanoidMotion.Read(_file.bytes);
                }
                return _motion;
            }
        }

        /// <summary>ファイルを決める（エディタのビルダーが呼ぶ）。</summary>
        public void Configure(TextAsset file)
        {
            _file = file;
            _motion = null;
        }

        // ファイルを書き出し直したときに、読み直す。
        private void OnValidate()
        {
            _motion = null;
        }
    }
}
