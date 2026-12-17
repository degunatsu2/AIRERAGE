using System;
using System.Collections.Generic;

namespace Airerage.Core.Rollback
{
    /// <summary>
    /// 1 人のプレイヤーが試合から抜けていた間（ティックの区間）の記録（docs/15 T6-10、docs/23 T10-23 A-12 切断からの復帰）。
    /// 区間は [From, Through]（両端を含む）。今も抜けている区間は「開いて」いて、Through はホストが延ばしていく期限（その先は、まだ
    /// 抜けているか戻るかが決まっていない）か、ずっと（Forever）。戻ったら閉じ、Through がその区間の最後のティックになる。
    /// 区間は古い順で、重ならない。
    /// </summary>
    public sealed class AwaySpans
    {
        /// <summary>ずっと抜けている（戻らない）区間の Through。</summary>
        public const int Forever = int.MaxValue - 1;

        private readonly List<Span> _spans = new List<Span>();

        /// <summary>今、抜けているか（最後の区間が開いている）。</summary>
        public bool IsAway => _spans.Count > 0 && _spans[_spans.Count - 1].Open;

        /// <summary>区間が 1 つでもあるか。</summary>
        public bool Any => _spans.Count > 0;

        /// <summary>最後の区間の始まり（区間がなければ InvalidOperationException）。</summary>
        public int From => Last.From;

        /// <summary>最後の区間の終わり（開いていれば今の期限。区間がなければ InvalidOperationException）。</summary>
        public int Through => Last.Through;

        /// <summary>今、ずっと抜けている（期限がない）か。</summary>
        public bool IsForever => IsAway && Last.Through == Forever;

        /// <summary>区間の数（古くなって捨てた区間は数えない）。</summary>
        public int Count => _spans.Count;

        /// <summary>tick がどれかの区間に入るか。</summary>
        public bool Covers(int tick)
        {
            for (int i = _spans.Count - 1; i >= 0; i--)
            {
                Span span = _spans[i];
                if (tick >= span.From && tick <= span.Through)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>
        /// 新しく抜けた区間を始める（from から through まで。through が from - 1 なら、まだどのティックも決まっていない）。前の区間は閉じて
        /// いて、from はその後であること。
        /// </summary>
        public void Begin(int from, int through)
        {
            if (through < from - 1)
            {
                throw new ArgumentOutOfRangeException(nameof(through), through, $"期限（{through}）が抜けたティック（{from}）の前の前");
            }
            if (_spans.Count > 0)
            {
                Span last = Last;
                if (last.Open)
                {
                    throw new InvalidOperationException($"ティック {last.From} から抜けている区間が閉じていない");
                }
                if (from <= last.Through)
                {
                    throw new ArgumentOutOfRangeException(nameof(from), from, $"前に抜けていた区間（〜{last.Through}）と重なる");
                }
            }
            _spans.Add(new Span(from, through, true));
        }

        /// <summary>開いた区間の期限を through まで延ばす（短くはしない）。延びたら true。ずっと抜けている区間と、閉じた区間は変えない。</summary>
        public bool Extend(int through)
        {
            if (!IsAway || IsForever || through <= Last.Through)
            {
                return false;
            }
            Span last = Last;
            _spans[_spans.Count - 1] = new Span(last.From, through, true);
            return true;
        }

        /// <summary>
        /// 開いた区間を閉じる（戻った）。lastTick がその区間の最後のティックで、今の期限より前にはできない（期限までは、もう全員が抜けた
        /// 入力で確定してよいことになっている）。
        /// </summary>
        public void End(int lastTick)
        {
            if (!IsAway)
            {
                throw new InvalidOperationException("抜けている区間がない");
            }
            if (IsForever)
            {
                throw new InvalidOperationException("ずっと抜けている区間は閉じられない（期限つきで抜けた人だけが戻れる）");
            }
            Span last = Last;
            if (lastTick < last.Through)
            {
                throw new ArgumentOutOfRangeException(nameof(lastTick), lastTick, $"期限（{last.Through}）より前には戻れない");
            }
            _spans[_spans.Count - 1] = new Span(last.From, lastTick, false);
        }

        /// <summary>閉じていて、beforeTick より前に終わった区間を捨てる（最後の区間は残す）。</summary>
        public void Forget(int beforeTick)
        {
            while (_spans.Count > 1 && !_spans[0].Open && _spans[0].Through < beforeTick)
            {
                _spans.RemoveAt(0);
            }
        }

        private Span Last
        {
            get
            {
                if (_spans.Count == 0)
                {
                    throw new InvalidOperationException("抜けていた区間がない");
                }
                return _spans[_spans.Count - 1];
            }
        }

        private readonly struct Span
        {
            public readonly int From;
            public readonly int Through;
            public readonly bool Open;

            public Span(int from, int through, bool open)
            {
                From = from;
                Through = through;
                Open = open;
            }
        }
    }
}
