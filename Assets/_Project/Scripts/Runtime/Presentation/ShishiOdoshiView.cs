using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// からくり屋敷の庭の大きなししおどし（周期のある発射台 + ZoneLook.ShishiOdoshi。2026-11-30 の要望で作った新しいステージ。表示だけ）。
    /// 本物のししおどしは、筧（かけい）の水が竹の筒にたまると重くなって傾き、水を吐くと軽くなって跳ね戻り、尻が石を打って
    /// 「カコーン」と鳴る（docs/16 6.10 の出典）。ここでは、効き始める少し前から竹の口がゆっくり下がり（水がたまる）、直前に一気に
    /// 傾いて水を吐き、効き始めた瞬間に跳ね戻る（そのとき口の上にいる人を打ち上げる。判定は Core の周期のある発射台）。
    /// </summary>
    public sealed class ShishiOdoshiView : MonoBehaviour
    {
        // 水がたまって口が下がり始めるのは効く何秒前からか、一気に傾くのは何秒前からか、跳ね戻るのにかかる秒。
        private const float FillSeconds = 2.4f;
        private const float TipSeconds = 0.4f;
        private const float SnapSeconds = 0.12f;

        [Tooltip("状態を見るギミックの表示")]
        [SerializeField] private StageZoneView _view;
        [Tooltip("竹の筒（軸の周りに回す）")]
        [SerializeField] private Transform _tube;
        [Tooltip("ふだんの角度（度。口が上を向く）")]
        [SerializeField] private float _restAngle = 18f;
        [Tooltip("水を吐くときの角度（度。口が下を向く）")]
        [SerializeField] private float _dumpAngle = -32f;
        [Tooltip("水を吐く間だけ出す水の筋（なくてもよい）")]
        [SerializeField] private GameObject _pour;

        /// <summary>今の竹の角度（テスト用）。</summary>
        public float Angle { get; private set; }

        /// <summary>設定する（シーンのビルダー用）。</summary>
        public void Configure(StageZoneView view, Transform tube, float restAngle, float dumpAngle, GameObject pour)
        {
            _view = view;
            _tube = tube;
            _restAngle = restAngle;
            _dumpAngle = dumpAngle;
            _pour = pour;
        }

        private void LateUpdate()
        {
            if (_view == null || _tube == null)
            {
                return;
            }
            bool active = _view.ShowsActive && _view.ActiveElapsedTicks >= 0;
            float heavy = _restAngle - (_restAngle - _dumpAngle) * 0.3f;
            float angle;
            bool pouring = false;
            if (active)
            {
                // 跳ね戻って、石を打った反動で小さく揺れて止まる。
                float since = _view.ActiveElapsedTicks / 60f;
                if (since < SnapSeconds)
                {
                    float u = since / SnapSeconds;
                    angle = Mathf.Lerp(_dumpAngle, _restAngle, u * u);
                }
                else
                {
                    float after = since - SnapSeconds;
                    angle = _restAngle - 6f * Mathf.Exp(-after * 9f) * Mathf.Abs(Mathf.Sin(after * 26f));
                }
            }
            else
            {
                float until = _view.TicksUntilActive / 60f;
                if (until > FillSeconds)
                {
                    angle = _restAngle;
                }
                else if (until > TipSeconds)
                {
                    // 水がたまるほど重くなって、口が少しずつ下がる。
                    float f = 1f - (until - TipSeconds) / (FillSeconds - TipSeconds);
                    angle = Mathf.Lerp(_restAngle, heavy, f * f);
                }
                else
                {
                    // 重さが軸を越えて一気に傾き、水を吐く。
                    float f = 1f - until / TipSeconds;
                    angle = Mathf.Lerp(heavy, _dumpAngle, f * f * (3f - 2f * f));
                    pouring = f > 0.5f;
                }
            }
            Angle = angle;
            _tube.localRotation = Quaternion.Euler(0f, 0f, angle);
            if (_pour != null && _pour.activeSelf != pouring)
            {
                _pour.SetActive(pouring);
            }
        }
    }
}
