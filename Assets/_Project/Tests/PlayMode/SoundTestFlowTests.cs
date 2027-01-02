using System.Collections;
using Airerage.Runtime.Audio;
using Airerage.Runtime.Flow;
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
    /// サウンドテスト（docs/23_quality_up_plan.md T10-29。L-5）: オプションの GENERAL の SOUND TEST（RANDOM STAGES の右）から開き、
    /// MUSIC の曲を決定すると、メニューの BGM と同じ部品（MusicPlayer）でその曲を鳴らし、速さ（残り 1 分の ×1.2）と流し方を変えられ、
    /// もう一度の決定で止まる。SOUNDS で効果音を鳴らせる。戻るとオプションの SOUND TEST へ戻り、メニューの BGM はいつもの曲へ戻る。
    /// </summary>
    public sealed class SoundTestFlowTests
    {
        [UnityTest]
        public IEnumerator SoundTest_OpensFromOptions_PlaysMusicAndSounds_AndReturns()
        {
            GameSettings.DeleteSaved();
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
            menu.Options.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            OptionsScreen options = menu.OptionsScreen;
            Assert.That(menu.ShowingOptions, Is.True, "前提: オプション");
            Assert.That(options.SoundTest, Is.Not.Null, "SOUND TEST の項目がない");
            // RANDOM STAGES の右に並ぶ（左右で行き来できる）。
            Assert.That(options.RandomStages.Button.navigation.selectOnRight, Is.EqualTo(options.SoundTest.Button), "RANDOM STAGES の右が SOUND TEST でない");
            Assert.That(options.SoundTest.Button.navigation.selectOnLeft, Is.EqualTo(options.RandomStages.Button));
            Assert.That(options.SoundTest.Button.navigation.selectOnDown, Is.EqualTo(options.ResetGeneral.Button), "SOUND TEST の下が RESET でない");
            yield return null;

            options.SoundTest.Button.onClick.Invoke();
            menu.Transition.Complete();
            yield return null;
            SoundTestScreen screen = menu.SoundTest;
            Assert.That(menu.ShowingSoundTest, Is.True, "SOUND TEST を決定してもサウンドテストが出ない");
            Assert.That(menu.ShowingOptions, Is.False);
            Assert.That(screen.Tab, Is.EqualTo(SoundTestScreen.MusicTab));
            Assert.That(screen.Tracks.Count, Is.GreaterThanOrEqualTo(3), "タイトル・選択・ステージの曲が並ばない");
            Assert.That(screen.Tracks[0].Cue, Is.EqualTo(music.MenuMusic), "最初の行がタイトルの曲でない");
            Assert.That(screen.Tracks[1].Cue, Is.EqualTo(music.SelectMusic), "2 行目が選択の曲でない");
            Assert.That(music.Auditioning, Is.False, "開いただけで曲を替えた");
            Assert.That(screen.Rows[0].SilentDecide, Is.False, "曲の行の決定の音が消えた");

            // ステージの曲を鳴らす（頭から。メニューの BGM と同じ部品）。
            int stageTrack = 2;
            MusicCue cue = screen.Tracks[stageTrack].Cue;
            Assume.That(cue.IsPlayable, "前提: 曲のファイルを読み込める（git lfs pull）");
            screen.ActivateRow(stageTrack);
            yield return null;
            yield return null;
            Assert.That(screen.PlayingTrack, Is.EqualTo(stageTrack));
            Assert.That(music.Auditioning, Is.True);
            Assert.That(music.AuditionCue, Is.EqualTo(cue));
            Assert.That(music.Current, Is.EqualTo(cue), "決定した曲が鳴らない");
            Assert.That(screen.NowPlayingText, Is.EqualTo(Loc.Japanese ? screen.Tracks[stageTrack].NameJa : screen.Tracks[stageTrack].NameEn),
                "再生中の札に曲の名前が出ない");

            // 速さ: 残り 1 分の ×1.2 と ×1.0。
            screen.ToggleSpeed();
            Assert.That(screen.Fast, Is.True);
            Assert.That(music.Speed, Is.EqualTo(SoundTestCatalog.LastMinuteSpeed).Within(1e-4f), "速さが曲に効かない");
            screen.ToggleSpeed();
            Assert.That(music.Speed, Is.EqualTo(1f).Within(1e-4f));

            // 流し方: 1 曲リピート → 順に流す → シャッフル → 1 曲リピート。
            Assert.That(screen.Mode, Is.EqualTo(SoundTestMode.RepeatOne));
            screen.CycleMode();
            Assert.That(screen.Mode, Is.EqualTo(SoundTestMode.PlayAll));
            Assert.That(screen.NowInfoText, Does.Contain(SoundTestCatalog.ModeName(SoundTestMode.PlayAll, Loc.Japanese)), "流し方が札に出ない");
            screen.CycleMode();
            screen.CycleMode();
            Assert.That(screen.Mode, Is.EqualTo(SoundTestMode.RepeatOne));

            // 別の曲を決定するとすぐ替わり、同じ曲をもう一度決定すると止まる（無音）。
            screen.ActivateRow(0);
            yield return null;
            Assert.That(music.Current, Is.EqualTo(screen.Tracks[0].Cue), "別の曲に替わらない");
            screen.ActivateRow(0);
            yield return null;
            Assert.That(screen.PlayingTrack, Is.EqualTo(-1), "もう一度決定しても止まらない");
            Assert.That(music.Current, Is.Null, "止めても曲が鳴っている");

            // 効果音。
            screen.SwitchTab(SoundTestScreen.SoundsTab);
            Assert.That(screen.RowCount, Is.EqualTo(SoundTestCatalog.Sounds.Length), "効果音が全部並ばない");
            // 効果音の行は、決定の音を重ねない（鳴らす音が聞き取りにくい）。
            foreach (MenuOption row in screen.Rows)
            {
                Assert.That(row.SilentDecide, Is.True, "効果音と一緒に決定の音が鳴る");
            }
            int hit = System.Array.FindIndex(SoundTestCatalog.Sounds, entry => entry.Id == SoundId.Hit);
            screen.ActivateRow(hit);
            Assert.That(screen.LastSound, Is.EqualTo(SoundId.Hit), "効果音が鳴らない");
            Assert.That(screen.HeadingText, Is.EqualTo(SoundTestCatalog.NameEn(SoundId.Hit)));

            // 鳴らしたまま戻ると、オプションの SOUND TEST へ戻り、聞くのをやめていつもの曲に戻る。
            screen.SwitchTab(SoundTestScreen.MusicTab);
            screen.ActivateRow(stageTrack);
            screen.ToggleSpeed();
            yield return null;
            ExecuteEvents.Execute(screen.Rows[0].gameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
            menu.Transition.Complete();
            yield return null;
            Assert.That(menu.ShowingSoundTest, Is.False, "戻ってもサウンドテストが残っている");
            Assert.That(menu.ShowingOptions, Is.True, "戻るとオプションへ戻らない");
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(options.SoundTest.gameObject), "戻ったときに SOUND TEST を選んでいない");
            Assert.That(music.Auditioning, Is.False, "戻っても試しの曲が続く");
            Assert.That(music.AuditionSpeed, Is.EqualTo(1f), "速さが元に戻らない");
            start = Time.realtimeSinceStartup;
            while (music.Current != music.TitleCue)
            {
                Assert.That(Time.realtimeSinceStartup - start, Is.LessThan(5f), "いつもの曲に戻らない");
                yield return null;
            }
            Assert.That(music.Speed, Is.EqualTo(1f).Within(1e-4f), "いつもの曲が速いまま");
        }
    }
}
