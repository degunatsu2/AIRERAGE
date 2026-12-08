using UnityEngine;

namespace Airerage.Runtime.Simulation
{
    /// <summary>
    /// フックだけが掛かる線（Core の BoxTerrain.HookLine）: 点を順につないだ線（閉じるなら最後の点から最初の点へも）。人・ロープ・攻撃・物は
    /// 通り抜け、ワイヤーはどちらの側からも掛かってつながる。遊ぶ面の奥にある物の輪郭に使う（からくり屋敷の屋根。2026-12-08 の要望）。
    /// 点はワールドの XY。シミュレーションの開始時に集めるので（SceneTerrainBuilder）、プレイ中に動かしても反映されない。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WireHookOutline : MonoBehaviour
    {
        [Tooltip("輪郭の点（ワールドの XY。順につなぐ）")]
        [SerializeField] private Vector2[] _points = new Vector2[0];
        [Tooltip("最後の点から最初の点へもつなぐか")]
        [SerializeField] private bool _closed = true;

        public Vector2[] Points => _points;
        public bool Closed => _closed;

        /// <summary>線の数（点が 2 つ未満なら 0）。</summary>
        public int SegmentCount => _points == null || _points.Length < 2 ? 0 : _closed && _points.Length > 2 ? _points.Length : _points.Length - 1;

        /// <summary>点と閉じるかを決める（シーンのビルダー用）。</summary>
        public void Configure(Vector2[] points, bool closed)
        {
            _points = points;
            _closed = closed;
        }

        /// <summary>index 番目の線の両端。</summary>
        public void GetSegment(int index, out Vector2 a, out Vector2 b)
        {
            a = _points[index];
            b = _points[(index + 1) % _points.Length];
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.5f, 0.1f);
            for (int i = 0; i < SegmentCount; i++)
            {
                GetSegment(i, out Vector2 a, out Vector2 b);
                Gizmos.DrawLine(new Vector3(a.x, a.y, 0f), new Vector3(b.x, b.y, 0f));
            }
        }
    }
}
