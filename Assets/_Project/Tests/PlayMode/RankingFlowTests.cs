using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using Airerage.Core.Match;
using Airerage.Net;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Profile;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// ランキングの画面（docs/23_quality_up_plan.md T10-25）: NETWORK の下の RANKING を開くとステージごとの表が出て、決定で上位と自分の周りを切り替え、
    /// つながらないときは理由を出して画面は使え続ける。RANKED のタブに自分の段位と、シーズンの表・段位の一覧。
    /// </summary>
    public sealed class RankingFlowTests
    {
        // 40 人が載っている表（自分は 25 位）。
        internal sealed class CrowdBackend : IRankingBackend
        {
            public bool Offline;
            public readonly List<string> Reads = new List<string>();

            private static RankingEntry Entry(string board, int rank)
            {
                bool time = RankingBoards.IsTimeBoard(board);
                return new RankingEntry
                {
                    PlayerId = rank == 25 ? "me" : "p" + rank,
                    Rank = rank,
                    Score = time ? 3000 + rank * 60 : 2000 - rank * 20,
                    Metadata = $"{{\"name\":\"RIVAL{rank}\",\"character\":\"Thief\",\"matches\":{rank},\"wins\":{rank / 2}}}",
                };
            }

            public Task<string> SignInAsync()
            {
                return Offline ? throw new RankingException(RankingProblem.Offline, "テスト: つながらない") : Task.FromResult("me");
            }

            public Task SubmitAsync(string board, double score, IReadOnlyDictionary<string, object> metadata) => Task.CompletedTask;

            public Task<RankingPage> TopAsync(string board, int count)
            {
                Reads.Add(board);
                var rows = new List<RankingEntry>();
                for (int i = 1; i <= count; i++)
                {
                    rows.Add(Entry(board, i));
                }
                return Task.FromResult(new RankingPage { Entries = rows, Total = 40 });
            }

            public Task<IReadOnlyList<RankingEntry>> AroundAsync(string board, int range)
            {
                var rows = new List<RankingEntry>();
                for (int i = 25 - range; i <= 25 + range; i++)
                {
                    rows.Add(Entry(board, i));
                }
                return Task.FromResult((IReadOnlyList<RankingEntry>)rows);
            }
        }

        [UnityTest]
        public IEnumerator RankingScreen_ShowsBoards_AroundYou_AndTheRankedTab()
        {
            ProfileStore.Default.Update(profile =>
            {
                profile.TimeAttack.Clear();
                profile.Ranked = new RankedRecord();
            });
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            float start = Time.realtimeSinceStartup;
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(10f), "メニューにならない");
                yield return null;
            }
            var service = Object.FindFirstObjectByType<RankingService>();
            Assert.That(service, Is.Not.Null, "App のシーンにランキングの窓口がない");
            var backend = new CrowdBackend();
            service.UseBackend(backend);

            var menu = Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            yield return null;
            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(menu.NetworkMenu.Has(SubMenuScreen.Ranking), Is.True, "NETWORK の下に RANKING がない");
            menu.NetworkMenu.Option(SubMenuScreen.Ranking).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;

            RankingScreen screen = menu.Ranking;
            Assert.That(screen.IsShowing, Is.True);
            Assert.That(menu.ShowingNetworkMenu, Is.False, "ランキングの後ろに下のページが残っている");
            Assert.That(screen.RowCount, Is.EqualTo(flow.Stages.Count), "ステージの数だけ札がない");
            Assert.That(screen.HeadingText, Is.EqualTo(flow.Stages.Stages[0].DisplayName));
            Assert.That(screen.MessageText, Is.Not.Empty, "読み込み中の文字がない");

            // カーソルを速く動かしている間は問い合わせない: 止まった所の表だけを読む。
            screen.Rows[1].Button.Select();
            yield return null;
            screen.Rows[2].Button.Select();
            yield return WaitForRows(screen, 11);
            string third = RankingBoards.TimeBoard(flow.Stages.Stages[2].SceneName);
            Assert.That(screen.Board, Is.EqualTo(third));
            Assert.That(backend.Reads, Is.EqualTo(new[] { third }), "通り過ぎたステージの表まで読んだ");
            Assert.That(screen.BoardRow(0).RankText, Is.EqualTo("1"));
            Assert.That(screen.BoardRow(0).NameText, Is.EqualTo("RIVAL1"));
            Assert.That(screen.BoardRow(0).ValueText, Is.EqualTo(TimeAttackRecord.Format(3060)));
            Assert.That(screen.BoardRow(10).Highlighted, Is.True, "上位の外の自分の行を、いちばん下に出さない");
            Assert.That(screen.BoardRow(10).RankText, Is.EqualTo("25"));
            Assert.That(screen.FooterText, Does.Contain("24"), "すぐ上の人までの差を出さない");

            // 決定で自分の周り（自分は真ん中）、もう一度で上位。
            screen.Rows[2].Button.onClick.Invoke();
            Assert.That(screen.ShowingAround, Is.True);
            Assert.That(screen.BoardRow(0).RankText, Is.EqualTo("20"));
            Assert.That(screen.BoardRow(5).Highlighted, Is.True);
            screen.Rows[2].Button.onClick.Invoke();
            Assert.That(screen.BoardRow(0).RankText, Is.EqualTo("1"));

            // ランク戦: 自分の段位の札、シーズンの表、段位の一覧。
            screen.SwitchTab(RankingScreen.RankedTab);
            yield return WaitForRows(screen, 11);
            Assert.That(screen.Board, Is.EqualTo(RankingBoards.Ranked));
            Assert.That(screen.OwnCardText, Does.Contain($"{RatingRules.Initial} RP"));
            Assert.That(screen.BoardRow(0).ValueText, Is.EqualTo("1980 RP"));
            screen.Rows[1].Button.Select();
            yield return null;
            Assert.That(screen.HeadingText, Is.EqualTo("RANK TIERS"));
            Assert.That(screen.BoardRowCount, Is.EqualTo((int)RankTier.Master + 1));
            int highlighted = 0;
            for (int i = 0; i < screen.BoardRowCount; i++)
            {
                highlighted += screen.BoardRow(i).Highlighted ? 1 : 0;
            }
            Assert.That(highlighted, Is.EqualTo(1), "自分の段位だけを強調しない");

            // つながらない: 理由を出し、画面は使え続ける。
            LogAssert.ignoreFailingMessages = true;
            backend.Offline = true;
            screen.SwitchTab(RankingScreen.TimeTab);
            screen.Rows[4].Button.Select();
            start = Time.realtimeSinceStartup;
            string loading = screen.MessageText;
            while (screen.MessageText == loading)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(5f), "つながらない理由を出さない");
                yield return null;
            }
            Assert.That(screen.MessageText, Is.Not.Empty);
            Assert.That(screen.BoardRowCount, Is.EqualTo(0));
            LogAssert.ignoreFailingMessages = false;

            ExecuteEvents.Execute(screen.Rows[4].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            Assert.That(screen.IsShowing, Is.False, "戻っても画面が残っている");
            Assert.That(menu.ShowingNetworkMenu, Is.True, "戻ると NETWORK の下のページに戻らない");
        }

        private static IEnumerator WaitForRows(RankingScreen screen, int rows)
        {
            float start = Time.realtimeSinceStartup;
            while (screen.BoardRowCount != rows)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(5f), $"表が出ない（{screen.MessageText}）");
                yield return null;
            }
        }
    }
}
