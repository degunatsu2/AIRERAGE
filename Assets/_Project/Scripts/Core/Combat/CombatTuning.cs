using System;
using Airerage.Core.Common;
using Airerage.Core.Skills;

namespace Airerage.Core.Combat
{
    /// <summary>長押しの技で、判定や動きを出す押し方（AttackData.ChargedFromTicks）。</summary>
    public enum ChargeFilter : byte
    {
        /// <summary>どちらでも出す。</summary>
        Any,

        /// <summary>短く押したときだけ。</summary>
        Tapped,

        /// <summary>長押ししたときだけ。</summary>
        Charged,
    }

    /// <summary>
    /// 攻撃の判定1つ（docs/01_game_design.md 6.4）。攻撃を始めてから StartTick ティック目から ActiveTicks ティックの間だけ出る、
    /// 軸平行の箱（D-37。AngleDeg で傾けられる）。1つの攻撃に複数持てる（二段技）。同じ判定は同じ相手に1回だけ当たる。
    /// 位置と吹き飛びの X は、攻撃した側の向いている方向を正とする。
    /// </summary>
    [Serializable]
    public sealed class AttackHit
    {
        /// <summary>判定が出始めるティック（攻撃を始めたティックが 0）。</summary>
        public int StartTick = 5;

        /// <summary>判定が出ている長さ（ティック）。</summary>
        public int ActiveTicks = 3;

        /// <summary>出始めたら、技が終わるまで出し続ける（走り続ける地上技の体の判定。ActiveTicks は使わない）。</summary>
        public bool UntilEnd;

        /// <summary>判定の箱の、キャラクターの中心からの位置（m）。</summary>
        public float OffsetX = 0.9f;
        public float OffsetY;

        /// <summary>判定の箱の半分の大きさ（m）。</summary>
        public float HalfWidth = 0.6f;
        public float HalfHeight = 0.6f;

        /// <summary>
        /// 威力（ダメージ）。HP はなく（D-23）、コンボが終わるとそのまま同じ枚数のコインになる（MatchRules.DamageRewardPercent。
        /// 威力とコインは等価。ユーザーの要望、2026-10-22）。コンボの表示にも使う。
        /// </summary>
        public int Damage = 2;

        /// <summary>
        /// 当てたときに、当てた側が得るゲージ（0.1% 単位。技（判定）ごとに決める。ユーザーの要望、2026-10-22）。ふつうのガードを
        /// されたら CombatTuning.GaugeGuardedPercent の割合だけ得る。必殺技の判定は 0（必殺技ではたまらない）。
        /// </summary>
        public int Gauge = 80;

        /// <summary>ヒットストップ（ティック）。当てた側と当たった側の両方が止まる。</summary>
        public int HitstopTicks = 6;

        /// <summary>のけぞり（ティック）。当たった側が入力を受け付けない。ヒットストップの後から数える。</summary>
        public int HitstunTicks = 20;

        /// <summary>当たった側の吹き飛びの速度（m/s）。AttackData.SpeedScaled の技なら、打つ直前の速さで倍率がかかる（D-38）。</summary>
        public float KnockbackX = 8f;
        public float KnockbackY = 6f;

        /// <summary>
        /// 多段の途中の判定（STORM RUNNER の空中・横の 1 段目。2026-12-25）。0 より大きければ、当てた人の速度を、この速さ（m/s）まで
        /// 吹き飛びに足す。動きながら打っても相手が一緒に運ばれ、次の段が続けて当たる。
        /// </summary>
        public float CarrySpeed;

        /// <summary>
        /// 箱の傾き（度。向いている方向から見て左回りが正。左を向けば左右を反転する）。0 なら軸平行。斜めに伸びた判定に使う
        /// （PASTRY CHEF のパレットナイフ。2026-10-21）。
        /// </summary>
        public float AngleDeg;

        /// <summary>
        /// クリティカル判定（SOLDERER の指先。2026-10-21）。相手の体の中心（CombatTuning.CriticalCenterRadius の余裕）が箱に入ったときだけ
        /// 当たり、当たれば FATAL で、吹き飛びと威力に CriticalScale を掛ける。
        /// </summary>
        public bool Critical;
        public float CriticalScale = 1f;

        /// <summary>長押しの技で、この判定を出す押し方（AttackData.ChargedFromTicks。SOLDERER の Q）。</summary>
        public ChargeFilter Charge;

        /// <summary>
        /// この判定より前の判定がどれも当たっていない相手に当たったら FATAL（THIEF の空中上の 5 段目。1〜4 段目を外して 5 段目だけを
        /// 当てる。ユーザーの案、2026-10-28）。FATAL なら威力を LoneFatalDamage にし、吹き飛びに LoneFatalKnockbackScale を掛ける。
        /// </summary>
        public bool LoneFatal;
        public int LoneFatalDamage;
        public float LoneFatalKnockbackScale = 1f;

        /// <summary>
        /// 攻撃の追加効果の感電（ティック。0 なら感電させない。SOLDERER のボールライトニング。2026-10-22）。当たったら先にこの長さだけ
        /// 感電してその場に止まり、感電が終わってから吹き飛んでのけぞる（ユーザーの要望、2026-10-26。のけぞりは感電の分だけ長い。
        /// CombatState.HasStunKnockback）。感電しない間（StunGuardTicks）なら、ふつうに吹き飛ぶ。
        /// </summary>
        public int StunTicks;

        /// <summary>
        /// 水平に回る砲塔の先の判定（JUGGERNAUT の地上技。ユーザーの案、2026-10-29）。0 より大きければ、判定の横の位置 OffsetX が
        /// SweepTicks ティックで 1 周の回転に合わせて前と後ろを行き来する（OffsetX × cos。StartTick で前）。
        /// </summary>
        public int SweepTicks;

        /// <summary>
        /// 当てた所が急所の判定（JUGGERNAUT の砲塔の先。ユーザーの案、2026-10-29）。0 より大きければ、当たれば FATAL で、威力と吹き飛びに
        /// FatalScale を掛ける（PowerSource.SweetSpot）。同じ攻撃の体の判定より先に並べ、AttackData.ExclusiveHits にする。
        /// </summary>
        public float FatalScale;

        /// <summary>
        /// 急所（FatalScale）が効くのは、判定が出てから（StartTick から）この長さ（ティック）の間だけ。0 なら判定が出ている間ずっと。
        /// それより後に当たったら、ふつうのヒット（JUGGERNAUT の砲塔の先は出始めの一瞬だけ FATAL。ユーザーの要望、2026-10-29）。
        /// </summary>
        public int FatalTicks;

