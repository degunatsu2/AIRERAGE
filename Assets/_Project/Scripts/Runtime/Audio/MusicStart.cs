using System;

namespace Airerage.Runtime.Audio
{
    /// <summary>
    /// 試合の始まり（ROLL!）に曲の拍の頭が来るように、曲の鳴らし始め方を決める（docs/18 4.22）。少し待ってから頭を鳴らすか、頭を少し飛ばして
    /// 鳴らす。待つのも飛ばすのも短いほどよく、合わせる拍は小節の頭（1 拍目）がいちばん、次が 3 拍目。曲の速さはそのままで、鳴らし始める時刻だけを
    /// 動かす。
    /// </summary>
    public readonly struct MusicStart
    {
        /// <summary>鳴らし始めるまでに必ず空ける余裕（秒。予約が音の処理に届くまでの分）。</summary>
        public const double Lead = 0.2;

        /// <summary>頭を鳴らすまで待つ長さと、飛ばす長さの上限（秒）。</summary>
        public const double MaxWait = 1.4;
        public const double MaxSkip = 0.7;

        // 小節の頭でない拍に合わせるときの、悪さ（秒に直したもの）。3 拍目・2 と 4 拍目。飛ばすのは、待つより少し悪い。
        private const double HalfBarCost = 0.5;
        private const double OtherBeatCost = 1.0;
        private const double SkipCost = 0.1;

        private MusicStart(double delay, double from, int beat)
        {
            Delay = delay;
            From = from;
            Beat = beat;
        }

        /// <summary>鳴らし始めるまで（秒）。</summary>
        public double Delay { get; }

        /// <summary>曲の中の、鳴らし始める所（秒。0 なら頭から）。</summary>
        public double From { get; }

        /// <summary>試合の始まりに来る拍（合わせられなければ -1）。</summary>
        public int Beat { get; }

        /// <summary>今から until 秒後の始まりに合わせる。拍のデータがない・始まりまで短すぎるときは、頭からすぐに鳴らす。</summary>
        public static MusicStart For(BeatGrid grid, double until)
        {
            var best = new MusicStart(Lead, 0.0, -1);
            if (grid == null || until < Lead)
            {
                return best;
            }
            double bestCost = double.MaxValue;
            int first = Math.Max(0, (int)Math.Floor(grid.BeatAt(until - Lead - MaxWait)));
            int last = (int)Math.Ceiling(grid.BeatAt(until - Lead + MaxSkip));
            for (int beat = first; beat <= last; beat++)
            {
                double at = grid.TimeOf(beat);
                double wait = until - at - Lead;
                if (wait > MaxWait || -wait > MaxSkip || (wait < 0.0 && -wait > at))
                {
                    continue;
                }
                int inBar = beat % BeatGrid.BeatsPerBar;
                double cost = (wait >= 0.0 ? wait : -wait + SkipCost) + (inBar == 0 ? 0.0 : inBar == 2 ? HalfBarCost : OtherBeatCost);
                if (cost < bestCost)
                {
                    bestCost = cost;
                    best = new MusicStart(Lead + Math.Max(0.0, wait), Math.Max(0.0, -wait), beat);
                }
            }
            return best;
        }
    }
}
