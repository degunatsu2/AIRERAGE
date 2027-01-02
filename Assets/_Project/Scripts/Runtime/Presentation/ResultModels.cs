using System;
using System.Collections.Generic;
using Airerage.Runtime.Data;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.UI;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 試合の結果で、勝った人のロゴの代わりに見せる 3D モデル（ユーザーの要望、2026-12-31。docs/15 6.85）。キャラクター選択と同じ舞台（SelectModelStage）を
    /// 実行中に 1 人 1 つ作り、札が着いた瞬間から決めの動き（宙返り → ピース。decide → decided）を見せる。動きの間は体の全部、着地したら上半身に寄る。
    /// 色は試合で着ていた色違い。3D モデルがまだないキャラクターは対象にしない（呼ぶ側がロゴのまま出す）。
    /// </summary>
    internal sealed class ResultModels : IDisposable
    {
        // 舞台の場所（キャラクター選択の舞台・技の見本の部屋と重ならない所）と、舞台どうしの間。
        private static readonly Vector3 Origin = SelectModelStage.Origin + new Vector3(300f, 0f, 0f);
        private const float Gap = 40f;

        // 決めの動きのない物の、枠の高さの割合。
        private const float StillView = 0.75f;

        private readonly List<SelectModelStage> _stages = new List<SelectModelStage>();
        private readonly List<int> _players = new List<int>();
        private int _used;

        /// <summary>この人の舞台（なければ null）。</summary>
        public SelectModelStage StageOf(int player)
        {
            int i = _players.IndexOf(player);
            return i >= 0 ? _stages[i] : null;
        }

        /// <summary>前の結果の舞台を片づけて、出す人を選び直す（結果を開いたとき）。</summary>
        public void Clear()
        {
            foreach (SelectModelStage stage in _stages)
            {
                if (stage != null)
                {
                    stage.Hide();
                }
            }
            _players.Clear();
            _used = 0;
        }

        /// <summary>player の 3D モデルを、始めの姿で用意する（動き出すのは Play から）。モデルがなければ何もしない。</summary>
        public void Add(ISimulationFeed feed, int player, SelectModelStage.Framing acting, SelectModelStage.Framing settled)
        {
            CharacterConfigAsset character = feed.CharacterOf(player);
            if (character == null || CharacterModelSet.Load().IndexOf(character.Costume) < 0)
            {
                return;
            }
            if (_used == _stages.Count)
            {
                _stages.Add(SelectModelStage.Create($"ResultModel{_used + 1}", Origin + new Vector3(Gap * _used, 0f, 0f)));
            }
            SelectModelStage stage = _stages[_used++];
            CharacterView view = feed.ViewOf(player);
            stage.Hold = true;
            if (!stage.HasPoses(character))
            {
                // 決めの動きのない物（戦車）は、とび上がる分の空きがいらないので、初めから寄る。
                acting = settled = new SelectModelStage.Framing(acting.View * StillView, acting.Foot + 0.03f);
            }
            stage.SetFraming(acting, settled);
            stage.Show(character, view != null && view.Costume != null ? view.Costume.Palette : 0, true);
            _players.Add(player);
        }

        /// <summary>決めの動きを始める（札が着いた瞬間から）。</summary>
        public void Play()
        {
            for (int i = 0; i < _used; i++)
            {
                _stages[i].Hold = false;
            }
        }

        public void Dispose()
        {
            foreach (SelectModelStage stage in _stages)
            {
                if (stage != null)
                {
                    UnityEngine.Object.Destroy(stage.gameObject);
                }
            }
            _stages.Clear();
            _players.Clear();
            _used = 0;
        }
    }
}