        /// <summary>攻撃を始めてから ticks ティック目に当たったら、急所の判定（FATAL）になるか。</summary>
        public bool IsFatalAt(int ticks)
        {
            return FatalScale > 0f && (FatalTicks <= 0 || ticks - StartTick < FatalTicks);
        }

        public bool IsActiveAt(int ticks)
        {
            return ticks >= StartTick && (UntilEnd || ticks < StartTick + ActiveTicks);
        }

        public TuningValidator Validate(string name, int totalTicks)
        {
            var v = new TuningValidator(name);
            v.NonNegative(nameof(StartTick), StartTick);
            v.Positive(nameof(ActiveTicks), ActiveTicks);
            if (!UntilEnd && StartTick + ActiveTicks > totalTicks)
            {
                v.Fail($"判定（{StartTick}〜{StartTick + ActiveTicks} ティック）が攻撃の長さ（{totalTicks}）を超えています");
            }
            v.Positive(nameof(HalfWidth), HalfWidth);
            v.Positive(nameof(HalfHeight), HalfHeight);
            v.NonNegative(nameof(Damage), Damage);
            v.InRange(nameof(Gauge), Gauge, 0f, CombatTuning.MaxGauge);
            v.NonNegative(nameof(CarrySpeed), CarrySpeed);
            v.NonNegative(nameof(HitstopTicks), HitstopTicks);
            v.NonNegative(nameof(HitstunTicks), HitstunTicks);
            v.NonNegative(nameof(StunTicks), StunTicks);
            v.Positive(nameof(CriticalScale), CriticalScale);
            v.NonNegative(nameof(LoneFatalDamage), LoneFatalDamage);
            v.Positive(nameof(LoneFatalKnockbackScale), LoneFatalKnockbackScale);
            v.NonNegative(nameof(SweepTicks), SweepTicks);
            v.NonNegative(nameof(FatalScale), FatalScale);
            v.NonNegative(nameof(FatalTicks), FatalTicks);
            return v;
        }
    }

    /// <summary>
    /// 攻撃中の動き1つ。攻撃を始めてから StartTick ティック目から Ticks ティックの間、速度をこの値にする（踏み込み、飛び出し、
    /// 飛び込み）。決めていない間は慣性のまま動く。X は向いている方向を正とする。
    /// </summary>
    [Serializable]
    public sealed class AttackMotion
    {
        public int StartTick;
        public int Ticks = 1;
        public float VelocityX;
        public float VelocityY;

        /// <summary>この攻撃が相手に当たっているときだけ動く（当たったら飛び出す、など。RISK TAKER のオールイン）。</summary>
        public bool RequiresHit;

        /// <summary>
        /// 技の向き（ActionState.Aim。AttackData.AimTurnsFacing なら照準の方向）へ VelocityX の速さで動く（VelocityY は使わない。
        /// SOLDERER のイナズマステップ）。
        /// </summary>
        public bool AlongAim;

        /// <summary>長押しの技で、この動きをする押し方（AttackData.ChargedFromTicks）。</summary>
        public ChargeFilter Charge;

        public bool IsActiveAt(int ticks)
        {
            return ticks >= StartTick && ticks < StartTick + Ticks;
        }

        public TuningValidator Validate(string name, int totalTicks)
        {
            var v = new TuningValidator(name);
            v.NonNegative(nameof(StartTick), StartTick);
            v.Positive(nameof(Ticks), Ticks);
            if (StartTick + Ticks > totalTicks)
            {
                v.Fail($"動き（{StartTick}〜{StartTick + Ticks} ティック）が攻撃の長さ（{totalTicks}）を超えています");
            }
            return v;
        }
    }

    /// <summary>
    /// ための段階 1 つ（長押しの攻撃。RISK TAKER のオールイン）。ためた長さが FromTicks 以上なら、この段階の上乗せ（威力に BonusPercent %、
    /// 吹き飛びに KnockbackPercent %）をのせる（AttackPower）。表示（オーラの色）は段階の番号で決める（最後の段階は虹色）。
    /// </summary>
    [Serializable]
    public sealed class ChargeLevel
    {
        /// <summary>この段階になる、ためた長さ（ティック）。</summary>
        public int FromTicks;

        /// <summary>威力の上乗せ（%）。</summary>
        public int BonusPercent;

        /// <summary>吹き飛びの上乗せ（%。ユーザーの要望、2026-10-16: 吹き飛びもためで強くする）。</summary>
        public int KnockbackPercent;
    }

    /// <summary>
    /// 1つの攻撃のデータ（docs/01_game_design.md 6.4）。全体の長さ、判定（1〜4つ）、攻撃中の動き。
    /// 段階（表示用）は判定から決まる: 最初の判定の前が発生、判定が出ている間が持続、それ以外が硬直。
    /// </summary>
    [Serializable]
    public sealed class AttackData
    {
        /// <summary>1つの攻撃が持てる判定の数の上限（当てた相手の記録 ActionState.HitMask のビット数による）。</summary>
        public const int MaxHits = 8;

        /// <summary>技の名前（表示用。特殊攻撃と必殺技の表示に使う。空なら表示しない）。</summary>
        public string Name = string.Empty;

        /// <summary>技の効果（物を置く、投射物を撃つ、強化など。docs/13 T5-6）。None なら効果はない。</summary>
        public SkillEffect Effect;

        /// <summary>効果を起こすティック（攻撃を始めたティックが 0）。</summary>
        public int EffectTick;

        /// <summary>
        /// 0 より大きければ、ボタンを押している間は技を出さずにためて（動ける）、離したときに出す（RISK TAKER の E。最大のティック数）。
        /// ためた長さは ActionState.Charge に入る。
        /// </summary>
        public int HoldMaxTicks;

        /// <summary>長押しでためている間は、その場から動かない（向きだけ変えられる。ジャンプ・ワイヤーもできない）。</summary>
        public bool HoldRooted;

        /// <summary>
        /// 走り続ける地上技（STORM RUNNER。SkillTuning.Run の値で動く）。別の行動（ジャンプ・ワイヤー・ガード・空中の攻撃・技）を
        /// するまで終わらない（TotalTicks で終わらない）。判定は UntilEnd にする。
        /// </summary>
        public bool Run;

        /// <summary>
        /// 回る技（表示だけに使う。STORM RUNNER のつむじ風）。判定 1 つにつき 1 回転し、最後の判定の後で元の向きで止まる
        /// （ユーザーの要望、2026-10-16）。
        /// </summary>
        public bool SpinPerHit;

        /// <summary>前転する技（表示だけに使う。THIEF の空中 N）。最初の判定から最後の判定の終わりまでに、体を前へ 1 回転させる。</summary>
        public bool Flip;

