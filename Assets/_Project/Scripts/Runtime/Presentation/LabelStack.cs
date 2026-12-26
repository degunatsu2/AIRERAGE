using System;
using System.Collections.Generic;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 画面の上で近い人どうしの札（番号・所持コイン・連鎖）が重ならないように、上へ積む（docs/15 6.80）。フレームごとに、札のある人の四角
    /// （GUI の座標。y は下へ）を <see cref="Add"/> で集め、<see cref="Arrange"/> で上げる画素を決める。下にある札はそのままで、重なる札だけを上げる。
    /// 上げた札は、相手より 1 枚分より低くならない限り上のままにする（近くで動き回っても入れ替わり続けない）。上げ下げはなめらかに動かす。
    /// </summary>
    public sealed class LabelStack
    {
        private const float Gap = 4f;
        private const float Rate = 16f;

        private readonly List<int> _order = new List<int>();
        private readonly List<Rect> _placed = new List<Rect>();
        private readonly Comparison<int> _lowerFirst;
        private Rect[] _boxes = new Rect[0];
        private float[] _lifts = new float[0];

        public LabelStack()
        {
            _lowerFirst = LowerFirst;
        }

        /// <summary>index の人の札を、本来の高さから上げる画素。</summary>
        public float LiftOf(int index) => index >= 0 && index < _lifts.Length ? _lifts[index] : 0f;

        /// <summary>集めた札の数。</summary>
        public int Count => _order.Count;

        /// <summary>集めた札のうち k 枚目の、上げた後の四角（<see cref="Arrange"/> の後）。</summary>
        public Rect ShownAt(int k)
        {
            Rect box = _boxes[_order[k]];
            box.y -= _lifts[_order[k]];
            return box;
        }

        /// <summary>count 人の札を集め始める。</summary>
        public void Begin(int count)
        {
            _order.Clear();
            if (_boxes.Length < count)
            {
                Array.Resize(ref _boxes, count);
                Array.Resize(ref _lifts, count);
            }
        }

        /// <summary>index の人の、上げる前の札の四角。</summary>
        public void Add(int index, Rect box)
        {
            _boxes[index] = box;
            _order.Add(index);
        }

        /// <summary>集めた札の上げる画素を決める。seconds は前のフレームからの秒。集めなかった人の分は 0 に戻す。</summary>
        public void Arrange(float seconds)
        {
            _order.Sort(_lowerFirst);
            _placed.Clear();
            float keep = Mathf.Exp(-Rate * seconds);
            foreach (int index in _order)
            {
                Rect box = _boxes[index];
                // 上げた先でまた別の札に重なることがあるので、重ならなくなるまで見直す（1 回で少なくとも 1 枚の上に出る）。
                for (int pass = 0; pass <= _placed.Count; pass++)
                {
                    float before = box.y;
                    foreach (Rect other in _placed)
                    {
                        if (box.Overlaps(other))
                        {
                            box.y = other.y - box.height - Gap;
                        }
                    }
                    if (box.y == before)
                    {
                        break;
                    }
                }
                _placed.Add(box);
                _lifts[index] = Mathf.Lerp(_boxes[index].y - box.y, _lifts[index], keep);
            }
            for (int i = 0; i < _lifts.Length; i++)
            {
                if (!_order.Contains(i))
                {
                    _lifts[i] = 0f;
                }
            }
        }

        // 画面で低い札から先に場所を決める。上げている札は 1 枚分だけ高い所にあるものとして比べる。同じなら番号の順。
        private int LowerFirst(int a, int b)
        {
            float lowA = _boxes[a].yMax - Mathf.Min(_lifts[a], _boxes[a].height + Gap);
            float lowB = _boxes[b].yMax - Mathf.Min(_lifts[b], _boxes[b].height + Gap);
            int by = lowB.CompareTo(lowA);
            return by != 0 ? by : a.CompareTo(b);
        }
    }
}
