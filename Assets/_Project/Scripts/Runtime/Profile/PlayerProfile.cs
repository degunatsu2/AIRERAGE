using System;
using System.Collections.Generic;

namespace Airerage.Runtime.Profile
{
    /// <summary>
    /// プレイヤーのプロフィール（docs/23 T10-3。D-106【仮】: 初めは PC の中のファイル）。後の項目の置き場所:
    /// ポイントと持ち物（L-4 のショップ・V-14 の色違い・L-2 の札の模様・L-5 の曲）、タイムアタックの自己ベスト（M-4。T10-8）、戦績（U-4。T10-15）。
    /// 実績（L-1）・札の称号と模様（L-2）は T10-27 で足した。熟練度（L-3）は戦績から毎回計算するので、保存する項目はない
    /// （JsonUtility は知らない項目を飛ばし、ない項目は初めの値で読むので、足しても前のファイルを読める）。
    /// - 試合の結果には一切関わらない（シミュレーションは読まない。版の指紋 BuildFingerprint にも入れない）。
    /// - 値を変えるのはこのクラスのメソッドだけ（ポイントが負になる・同じ物を 2 回持つ、を防ぐ）。保存は ProfileStore。
    /// </summary>
    [Serializable]
    public sealed class PlayerProfile
    {
        /// <summary>この版のビルドが書く形式。項目を足すだけなら上げない（上げるのは意味を変えるときだけ。ProfileStore.Migrate）。</summary>
        public const int CurrentVersion = 1;

        /// <summary>ファイルの形式。</summary>
        public int Version = CurrentVersion;

        /// <summary>作った日時（UTC、ISO 8601。表示だけに使う）。</summary>
        public string Created = string.Empty;

        /// <summary>ポイント（L-4。ミッションの報酬でもらい、ショップで使う。0 以上）。</summary>
        public int Points;

        /// <summary>持っているコレクションの鍵（L-4・V-14・L-2・L-5。"color.storm.2" のような文字。重なりなし）。</summary>
        public List<string> Owned = new List<string>();

        /// <summary>タイムアタックの自己ベスト（M-4。ステージ・キャラクター・コインの配置の組ごとに 1 件。RecordTimeAttack で変える）。</summary>
        public List<TimeAttackRecord> TimeAttack = new List<TimeAttackRecord>();

        /// <summary>自分の戦績（U-4。通算・試合の種類ごと・キャラクターごと・最近の試合・称号。CareerRecord.Record で足す）。</summary>
        public CareerRecord Career = new CareerRecord();

        /// <summary>達成した実績（L-1。達成した順。ProfileRewards.Refresh で足す。docs/23 6.27）。</summary>
        public List<AchievementUnlock> Achievements = new List<AchievementUnlock>();

        /// <summary>札に出す称号（L-2。CardCatalog の鍵。空なら称号なし。持っている物だけ選べる）。</summary>
        public string Title = string.Empty;

        /// <summary>札の模様（L-2。CardCatalog の鍵。空か持っていなければ無地）。</summary>
        public string Pattern = string.Empty;

        /// <summary>出ている日替わりのミッション（L-4。DailyMissions。いつも 3 つ）。</summary>
        public List<MissionSlot> Missions = new List<MissionSlot>();

        /// <summary>ミッションを最後に入れ替えた日（DailyMissions.DayOf）。</summary>
        public string MissionDay = string.Empty;

        /// <summary>ミッションを最後に引き直した日（1 日 1 回）。</summary>
        public string RerollDay = string.Empty;

        /// <summary>引き直した回数（次のミッションを選ぶ種に使う）。</summary>
        public int Rerolls;

        /// <summary>タイトルとメニューで流すステージの曲（L-4 のショップ。ステージのシーンの名前。空ならいつものタイトルの曲）。</summary>
        public string MenuMusic = string.Empty;

        /// <summary>キャラクターごとに最後に選んだ色違い（V-14。キャラクター選択で選ぶ。ChooseColor で変える）。</summary>
        public List<ColorChoice> Colors = new List<ColorChoice>();

        /// <summary>ネットワークのランキングに送った値（M-4・O-3。docs/23 6.25。表ごとに 1 件。MarkRankingSent で変える）。</summary>
        public List<RankingSent> RankingSent = new List<RankingSent>();