        /// <summary>
        /// 攻撃中も、移動のスティックで左右に動ける（ふだんの走る速さ。ジャンプ・ワイヤーはできない。JUGGERNAUT の地上技。2026-10-29）。
        /// </summary>
        public bool Mobile;

        /// <summary>
        /// 攻撃ボタンを押し続けている間は技を続ける（TotalTicks で終わらず、離したら終わる。押し始めから SustainMaxTicks まで。JUGGERNAUT の
        /// 地上技。ユーザーの案、2026-10-29）。押し続けた長さが SustainRiseFromTicks 以上なら、SustainRiseSpeed（m/s）でゆっくり上がる。
        /// 押し続けた長さは ActionState.Charge（離したら -1）。判定は UntilEnd にする。
        /// </summary>
        public bool HeldSustain;
        public int SustainRiseFromTicks;
        public int SustainMaxTicks;
        public float SustainRiseSpeed;

        /// <summary>
        /// 0 より大きければ、攻撃のティックが RehitTicks の倍数を越えるたびに当てた相手を忘れ、同じ相手にもう一度当たる（回り続ける
        /// JUGGERNAUT の地上技。2026-10-29）。ExclusiveHits と合わせると、その間ごとに、先に並べた判定が 1 つだけ当たる。
        /// </summary>
        public int RehitTicks;

        /// <summary>
        /// ための段階（長押しの攻撃。FromTicks の小さい順。最初は 0）。空なら、ためても威力は変わらない。
        /// 最後の段階で当てたら JACKPOT（ルーレットの最大と同じ演出。ユーザーの要望、2026-10-16）。
        /// </summary>
        public ChargeLevel[] ChargeLevels = new ChargeLevel[0];

        /// <summary>ためた長さ charge の段階の番号（段階がなければ -1）。</summary>
        public int ChargeLevelOf(int charge)
        {
            int level = -1;
            for (int i = 0; i < ChargeLevels.Length; i++)
            {
                if (charge >= ChargeLevels[i].FromTicks)
                {
                    level = i;
                }
            }
            return level;
        }

        /// <summary>段階 level が最後の段階か（JACKPOT になる）。</summary>
        public bool IsTopChargeLevel(int level)
        {
            return ChargeLevels.Length > 1 && level == ChargeLevels.Length - 1;
        }

        /// <summary>
        /// 吹き飛びと威力の倍率を、当てたときにルーレットで決める（0.5〜2 倍のどれか。試合の種と攻撃の番号で決めるので全員で同じ。
        /// 最大なら JACKPOT。RISK TAKER のルーレットスマッシュ）。
        /// </summary>
        public bool Roulette;

        /// <summary>
        /// 長押しとみなす、ためた長さ（ティック。0 なら分けない）。短く押したときと長押ししたときで、判定と動き（ChargeFilter）と
        /// 全体の長さ（ChargedTotalTicks）を変える（SOLDERER のイナズマステップ。2026-10-21）。
        /// </summary>
        public int ChargedFromTicks;

        /// <summary>長押しで出したときの全体の長さ（ティック。0 なら TotalTicks）。</summary>
        public int ChargedTotalTicks;

        /// <summary>
        /// 長押しになった瞬間（ためた長さが ChargedFromTicks になったとき）に、離さなくても長押しの形で出す（SOLDERER のイナズマステップ。
        /// ユーザーの要望、2026-10-22）。
        /// </summary>
        public bool FiresWhenCharged;

        /// <summary>
        /// 出している間ずっと、照準（マウスポインター）を技の照準（CombatState.SkillAim）として覚える（ボタンを離していても。SOLDERER の
        /// ボールライトニングは、1 つずつ放つ瞬間の照準の方向へ。ユーザーの要望、2026-10-22）。
        /// </summary>
        public bool TracksAim;

        /// <summary>
        /// 技の向き（ActionState.Aim）を、出したときの照準（マウスポインター。ゲームパッドは右スティックか移動のスティック）の方向の長さ 1 に
        /// し、向きもそちらへ変える（照準がなければ向いている方向。SOLDERER のイナズマステップ。ユーザーの要望で移動の入力から変えた、2026-10-22）。
        /// </summary>
        public bool AimTurnsFacing;

        /// <summary>
        /// 照準（マウスポインター）の方向に出す技を、長押しで狙えるようにする: 押している間は出さずにためる形で待ち（動ける。
        /// CombatState.Holding）、離した瞬間の照準の方向に出す。短く押せば、離したティックに出る。狙っている間は、照準の方向に
        /// 水色の矢印を出す（表示。SkillAimView）。ためても強くならない（HoldMaxTicks は 0 でよい）。長押しで別の効果になる技には
        /// 使わない（ユーザーの要望、2026-10-29。これから作る照準の方向の技も同じ）。
        /// </summary>
        public bool AimHold;

        /// <summary>長押しで待つ技か（ためる技 HoldMaxTicks か、狙う技 AimHold）。</summary>
        public bool HoldsBeforeFiring => HoldMaxTicks > 0 || AimHold;

        /// <summary>
        /// 続けて出せる回数（2 以上なら連続技。特殊攻撃 1 だけ）。出すたびに ChainWindowTicks の間、次を出せる。回数を使い切るか、
        /// 長押しで出すか、時間が切れたら終わり、出した回数 × クールタイムを数える（SOLDERER のイナズマステップ。2026-10-21）。
        /// </summary>
        public int ChainMax;
        public int ChainWindowTicks;

        /// <summary>1 人には、判定のどれか 1 つだけが当たる（先に当たった判定だけ。クリティカル判定と通常の判定など）。</summary>
        public bool ExclusiveHits;

        /// <summary>
        /// 打つ直前の速さで強くなる（威力と吹き飛びに CombatTuning.KoKnockbackScale の倍率、FatalStrikeSpeed 以上で FATAL。D-38）。
        /// STANDARD の撃破技だけ（ほかのキャラクターは技そのもので差をつけるので使わない。ユーザーの指示、2026-10-22）。
        /// </summary>
        public bool SpeedScaled;

        /// <summary>当たったら、当たったときの動き（AttackMotion.RequiresHit。反動）を 1 回つけて、攻撃を終える（SOLDERER のストンピング）。</summary>
        public bool EndsOnHit;

        /// <summary>
        /// 判定が出ている間、その判定の箱で、上から飛んできたほかの人の投射物を防ぐ（PASTRY CHEF のボウル。防いだら GUARD。2026-10-21）。
        /// </summary>
        public bool BlocksProjectilesAbove;

