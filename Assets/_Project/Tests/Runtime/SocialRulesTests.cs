using System;
using System.Collections.Generic;
using Airerage.Runtime.Social;
using NUnit.Framework;
using UnityEngine;

namespace Airerage.Runtime.Tests
{
    /// <summary>ピン・エモート・定型文の決まり（docs/23 T10-21）: 回数の制限、ピンの種類の決め方、押し方、文の一覧。</summary>
    public sealed class SocialRulesTests
    {
        [Test]
        public void Limiter_WaitsTheMinimumInterval_AndCapsTheWindow()
        {
            var limiter = new CommsLimiter();
            CommsLimiter.Limit limit = CommsLimiter.For(CommsKind.Chat);
            Assert.That(limiter.TryUse(CommsKind.Chat, 0.0), Is.True);
            Assert.That(limiter.TryUse(CommsKind.Chat, limit.MinInterval * 0.5), Is.False, "間隔の中で送れた");
            Assert.That(limiter.ReadyIn(CommsKind.Chat, limit.MinInterval * 0.5), Is.EqualTo(limit.MinInterval * 0.5).Within(1e-9));
            // 種類ごとに別に数える。
            Assert.That(limiter.TryUse(CommsKind.Emote, 0.1), Is.True, "定型文の後にエモートを送れない");

            double t = 0.0;
            int sent = 1;
            for (int i = 0; i < 8; i++)
            {
                t += limit.MinInterval + 0.01;
                sent += limiter.TryUse(CommsKind.Chat, t) ? 1 : 0;
            }
            Assert.That(sent, Is.EqualTo(limit.MaxInWindow), "決まった時間の中で、決まった回数より多く送れた");
            // 時間がたつと、また送れる。
            Assert.That(limiter.TryUse(CommsKind.Chat, limit.Window + 0.5), Is.True);
        }

        [Test]
        public void LenientLimit_IsLooserThanTheSender()
        {
            // ホストの確かめは、通信で届く間隔が揺れても、決まりを守る人の分を落とさない。
            foreach (CommsKind kind in new[] { CommsKind.Ping, CommsKind.Emote, CommsKind.Chat })
            {
                CommsLimiter.Limit limit = CommsLimiter.For(kind);
                Assert.That(limit.Lenient.MinInterval, Is.LessThan(limit.MinInterval), kind.ToString());
                Assert.That(limit.Lenient.MaxInWindow, Is.GreaterThan(limit.MaxInWindow), kind.ToString());
                var sender = new CommsLimiter();
                var host = new CommsLimiter(lenient: true);
                var random = new System.Random(3);
                double t = 0.0;
                for (int i = 0; i < 200; i++)
                {
                    t += random.NextDouble() * 1.5;
                    if (sender.TryUse(kind, t))
                    {
                        // 届くまでの揺れ（0〜0.1 秒）。
                        Assert.That(host.TryUse(kind, t + random.NextDouble() * 0.1), Is.True, $"{kind}: 決まりを守った送信をホストが落とした（{t:0.00} 秒）");
                    }
                }
            }
        }

        [Test]
        public void Ping_PicksTheEnemy_ThenTheCoin_ThenTheBank_ElseHere()
        {
            var enemies = new List<Vector2> { new Vector2(10f, 0f) };
            var coins = new List<Vector2> { new Vector2(0f, 1f), new Vector2(10.5f, 0f) };
            Vector2? bank = new Vector2(-8f, 0f);
            Assert.That(PingRules.Resolve(new Vector2(10.4f, 0.2f), enemies, coins, bank, 1.7f, out Vector2 at), Is.EqualTo(PingKind.Enemy),
                "敵とコインが近いときは敵");
            Assert.That(at, Is.EqualTo(new Vector2(10f, 0f)), "印を敵の場所に置かない");
            Assert.That(PingRules.Resolve(new Vector2(0.5f, 0.5f), enemies, coins, bank, 1.7f, out at), Is.EqualTo(PingKind.Coin));
            Assert.That(at, Is.EqualTo(new Vector2(0f, 1f)));
            Assert.That(PingRules.Resolve(new Vector2(-6f, 0f), enemies, coins, bank, 1.7f, out at), Is.EqualTo(PingKind.Bank));
            Assert.That(at, Is.EqualTo(new Vector2(-8f, 0f)));
            Assert.That(PingRules.Resolve(new Vector2(0f, 20f), enemies, coins, bank, 1.7f, out at), Is.EqualTo(PingKind.Here));
            Assert.That(at, Is.EqualTo(new Vector2(0f, 20f)));
            Assert.That(PingRules.Resolve(new Vector2(-8f, 0f), null, null, null, 1.7f, out _), Is.EqualTo(PingKind.Here), "拠点がないのに拠点");
        }

        [Test]
        public void PingButton_TapAndHold()
        {
            var button = new PingButton();
            Assert.That(button.Update(true, 0.016f), Is.EqualTo(PingGesture.None));
            Assert.That(button.Update(true, 0.1f), Is.EqualTo(PingGesture.None));
            Assert.That(button.Update(false, 0.016f), Is.EqualTo(PingGesture.Tap), "短く押して離したのに出ない");
            Assert.That(button.Update(false, 0.016f), Is.EqualTo(PingGesture.None));

            Assert.That(button.Update(true, 0.016f), Is.EqualTo(PingGesture.None));
            PingGesture held = PingGesture.None;
            for (int i = 0; i < 30 && held == PingGesture.None; i++)
            {
                held = button.Update(true, 0.016f);
            }
            Assert.That(held, Is.EqualTo(PingGesture.Hold), "長押しで「助けて」にならない");
            Assert.That(button.Update(true, 1f), Is.EqualTo(PingGesture.None), "押し続けると何度も出る");
            Assert.That(button.Update(false, 0.016f), Is.EqualTo(PingGesture.None), "長押しの後に離すと、もう 1 つ出る");
        }

        [Test]
        public void Catalog_HasTextAndColorsForEverything_AndRejectsUnknownIds()
        {
            Assert.That(Enum.GetValues(typeof(PingKind)).Length, Is.EqualTo(CommsCatalog.PingKinds));
            Assert.That(Enum.GetValues(typeof(EmoteId)).Length, Is.EqualTo(CommsCatalog.Emotes));
            Assert.That(Enum.GetValues(typeof(ChatPhrase)).Length, Is.EqualTo(CommsCatalog.Phrases));
            for (int i = 0; i < CommsCatalog.PingKinds; i++)
            {
                Assert.That(CommsCatalog.PingText((PingKind)i), Is.Not.Empty);
                Assert.That(CommsCatalog.PingColor((PingKind)i).a, Is.EqualTo(1f));
            }
            for (int i = 0; i < CommsCatalog.Emotes; i++)
            {
                Assert.That(CommsCatalog.EmoteText((EmoteId)i), Is.Not.Empty);
            }
            for (int i = 0; i < CommsCatalog.Phrases; i++)
            {
                Assert.That(CommsCatalog.PhraseText((ChatPhrase)i), Is.Not.Empty);
            }
            Assert.That(CommsCatalog.IsValid(CommsKind.Chat, CommsCatalog.Phrases), Is.False);
            Assert.That(CommsCatalog.IsValid(CommsKind.Emote, -1), Is.False);
            Assert.That(CommsCatalog.IsValid((CommsKind)9, 0), Is.False);
        }
    }
}
