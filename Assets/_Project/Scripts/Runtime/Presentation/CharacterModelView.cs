using Airerage.Core.Combat;
using Airerage.Core.Simulation;
using Airerage.Core.Skills;
using Airerage.Runtime.Presentation.Vfx;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>モデルを動かすのに要る、状態のほかの様子（CharacterView が毎フレーム、Render の前に渡す）。</summary>
    public struct CharacterMoment
    {
        /// <summary>1 ティック前の状態と、今の状態との間の割合（0〜1）。</summary>
        public CharacterState Previous;
        public float Alpha;

        /// <summary>今の状態のティック（分からなければ -1。モデルは流れた時間で動く）。</summary>
        public int Tick;

        /// <summary>コイルガンの中か（握られている間だけ意味がある。false なら悪魔の手）。</summary>
        public bool InCoil;

        /// <summary>地面で流されている速さ（m/s。ベルトコンベアと横風。右が正）。</summary>
        public float Drift;
    }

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

        /// <summary>身に付けた装置のコアの色。A が 0 なら装置を持たない（光は、キャラクターのテーマの色にする）。</summary>
        public virtual Color CoreColor => Color.clear;

        /// <summary>装置のコアの位置と光の強さ（0〜1。ワイヤーかガードを出している間は 1）。装置がなければ false。</summary>
        public virtual bool TryGetCore(out Vector3 point, out float charge)
        {
            point = default;
            charge = 0f;
            return false;
        }

        /// <summary>Render の前に、状態のほかの様子を渡す（使わないモデルは何もしない）。</summary>
        public virtual void SetMoment(in CharacterMoment moment)
        {
        }

        /// <summary>ワイヤーを手で持っているなら、その手の位置（線の始まりに使う）。持っていなければ false。</summary>
        public virtual bool TryGetWireHand(out Vector3 point)
        {
            point = default;
            return false;
        }

        /// <summary>足の後ろ（[0] = 左、[1] = 右。足に付ける光の翼の付け根）。足のないモデルは false。</summary>
        public virtual bool TryGetFeet(FootPose[] feet) => false;

        /// <summary>
        /// 今の状態の姿勢にする。sweepDegrees は水平に回る技の回転（度。前が 0）。flash は体を光らせる色（A = 強さ。0 なら光らせない）。
        /// </summary>
        public abstract void Render(in CharacterState state, CombatTuning combat, SkillTuning skills, float sweepDegrees, Color flash);
    }
}