        /// <summary>ためた長さ charge が長押しか。</summary>
        public bool IsCharged(int charge)
        {
            return ChargedFromTicks > 0 && charge >= ChargedFromTicks;
        }

        /// <summary>押し方の決まり filter の判定・動きを、ためた長さ charge で出すか。</summary>
        public bool Uses(ChargeFilter filter, int charge)
        {
            return filter == ChargeFilter.Any || (filter == ChargeFilter.Charged) == IsCharged(charge);
        }

        /// <summary>ためた長さ charge で出したときの全体の長さ（ティック）。</summary>
        public int TotalTicksFor(int charge)
        {
            return IsCharged(charge) && ChargedTotalTicks > 0 ? ChargedTotalTicks : TotalTicks;
        }

        /// <summary>攻撃の全体の長さ（ティック）。終わったティックから次の行動ができる。</summary>
        public int TotalTicks = 18;

        /// <summary>
        /// ワイヤーでキャンセルできるようになるティック（攻撃を始めたティックが 0）。攻撃の終わりまでできる（D-20）。
        /// 既定は最初の判定が出るティック（持続の開始から硬直の終わりまで。発生中にできるとフェイントとして強すぎるため）。
        /// </summary>
        public int WireCancelFromTick = 5;

        public AttackHit[] Hits = { new AttackHit() };
        public AttackMotion[] Motions = new AttackMotion[0];

        /// <summary>最初の判定が出るティック（発生）。</summary>
        public int FirstHitTick
        {
            get
            {
                int first = int.MaxValue;
                foreach (AttackHit hit in Hits)
                {
                    first = Math.Min(first, hit.StartTick);
                }
                return first;
            }
        }

        /// <summary>ルーレットの倍率（Roulette。順に 0.5〜2 倍。最後が JACKPOT）。</summary>
        public static readonly float[] RouletteScales = { 0.5f, 0.8f, 1f, 1.2f, 1.5f, 2f };

        /// <summary>攻撃を始めてから ticks ティック目の段階。</summary>
        public AttackPhase PhaseAt(int ticks)
        {
            foreach (AttackHit hit in Hits)
            {
                if (hit.IsActiveAt(ticks))
                {
                    return AttackPhase.Active;
                }
            }
            return ticks < FirstHitTick ? AttackPhase.Startup : AttackPhase.Recovery;
        }

        public TuningValidator Validate(string name)
        {
            var v = new TuningValidator(name);
            v.Positive(nameof(TotalTicks), TotalTicks);
            v.InRange(nameof(WireCancelFromTick), WireCancelFromTick, 0f, TotalTicks);
            v.NotNull(nameof(Hits), Hits);
            v.NotNull(nameof(Motions), Motions);
            v.InRange(nameof(EffectTick), EffectTick, 0f, TotalTicks - 1);
            v.NonNegative(nameof(HoldMaxTicks), HoldMaxTicks);
            v.NonNegative(nameof(ChargedFromTicks), ChargedFromTicks);
            v.NonNegative(nameof(ChargedTotalTicks), ChargedTotalTicks);
            v.NonNegative(nameof(ChainMax), ChainMax);
            v.NonNegative(nameof(ChainWindowTicks), ChainWindowTicks);
            v.NonNegative(nameof(SustainRiseFromTicks), SustainRiseFromTicks);
            v.NonNegative(nameof(SustainMaxTicks), SustainMaxTicks);
            v.NonNegative(nameof(SustainRiseSpeed), SustainRiseSpeed);
            v.NonNegative(nameof(RehitTicks), RehitTicks);
            v.NotNull(nameof(ChargeLevels), ChargeLevels);
            if (ChargeLevels != null)
            {
                for (int i = 0; i < ChargeLevels.Length; i++)
                {
                    v.NotNull($"ChargeLevels[{i}]", ChargeLevels[i]);
                    if (ChargeLevels[i] == null)
                    {
                        continue;
                    }
                    v.NonNegative($"ChargeLevels[{i}].BonusPercent", ChargeLevels[i].BonusPercent);
                    v.NonNegative($"ChargeLevels[{i}].KnockbackPercent", ChargeLevels[i].KnockbackPercent);
                    v.InRange($"ChargeLevels[{i}].FromTicks", ChargeLevels[i].FromTicks, i == 0 ? 0f : ChargeLevels[i - 1]?.FromTicks + 1 ?? 0f,
                        i == 0 ? 0f : HoldMaxTicks);
                }
            }
            if (Hits != null)
            {
                // 効果のある技（物を置くなど）は、判定がなくてもよい。
                int minHits = Effect != SkillEffect.None ? 0 : 1;
                if (Hits.Length < minHits || Hits.Length > MaxHits)
                {
                    v.Fail($"判定は {minHits}〜{MaxHits} つ（{Hits.Length} つ）");
                }
                for (int i = 0; i < Hits.Length; i++)
                {
                    v.NotNull($"Hits[{i}]", Hits[i]);
                    if (Hits[i] != null)
                    {
                        v.Merge(Hits[i].Validate($"{name}.Hits[{i}]", Math.Max(TotalTicks, ChargedTotalTicks)));
                    }
                }
            }
            if (Motions != null)
            {
                for (int i = 0; i < Motions.Length; i++)
                {
                    v.NotNull($"Motions[{i}]", Motions[i]);
                    if (Motions[i] != null)
                    {
                        v.Merge(Motions[i].Validate($"{name}.Motions[{i}]", Math.Max(TotalTicks, ChargedTotalTicks)));
                    }
                }
            }
            return v;
        }
    }

