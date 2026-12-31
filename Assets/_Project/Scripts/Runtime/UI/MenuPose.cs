using System;
using UnityEngine;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// メインメニューの主役（MenuHero。docs/15 6.84）の姿 1 つ: 動きの名前と、向き・速さ・始めるコマと、写す範囲。
    /// </summary>
    [Serializable]
    public struct MenuPose
    {
        [Tooltip("動きの名前（くり返して見せる。空か、その動きのないキャラクターなら準備運動）")]
        public string Clip;

        [Tooltip("体の正面をカメラの側へ向ける角度（度。0 = 右向き、90 = 正面）")]
        public float Turn;

        [Tooltip("動きの速さ（1 = 作ったときの速さ）")]
        public float Speed;

        [Tooltip("始めるコマ")]
        public float Start;

        [Tooltip("絵の高さに写す長さ（m）")]
        public float View;

        [Tooltip("足もとの高さ（絵の下から。割合。負なら足は絵の外）")]
        public float Foot;

        [Tooltip("キャラクターを右へ寄せる長さ（m）")]
        public float Side;

        public MenuPose(string clip, float turn, float view, float foot, float side = 0f, float speed = 1f, float start = 0f)
        {
            Clip = clip;
            Turn = turn;
            Speed = speed;
            Start = start;
            View = view;
            Foot = foot;
            Side = side;
        }
    }
}
