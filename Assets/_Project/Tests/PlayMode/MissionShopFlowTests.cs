using System;
using System.Collections;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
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
    /// 日替わりのミッションとショップ（docs/23_quality_up_plan.md T10-28a。L-4）:
    /// NETWORK の下の MISSIONS &amp; SHOP を開くと今日のミッションが 3 つ出て、ショップの品は決定 2 回で交換して付けられ（足りなければ何も変えない）、
    /// MUSIC のタブではカーソルを合わせた曲を試しに流し、戻ると試しの曲をやめる。
    /// </summary>
    public sealed class MissionShopFlowTests
    {
        [UnityTest]
        public IEnumerator ShopOpensFromNetwork_BuysWithTwoPresses_AndPreviewsMusic()
        {
            // PlayMode のテストの一時的なプロフィール（PlayModeTestStorage）に、ポイントだけを入れておく。
            ProfileStore.Default.Update(profile =>
            {
                profile.Owned.RemoveAll(key => ShopCatalog.TryPrice(key, out _, out _));
                profile.Points = ShopCatalog.PatternPrice + 100;
                profile.Pattern = string.Empty;
                profile.Title = string.Empty;
                profile.MenuMusic = string.Empty;
                profile.Missions = null;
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
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            var music = Object.FindFirstObjectByType<MusicPlayer>();
            Assert.That(music, Is.Not.Null, "前提: App のシーンに曲を鳴らす部品がある");
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            yield return null;
            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            Assert.That(menu.NetworkMenu.Has(SubMenuScreen.Shop), Is.True, "NETWORK の下に MISSIONS & SHOP がない");
            menu.NetworkMenu.Option(SubMenuScreen.Shop).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;

            MissionShopScreen screen = menu.Shop;
            Assert.That(screen, Is.Not.Null, "メニューにショップの画面がない");
            Assert.That(screen.IsShowing, Is.True, "MISSIONS & SHOP でショップの画面を出さない");
            Assert.That(menu.ShowingNetworkMenu, Is.False, "ショップの後ろに下のページが残っている");
            Assert.That(screen.Tab, Is.EqualTo(MissionShopScreen.MissionsTab), "初めは MISSIONS");
            Assert.That(screen.RowCount, Is.EqualTo(DailyMissions.SlotCount), "今日のミッションが 3 つ出ない");
            Assert.That(ProfileStore.Default.Load().Missions.Count, Is.EqualTo(DailyMissions.SlotCount), "今日のミッションを保存しない");
            Assert.That(screen.HeadingText, Is.EqualTo("EASY"));

            // 模様: 1 回目は「もう 1 回」を待つだけ。2 回目で交換して付ける。
            screen.SwitchTab(MissionShopScreen.PatternsTab);
            yield return null;
            Assert.That(screen.RowCount, Is.EqualTo(ShopCatalog.Patterns().Count));
            string pattern = screen.ItemAt(0);
            screen.ActivateRow(0);
            Assert.That(screen.ArmedIndex, Is.EqualTo(0), "1 回目で交換した");
            Assert.That(screen.Profile.Owns(pattern), Is.False);
            screen.ActivateRow(0);
            Assert.That(screen.ArmedIndex, Is.EqualTo(-1));
            PlayerProfile saved = ProfileStore.Default.Load();
            Assert.That(saved.Owns(pattern), Is.True, "2 回目で交換しない");
            Assert.That(saved.Pattern, Is.EqualTo(pattern), "交換した模様を付けない");
            Assert.That(saved.Points, Is.EqualTo(100));

            // ポイントが足りない品は、何度押しても何も変えない。
            string second = screen.ItemAt(1);
            screen.ActivateRow(1);
            screen.ActivateRow(1);
            Assert.That(screen.ArmedIndex, Is.EqualTo(-1), "足りないのに「もう 1 回」を待つ");
            Assert.That(ProfileStore.Default.Load().Owns(second), Is.False);
            Assert.That(ProfileStore.Default.Load().Points, Is.EqualTo(100));

            // 曲: カーソルを合わせた曲を試しに流す（いちばん上はいつものタイトルの曲）。
            screen.SwitchTab(MissionShopScreen.MusicTab);
            yield return null;
            Assert.That(screen.RowCount, Is.GreaterThanOrEqualTo(2), "曲のあるステージがない");
            Assert.That(screen.ItemAt(0), Is.Empty, "いちばん上がいつものタイトルの曲でない");
            Assert.That(music.Previewing, Is.True, "MUSIC のタブで試しに流さない");
            Assert.That(music.PreviewStage, Is.Empty);
            screen.Rows[1].Button.Select();
            yield return null;
            Assert.That(music.PreviewStage, Is.EqualTo(screen.ItemAt(1).Substring(ShopCatalog.MusicPrefix.Length)), "合わせた曲を試さない");
            yield return null;
            Assert.That(music.TitleCue, Is.Not.Null, "試しの曲もいつもの曲も鳴らせない");

            ExecuteEvents.Execute(screen.Rows[1].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            Assert.That(screen.IsShowing, Is.False, "戻ってもショップが残っている");
            Assert.That(menu.ShowingNetworkMenu, Is.True, "戻ると NETWORK の下のページに戻らない");
            Assert.That(music.Previewing, Is.False, "戻っても試しの曲が続く");
            Assert.That(music.MenuStage, Is.Empty, "交換していない曲がメニューの曲になった");
        }

        [UnityTest]
        public IEnumerator ColorsTab_BuysAnOutfitColor_AndCharacterSelectCyclesAndRemembersIt()
        {
            // 衣装の色違い（docs/23 T10-28b。V-14）: ショップの COLORS で交換すると、そのキャラクターの色になり、キャラクター選択では
            // 使える色（0・1 番と交換した色）を回せて、決めた色をプロフィールに残す。
            ProfileStore.Default.Update(profile =>
            {
                profile.Owned.RemoveAll(key => ShopCatalog.TryPrice(key, out _, out _));
                profile.Colors.Clear();
                profile.Points = ShopCatalog.ColorPrice;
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
            var menu = Object.FindFirstObjectByType<MenuScreens>();
            menu.ContinueFromTitle();
            menu.Transition.Complete();
            yield return null;
            menu.Network.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            menu.NetworkMenu.Option(SubMenuScreen.Shop).Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;

            MissionShopScreen screen = menu.Shop;
            screen.SwitchTab(MissionShopScreen.ColorsTab);
            yield return null;
            // 衣装のある 7 体 × 交換する色 4 つ。
            Assert.That(screen.RowCount, Is.EqualTo(7 * (CharacterPalettes.Count - CharacterPalettes.FreeCount)), "COLORS の品の数が違う");
            string key = screen.ItemAt(0);
            Assert.That(CharacterPalettes.TryParseKey(key, out string characterName, out int palette), Is.True, "COLORS の品が色の鍵でない");
            Assert.That(palette, Is.EqualTo(CharacterPalettes.FreeCount));
            screen.ActivateRow(0);
            screen.ActivateRow(0);
            PlayerProfile saved = ProfileStore.Default.Load();
            Assert.That(saved.Owns(key), Is.True, "2 回目で交換しない");
            Assert.That(saved.ColorOf(characterName), Is.EqualTo(palette), "交換した色をそのキャラクターの色にしない");
            Assert.That(saved.Points, Is.Zero);

            ExecuteEvents.Execute(screen.Rows[0].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            ExecuteEvents.Execute(menu.NetworkMenu.Option(SubMenuScreen.Shop).gameObject, new BaseEventData(EventSystem.current),
                ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            Assert.That(menu.ShowingMain, Is.True, "メインメニューに戻らない");

            // トレーニングのキャラクター選択: そのキャラクターから始めると、交換した色から始まる。
            CharacterSelectScreen characters = menu.CharacterSelect;
            int index = -1;
            for (int i = 0; i < characters.Count; i++)
            {
                if (characters.CharacterAt(i).name == characterName)
                {
                    index = i;
                }
            }
            Assert.That(index, Is.GreaterThanOrEqualTo(0), "交換した色のキャラクターが一覧にない");
            PlayerPrefs.SetInt(Airerage.Runtime.Data.CharacterRoster.SelectedPreferenceKey, index);
            menu.Training.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            yield return null;
            Assert.That(menu.ShowingCharacterSelect, Is.True);
            Assert.That(characters.CharacterOf(0), Is.EqualTo(index));
            Assert.That(characters.PaletteOf(0), Is.EqualTo(palette), "前に選んだ色から始まらない");
            characters.StepPalette(0, 1);
            Assert.That(characters.PaletteOf(0), Is.Zero, "持っていない色を飛ばして いつもの色へ回らない");
            characters.StepPalette(0, 1);
            Assert.That(characters.PaletteOf(0), Is.EqualTo(1), "対の色へ回らない");
            characters.Icon(index).OnPointerClick(new PointerEventData(EventSystem.current) { button = PointerEventData.InputButton.Left });
            Assert.That(ProfileStore.Default.Load().ColorOf(characterName), Is.EqualTo(1), "決めた色をプロフィールに残さない");
        }
    }
}