    /// <summary>
    /// 戦闘の調整値（攻撃のセット）。初期値はすべて【仮】（docs/11_combat_plan.md）。
    /// 地上技1つと、空中のニュートラル／横／上／下の4つ（D-35）。そのうち1つが撃破技（D-38）。
    /// ほかに特殊攻撃 2 つ（それぞれのクールタイム）と必殺技（ゲージを消費）を持つ（D-53、D-55。docs/13 T5-2、T5-3）。
    /// 友達との対戦の結果（ワイヤーで動きながらだと当てにくい。ユーザーの要望、2026-10-13）で、判定の箱を縦横とも約 2.5 倍に
    /// （体の近くも含むように、キャラクターの側の端はおおむね残して前へ広げた）、ヒットストップを 2 倍にした（最初の攻撃から
    /// コンボへ行きやすいように）。
    /// </summary>
    [Serializable]
    public sealed class CombatTuning
    {
        /// <summary>
        /// 地上技（デフォルトのキャラクター）: 前へ大きく踏み込みながら1段目、斜め上へ飛び出しながら2段目の二段技。
        /// 最後に地面を離れて空中に移る（キャラクターを作るときの方針。D-35）。1段目は踏み込みに追い越されないように前へ飛ばし、
        /// 2段目は飛び出しとほぼ同じ速度で飛ばす（空中技につなげやすいように。相手との距離 0〜6m で2段とも当たる）。
        /// </summary>
        public AttackData Ground = new AttackData
        {
            TotalTicks = 28,
            WireCancelFromTick = 5,
            Hits = new[]
            {
                new AttackHit
                {
                    StartTick = 5, ActiveTicks = 8, OffsetX = 1.6f, HalfWidth = 1.75f, HalfHeight = 1.75f,
                    Damage = 1, Gauge = 75, HitstopTicks = 10, HitstunTicks = 20, KnockbackX = 13f, KnockbackY = 5f,
                },
                new AttackHit
                {
                    StartTick = 13, ActiveTicks = 5, OffsetX = 1.6f, OffsetY = 1.5f, HalfWidth = 2f, HalfHeight = 2f,
                    Damage = 1, Gauge = 80, HitstopTicks = 12, HitstunTicks = 24, KnockbackX = 10.5f, KnockbackY = 13.5f,
                },
            },
            Motions = new[]
            {
                new AttackMotion { StartTick = 5, Ticks = 8, VelocityX = 18f },
                new AttackMotion { StartTick = 13, Ticks = 1, VelocityX = 10.5f, VelocityY = 12.5f },
            },
        };

        /// <summary>空中・ニュートラル: 体の周りを広く。軽く浮かせる（コンボの始動）。</summary>
        public AttackData AirNeutral = new AttackData
        {
            TotalTicks = 19,
            WireCancelFromTick = 5,
            Hits = new[]
            {
                new AttackHit
                {
                    StartTick = 5, ActiveTicks = 4, OffsetX = 0f, HalfWidth = 2.75f, HalfHeight = 2.75f,
                    Damage = 1, Gauge = 60, HitstopTicks = 10, HitstunTicks = 20, KnockbackX = 5f, KnockbackY = 7f,
                },
            },
        };

        /// <summary>空中・横: 前へ長く。横へ大きく飛ばす（横からステージの外へ）。</summary>
        public AttackData AirSide = new AttackData
        {
            TotalTicks = 25,
            WireCancelFromTick = 7,
            Hits = new[]
            {
                new AttackHit
                {
                    StartTick = 7, ActiveTicks = 4, OffsetX = 2f, OffsetY = 0.1f, HalfWidth = 2f, HalfHeight = 1.25f,
                    Damage = 2, Gauge = 80, HitstopTicks = 14, HitstunTicks = 24, KnockbackX = 14f, KnockbackY = 4f,
                },
            },
        };

        /// <summary>空中・上: 頭上。真上へ打ち上げる（追撃の始動）。</summary>
        public AttackData AirUp = new AttackData
        {
            TotalTicks = 24,
            WireCancelFromTick = 6,
            Hits = new[]
            {
                new AttackHit
                {
                    StartTick = 6, ActiveTicks = 4, OffsetX = 0.2f, OffsetY = 1.75f, HalfWidth = 1.75f, HalfHeight = 1.75f,
                    Damage = 2, Gauge = 75, HitstopTicks = 12, HitstunTicks = 22, KnockbackX = 2f, KnockbackY = 14f,
                },
            },
        };

        /// <summary>
        /// 空中・下（デフォルトのキャラクターの撃破技。D-38）: 発生（チャージ）が遅く、その間は慣性のまま。チャージの後、
        /// 斜め下へ飛び込みながら攻撃し、相手を斜め下へたたき落とす。打つ直前の速さで強くなる（SpeedScaled。STANDARD だけ）。
        /// </summary>
        public AttackData AirDown = new AttackData
        {
            TotalTicks = 40,
            WireCancelFromTick = 16,
            SpeedScaled = true,
            Hits = new[]
            {
                new AttackHit
                {
                    StartTick = 16, ActiveTicks = 12, OffsetX = 1f, OffsetY = -2f, HalfWidth = 1.75f, HalfHeight = 2f,
                    Damage = 2, Gauge = 80, HitstopTicks = 20, HitstunTicks = 28, KnockbackX = 6f, KnockbackY = -12f,
                },
            },
            Motions = new[]
            {
                new AttackMotion { StartTick = 16, Ticks = 12, VelocityX = 9f, VelocityY = -15f },
            },
        };

        /// <summary>
        /// 特殊攻撃 1（デフォルトのキャラクター。docs/13 T5-2 の仮の技）: 少しためてから、向いている方向へまっすぐ突進して当てる
        /// （突進の間は高さを保つ。横への移動技にもなる）。
        /// </summary>
        public AttackData Special1 = new AttackData
        {
            Name = "DASH",
            TotalTicks = 30,
            WireCancelFromTick = 6,
            Hits = new[]
            {
                new AttackHit
                {
                    StartTick = 6, ActiveTicks = 12, OffsetX = 1f, HalfWidth = 1.5f, HalfHeight = 1.5f,
                    Damage = 2, Gauge = 80, HitstopTicks = 12, HitstunTicks = 24, KnockbackX = 12f, KnockbackY = 8f,
                },
            },
            Motions = new[]
            {
                new AttackMotion { StartTick = 0, Ticks = 6, VelocityX = 0f, VelocityY = 0f },
                new AttackMotion { StartTick = 6, Ticks = 12, VelocityX = 22f, VelocityY = 0f },
            },
        };

        /// <summary>特殊攻撃 1 をもう一度使えるまで（ティック。使い始めたときから数える。D-55）。【仮】4 秒。</summary>
        public int Special1CooldownTicks = 240;

        /// <summary>
        /// 特殊攻撃を続けて使える回数（2 以上ならスタック。SPACE TRAVELER のワープポータル: 2。C-6）。使うと 1 つ減り、減っている間は
        /// クールタイムごとに 1 つずつ戻る。1 ならふつうのクールタイム。
        /// </summary>
        public int Special1MaxCharges = 1;
        public int Special2MaxCharges = 1;

        /// <summary>
        /// 特殊攻撃 2（デフォルトのキャラクター。docs/13 T5-2 の仮の技）: すぐに斜め上へ飛び上がりながら、頭上を打ち上げる
        /// （上への移動技にもなる。ステージの外から戻るのにも使える）。
        /// </summary>
        public AttackData Special2 = new AttackData
        {
            Name = "RISE",
            TotalTicks = 30,
            WireCancelFromTick = 4,
            Hits = new[]
            {
                new AttackHit
                {
                    StartTick = 4, ActiveTicks = 8, OffsetX = 0.4f, OffsetY = 1.2f, HalfWidth = 1.5f, HalfHeight = 2f,
                    Damage = 2, Gauge = 80, HitstopTicks = 12, HitstunTicks = 26, KnockbackX = 3f, KnockbackY = 15f,
                },
            },
            Motions = new[]
            {
                new AttackMotion { StartTick = 4, Ticks = 8, VelocityX = 3f, VelocityY = 14f },
            },
        };

