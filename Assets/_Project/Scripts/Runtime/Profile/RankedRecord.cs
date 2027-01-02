using System;
using System.Collections.Generic;
using Airerage.Core.Match;

namespace Airerage.Runtime.Profile
{
    /// <summary>ランク戦の 1 人のレートと、このシーズンの試合の数（ロビーと試合の開始のメッセージで送る。O-3。docs/23 6.25）。</summary>
    public readonly struct RankInfo : IEquatable<RankInfo>
    {
        /// <summary>レート（0 なら、まだ届いていない）。</summary>
        public readonly ushort Rating;

        /// <summary>このシーズンの試合の数（始めの 10 試合は大きく動く。RatingRules.PlacementMatches）。</summary>
        public readonly ushort Matches;

        public RankInfo(int rating, int matches)
        {
            Rating = (ushort)(rating <= 0 ? 0 : RatingRules.Clamp(rating));
            Matches = (ushort)Math.Max(0, Math.Min(ushort.MaxValue, matches));
        }

        public bool Known => Rating != 0;

        /// <summary>計算に使うレート（届いていなければ初めの値）。</summary>
        public int RatingOrInitial => Known ? Rating : RatingRules.Initial;

        public RankStep Step => RatingRules.StepOf(RatingOrInitial);

        public bool Equals(RankInfo other)
        {
            return Rating == other.Rating && Matches == other.Matches;
        }

        public override bool Equals(object obj)
        {
            return obj is RankInfo other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Rating << 16 | Matches;
        }

        public override string ToString()
        {
            return Known ? $"{Rating} RP ({Matches})" : "-";
        }
    }

    /// <summary>
    /// 自分のランク戦の成績（PlayerProfile.Ranked。今のシーズンと、前のシーズンの結果）。レートの正本はこの PC のプロフィールで、ランキングの表には
    /// 写しを送る（友達の間のゲームなので、サーバーで確かめない。docs/23 6.25）。
    /// </summary>
    [Serializable]
    public sealed class RankedRecord
    {
        /// <summary>このシーズンの番号（RatingRules.SeasonOf。0 ならまだ遊んでいない）。</summary>
        public int Season;

        public int Rating = RatingRules.Initial;
        public int Matches;
        public int Wins;

        /// <summary>このシーズンでいちばん高かったレート。</summary>
        public int Best = RatingRules.Initial;

        /// <summary>前に遊んだシーズンの番号と、終わりのレート・いちばん高かったレート・試合の数（なければ 0）。</summary>
        public int LastSeason;
        public int LastRating;
        public int LastBest;
        public int LastMatches;

        /// <summary>ランキングの表にまだ送っていないか。</summary>
        public bool Unsent;

        /// <summary>最後のランク戦で使ったキャラクター（CharacterConfigAsset の名前。表の行に出す）。</summary>
        public string Character = string.Empty;

        /// <summary>
        /// 今しているランク戦の、最下位だったときの増減と、その試合をしているゲームの印（空なら試合をしていない）。ゲームを途中で終えたら、
        /// 次に開いたときにこの分を下げる（RankedStore.Current）。
        /// </summary>
        public int PendingDelta;
        public string PendingOwner = string.Empty;

        public RankInfo Info => new RankInfo(Rating, Matches);

        /// <summary>読み込んだ値を、使える値に直す。</summary>
        public void Normalize()
        {
            Season = Math.Max(0, Season);
            Rating = Rating <= 0 ? RatingRules.Initial : RatingRules.Clamp(Rating);
            Matches = Math.Max(0, Matches);
            Wins = Math.Max(0, Math.Min(Wins, Matches));
            Best = Math.Max(Rating, RatingRules.Clamp(Best));
            LastSeason = Math.Max(0, LastSeason);
            LastMatches = Math.Max(0, LastMatches);
            Character = Character ?? string.Empty;
            PendingOwner = PendingOwner ?? string.Empty;
        }

        /// <summary>1 試合の結果を足す。</summary>
        public void Apply(int delta, bool won)
        {
            Rating = RatingRules.Clamp(Rating + delta);
            Matches++;
            Wins += won ? 1 : 0;
            Best = Math.Max(Best, Rating);
            Unsent = true;
            PendingDelta = 0;
            PendingOwner = string.Empty;
        }

        /// <summary>シーズンを season まで進める（前のシーズンの結果を控え、レートを初めの値へ半分寄せる）。進めたら true。</summary>
        public bool AdvanceTo(int season)
        {
            if (Season == 0)
            {
                Season = season;
                return true;
            }
            if (season <= Season)
            {
                // PC の時計が戻っていても、シーズンは戻さない。
                return false;
            }
            if (Matches > 0)
            {
                LastSeason = Season;
                LastRating = Rating;
                LastBest = Best;
                LastMatches = Matches;
            }
            // 何シーズンも空いていたら、その数だけ寄せる（8 回でほぼ初めの値）。
            for (int i = 0; i < Math.Min(8, season - Season); i++)
            {
                Rating = RatingRules.SoftReset(Rating);
            }
            Season = season;
            Matches = 0;
            Wins = 0;
            Best = Rating;
            Unsent = false;
            return true;
        }
    }

    /// <summary>1 試合のランク戦の結果（ホストが確定した順位から、全員が同じ計算をする。OnlineSession.RankedResult）。</summary>
    public sealed class RankedOutcome
    {
        /// <summary>試合の番号（OnlineSession.MatchNumber）。</summary>
        public int Match;

