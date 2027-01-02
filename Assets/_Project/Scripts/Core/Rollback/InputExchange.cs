using System;
using System.Collections.Generic;
using Airerage.Core.Input;

namespace Airerage.Core.Rollback
{
    /// <summary>
    /// 入力の送受信の規則（docs/10_online_plan.md T2-4）。RollbackSession を包み、
    /// 自分の入力は InputNormalizer で正規化してから使う（自分のシミュレーションにも、送るのにも同じものを使う）。
    /// 相手ごとに「まだ確認されていない自分の入力」を覚えておき、毎回まとめて送り直す（欠落に備えた冗長送信）。
    /// 届いたメッセージの入力はセッションに渡し、確認応答で送らなくてよい入力を捨てる。
    /// メッセージで互いのティックを伝え合い、TimeSync で進みすぎを推定する（T2-6）。
    /// 通信はしない（BuildMessage で作ったメッセージを送り、届いたメッセージを Receive に渡すのは呼び出し側）。
    /// </summary>
    public sealed class InputExchange
    {
        /// <summary>
        /// 1つのメッセージに入れる入力の最大の数。通信路が一度に送れる大きさ（約1400バイト）に収まるようにする
        /// （16 バイト＋160 × 7 バイト = 1136 バイト。入力に照準の届く先の 1 バイトを足したので 180 から減らした。2026-11-12）。
        /// </summary>
        public const int MaxInputsPerMessage = 160;

        private readonly RollbackSession _session;
        private readonly RollbackSettings _settings;
        private readonly TimeSync _timeSync;
        private PlayerInput _lastLocalInput;

        // まだ全員に確認されていない自分の入力。ティック → 入力。
        private readonly Dictionary<int, PlayerInput> _unacked = new Dictionary<int, PlayerInput>();
        private int _oldestUnacked;

        // 相手ごとの、自分の入力をどこまで受け取ったと確認されたか。
        private readonly int[] _ackedBy;

        // 試合から抜けた相手（もう送らず、届いても使わない。RemovePlayer）。
        private readonly bool[] _left;

        public InputExchange(RollbackSession session, RollbackSettings settings)
        {
            _session = session ?? throw new ArgumentNullException(nameof(session));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _ackedBy = new int[session.PlayerCount];
            _left = new bool[session.PlayerCount];
            int lastDefault = session.LocalInputTick - 1; // 入力遅延の分の最初のティックは、全員が空の入力で確定している
            for (int p = 0; p < _ackedBy.Length; p++)
            {
                _ackedBy[p] = lastDefault;
            }
            _oldestUnacked = lastDefault + 1;
            _timeSync = new TimeSync(session.PlayerCount, session.LocalPlayer, session.CurrentTick, settings);
            // 途中から始めたセッション（切断から戻った人。RollbackSession.Resume）で、もう抜けている人には送らない。
            for (int p = 0; p < _left.Length; p++)
            {
                if (p != session.LocalPlayer && session.HasLeft(p))
                {
                    _left[p] = true;
                    _timeSync.Remove(p);
                }
            }
        }

        public RollbackSession Session => _session;

        /// <summary>まだ全員に確認されていない自分の入力の数（再送の量の目安）。</summary>
        public int UnackedCount => _unacked.Count;

        /// <summary>自分が相手より何ティック先に進んでいるかの推定（TimeSync.TicksAhead）。</summary>
        public float TicksAhead => _timeSync.TicksAhead;

        /// <summary>
        /// 待つべきフレーム数（TimeSync.RecommendWait）。毎フレーム呼び、0 でなければその数のフレームだけ
        /// AdvanceFrame を呼ばずに待つ（BuildMessage と Receive は続ける）。
        /// </summary>
        public int RecommendWaitFrames()
        {
            return _timeSync.RecommendWait(_session.CurrentTick);
        }