        /// <summary>特殊攻撃 2 をもう一度使えるまで（ティック）。【仮】6 秒。</summary>
        public int Special2CooldownTicks = 360;

        /// <summary>
        /// 必殺技（デフォルトのキャラクター。docs/13 T5-3 の仮の技）: その場で止まってためた後、体の周りを大きく吹き飛ばす。
        /// ダメージは 60（ユーザーの要望、2026-10-15。15 では低かった）。
        /// </summary>
        public AttackData Super = new AttackData
        {
            Name = "BURST",
            TotalTicks = 54,
            WireCancelFromTick = 18,
            Hits = new[]
            {
                new AttackHit
                {
                    StartTick = 18, ActiveTicks = 8, OffsetX = 0f, HalfWidth = 4.5f, HalfHeight = 4.5f,
                    Damage = 18, Gauge = 0, HitstopTicks = 24, HitstunTicks = 40, KnockbackX = 16f, KnockbackY = 12f,
                },
            },
            Motions = new[]
            {
                new AttackMotion { StartTick = 0, Ticks = 26, VelocityX = 0f, VelocityY = 0f },
            },
        };

        /// <summary>
        /// 必殺技に使うゲージ（0.1% 単位）。出したときに減る。キャラクターごとに変える（ユーザーの要望、2026-10-15。最大の 100% 以下）。
        /// デフォルトのキャラクター（STANDARD）の BURST は 70%（ユーザーの要望、2026-10-16）。
        /// </summary>
        public int SuperGaugeCost = 700;

        /// <summary>撃破技にする攻撃（キャラクターごとに1つ。D-38）。</summary>
        public AttackSlot KoAttack = AttackSlot.AirDown;

        /// <summary>
        /// 撃破技の倍率 = KoKnockbackBase + KoKnockbackPerSpeed × 打つ直前の速さ（m/s）。吹き飛びと威力（ダメージ）の両方にかける
        /// （D-38。速さの係数は、うまく速さを乗せて当てたときに爽快に飛ぶよう 0.1 から 3 倍の 0.3 にした。ユーザーの要望、2026-10-13）。【仮】
        /// </summary>
        public float KoKnockbackBase = 0.5f;
        public float KoKnockbackPerSpeed = 0.3f;

        /// <summary>
        /// 撃破技をこの速さ（m/s）以上で打って当てると「FATAL」: ヒットストップが FatalHitstopMultiplier 倍になり、派手な演出を出す
        /// （ユーザーの要望、2026-10-13。倍率は 3 倍で長すぎたので 2 倍にした。撃破技のヒットストップ 20 ティックの 2 倍で 40 ティック）。【仮】
        /// </summary>
        public float FatalStrikeSpeed = 14f;

        /// <summary>
        /// 撃破技の溜め（S-8。docs/23 T10-6）: 撃破技を出して攻撃ボタンを押し続けると、判定が出る 1 ティック前で止まってためる（最長
        /// KoChargeMaxTicks。0 ならためられない。MatchRules.KoCharge が OFF の試合は SimWorld が 0 にする）。ためた長さに比例して、威力と
        /// 吹き飛びに KoChargeBonusPercent（%）まで上乗せする。打つ直前の速さで強くなる撃破技（SpeedScaled）は FATAL になる速さが最大
        /// KoChargeFatalDropPercent（%）下がり、ほかの撃破技は最後までためると FATAL。ためている間は技の動きを止め（慣性と重力のまま）、光って
        /// 目立つ（その間に攻撃されたら、ためた分は消える）。スマブラのスマッシュ攻撃の溜め（最長 1 秒・最後までためると 1.4 倍）を手本にした【仮】。
        /// </summary>
        public int KoChargeMaxTicks = 60;
        public int KoChargeBonusPercent = 40;
        public int KoChargeFatalDropPercent = 50;

        /// <summary>
        /// クリティカル判定（AttackHit.Critical）で、相手の体の中心とみなす範囲の半径（m）。体の中心からこの距離までが箱に入れば当たる
        /// 【仮】（SOLDERER の指先。2026-10-21）。
        /// </summary>
        public float CriticalCenterRadius = 0.3f;
        public int FatalHitstopMultiplier = 2;

        /// <summary>
        /// のけぞり中に床・壁・天井へぶつかったとき、ぶつかった向きの速さがこれ以上（m/s）なら跳ね返る（ユーザーの要望、2026-10-13）。【仮】
        /// </summary>
        public float BounceMinSpeed = 10f;

        /// <summary>跳ね返るときの速さの倍率（0〜1）。【仮】</summary>
        public float BounceRestitution = 0.6f;

        /// <summary>
        /// 攻撃をワイヤーでキャンセルした後、もう一度ワイヤーでキャンセルできるまでのティック数（P-1。永久コンボを止める）。
        /// 通常のワイヤーの射出には影響しない。【仮】
        /// </summary>
        public int WireCancelCooldownTicks = 180;

        /// <summary>
        /// 攻撃ボタンの先行入力（ティック）。押してからこの間に攻撃を始められる・キャンセルできるようになれば、そのときに出る。【仮】
        /// 地上技の1段目が当たった瞬間に押しても、空中に出たとき（2段目の始め）に空中の攻撃へキャンセルできる長さにする。
        /// </summary>
        public int AttackBufferTicks = 10;

        /// <summary>ガードの持続（ティック。D-21: 0.5 秒）。</summary>
        public int GuardTicks = 30;

        /// <summary>ガードを始めてから、ジャストガードになる長さ（ティック。D-21: 0.1 秒）。</summary>
        public int JustGuardTicks = 6;

        /// <summary>ガードが終わってから、次のガードができるまで（ティック。D-21: 2 秒）。ジャストガードに成功したら 0 に戻る（D-39）。</summary>
        public int GuardCooldownTicks = 120;

        /// <summary>
        /// 0 より大きければ、ガードボタンを押し続けている間はガードを延ばせる（押し始めからこの長さまで。JUGGERNAUT は 4 秒。ユーザーの案、
        /// 2026-10-29）。ふつうのキャラクターは 0（GuardTicks で終わる）。
        /// </summary>
        public int GuardHoldMaxTicks;

