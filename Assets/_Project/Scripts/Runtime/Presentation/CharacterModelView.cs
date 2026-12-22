using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// キャラクターの 3D モデル（箱と仮の衣装の代わりに出す見た目。docs/13 3.37）。衣装の部品の親（CostumeView の _bodySets）の子に置き、
    /// CostumeView が見つけて、CharacterView が毎フレーム Render を呼ぶ。状態を読むだけで、書き換えない。
    /// 右を向いているときに前が +X になるように作る。向きはモデルが自分で回して見せる（箱の向きの印のような左右の反転はしない）。
    /// </summary>
    public abstract class CharacterModelView : MonoBehaviour
    {
        /// <summary>水平に回る技（AttackHit.SweepTicks）の回転を、モデルが自分で見せるか（true なら、体の箱ごとは回さない）。</summary>
        public abstract bool HandlesSweep { get; }

        /// <summary>色違い palette（CharacterPalettes の番号）で塗る。</summary>
        public abstract void Paint(int palette);

        /// <summary>だれかを見分ける色（プレイヤーの色）を付ける。</summary>
        public abstract void SetOwnerColor(Color color);

        /// <summary>
        /// 今の状態の姿勢にする。sweepDegrees は水平に回る技の回転（度。前が 0）。flash は体を光らせる色（A = 強さ。0 なら光らせない）。
        /// </summary>
        public abstract void Render(in CharacterState state, CombatTuning combat, SkillTuning skills, float sweepDegrees, Color flash);
    }
}
