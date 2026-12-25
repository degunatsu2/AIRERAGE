using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Audio
{
    /// <summary>
    /// 1 曲の拍の目盛り（docs/29 1.2・docs/18 4.22）: 小節の頭の時刻の表から、曲の中の秒と「何拍目か」を行き来する。0 拍が最初の小節の頭で、
    /// 1 小節は 4 拍。曲は人が弾くように少し速くなったり遅くなったりするので、平均の速さではなく、小節ごとの時刻の間を分ける。
    /// 表の外（前奏の前・曲の終わりの先）は、平均の 1 拍の長さで延ばす。
    /// </summary>
    public sealed class BeatGrid
    {
        public const int BeatsPerBar = 4;

        private readonly double[] _bars;

        /// <summary>bars は小節の頭の時刻（秒。古い順）、beatSeconds は 1 拍の長さの平均。</summary>
        public BeatGrid(IReadOnlyList<float> bars, double beatSeconds)
        {
            if (!(beatSeconds > 0.05 && beatSeconds < 5.0))
            {
                throw new ArgumentOutOfRangeException(nameof(beatSeconds), beatSeconds, "1 拍の長さ（秒）がおかしい");
            }
            BeatSeconds = beatSeconds;
            int count = bars != null ? bars.Count : 0;
            _bars = new double[Math.Max(1, count)];
            for (int i = 0; i < count; i++)
            {
                _bars[i] = bars[i];
                if (i > 0 && _bars[i] <= _bars[i - 1])
                {
                    throw new ArgumentException($"小節の頭の時刻が順に並んでいない（{i} 番目）", nameof(bars));
                }
            }
        }

        /// <summary>1 拍の長さの平均（秒）。</summary>
        public double BeatSeconds { get; }

        /// <summary>小節の頭の時刻の数。</summary>
        public int BarCount => _bars.Length;

        /// <summary>曲の中の秒 seconds は何拍目か（最初の小節の頭が 0。それより前は負）。</summary>
        public double BeatAt(double seconds)
        {
            int last = _bars.Length - 1;
            if (seconds < _bars[0])
            {
                return (seconds - _bars[0]) / BeatSeconds;
            }
            if (seconds >= _bars[last])
            {
                return last * BeatsPerBar + (seconds - _bars[last]) / BeatSeconds;
            }
            int lo = 0;
            int hi = last;
            while (hi - lo > 1)
            {
                int middle = (lo + hi) / 2;
                if (_bars[middle] <= seconds)
                {
                    lo = middle;
                }
                else
                {
                    hi = middle;
                }
            }
            return (lo + (seconds - _bars[lo]) / (_bars[lo + 1] - _bars[lo])) * BeatsPerBar;
        }

        /// <summary>beat 拍目の、曲の中の秒（BeatAt の逆）。</summary>
        public double TimeOf(double beat)
        {
            int last = _bars.Length - 1;
            if (beat < 0.0)
            {
                return _bars[0] + beat * BeatSeconds;
            }
            if (beat >= last * BeatsPerBar)
            {
                return _bars[last] + (beat - last * BeatsPerBar) * BeatSeconds;
            }
            int bar = (int)(beat / BeatsPerBar);
            return _bars[bar] + (beat / BeatsPerBar - bar) * (_bars[bar + 1] - _bars[bar]);
        }
    }
}
