using System;
using System.Collections.Generic;
using Airerage.Core.Simulation;
using Airerage.Runtime.Simulation;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// ステージの危険を切った試合（M-2。MatchRules.StageHazards。docs/23_quality_up_plan.md 6.5）で、試合のワールドに入れなかった危険と
    /// 攻撃してくる仕掛け（StageHazardRules）の見た目と音を隠す。試合を進める部品（LocalMatchRunner・OnlineRunner）が、試合のワールドを
    /// 作ったときに呼ぶ。危険を入れる試合では、前に隠したものを元に戻す（同じステージで続けて遊ぶとき）。
    /// - 置き場（StageZoneAuthoring・StageTrapAuthoring）の物体そのものは消さない（ステージのギミックを集める Collect が、動いていない
    ///   物体を数えないので、次に集めるときに数が変わらないように）。代わりに、子の物体を隠し、置き場の物体の描画と置き場以外の部品を止める。
    /// - 判定は Core が決める（隠すのは見た目だけ。隠し忘れても試合の結果は変わらない）。
    /// </summary>
    public static class StageHazardVisibility
    {
        /// <summary>今のシーンのステージの危険を、hazards が false なら隠し、true なら前に隠したものを戻す。隠した置き場の数を返す。</summary>
        public static int Apply(bool hazards)
        {
            int hidden = 0;
            foreach (StageZoneAuthoring zone in UnityEngine.Object.FindObjectsByType<StageZoneAuthoring>(FindObjectsInactive.Exclude,
                         FindObjectsSortMode.None))
            {
                if (zone.IsCopy)
                {
                    continue;
                }
                bool hazard;
                try
                {
                    hazard = StageHazardRules.IsHazard(zone.ToZone());
                }
                catch (ArgumentException e)
                {
                    // ステージのギミックを集めるときにも除かれている（Collect が理由を書く）。ここでは見た目を変えない。
                    Debug.LogWarning($"StageHazardVisibility: ギミック（{zone.name}）を調べられません: {e.Message}", zone);
                    continue;
                }
                hidden += Set(zone.gameObject, hazard && !hazards) ? 1 : 0;
            }
            foreach (StageTrapAuthoring trap in UnityEngine.Object.FindObjectsByType<StageTrapAuthoring>(FindObjectsInactive.Exclude,
                         FindObjectsSortMode.None))
            {
                hidden += Set(trap.gameObject, StageHazardRules.IsHazard(trap.Kind) && !hazards) ? 1 : 0;
            }
            return hidden;
        }

        // root を隠す（hide）か戻す。隠したら true。
        private static bool Set(GameObject root, bool hide)
        {
            var hidden = root.GetComponent<HiddenHazard>();
            if (!hide)
            {
                if (hidden != null)
                {
                    hidden.Restore();
                    UnityEngine.Object.Destroy(hidden);
                }
                return false;
            }
            if (hidden == null)
            {
                hidden = root.AddComponent<HiddenHazard>();
                hidden.Hide();
            }
            return true;
        }

        /// <summary>隠した物の印と、戻すために覚えておくもの（隠す前に動いていた子・描画・部品だけを戻す）。</summary>
        private sealed class HiddenHazard : MonoBehaviour
        {
            private readonly List<GameObject> _children = new List<GameObject>();
            private readonly List<Renderer> _renderers = new List<Renderer>();
            private readonly List<Behaviour> _behaviours = new List<Behaviour>();

            public void Hide()
            {
                foreach (Transform child in transform)
                {
                    if (child.gameObject.activeSelf)
                    {
                        _children.Add(child.gameObject);
                        child.gameObject.SetActive(false);
                    }
                }
                foreach (Renderer renderer in GetComponents<Renderer>())
                {
                    if (renderer.enabled)
                    {
                        _renderers.Add(renderer);
                        renderer.enabled = false;
                    }
                }
                foreach (Behaviour behaviour in GetComponents<Behaviour>())
                {
                    if (behaviour == this || behaviour is StageZoneAuthoring || behaviour is StageTrapAuthoring || !behaviour.enabled)
                    {
                        continue;
                    }
                    _behaviours.Add(behaviour);
                    behaviour.enabled = false;
                }
            }

            public void Restore()
            {
                foreach (GameObject child in _children)
                {
                    if (child != null)
                    {
                        child.SetActive(true);
                    }
                }
                foreach (Renderer renderer in _renderers)
                {
                    if (renderer != null)
                    {
                        renderer.enabled = true;
                    }
                }
                foreach (Behaviour behaviour in _behaviours)
                {
                    if (behaviour != null)
                    {
                        behaviour.enabled = true;
                    }
                }
                _children.Clear();
                _renderers.Clear();
                _behaviours.Clear();
            }
        }
    }
}