        /// <summary>
        /// 自分の入力を正規化して、セッションを1ティック進める（RollbackSession.AdvanceFrame）。使った入力を返す。
        /// keepWireAim なら、ワイヤーのボタンを押している間の照準も残す。keepAim なら、いつも照準を残す（InputNormalizer）。
        /// </summary>
        public PlayerInput AdvanceFrame(PlayerInput localInput, bool keepWireAim = false, bool keepAim = false)
        {
            int tick = _session.LocalInputTick;
            PlayerInput normalized = InputNormalizer.Normalize(localInput, _lastLocalInput, _settings.MoveHysteresis, keepWireAim, keepAim);
            _session.AdvanceFrame(normalized);
            _lastLocalInput = normalized;
            if (HasRemote())
            {
                _unacked[tick] = normalized;
            }
            else
            {
                // 送る相手がいない間の入力は残さない（戻った人へは、確定した入力としてホストから届く。_unacked は _oldestUnacked から
                // 今の入力の手前まで、途切れずに持つ）。
                _oldestUnacked = Math.Max(_oldestUnacked, tick + 1);
            }
            return normalized;
        }

        /// <summary>
        /// 相手 remotePlayer に送るメッセージを作る。確認されていない自分の入力（古い方から最大 MaxInputsPerMessage 個）と、
        /// 相手の入力をどこまで受け取ったかを入れる。毎フレーム、相手ごとに送る。
        /// </summary>
        public InputMessage BuildMessage(int remotePlayer)
        {
            CheckRemote(remotePlayer);
            if (_left[remotePlayer])
            {
                throw new InvalidOperationException($"プレイヤー {remotePlayer} は試合から抜けたので、メッセージを作りません");
            }
            int start = _ackedBy[remotePlayer] + 1;
            int last = Math.Min(_session.LocalInputTick - 1, start + MaxInputsPerMessage - 1);
            var inputs = new List<PlayerInput>(Math.Max(0, last - start + 1));
            for (int tick = start; tick <= last; tick++)
            {
                inputs.Add(_unacked[tick]);
            }
            int now = _session.CurrentTick;
            return new InputMessage(
                _session.LocalPlayer, now, _timeSync.AdvantageOver(remotePlayer, now), _session.ContiguousTick(remotePlayer), start, inputs);
        }

        /// <summary>相手 player が試合から抜けたか（RemovePlayer）。</summary>
        public bool HasLeft(int player)
        {
            return player >= 0 && player < _left.Length && _left[player];
        }

        /// <summary>
        /// 相手 player が試合から抜けた（docs/15 T6-10）。inputs はその人のティック startTick からの入力（抜ける fromTick より前の分。
        /// 自分にまだ届いていない分を含むこと）で、セッションに渡してから、fromTick 以降を抜けた人の入力で確定する
        /// （RollbackSession.RemovePlayer）。その人へはもう送らず、その人から届いたメッセージは使わない。
        /// </summary>
        public void RemovePlayer(int player, int fromTick, int startTick, IReadOnlyList<PlayerInput> inputs)
        {
            RemovePlayer(player, fromTick, startTick, inputs, AwaySpans.Forever);
        }

        /// <summary>
        /// 相手 player が試合から抜けた（期限つき。docs/23 T10-23 A-12）。throughTick までを抜けた入力で確定してよい（期限。ExtendDeparture で
        /// 延ばし、戻ることが決まったら RestorePlayer）。ほかは RemovePlayer(player, fromTick, startTick, inputs) と同じ。
        /// </summary>
        public void RemovePlayer(int player, int fromTick, int startTick, IReadOnlyList<PlayerInput> inputs, int throughTick)
        {
            CheckRemote(player);
            if (inputs == null)
            {
                throw new ArgumentNullException(nameof(inputs));
            }
            if (!_left[player])
            {
                for (int i = 0; i < inputs.Count; i++)
                {
                    int tick = startTick + i;
                    if (tick >= _session.FirstInputTick && tick < fromTick)
                    {
                        _session.AddRemoteInput(player, tick, inputs[i]);
                    }
                }
            }
            _session.RemovePlayer(player, fromTick, throughTick);
            _left[player] = true;
            _timeSync.Remove(player);
            DiscardAcked();
        }

