using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Social
{
    /// <summary>
    /// ピン・エモート・定型文の回数の制限（docs/23 T10-21）。前に送ってから MinInterval 秒たつまでと、Window 秒の間に MaxInWindow 回を
    /// 超えるときは送らない（Rocket League の「チャットを数秒止める」、Black Ops 6 の試合の後のエモートの制限に当たる）。送る人の手もとで
    /// 止め、ホストも同じ規則を少し緩めて（届く間隔は通信で揺れる）もう一度確かめて、はみ出した分は中継しない。
    /// </summary>
    public sealed class CommsLimiter
    {
        /// <summary>1 種類の制限。</summary>
        public readonly struct Limit
        {
            public readonly double MinInterval;
            public readonly double Window;
            public readonly int MaxInWindow;

            public Limit(double minInterval, double window, int maxInWindow)
            {
                MinInterval = minInterval;
                Window = window;
                MaxInWindow = maxInWindow;
            }

            /// <summary>ホストが確かめるときの緩めた制限（間隔は半分、回数は 1 つ多く）。</summary>
            public Limit Lenient => new Limit(MinInterval * 0.5, Window, MaxInWindow + 1);
        }

        /// <summary>種類ごとの制限【仮】: ピン 0.3 秒・4 秒に 3 回、エモート 1 秒・6 秒に 3 回、定型文 1 秒・10 秒に 4 回。</summary>
        public static Limit For(CommsKind kind)
        {
            switch (kind)
            {
                case CommsKind.Ping:
                    return new Limit(0.3, 4.0, 3);
                case CommsKind.Emote:
                    return new Limit(1.0, 6.0, 3);
                default:
                    return new Limit(1.0, 10.0, 4);
            }
        }

        private readonly bool _lenient;
        private readonly Dictionary<CommsKind, List<double>> _sent = new Dictionary<CommsKind, List<double>>();

        /// <param name="lenient">ホストの確かめ（緩めた制限）か。</param>
        public CommsLimiter(bool lenient = false)
        {
            _lenient = lenient;
        }

        /// <summary>今 now（秒）に送ってよいか（数えない）。</summary>
        public bool CanUse(CommsKind kind, double now)
        {
            return ReadyIn(kind, now) <= 0.0;
        }

        /// <summary>あと何秒で送れるか（0 以下なら今送れる）。</summary>
        public double ReadyIn(CommsKind kind, double now)
        {
            Limit limit = _lenient ? For(kind).Lenient : For(kind);
            List<double> times = Times(kind);
            Trim(times, now, limit.Window);
            if (times.Count == 0)
            {
                return 0.0;
            }
            double wait = times[times.Count - 1] + limit.MinInterval - now;
            if (times.Count >= limit.MaxInWindow)
            {
                wait = Math.Max(wait, times[times.Count - limit.MaxInWindow] + limit.Window - now);
            }
            return wait;
        }

        /// <summary>送ってよければ数えて true。</summary>
        public bool TryUse(CommsKind kind, double now)
        {
            if (!CanUse(kind, now))
            {
                return false;
            }
            Times(kind).Add(now);
            return true;
        }

        /// <summary>数えたものを消す（新しい部屋・接続）。</summary>
        public void Reset()
        {
            _sent.Clear();
        }

        private List<double> Times(CommsKind kind)
        {
            if (!_sent.TryGetValue(kind, out List<double> times))
            {
                times = new List<double>();
                _sent.Add(kind, times);
            }
            return times;
        }

        // 窓より古いものを捨てる（時計が戻ったときは全部捨てる）。
        private static void Trim(List<double> times, double now, double window)
        {
            times.RemoveAll(t => t <= now - window || t > now);
        }
    }
}