        /// <summary>送ったときのサービスのプレイヤーの番号（別の番号でサインインしたら、送り直す）。</summary>
        public string RankingPlayer = string.Empty;

        /// <summary>ランク戦の成績（O-3。docs/23 6.25。RankedStore で変える）。</summary>
        public RankedRecord Ranked = new RankedRecord();

        /// <summary>この版より新しいビルドが書いたファイルだった（知らない項目を消さないように、保存しない。ProfileStore.Save）。</summary>
        [NonSerialized] public bool FromNewerVersion;

        /// <summary>key を持っているか。</summary>
        public bool Owns(string key)
        {
            return !string.IsNullOrEmpty(key) && Owned.Contains(key);
        }

        /// <summary>key をもらう（ミッションの報酬や初めから持っている物）。持っていたら false。</summary>
        public bool Grant(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("持ち物の鍵が空です", nameof(key));
            }
            if (Owned.Contains(key))
            {
                return false;
            }
            Owned.Add(key);
            return true;
        }

        /// <summary>ポイントを足す（amount は 0 以上。上限は int の最大で止める）。</summary>
        public void AddPoints(int amount)
        {
            if (amount < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), amount, "足すポイントが負です（使うときは TrySpend）");
            }
            Points = amount > int.MaxValue - Points ? int.MaxValue : Points + amount;
        }

        /// <summary>
        /// ポイント cost で key と交換する（ショップ）。ポイントが足りない・もう持っている・値がおかしいときは何も変えずに false。
        /// </summary>
        public bool TrySpend(int cost, string key)
        {
            if (cost < 0 || string.IsNullOrEmpty(key) || Owned.Contains(key) || Points < cost)
            {
                return false;
            }
            Points -= cost;
            Owned.Add(key);
            return true;
        }

        /// <summary>実績 key を達成しているか。</summary>
        public bool HasAchievement(string key)
        {
            return !string.IsNullOrEmpty(key) && Achievements.Exists(a => string.Equals(a.Key, key, StringComparison.Ordinal));
        }

        /// <summary>実績 key を達成したと記録する（もう達成していたら false）。報酬は ProfileRewards が渡す。</summary>
        public bool Unlock(string key, DateTime utcNow)
        {
            if (string.IsNullOrEmpty(key))
            {
                throw new ArgumentException("実績の鍵が空です", nameof(key));
            }
            if (HasAchievement(key))
            {
                return false;
            }
            Achievements.Add(new AchievementUnlock
            {
                Key = key,
                Date = utcNow.ToUniversalTime().ToString("o", System.Globalization.CultureInfo.InvariantCulture),
            });
            return true;
        }

        /// <summary>見ていない（NEW の）実績の数。</summary>
        public int UnseenAchievements => Achievements.FindAll(a => !a.Seen).Count;

        /// <summary>実績 key を見たことにする（見ていなかったら true）。</summary>
        public bool MarkSeen(string key)
        {
            AchievementUnlock unlock = Achievements.Find(a => string.Equals(a.Key, key, StringComparison.Ordinal));
            if (unlock == null || unlock.Seen)
            {
                return false;
            }
            unlock.Seen = true;
            return true;
        }

        /// <summary>札の称号を key にする（空は称号なし）。持っていない称号は選べない（false）。</summary>
        public bool ChooseTitle(string key)
        {
            key = key ?? string.Empty;
            if (key.Length > 0 && !Owns(key))
            {
                return false;
            }
            Title = key;
            return true;
        }

        /// <summary>札の模様を key にする（無地はいつでも選べる）。持っていない模様は選べない（false）。</summary>
        public bool ChoosePattern(string key)
        {
            key = key ?? string.Empty;
            if (key.Length > 0 && key != CardCatalog.PlainPattern && !Owns(key))
            {
                return false;
            }
            Pattern = key == CardCatalog.PlainPattern ? string.Empty : key;
            return true;
        }

        /// <summary>
        /// タイトルとメニューの曲をステージ stageScene の曲にする（空はいつものタイトルの曲）。ショップで交換していない曲は選べない（false）。
        /// </summary>
        public bool ChooseMenuMusic(string stageScene)
        {
            stageScene = stageScene ?? string.Empty;
            if (stageScene.Length > 0 && !Owns(ShopCatalog.MusicKey(stageScene)))
            {
                return false;
            }
            MenuMusic = stageScene;
            return true;
        }

        /// <summary>キャラクター character（アセットの名前）に最後に選んだ色違い（選んでいない・今は使えない色なら 0）。</summary>
        public int ColorOf(string character)
        {
            ColorChoice found = Colors.Find(choice => string.Equals(choice.Character, character, StringComparison.Ordinal));
            if (found == null || !Airerage.Runtime.Presentation.CharacterPalettes.Owns(this, character, found.Palette))
            {
                return 0;
            }
            return found.Palette;
        }

        /// <summary>キャラクター character の色違いを palette にする（使えない色なら何も変えずに false。0 は記録を消す）。</summary>
        public bool ChooseColor(string character, int palette)
        {
            if (string.IsNullOrEmpty(character) || !Airerage.Runtime.Presentation.CharacterPalettes.Owns(this, character, palette))
            {
                return false;
            }
            Colors.RemoveAll(choice => string.Equals(choice.Character, character, StringComparison.Ordinal));
            if (palette != 0)
            {
                Colors.Add(new ColorChoice { Character = character, Palette = palette });
            }
            return true;
        }

        /// <summary>ステージ stage・キャラクター character の自己ベスト（なければ null。複製を返す）。</summary>
        public TimeAttackRecord BestTime(string stage, string character)
        {
            TimeAttackRecord found = TimeAttack.Find(record => record.SameCourse(stage, character, TimeAttackRecord.CurrentCourse));
            return found?.Clone();
        }

        /// <summary>ステージ stage の、どのキャラクターも含めたいちばん速い記録（なければ null。複製を返す）。</summary>
        public TimeAttackRecord BestTimeOfStage(string stage)
        {
            TimeAttackRecord best = null;
            foreach (TimeAttackRecord record in TimeAttack)
            {
                if (record.IsCurrent && string.Equals(record.Stage, stage, StringComparison.Ordinal) && (best == null || record.Ticks < best.Ticks))
                {
                    best = record;
                }
            }
            return best?.Clone();
        }

        /// <summary>
        /// タイムアタックの結果を記録する。同じ組の自己ベストより速ければ（初めてなら）入れ替えて true（自己ベストの更新）。同じか遅ければ何も
        /// 変えずに false。値がおかしい結果（時間が 1 未満・組が空）は記録しない。
        /// </summary>
        public bool RecordTimeAttack(TimeAttackRecord run)
        {
            if (run == null || run.Ticks <= 0 || string.IsNullOrEmpty(run.Stage) || string.IsNullOrEmpty(run.Character))
            {
                return false;
            }
            int index = TimeAttack.FindIndex(record => record.SameCourse(run.Stage, run.Character, run.Course));
            if (index >= 0 && TimeAttack[index].Ticks <= run.Ticks)
            {
                return false;
            }
            TimeAttackRecord copy = run.Clone();
            if (index >= 0)
            {
                TimeAttack[index] = copy;
            }
            else
            {
                TimeAttack.Add(copy);
            }
            return true;
        }

        /// <summary>表 board に、番号 playerId の人として送った値（送っていなければ null）。</summary>
        public int? SentScore(string playerId, string board)
        {
            if (string.IsNullOrEmpty(playerId) || !string.Equals(RankingPlayer, playerId, StringComparison.Ordinal))
            {
                return null;
            }
            RankingSent found = RankingSent.Find(sent => string.Equals(sent.Board, board, StringComparison.Ordinal));
            return found != null ? found.Score : (int?)null;
        }

        /// <summary>表 board に値 score を送った（番号が変わっていたら、前の番号の控えは捨てる）。</summary>
        public void MarkRankingSent(string playerId, string board, int score)
        {
            if (string.IsNullOrEmpty(playerId) || string.IsNullOrEmpty(board))
            {
                return;
            }
            if (!string.Equals(RankingPlayer, playerId, StringComparison.Ordinal))
            {
                RankingPlayer = playerId;
                RankingSent.Clear();
            }
            RankingSent.RemoveAll(sent => string.Equals(sent.Board, board, StringComparison.Ordinal));
            RankingSent.Add(new RankingSent { Board = board, Score = score });
        }

        /// <summary>読み込んだ値を正す（null の一覧・負のポイント・重なった持ち物。ファイルを手で書き換えられても壊れないように）。</summary>
        internal void Normalize()
        {
            Created = Created ?? string.Empty;
            Career = Career ?? new CareerRecord();
            Career.Normalize();
            if (Points < 0)
            {
                Points = 0;
            }
            if (Owned == null)
            {
                Owned = new List<string>();
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            Owned.RemoveAll(key => string.IsNullOrEmpty(key) || !seen.Add(key));
            // 実績: 鍵のない記録・同じ実績の 2 件目を外す。札: 持っていない称号と模様は外す。
            Achievements = Achievements ?? new List<AchievementUnlock>();
            var unlocked = new HashSet<string>(StringComparer.Ordinal);
            Achievements.RemoveAll(a => a == null || string.IsNullOrEmpty(a.Key) || !unlocked.Add(a.Key));
            foreach (AchievementUnlock unlock in Achievements)
            {
                unlock.Date = unlock.Date ?? string.Empty;
            }
            Title = Title ?? string.Empty;
            Pattern = Pattern ?? string.Empty;
            if (Title.Length > 0 && !Owns(Title))
            {
                Title = string.Empty;
            }
            if (Pattern.Length > 0 && !Owns(Pattern))
            {
                Pattern = string.Empty;
            }
            // 日替わりのミッション: 壊れた枠は DailyMissions.Refresh が作り直す。交換していない曲は選べない。
            Missions = Missions ?? new List<MissionSlot>();
            foreach (MissionSlot slot in Missions)
            {
                if (slot != null)
                {
                    slot.Key = slot.Key ?? string.Empty;
                    slot.Character = slot.Character ?? string.Empty;
                    slot.Day = slot.Day ?? string.Empty;
                    slot.Progress = Math.Max(0, slot.Progress);
                }
            }
            MissionDay = MissionDay ?? string.Empty;
            RerollDay = RerollDay ?? string.Empty;
            Rerolls = Math.Max(0, Rerolls);
            MenuMusic = MenuMusic ?? string.Empty;
            if (MenuMusic.Length > 0 && !Owns(ShopCatalog.MusicKey(MenuMusic)))
            {
                MenuMusic = string.Empty;
            }
            // 色違い: 空・同じキャラクターの 2 件目・使えない色を外す。
            Colors = Colors ?? new List<ColorChoice>();
            var colored = new HashSet<string>(StringComparer.Ordinal);
            Colors.RemoveAll(choice => choice == null || string.IsNullOrEmpty(choice.Character) || !colored.Add(choice.Character)
                || choice.Palette == 0 || !Airerage.Runtime.Presentation.CharacterPalettes.Owns(this, choice.Character, choice.Palette));
            RankingPlayer = RankingPlayer ?? string.Empty;
            Ranked = Ranked ?? new RankedRecord();
            Ranked.Normalize();
            RankingSent = RankingSent ?? new List<RankingSent>();
            var boards = new HashSet<string>(StringComparer.Ordinal);
            RankingSent.RemoveAll(sent => sent == null || string.IsNullOrEmpty(sent.Board) || !boards.Add(sent.Board));
            // タイムアタックの記録: 値のおかしい記録を外し、同じ組が 2 件あれば速い方だけ残す。
            if (TimeAttack == null)
            {
                TimeAttack = new List<TimeAttackRecord>();
            }
            TimeAttack.RemoveAll(record => record == null || record.Ticks <= 0 || string.IsNullOrEmpty(record.Stage)
                || string.IsNullOrEmpty(record.Character));
            var best = new List<TimeAttackRecord>();
            foreach (TimeAttackRecord record in TimeAttack)
            {
                record.Splits = record.Splits ?? new int[0];
                record.Date = record.Date ?? string.Empty;
                record.Build = record.Build ?? string.Empty;
                int index = best.FindIndex(other => other.SameCourse(record.Stage, record.Character, record.Course));
                if (index < 0)
                {
                    best.Add(record);
                }
                else if (record.Ticks < best[index].Ticks)
                {
                    best[index] = record;
                }
            }
            TimeAttack = best;
        }
    }

    /// <summary>キャラクターごとの色違いの選択（V-14）。</summary>
    [Serializable]
    public sealed class ColorChoice
    {
        /// <summary>キャラクター（CharacterConfigAsset の名前）。</summary>
        public string Character = string.Empty;

        /// <summary>色違いの番号（CharacterPalettes。1〜5）。</summary>
        public int Palette;
    }
}