        /// <summary>ガードしながら地上を歩ける（ふだんの走る速さ。空中では動けない。JUGGERNAUT。ユーザーの回答、2026-10-29）。</summary>
        public bool GuardWalk;

        /// <summary>ふつうのガードで攻撃を受けたとき、ガードが少なくともこの後まで続く（ガード硬直。ティック）。【仮】</summary>
        public int GuardStunTicks = 12;

        /// <summary>ふつうのガードで受けたときの吹き飛びの倍率（攻撃の吹き飛びにかける。ノックバック）。【仮】</summary>
        public float GuardKnockbackScale = 0.4f;

        /// <summary>ジャストガードされた攻撃側の隙（のけぞりの長さ。ティック）。【仮】</summary>
        public int ParriedStunTicks = 30;

        /// <summary>
        /// ジャストガードされた攻撃側が弾かれる速度（m/s。X は守った側から離れる向き、Y は上）。少しだけ斜め上に押し戻す
        /// （ユーザーの要望、2026-10-13）。【仮】
        /// </summary>
        public float ParriedPushbackX = 4f;
        public float ParriedPushbackY = 6f;

        /// <summary>ゲージ 1% あたりの値（ゲージは 0.1% 単位の整数。％で小数第 1 位まで表示する。ユーザーの要望、2026-10-15）。</summary>
        public const int GaugePerPercent = 10;

        /// <summary>
        /// ゲージの最大（0.1% 単位で 100%。docs/01_game_design.md 6.7）。どのキャラクターも同じ（ユーザーの指示、2026-10-15）。
        /// 使い道は必殺技だけ（D-55、D-57）。
        /// </summary>
        public const int MaxGauge = 100 * GaugePerPercent;

        /// <summary>
        /// 攻撃がふつうのガードをされたときに、攻撃した側が得るゲージの割合（%。判定のゲージ AttackHit.Gauge にかける。前の
        /// 当てたとき 8%・ガードされたとき 3% の比に近い値）。【仮】
        /// </summary>
        public int GaugeGuardedPercent = 40;

        /// <summary>攻撃を受けた（のけぞった）ときに得るゲージ（小。4%）。【仮】</summary>
        public int GaugeOnDamaged = 40;

        /// <summary>攻撃をふつうのガードで受けたときに得るゲージ（2%）。【仮】</summary>
        public int GaugeOnGuard = 20;

        /// <summary>ジャストガードに成功したときに得るゲージ（大。20%。D-21）。【仮】</summary>
        public int GaugeOnJustGuard = 200;

        /// <summary>
        /// コインを拾ったときに、コインの価値 1 枚あたり得るゲージ（0.2%。価値の高いコインはその枚数分。ユーザーの要望、2026-10-15）。
        /// 拾ったとき（フィールドのコインとドロップ）だけで、戦闘の報酬や拠点での確定では得ない。
        /// </summary>
        public int GaugePerCoin = 2;

        /// <summary>
        /// 特殊攻撃 1 だけを attack にした写し（クールタイムは cooldownTicks、続けて使える回数は 1。ほかの値は同じものを指す）。THIEF が
        /// コピーした Q を使うとき・奪ったギミックを置くときに使う（ThiefRules.ConfigFor）。
        /// </summary>
        /// <summary>同じ値の写し（技のデータは同じものを指す。アイテムのパッシブで値を変えた調整値を作る。ItemRules.ConfigFor）。</summary>
        public CombatTuning Clone()
        {
            return (CombatTuning)MemberwiseClone();
        }

        /// <summary>
        /// 特殊攻撃 2 つと必殺技（Q・E・R）の、キャラクターの判定の威力の上乗せ（%。AttackPower の上乗せ）。持っているアイテム（ダイアモンドアレイ）
        /// から ItemRules.ConfigFor が決める。キャラクターのデータでは 0。
        /// </summary>
        public int SkillDamageBonusPercent;

        /// <summary>
        /// 持っているパッシブアイテムで変わる値（ItemRules.ConfigFor が決める。キャラクターのデータでは初めの値のまま。docs/20_item_plan.md）:
        /// 受ける威力・吹き飛びの上乗せ（%。AttackPower に足す）、攻撃で得るゲージの上乗せ（%）、コインを拾える範囲の倍率、拠点で確定したときの
        /// ボーナス（%）、復帰待ちを短くするティック、撃破ドロップの倍率（%）と所持の全部を落とすか、逆境のお守りの最下位の間の威力・
        /// 攻撃で得るゲージ・戦闘の報酬の上乗せ（%）、張り付いた壁を凍らせるか。
        /// </summary>
        public int ItemDamageTakenPercent;
        public int ItemKnockbackTakenPercent;
        public int ItemGaugePercent;
        public float ItemCoinPickupScale = 1f;
        public int ItemBankBonusPercent;
        public int ItemRespawnReductionTicks;
        public int ItemKoDropPercent = 100;
        public bool ItemKoDropAll;
        public int ItemCharmDamagePercent;
        public int ItemCharmGaugePercent;
        public int ItemCharmCoinPercent;
        public bool ItemFreezesWalls;

        public CombatTuning WithSpecial1(AttackData attack, int cooldownTicks)
        {
            var copy = (CombatTuning)MemberwiseClone();
            copy.Special1 = attack;
            copy.Special1CooldownTicks = cooldownTicks;
            copy.Special1MaxCharges = 1;
            return copy;
        }

        public AttackData Get(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Ground: return Ground;
                case AttackSlot.AirNeutral: return AirNeutral;
                case AttackSlot.AirSide: return AirSide;
                case AttackSlot.AirUp: return AirUp;
                case AttackSlot.AirDown: return AirDown;
                case AttackSlot.Special1: return Special1;
                case AttackSlot.Special2: return Special2;
                case AttackSlot.Super: return Super;
                default: throw new ArgumentOutOfRangeException(nameof(slot), slot, "不明な攻撃の種類");
            }
        }

        /// <summary>特殊攻撃か必殺技か（地上でも空中でも同じ技で、使う条件がある）。</summary>
        public static bool IsSpecial(AttackSlot slot)
        {
            return slot == AttackSlot.Special1 || slot == AttackSlot.Special2 || slot == AttackSlot.Super;
        }

        /// <summary>特殊攻撃を続けて使える回数（それ以外は 1）。</summary>
        public int MaxChargesOf(AttackSlot slot)
        {
            return slot == AttackSlot.Special1 ? Special1MaxCharges : slot == AttackSlot.Special2 ? Special2MaxCharges : 1;
        }