        /// <summary>レートを動かすか（ホストが、途中でずれを見つけた試合・始まる前に終わった試合は動かさない）。</summary>
        public bool Valid;

        /// <summary>プレイヤーごとの順位（1 から。途中で抜けた人はいちばん下）。</summary>
        public int[] Places = Array.Empty<int>();

        /// <summary>プレイヤーごとの、試合の前のレートと、増減。</summary>
        public int[] Before = Array.Empty<int>();
        public int[] Deltas = Array.Empty<int>();

        /// <summary>始めのレート ranks と順位 places から、増減を計算する。</summary>
        public static RankedOutcome Of(int match, IReadOnlyList<RankInfo> ranks, IReadOnlyList<int> places, bool valid)
        {
            int count = ranks.Count;
            var before = new int[count];
            var matches = new int[count];
            var copied = new int[count];
            for (int p = 0; p < count; p++)
            {
                before[p] = ranks[p].RatingOrInitial;
                matches[p] = ranks[p].Matches;
                copied[p] = places != null && p < places.Count ? places[p] : 1;
            }
            return new RankedOutcome
            {
                Match = match,
                Valid = valid,
                Places = copied,
                Before = before,
                Deltas = valid ? RatingRules.Deltas(before, matches, copied) : new int[count],
            };
        }

        /// <summary>プレイヤー player が最下位で終わったときの増減（途中でやめた人の分）。ほかの人どうしは引き分けにして計算する。</summary>
        public static int LossOf(IReadOnlyList<RankInfo> ranks, int player)
        {
            var places = new int[ranks.Count];
            for (int p = 0; p < places.Length; p++)
            {
                places[p] = p == player ? 2 : 1;
            }
            return Of(0, ranks, places, true).Deltas[player];
        }
    }

    /// <summary>ランク戦の成績の読み書き（プロフィールのファイル）。</summary>
    public static class RankedStore
    {
        // このゲームが動いている間の印（途中でやめた試合が、自分のものか、前に動かしたゲームのものかを見分ける）。
        private static readonly string Owner = Guid.NewGuid().ToString("N");

        /// <summary>
        /// 今の成績: 前に動かしたゲームが試合の途中で終わっていたら最下位として下げ、シーズンが替わっていたら進める。変わったら保存する。
        /// </summary>
        public static RankedRecord Current(ProfileStore store, DateTime utcNow)
        {
            return Settle(store, utcNow, Owner);
        }

        /// <summary>Current の決まり（owner は今のゲームの印。テスト用）。</summary>
        public static RankedRecord Settle(ProfileStore store, DateTime utcNow, string owner)
        {
            RankedRecord record = store.Load().Ranked;
            bool leftMatch = record.PendingOwner.Length > 0 && record.PendingOwner != owner;
            int season = RatingRules.SeasonOf(utcNow);
            if (!leftMatch && record.Season >= season)
            {
                return record;
            }
            store.Update(profile =>
            {
                record = profile.Ranked;
                if (record.PendingOwner.Length > 0 && record.PendingOwner != owner)
                {
                    record.Apply(record.PendingDelta, false);
                }
                record.AdvanceTo(season);
            });
            return record;
        }

        /// <summary>ランク戦が始まった（途中でゲームを終えたら loss だけ下げるように控える）。</summary>
        public static void Begin(ProfileStore store, int loss, string character)
        {
            store.Update(profile =>
            {
                profile.Ranked.PendingDelta = Math.Min(0, loss);
                profile.Ranked.PendingOwner = Owner;
                profile.Ranked.Character = character ?? string.Empty;
            });
        }

        /// <summary>ランク戦の結果 delta（勝ったか won）を足す。</summary>
        public static RankedRecord Finish(ProfileStore store, int delta, bool won)
        {
            RankedRecord record = null;
            store.Update(profile =>
            {
                record = profile.Ranked;
                record.Apply(delta, won);
            });
            return record;
        }

        /// <summary>レートを動かさずに終わった（ホストが抜けた・通信が途切れて戻れなかった・無効になった試合）。</summary>
        public static void Cancel(ProfileStore store)
        {
            store.Update(profile =>
            {
                profile.Ranked.PendingDelta = 0;
                profile.Ranked.PendingOwner = string.Empty;
            });
        }

        /// <summary>途中でやめた（EXIT・メニューへ戻る）: 控えていた分だけ、すぐに下げる。</summary>
        public static RankedRecord Forfeit(ProfileStore store)
        {
            RankedRecord record = null;
            store.Update(profile =>
            {
                record = profile.Ranked;
                if (record.PendingOwner.Length > 0)
                {
                    record.Apply(record.PendingDelta, false);
                }
            });
            return record;
        }
    }

    /// <summary>ランク戦の読み取り口（OnlineRunner。試合の画面の表示が使う）。</summary>
    public interface IRankedFeed
    {
        /// <summary>今の試合がランク戦か。</summary>
        bool RankedMatch { get; }

        /// <summary>プレイヤー index の試合の前のレート（ランク戦でなければ Known が false）。</summary>
        RankInfo RankOf(int index);

        /// <summary>結果（まだ決まっていなければ null）。</summary>
        RankedOutcome RankedOutcome { get; }

        /// <summary>この PC の人の番号（観戦なら -1）。</summary>
        int RankedLocalPlayer { get; }
    }
}
