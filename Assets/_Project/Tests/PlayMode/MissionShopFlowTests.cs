using System;
using System.Collections;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Settings;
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
    /// NETWORK の下の MISSIONS &amp; SHOP を開くと今日のミッションが 3 つ出て、ショップの品は確認のはいで購入して付けられ（足りなければ失敗演出だけで何も変えない）、
    /// MUSIC のタブではカーソルを合わせた曲を試しに流し、戻ると試しの曲をやめる。
    /// </summary>
    public sealed class MissionShopFlowTests
    {
        [UnityTest]
        public IEnumerator ShopOpensFromNetwork_ConfirmsBeforeBuying_AndPreviewsMusic()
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

            // 模様: 値段は選んでいない行にも出す。決定で確認を出し、いいえなら何もしない。はいで購入して付ける。
            screen.SwitchTab(MissionShopScreen.PatternsTab);
            yield return null;
            Assert.That(screen.RowCount, Is.EqualTo(ShopCatalog.Patterns().Count));
            string pattern = screen.ItemAt(0);
            MenuOption last = screen.Rows[screen.RowCount - 1];
            Assert.That(last.IsSelected, Is.False);
            Assert.That(last.Sub.text, Does.EndWith(" P"), "値段がない");
            Assert.That(last.Sub.color.a, Is.EqualTo(1f).Within(0.01f), "選んでいない行の値段が見えない");
            Assert.That(last.Accent, Is.EqualTo(MenuAccents.Network), "買っていない物が NETWORK の色でない");
            screen.Rows[0].Button.onClick.Invoke();
            Assert.That(screen.Dialog.IsShowing, Is.True, "購入の確認が出ない");
            Assert.That(screen.Dialog.Message, Does.Contain(Loc.T("BUY THIS?", "購入しますか？")));
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(screen.Dialog.No.gameObject), "最初に「いいえ」を選んでいない");
            yield return Wait(0.25f);
            screen.Dialog.No.Button.onClick.Invoke();
            Assert.That(screen.Dialog.IsShowing, Is.False);
            Assert.That(screen.Profile.Owns(pattern), Is.False, "いいえで購入した");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(screen.Rows[0].gameObject), "確認を閉じても元の行に戻らない");
            screen.Rows[0].Button.onClick.Invoke();
            yield return Wait(0.25f);
            screen.Dialog.Yes.Button.onClick.Invoke();
            Assert.That(screen.Dialog.IsShowing, Is.False);
            Assert.That(screen.Rows[0].Sub.text, Does.Contain(Loc.T("EQUIPPED", "購入済")), "買った物が購入済にならない");
            Assert.That(screen.Rows[0].Accent, Is.Not.EqualTo(MenuAccents.Network));
            PlayerProfile saved = ProfileStore.Default.Load();
            Assert.That(saved.Owns(pattern), Is.True, "はいで購入しない");
            Assert.That(saved.Pattern, Is.EqualTo(pattern), "購入した模様を付けない");
            Assert.That(saved.Points, Is.EqualTo(100));

            // ポイントが足りない品は、確認を出さずに失敗演出（札が左右に震え、光らない）。
            string second = screen.ItemAt(1);
            screen.Rows[1].Button.Select();
            yield return Wait(0.4f);
            float home = ((RectTransform)screen.Rows[1].transform).anchoredPosition.x;
            screen.Rows[1].Button.onClick.Invoke();
            Assert.That(screen.Dialog.IsShowing, Is.False, "足りないのに購入の確認が出る");
            Assert.That(screen.Rows[1].IsRefusing, Is.True, "足りないのに失敗演出が出ない");
            Assert.That(screen.Rows[1].Burst, Is.Null, "足りないのに決定の光が出る");
            float moved = 0f;
            while (screen.Rows[1].IsRefusing)
            {
                yield return null;
                moved = Mathf.Max(moved, Mathf.Abs(((RectTransform)screen.Rows[1].transform).anchoredPosition.x - home));
            }
            Assert.That(moved, Is.GreaterThan(3f), "札が震えない");
            yield return null;
            Assert.That(((RectTransform)screen.Rows[1].transform).anchoredPosition.x, Is.EqualTo(home).Within(0.5f), "震えた後に元の場所へ戻らない");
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
            // 衣装のある 7 体の一覧 → 決定で、そのキャラクターの交換する色 18 個。戻ると一覧の元の行。
            Assert.That(screen.RowCount, Is.EqualTo(7), "COLORS のキャラクターの数が違う");
            screen.ActivateRow(1);
            Assert.That(screen.ColorsOf, Is.Not.Empty, "キャラクターの色の一覧を開かない");
            string second = screen.ColorsOf;
            ExecuteEvents.Execute(screen.Rows[0].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            Assert.That(screen.IsShowing, Is.True, "色の一覧から戻ると画面が閉じる");
            Assert.That(screen.ColorsOf, Is.Empty);
            Assert.That(screen.SelectedIndex, Is.EqualTo(1), "一覧の元の行に戻らない");
            screen.ActivateRow(0);
            Assert.That(screen.ColorsOf, Is.Not.EqualTo(second));
            Assert.That(screen.RowCount, Is.EqualTo(CharacterPalettes.Count - CharacterPalettes.FreeCount), "COLORS の品の数が違う");
            string key = screen.ItemAt(0);
            Assert.That(CharacterPalettes.TryParseKey(key, out string characterName, out int palette), Is.True, "COLORS の品が色の鍵でない");
            Assert.That(palette, Is.EqualTo(CharacterPalettes.FreeCount));

            // 右に、選んでいる色を着たそのキャラクターが立つ（docs/15 6.85）。
            yield return null;
            Assert.That(screen.Model, Is.Not.Null, "3D モデルの舞台がない");
            Assert.That(screen.Model.Shown, Is.True, "色の一覧で、キャラクターを見せない");
            Assert.That(screen.Model.Palette, Is.EqualTo(palette), "選んでいる色を着ていない");
            EventSystem.current.SetSelectedGameObject(screen.Rows[1].gameObject);
            yield return null;
            Assert.That(CharacterPalettes.TryParseKey(screen.ItemAt(1), out _, out int next), Is.True);
            Assert.That(screen.Model.Palette, Is.EqualTo(next), "行を替えても、モデルの色が替わらない");
            EventSystem.current.SetSelectedGameObject(screen.Rows[0].gameObject);
            yield return null;
            screen.ActivateRow(0);
            yield return Wait(0.25f);
            screen.Dialog.Yes.Button.onClick.Invoke();
            PlayerProfile saved = ProfileStore.Default.Load();
            Assert.That(saved.Owns(key), Is.True, "はいで購入しない");
            Assert.That(saved.ColorOf(characterName), Is.EqualTo(palette), "交換した色をそのキャラクターの色にしない");
            Assert.That(saved.Points, Is.Zero);

            ExecuteEvents.Execute(screen.Rows[0].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            ExecuteEvents.Execute(screen.Rows[0].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            ExecuteEvents.Execute(menu.NetworkMenu.Option(SubMenuScreen.Shop).gameObject, new BaseEventData(EventSystem.current),
                ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            Assert.That(menu.ShowingMain, Is.True, "メインメニューに戻らない");
            Assert.That(screen.Model.Shown, Is.False, "ショップを出ても、3D モデルの舞台が動いている");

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

        private static IEnumerator Wait(float seconds)
        {
            float end = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
            }
        }
    }
}