        /// <summary>特殊攻撃のクールタイム（ティック。それ以外は 0）。</summary>
        public int CooldownTicksOf(AttackSlot slot)
        {
            switch (slot)
            {
                case AttackSlot.Special1: return Special1CooldownTicks;
                case AttackSlot.Special2: return Special2CooldownTicks;
                default: return 0;
            }
        }

        /// <summary>
        /// ゲージを amount だけ増やす（最大 MaxGauge）。FEVER の間（CoinBoostTicksLeft）は、boost.GaugeBonusPercent だけ多く増やす
        /// （端数は CombatState.GaugeBonusRemainder にためる。ユーザーの要望、2026-10-16）。ゲージを得るところは、すべてここを通す。
        /// </summary>
        public static void AddGauge(ref CombatState combat, int amount, CoinBoostTuning boost)
        {
            if (amount > 0 && combat.CoinBoostTicksLeft > 0 && boost.GaugeBonusPercent > 0)
            {
                int bonus = amount * boost.GaugeBonusPercent + combat.GaugeBonusRemainder;
                amount += bonus / 100;
                combat.GaugeBonusRemainder = bonus % 100;
            }
            combat.Gauge = Math.Min(MaxGauge, combat.Gauge + amount);
        }

        /// <summary>
        /// 撃破技の溜めで止まる ActionState.Ticks（判定か技の効果が出る 1 ティック前）。ためられない撃破技（長押しで待つ技・押し続ける技・
        /// 走る技・判定のない技）と、溜めを切っているときは -1。
        /// </summary>
        public int KoChargeTick()
        {
            AttackData ko = Get(KoAttack);
            if (KoChargeMaxTicks <= 0 || ko == null || ko.HoldsBeforeFiring || ko.HeldSustain || ko.Run || ko.Hits == null || ko.Hits.Length == 0)
            {
                return -1;
            }
            int release = ko.FirstHitTick;
            if (ko.Effect != SkillEffect.None)
            {
                release = Math.Min(release, ko.EffectTick);
            }
            return Math.Max(0, release - 1);
        }

        /// <summary>撃破技を charge ティックためたときの、威力と吹き飛びの上乗せ（%。整数で切り捨て）。</summary>
        public int KoChargeBonus(int charge)
        {
            return KoChargeMaxTicks <= 0 ? 0 : KoChargeBonusPercent * Math.Min(charge, KoChargeMaxTicks) / KoChargeMaxTicks;
        }

        /// <summary>撃破技を charge ティックためたときの、FATAL になる速さ（m/s。SpeedScaled の撃破技）。</summary>
        public float FatalStrikeSpeedAfter(int charge)
        {
            if (KoChargeMaxTicks <= 0 || charge <= 0)
            {
                return FatalStrikeSpeed;
            }
            int drop = KoChargeFatalDropPercent * Math.Min(charge, KoChargeMaxTicks) / KoChargeMaxTicks;
            return FatalStrikeSpeed * (100 - drop) / 100f;
        }

        /// <summary>撃破技の倍率（吹き飛びと威力。打つ直前の速さ speed から）。</summary>
        public float KoKnockbackScale(float speed)
        {
            return KoKnockbackBase + KoKnockbackPerSpeed * speed;
        }

        public TuningValidator Validate()
        {
            var v = new TuningValidator(nameof(CombatTuning));
            foreach (AttackSlot slot in (AttackSlot[])Enum.GetValues(typeof(AttackSlot)))
            {
                AttackData attack = Get(slot);
                v.NotNull(slot.ToString(), attack);
                if (attack != null)
                {
                    v.Merge(attack.Validate($"{nameof(CombatTuning)}.{slot}"));
                }
            }
            if (!Enum.IsDefined(typeof(AttackSlot), KoAttack))
            {
                v.Fail($"{nameof(KoAttack)} が攻撃の種類ではありません（{KoAttack}）");
            }
            v.NonNegative(nameof(Special1CooldownTicks), Special1CooldownTicks);
            v.NonNegative(nameof(Special2CooldownTicks), Special2CooldownTicks);
            v.InRange(nameof(Special1MaxCharges), Special1MaxCharges, 1f, 9f);
            v.InRange(nameof(Special2MaxCharges), Special2MaxCharges, 1f, 9f);
            v.Positive(nameof(SuperGaugeCost), SuperGaugeCost);
            v.AtMost(nameof(SuperGaugeCost), SuperGaugeCost, nameof(MaxGauge), MaxGauge);
            v.NonNegative(nameof(KoKnockbackBase), KoKnockbackBase);
            v.NonNegative(nameof(KoKnockbackPerSpeed), KoKnockbackPerSpeed);
            v.NonNegative(nameof(FatalStrikeSpeed), FatalStrikeSpeed);
            v.NonNegative(nameof(KoChargeMaxTicks), KoChargeMaxTicks);
            v.NonNegative(nameof(KoChargeBonusPercent), KoChargeBonusPercent);
            v.InRange(nameof(KoChargeFatalDropPercent), KoChargeFatalDropPercent, 0f, 100f);
            v.Positive(nameof(FatalHitstopMultiplier), FatalHitstopMultiplier);
            v.NonNegative(nameof(BounceMinSpeed), BounceMinSpeed);
            v.InRange(nameof(BounceRestitution), BounceRestitution, 0f, 1f);
            v.NonNegative(nameof(WireCancelCooldownTicks), WireCancelCooldownTicks);
            v.NonNegative(nameof(AttackBufferTicks), AttackBufferTicks);
            v.Positive(nameof(GuardTicks), GuardTicks);
            v.NonNegative(nameof(JustGuardTicks), JustGuardTicks);
            v.AtMost(nameof(JustGuardTicks), JustGuardTicks, nameof(GuardTicks), GuardTicks);
            v.NonNegative(nameof(GuardCooldownTicks), GuardCooldownTicks);
            v.NonNegative(nameof(GuardHoldMaxTicks), GuardHoldMaxTicks);
            v.NonNegative(nameof(GuardStunTicks), GuardStunTicks);
            v.InRange(nameof(GuardKnockbackScale), GuardKnockbackScale, 0f, 1f);
            v.NonNegative(nameof(ParriedStunTicks), ParriedStunTicks);
            v.NonNegative(nameof(ParriedPushbackX), ParriedPushbackX);
            v.InRange(nameof(GaugeGuardedPercent), GaugeGuardedPercent, 0f, 100f);
            v.NonNegative(nameof(GaugeOnDamaged), GaugeOnDamaged);
            v.NonNegative(nameof(GaugeOnGuard), GaugeOnGuard);
            v.NonNegative(nameof(GaugeOnJustGuard), GaugeOnJustGuard);
            v.NonNegative(nameof(GaugePerCoin), GaugePerCoin);
            return v;
        }
    }
}
