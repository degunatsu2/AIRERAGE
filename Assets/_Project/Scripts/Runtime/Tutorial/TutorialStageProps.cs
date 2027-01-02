using System;
using System.Collections.Generic;
using Airerage.Core.Tutorial;
using UnityEngine;

namespace Airerage.Runtime.Tutorial
{
    /// <summary>
    /// チュートリアルのステージ（Stage_Tutorial）の、手順に合わせて初めて出す物（docs/23 6.30。2026-12-22 のユーザーの要望: 最初は足場だけを
    /// 出す）。シーンでは無効にして保存してあるので、始まるとき、実行（SimulationRunner）はこれらを集めない（足場だけのステージになる）。
    /// 手順が来たら TutorialDirector が Show で有効にし、実行にステージを集め直させる（RebuildStage）。
    /// 出すときは、見た目を 0 から少し行きすぎて元の大きさへ広げる（当たりの箱と、ワイヤーがつながる点の位置は変えない）。
    /// </summary>
    public sealed class TutorialStageProps : MonoBehaviour
    {
        /// <summary>広がるのにかかる長さ（秒）。</summary>
        public const float PopSeconds = 0.4f;

        /// <summary>出す物のまとまり（Prop の種類ごとに 1 つ）。</summary>
        [Serializable]
        public sealed class Group
        {
            public TutorialProps Prop;

            [Tooltip("有効にする物（当たりの箱・アンカー・コインの出現地点・拠点など）")]
            public GameObject[] Objects = new GameObject[0];

            [Tooltip("広がりながら現れる見た目（Objects かその子。当たりの箱は入れない）")]
            public Transform[] Pops = new Transform[0];

            [Tooltip("広がり終えてから有効にする物（足場の縁の光など）")]
            public GameObject[] Late = new GameObject[0];
        }

        [SerializeField] private Group[] _groups = new Group[0];

        private readonly List<(Transform Target, Vector3 Scale, float At)> _popping = new List<(Transform, Vector3, float)>();
        private readonly List<(GameObject Target, float At)> _late = new List<(GameObject, float)>();

        /// <summary>出し終えた物の種類（テスト用）。</summary>
        public TutorialProps Shown { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。物はここで無効にする。</summary>
        public void Configure(Group[] groups)
        {
            _groups = groups;
            foreach (Group group in groups)
            {
                SetActive(group.Objects, false);
                SetActive(group.Late, false);
            }
        }

        /// <summary>
        /// props の種類の物を出す。シミュレーションの当たり・地点が増えたら true（実行がステージを集め直す）。出した場所を centers に足す
        /// （目印の光の輪を出す所）。
        /// </summary>
        public bool Show(TutorialProps props, List<Vector2> centers)
        {
            bool added = false;
            foreach (Group group in _groups)
            {
                if ((props & group.Prop) == 0 || (Shown & group.Prop) != 0)
                {
                    continue;
                }
                SetActive(group.Objects, true);
                foreach (GameObject target in group.Objects)
                {
                    if (target != null)
                    {
                        CollectCenters(target, centers);
                        added = true;
                    }
                }
                foreach (Transform target in group.Pops)
                {
                    if (target != null)
                    {
                        _popping.Add((target, target.localScale, Time.time));
                        target.localScale = Vector3.zero;
                    }
                }
                foreach (GameObject target in group.Late)
                {
                    if (target != null)
                    {
                        _late.Add((target, Time.time + PopSeconds));
                    }
                }
            }
            Shown |= props;
            return added;
        }

        private void Update()
        {
            for (int i = _popping.Count - 1; i >= 0; i--)
            {
                (Transform target, Vector3 scale, float at) = _popping[i];
                float k = Mathf.Clamp01((Time.time - at) / PopSeconds);
                if (target != null)
                {
                    target.localScale = scale * PopScale(k);
                }
                if (k >= 1f)
                {
                    _popping.RemoveAt(i);
                }
            }
            for (int i = _late.Count - 1; i >= 0; i--)
            {
                if (Time.time >= _late[i].At)
                {
                    if (_late[i].Target != null)
                    {
                        _late[i].Target.SetActive(true);
                    }
                    _late.RemoveAt(i);
                }
            }
        }

        /// <summary>広がり方（0 で 0、途中で 1 を少し超え、1 でちょうど 1）。</summary>
        public static float PopScale(float k)
        {
            if (k >= 1f)
            {
                return 1f;
            }
            const float overshoot = 1.7f;
            float t = Mathf.Clamp01(k) - 1f;
            return 1f + (overshoot + 1f) * t * t * t + overshoot * t * t;
        }

        // 目印を出す場所: 当たりの箱は出さず（足場は広がる動きで分かる）、アンカー・コイン・拠点など、子があれば子ごと。
        private static void CollectCenters(GameObject target, List<Vector2> centers)
        {
            if (target.GetComponent<Collider>() != null || target.GetComponent<Renderer>() != null && target.GetComponent<Simulation.WireAnchorPoint>() == null)
            {
                return;
            }
            if (target.transform.childCount == 0 || target.GetComponent<Simulation.WireAnchorPoint>() != null)
            {
                centers.Add(target.transform.position);
                return;
            }
            foreach (Transform child in target.transform)
            {
                centers.Add(child.position);
            }
        }

        private static void SetActive(GameObject[] targets, bool active)
        {
            foreach (GameObject target in targets)
            {
                if (target != null)
                {
                    target.SetActive(active);
                }
            }
        }
    }
}
