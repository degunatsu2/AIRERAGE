using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Airerage.Runtime.Audio
{
    /// <summary>サウンドテストの効果音の分類（SOUNDS のタブで、この順に並べる）。</summary>
    public enum SoundGroup
    {
        Battle,
        Movement,
        Match,
        Characters,
        Stages,
        Items,
        Menu,
    }

    /// <summary>サウンドテストの曲の流し方（スマブラ SP の Sounds と同じ 3 つ）。</summary>
    public enum SoundTestMode
    {
        /// <summary>1 曲をくり返す（前奏の後はループをずっと）。</summary>
        RepeatOne,
        /// <summary>順に流す（前奏とループ 2 回で次の曲へ）。</summary>
        PlayAll,
        /// <summary>ランダムに流す（前奏とループ 2 回で、今と違う曲へ）。</summary>
        Shuffle,
    }

    /// <summary>サウンドテストの効果音 1 つ（音・分類・日本語の名前）。</summary>
    public readonly struct SoundEntry
    {
        public readonly SoundId Id;
        public readonly SoundGroup Group;
        public readonly string NameJa;

        public SoundEntry(SoundId id, SoundGroup group, string nameJa)
        {
            Id = id;
            Group = group;
            NameJa = nameJa;
        }
    }

    /// <summary>
    /// サウンドテスト（L-5。docs/23 6.29）の一覧と決まり。曲は MusicCue（タイトル・選択・ステージの曲）、効果音は SoundId（今は鳴らさない
    /// IntroWhoosh・IntroSlash を除く全部）。表示だけ（試合・保存に触れない）。
    /// </summary>
    public static class SoundTestCatalog
    {
        /// <summary>残り 1 分からのステージの曲の速さ（D-75。GameAudio の _rushMusicSpeed と同じ値）。</summary>
        public const float LastMinuteSpeed = 1.2f;

        /// <summary>順に・ランダムに流すとき、前奏の後にループを何回聞いたら次の曲へ移るか。</summary>
        public const int LoopsBeforeNext = 2;

        /// <summary>今は鳴らさない音（番号だけ残している。サウンドテストに出さない）。</summary>
        public static readonly SoundId[] Retired = { SoundId.IntroWhoosh, SoundId.IntroSlash };

        /// <summary>効果音の一覧（分類の順。分類の中は鳴る場面の近い順）。</summary>
        public static readonly SoundEntry[] Sounds =
        {
            new SoundEntry(SoundId.Swing, SoundGroup.Battle, "攻撃"),
            new SoundEntry(SoundId.Hit, SoundGroup.Battle, "命中"),
            new SoundEntry(SoundId.HeavyHit, SoundGroup.Battle, "強攻撃の命中"),
            new SoundEntry(SoundId.Launch, SoundGroup.Battle, "吹き飛び始め"),
            new SoundEntry(SoundId.Fatal, SoundGroup.Battle, "FATAL"),
            new SoundEntry(SoundId.Charge, SoundGroup.Battle, "撃破技のチャージ"),
            new SoundEntry(SoundId.Guard, SoundGroup.Battle, "ガード"),
            new SoundEntry(SoundId.GuardUp, SoundGroup.Battle, "ガードを構える"),
            new SoundEntry(SoundId.Parry, SoundGroup.Battle, "ジャストガード"),
            new SoundEntry(SoundId.WireCancel, SoundGroup.Battle, "ワイヤーキャンセル"),
            new SoundEntry(SoundId.Bounce, SoundGroup.Battle, "地形への衝突"),
            new SoundEntry(SoundId.Knockout, SoundGroup.Battle, "撃破"),
            new SoundEntry(SoundId.SpecialMove, SoundGroup.Battle, "特殊攻撃"),
            new SoundEntry(SoundId.SuperStart, SoundGroup.Battle, "必殺技"),
            new SoundEntry(SoundId.SkillReady, SoundGroup.Battle, "クールタイムの終了"),

            new SoundEntry(SoundId.Jump, SoundGroup.Movement, "ジャンプ"),
            new SoundEntry(SoundId.WireFire, SoundGroup.Movement, "ワイヤーの発射"),
            new SoundEntry(SoundId.WireAttach, SoundGroup.Movement, "ワイヤーの接続"),
            new SoundEntry(SoundId.JumpPad, SoundGroup.Movement, "ジャンプ台"),
            new SoundEntry(SoundId.Boost, SoundGroup.Movement, "加速リング"),
            new SoundEntry(SoundId.SpeedWind, SoundGroup.Movement, "高速移動の風"),

            new SoundEntry(SoundId.CallMarks, SoundGroup.Match, "始まりの合図 1"),
            new SoundEntry(SoundId.CallReady, SoundGroup.Match, "始まりの合図 2"),
            new SoundEntry(SoundId.CallRise, SoundGroup.Match, "始まりへの高まり"),
            new SoundEntry(SoundId.CallGo, SoundGroup.Match, "始まりの合図 3"),
            new SoundEntry(SoundId.CountdownTick, SoundGroup.Match, "残り10秒"),
            new SoundEntry(SoundId.Finish, SoundGroup.Match, "試合の終了"),
            new SoundEntry(SoundId.Overtime, SoundGroup.Match, "アディショナルタイム"),
            new SoundEntry(SoundId.ComboStep, SoundGroup.Match, "コンボが伸びる"),
            new SoundEntry(SoundId.PraiseGood, SoundGroup.Match, "コンボ終了: GOOD"),
            new SoundEntry(SoundId.PraiseGreat, SoundGroup.Match, "コンボ終了: GREAT"),
            new SoundEntry(SoundId.PraiseExcellent, SoundGroup.Match, "コンボ終了: EXCELLENT"),
            new SoundEntry(SoundId.PraiseWonderful, SoundGroup.Match, "コンボ終了: WONDERFUL"),
            new SoundEntry(SoundId.PraiseLegendary, SoundGroup.Match, "コンボ終了: LEGENDARY"),
            new SoundEntry(SoundId.Respawn, SoundGroup.Match, "復帰"),
            new SoundEntry(SoundId.Appear, SoundGroup.Match, "拠点などが現れる"),
            new SoundEntry(SoundId.CoinPickup, SoundGroup.Match, "コインを拾う"),
            new SoundEntry(SoundId.CoinBig, SoundGroup.Match, "20 枚のコインを拾う"),
            new SoundEntry(SoundId.Bank, SoundGroup.Match, "拠点で確定"),
            new SoundEntry(SoundId.BankNotice, SoundGroup.Match, "拠点の移動の予告"),
            new SoundEntry(SoundId.JackpotAlarm, SoundGroup.Match, "100 枚のコインの予告"),
            new SoundEntry(SoundId.JackpotGet, SoundGroup.Match, "100 枚のコインを取る"),
            new SoundEntry(SoundId.HotAreaNotice, SoundGroup.Match, "ホットエリアの予告"),
            new SoundEntry(SoundId.HotFruit, SoundGroup.Match, "フルーツを取る"),
            new SoundEntry(SoundId.WantedSiren, SoundGroup.Match, "WANTED"),
            new SoundEntry(SoundId.LeadChange, SoundGroup.Match, "首位の交代"),
            new SoundEntry(SoundId.MissionClear, SoundGroup.Match, "ミッション達成"),
            new SoundEntry(SoundId.MissionFail, SoundGroup.Match, "ミッション失敗"),
            new SoundEntry(SoundId.ResultSlam, SoundGroup.Match, "結果: 1 位の札"),
            new SoundEntry(SoundId.ResultRow, SoundGroup.Match, "結果: 順位の札"),
            new SoundEntry(SoundId.ResultStamp, SoundGroup.Match, "結果: 称号の印"),
            new SoundEntry(SoundId.Ping, SoundGroup.Match, "ピン"),

            new SoundEntry(SoundId.MirrorBall, SoundGroup.Characters, "RISK TAKER: ミラーボール"),
            new SoundEntry(SoundId.SafePlace, SoundGroup.Characters, "RISK TAKER: 金庫を置く"),
            new SoundEntry(SoundId.SafeCharge, SoundGroup.Characters, "RISK TAKER: 金庫のチャージ"),
            new SoundEntry(SoundId.SafeGold, SoundGroup.Characters, "RISK TAKER: 金庫 150 枚"),
            new SoundEntry(SoundId.SafeMax, SoundGroup.Characters, "RISK TAKER: 金庫 300 枚"),
            new SoundEntry(SoundId.SafeBreak, SoundGroup.Characters, "RISK TAKER: 金庫が壊れる"),
            new SoundEntry(SoundId.CoinToss, SoundGroup.Characters, "RISK TAKER: コイントス"),
            new SoundEntry(SoundId.ChargeUp, SoundGroup.Characters, "RISK TAKER: オールインの段階"),
            new SoundEntry(SoundId.ChargeMax, SoundGroup.Characters, "RISK TAKER: オールインの虹"),
            new SoundEntry(SoundId.RouletteSpin, SoundGroup.Characters, "RISK TAKER: ルーレットが回る"),
            new SoundEntry(SoundId.RouletteStop, SoundGroup.Characters, "RISK TAKER: ルーレットが止まる"),
            new SoundEntry(SoundId.Gust, SoundGroup.Characters, "STORM RUNNER: 突風"),
            new SoundEntry(SoundId.SkyRocket, SoundGroup.Characters, "STORM RUNNER: 風の帯"),
            new SoundEntry(SoundId.PortalPlace, SoundGroup.Characters, "SPACE TRAVELER: ポータルを置く"),
            new SoundEntry(SoundId.Warp, SoundGroup.Characters, "SPACE TRAVELER: ワープ"),
            new SoundEntry(SoundId.MissileFire, SoundGroup.Characters, "SPACE TRAVELER: ミサイル"),
            new SoundEntry(SoundId.MissileExplode, SoundGroup.Characters, "SPACE TRAVELER: ミサイルの爆発"),
            new SoundEntry(SoundId.CosmicRay, SoundGroup.Characters, "SPACE TRAVELER: コズミックレイ"),
            new SoundEntry(SoundId.ShieldBlock, SoundGroup.Characters, "PASTRY CHEF: ボウルで防ぐ"),
            new SoundEntry(SoundId.Zap, SoundGroup.Characters, "SOLDERER: 感電"),
            new SoundEntry(SoundId.Thunder, SoundGroup.Characters, "SOLDERER: 雷の波動"),
            new SoundEntry(SoundId.Smoke, SoundGroup.Characters, "THIEF: 煙"),
            new SoundEntry(SoundId.Snatch, SoundGroup.Characters, "THIEF: スナッチの弾"),
            new SoundEntry(SoundId.Steal, SoundGroup.Characters, "THIEF: 奪う"),
            new SoundEntry(SoundId.Heist, SoundGroup.Characters, "THIEF: バンクハイスト"),
            new SoundEntry(SoundId.Cannon, SoundGroup.Characters, "JUGGERNAUT: 砲弾"),
            new SoundEntry(SoundId.MineSet, SoundGroup.Characters, "JUGGERNAUT: 地雷"),
            new SoundEntry(SoundId.Jet, SoundGroup.Characters, "JUGGERNAUT: メーデー"),
            new SoundEntry(SoundId.Denied, SoundGroup.Characters, "JUGGERNAUT: 選べない場所"),

            new SoundEntry(SoundId.HazardWarning, SoundGroup.Stages, "危険の予告"),
            new SoundEntry(SoundId.BlizzardWarning, SoundGroup.Stages, "吹雪の予告"),
            new SoundEntry(SoundId.Freeze, SoundGroup.Stages, "凍る"),
            new SoundEntry(SoundId.Geyser, SoundGroup.Stages, "間欠泉"),
            new SoundEntry(SoundId.Splash, SoundGroup.Stages, "水に飛び込む"),
            new SoundEntry(SoundId.Drown, SoundGroup.Stages, "溺れる"),
            new SoundEntry(SoundId.FloodRoar, SoundGroup.Stages, "放流"),
            new SoundEntry(SoundId.Grab, SoundGroup.Stages, "悪魔の手"),
            new SoundEntry(SoundId.Vortex, SoundGroup.Stages, "牢屋へ吸い込まれる"),
            new SoundEntry(SoundId.WispChime, SoundGroup.Stages, "鬼火の輪"),
            new SoundEntry(SoundId.Alarm, SoundGroup.Stages, "赤外線"),
            new SoundEntry(SoundId.Pitch, SoundGroup.Stages, "ピッチャーマシン"),
            new SoundEntry(SoundId.AnimalNotice, SoundGroup.Stages, "動物の出現"),
            new SoundEntry(SoundId.BambooClack, SoundGroup.Stages, "鹿威し"),
            new SoundEntry(SoundId.KoiSplash, SoundGroup.Stages, "鯉が跳ねる"),
            new SoundEntry(SoundId.DummyHit, SoundGroup.Stages, "木人を打つ"),
            new SoundEntry(SoundId.DummyBreak, SoundGroup.Stages, "木人が折れる"),
            new SoundEntry(SoundId.DummyRepair, SoundGroup.Stages, "木人が直る"),

            new SoundEntry(SoundId.ItemPickup, SoundGroup.Items, "アイテムを拾う"),
            new SoundEntry(SoundId.ItemUse, SoundGroup.Items, "アイテムを使う"),
            new SoundEntry(SoundId.ItemDiscard, SoundGroup.Items, "アイテムを捨てる"),
            new SoundEntry(SoundId.ItemSlash, SoundGroup.Items, "刀を振る"),

            new SoundEntry(SoundId.UiMove, SoundGroup.Menu, "カーソル"),
            new SoundEntry(SoundId.UiConfirm, SoundGroup.Menu, "決定"),
            new SoundEntry(SoundId.UiTitleStart, SoundGroup.Menu, "タイトルの決定"),
            new SoundEntry(SoundId.UiCharacterDecide, SoundGroup.Menu, "キャラクターの決定"),
            new SoundEntry(SoundId.UiWhoosh, SoundGroup.Menu, "画面を進む"),
            new SoundEntry(SoundId.UiWhooshBack, SoundGroup.Menu, "画面を戻る"),
            new SoundEntry(SoundId.UiCascade, SoundGroup.Menu, "モードの決定"),
            new SoundEntry(SoundId.UiCascadeBack, SoundGroup.Menu, "モードから戻る"),
            new SoundEntry(SoundId.UiGateClose, SoundGroup.Menu, "試合へ: 扉が閉じる"),
            new SoundEntry(SoundId.UiGateOpen, SoundGroup.Menu, "試合へ: 扉が開く"),
            new SoundEntry(SoundId.UiPause, SoundGroup.Menu, "一時停止"),
            new SoundEntry(SoundId.UiRefused, SoundGroup.Menu, "決定できない"),
            new SoundEntry(SoundId.TitleRush, SoundGroup.Menu, "タイトル: 文字がそろい、ワイヤーが走る"),
            new SoundEntry(SoundId.TitleConnect, SoundGroup.Menu, "タイトル: アンカーにつながる"),
            new SoundEntry(SoundId.ChatBlip, SoundGroup.Menu, "定型文"),
            new SoundEntry(SoundId.EmotePop, SoundGroup.Menu, "エモート"),
            new SoundEntry(SoundId.AchievementUnlock, SoundGroup.Menu, "実績・報酬"),
        };

        /// <summary>分類の名前（英語は大文字）。</summary>
        public static string GroupName(SoundGroup group, bool japanese)
        {
            switch (group)
            {
                case SoundGroup.Battle:
                    return japanese ? "戦闘" : "BATTLE";
                case SoundGroup.Movement:
                    return japanese ? "移動とワイヤー" : "MOVEMENT";
                case SoundGroup.Match:
                    return japanese ? "試合" : "MATCH";
                case SoundGroup.Characters:
                    return japanese ? "キャラクター" : "CHARACTERS";
                case SoundGroup.Stages:
                    return japanese ? "ステージ" : "STAGES";
                case SoundGroup.Items:
                    return japanese ? "アイテム" : "ITEMS";
                default:
                    return japanese ? "メニュー" : "MENU";
            }
        }

        /// <summary>流し方の名前。</summary>
        public static string ModeName(SoundTestMode mode, bool japanese)
        {
            switch (mode)
            {
                case SoundTestMode.PlayAll:
                    return japanese ? "連続再生" : "PLAY ALL";
                case SoundTestMode.Shuffle:
                    return japanese ? "シャッフル" : "SHUFFLE";
                default:
                    return japanese ? "1曲リピート" : "REPEAT ONE";
            }
        }

        /// <summary>効果音の英語の名前（"WireFire" → "WIRE FIRE"。頭の "Ui" は "MENU"）。</summary>
        public static string NameEn(SoundId id)
        {
            string raw = id.ToString();
            var text = new StringBuilder();
            if (raw.StartsWith("Ui", StringComparison.Ordinal) && raw.Length > 2 && char.IsUpper(raw[2]))
            {
                text.Append("MENU");
                raw = raw.Substring(2);
            }
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (char.IsUpper(c) && text.Length > 0)
                {
                    text.Append(' ');
                }
                text.Append(char.ToUpperInvariant(c));
            }
            return text.ToString();
        }

        /// <summary>効果音の一覧での項目（なければ false）。</summary>
        public static bool TryFind(SoundId id, out SoundEntry entry)
        {
            foreach (SoundEntry sound in Sounds)
            {
                if (sound.Id == id)
                {
                    entry = sound;
                    return true;
                }
            }
            entry = default;
            return false;
        }

        /// <summary>秒を「分:秒」に（負なら 0:00）。</summary>
        public static string Clock(double seconds)
        {
            int total = seconds > 0 ? (int)Math.Floor(seconds) : 0;
            return string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", total / 60, total % 60);
        }

        /// <summary>サンプルの数を秒に（周波数が 0 以下なら 0）。</summary>
        public static double Seconds(int samples, int frequency)
        {
            return frequency > 0 && samples > 0 ? (double)samples / frequency : 0;
        }

        /// <summary>
        /// 次に流す曲の番号（count 曲の中で今は current）。1 曲リピートは今の曲、順には次（最後の次は最初）、シャッフルは今と違う曲
        /// （1 曲しかなければ同じ曲）。random はシャッフルだけが使う。
        /// </summary>
        public static int NextTrack(int current, int count, SoundTestMode mode, Random random)
        {
            if (count <= 0)
            {
                return -1;
            }
            if (current < 0 || current >= count)
            {
                return 0;
            }
            switch (mode)
            {
                case SoundTestMode.PlayAll:
                    return (current + 1) % count;
                case SoundTestMode.Shuffle:
                {
                    if (count == 1)
                    {
                        return current;
                    }
                    int pick = (random ?? new Random()).Next(count - 1);
                    return pick >= current ? pick + 1 : pick;
                }
                default:
                    return current;
            }
        }

        /// <summary>
        /// 鳴っている位置 position（曲の中のサンプル）が、前回の位置 previous からループの始まりへ戻ったか（ループを 1 回聞き終えたか）。
        /// 位置は前奏の後はループの区間の中だけを動くので、前回より小さくなったら戻ったとみなす（loopLength の半分より大きく下がったときだけ。
        /// 計算の誤差で少し戻ったのを数えない）。
        /// </summary>
        public static bool Wrapped(int previous, int position, int loopLength)
        {
            return previous >= 0 && position >= 0 && loopLength > 0 && previous - position > loopLength / 2;
        }

        /// <summary>分類ごとの効果音の数（テスト用）。</summary>
        public static Dictionary<SoundGroup, int> CountByGroup()
        {
            var counts = new Dictionary<SoundGroup, int>();
            foreach (SoundEntry sound in Sounds)
            {
                counts.TryGetValue(sound.Group, out int count);
                counts[sound.Group] = count + 1;
            }
            return counts;
        }
    }
}