        /// <summary>抜けている相手 player の期限を throughTick まで延ばす（RollbackSession.ExtendDeparture）。延びたら true。</summary>
        public bool ExtendDeparture(int player, int throughTick)
        {
            CheckRemote(player);
            return _left[player] && _session.ExtendDeparture(player, throughTick);
        }

        /// <summary>
        /// 抜けていた相手 player が、ティック returnTick から戻る（docs/23 T10-23 A-12。RollbackSession.EndDeparture）。その人のセッションは
        /// returnTick − 入力遅延 のティックから始まるので、自分の入力はそこから送る（もう全員に確認されて捨てた分は、確定した入力として
        /// ホストが送る）。その人からのメッセージを、また受け取る。
        /// </summary>
        public void RestorePlayer(int player, int returnTick)
        {
            CheckRemote(player);
            if (!_left[player])
            {
                throw new InvalidOperationException($"プレイヤー {player} は抜けていません");
            }
            _session.EndDeparture(player, returnTick);
            _left[player] = false;
            int resumeFrom = returnTick - _settings.InputDelayTicks;
            _ackedBy[player] = Math.Min(_session.LocalInputTick - 1, Math.Max(_oldestUnacked - 1, resumeFrom - 1));
            _timeSync.Restore(player, _session.CurrentTick);
        }

        /// <summary>届いたメッセージを処理する。同じメッセージが何度届いても、順番が前後してもよい。</summary>
        public void Receive(InputMessage message)
        {
            if (message == null)
            {
                throw new ArgumentNullException(nameof(message));
            }
            CheckRemote(message.Sender);
            if (_left[message.Sender])
            {
                // 抜けた人から遅れて届いたメッセージ（必要な入力は RemovePlayer で受け取っている）。
                return;
            }
            _timeSync.OnMessage(message.Sender, _session.CurrentTick, message.SenderTick, message.Advantage);
            // 同じ入力の再送や、確定して古くなった入力は、セッションが無視する。途中から始めたセッション（RollbackSession.Resume）では、
            // 始めたティックより前の入力は始めたワールドに入っているので受け取らない（戻る前に送られたメッセージが遅れて届く）。
            int first = Math.Max(0, _session.FirstInputTick - message.StartTick);
            for (int i = first; i < message.Inputs.Count; i++)
            {
                _session.AddRemoteInput(message.Sender, message.StartTick + i, message.Inputs[i]);
            }
            if (message.Ack > _ackedBy[message.Sender])
            {
                _ackedBy[message.Sender] = Math.Min(message.Ack, _session.LocalInputTick - 1);
                DiscardAcked();
            }
        }

        // 全員に確認された自分の入力は、もう送らないので捨てる。
        private void DiscardAcked()
        {
            int ackedByAll = int.MaxValue;
            for (int p = 0; p < _ackedBy.Length; p++)
            {
                if (p != _session.LocalPlayer && !_left[p])
                {
                    ackedByAll = Math.Min(ackedByAll, _ackedBy[p]);
                }
            }
            // 相手が全員抜けたら、自分の入力はもう送らない（今までの分を捨てる）。
            ackedByAll = Math.Min(ackedByAll, _session.LocalInputTick - 1);
            while (_oldestUnacked <= ackedByAll)
            {
                _unacked.Remove(_oldestUnacked);
                _oldestUnacked++;
            }
        }

        // 送る相手（抜けていない相手）がいるか。
        private bool HasRemote()
        {
            for (int p = 0; p < _left.Length; p++)
            {
                if (p != _session.LocalPlayer && !_left[p])
                {
                    return true;
                }
            }
            return false;
        }

        private void CheckRemote(int player)
        {
            if (player == _session.LocalPlayer || player < 0 || player >= _session.PlayerCount)
            {
                throw new ArgumentOutOfRangeException(nameof(player), player,
                    $"相手のプレイヤーの番号は 0〜{_session.PlayerCount - 1}（自分の {_session.LocalPlayer} を除く）");
            }
        }
    }
}
