using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Airerage.Core.Replay;
using Airerage.Runtime.Settings;
using Unity.Services.Core;
using Unity.Services.Relay;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>
    /// リプレイの共有のつなぎ方（docs/23 T10-12）。送る側は共有コードを作って待ち受け、受け取る側はコードでつなぐ。ゲームでは Relay の
    /// 参加コード（RelayShareLinks）、テストでは同じ PC の中の直接の接続（LoopbackShareLinks。コードはポートの番号）。
    /// </summary>
    public interface IShareLinks
    {
        /// <summary>待ち受ける（maxReceivers は同時につないでよい人数）。つないだ通信路と、相手に伝えるコード。</summary>
        Task<KeyValuePair<TransportLink, string>> HostAsync(int maxReceivers);

        /// <summary>code の送る側につなぐ（つながったかは通信路の Connected で分かる）。</summary>
        Task<TransportLink> JoinAsync(string code);
    }

    /// <summary>Relay の参加コードでつなぐ（ネットワーク対戦の参加コードと同じ仕組み。D-16）。コードはふつう 6 文字の英数字。</summary>
    public sealed class RelayShareLinks : IShareLinks
    {
        private readonly IRelayBackend _relay;

        public RelayShareLinks(IRelayBackend relay)
        {
            _relay = relay ?? throw new ArgumentNullException(nameof(relay));
        }

        public async Task<KeyValuePair<TransportLink, string>> HostAsync(int maxReceivers)
        {
            RelayHostAllocation allocation = await _relay.CreateAsync(maxReceivers);
            return new KeyValuePair<TransportLink, string>(TransportLink.HostRelay(allocation.ServerData), allocation.JoinCode);
        }

        public async Task<TransportLink> JoinAsync(string code)
        {
            return TransportLink.ConnectRelay(await _relay.JoinAsync(code));
        }
    }

    /// <summary>同じ PC の中で直接つなぐ（テスト用）。コードは "P" とポートの番号。</summary>
    public sealed class LoopbackShareLinks : IShareLinks
    {
        public Task<KeyValuePair<TransportLink, string>> HostAsync(int maxReceivers)
        {
            TransportLink link = TransportLink.Host(0);
            return Task.FromResult(new KeyValuePair<TransportLink, string>(link, "P" + link.LocalPort));
        }

        public Task<TransportLink> JoinAsync(string code)
        {
            if (code == null || code.Length < 2 || code[0] != 'P' || !ushort.TryParse(code.Substring(1), out ushort port))
            {
                throw new ArgumentException($"コードが違います: {code}", nameof(code));
            }
            return Task.FromResult(TransportLink.Connect("127.0.0.1", port));
        }
    }

    /// <summary>共有のセッションの段階。</summary>
    public enum ReplayShareStatus
    {
        /// <summary>何もしていない。</summary>
        Idle,

        /// <summary>サービスに問い合わせている（コードを作る・コードの相手を探す）。</summary>
        Requesting,

        /// <summary>送る側: コードを出して待っている（だれかに送っている間も）。受け取る側: つないでいる・受け取っている。</summary>
        Active,

        /// <summary>受け取る側: 受け取り終えた（保存は画面が行う）。</summary>
        Received,

        /// <summary>うまくいかなかった（Problem・Detail）。</summary>
        Failed,
    }

    /// <summary>
    /// リプレイの共有のセッション（docs/23 T10-12。O-4）。通信路（TransportLink の信頼性あり・順序ありの経路）と、Core の送る側
    /// （ReplayShareSender）・受け取る側（ReplayShareReceiver）をつなぐ。試合のセッション（OnlineSession）とは別で、試合には関わらない。
    /// - 送る: Send でコードを作って待ち受け、つないできた人それぞれに送る。画面を閉じる（Stop）までコードは使える。
    /// - 受け取る: Receive でコードの相手につなぎ、受け取って確かめ、Store（画面が ReplayStore につなぐ）で保存してから、相手に受け取ったと
    ///   知らせる（保存できなければ、受け取れなかったと知らせる）。
    /// - 時間切れ: つながるまで ConnectTimeoutSeconds、受け取っている途中で何も届かないまま StallTimeoutSeconds。
    /// 毎フレーム Update を呼ぶ。
    /// </summary>
    public sealed class ReplayShareSession : IDisposable
    {
        /// <summary>同時につないでよい人数（送る側。Relay の割り当ての人数）。</summary>
        public const int MaxReceivers = 8;

        /// <summary>受け取る側が、つながるまで待つ秒数。</summary>
        public const float ConnectTimeoutSeconds = 15f;

        /// <summary>受け取る側が、途中で何も届かないまま待つ秒数。</summary>
        public const float StallTimeoutSeconds = 20f;

        // 受け取り終えて知らせを送った後、相手が切るのを待つ秒数（切られなければ自分で切る）。
        private const float CloseGraceSeconds = 3f;

        private readonly IShareLinks _links;
        private readonly List<TransportLink.Event> _events = new List<TransportLink.Event>();
        private TransportLink _link;
        private int _request;
        private bool _connected;
        private float _idle;
        private float _closing = -1f;

        public ReplayShareSession(IShareLinks links)
        {
            _links = links ?? throw new ArgumentNullException(nameof(links));
        }

        public ReplayShareStatus Status { get; private set; } = ReplayShareStatus.Idle;

        /// <summary>送っているか（false なら受け取っているか、何もしていない）。</summary>
        public bool IsSender { get; private set; }

        /// <summary>送る側: 相手に伝えるコード（作るまで空）。</summary>
        public string Code { get; private set; } = string.Empty;

        /// <summary>うまくいかなかった理由。</summary>
        public ReplayShareProblem Problem { get; private set; }

        /// <summary>理由の詳しい文（サービスの返事など。なければ空）。</summary>
        public string Detail { get; private set; } = string.Empty;

        public ReplayShareSender Sender { get; private set; }

        public ReplayShareReceiver Receiver { get; private set; }

        /// <summary>受け取る側: つながったか。</summary>
        public bool Connected => _connected;

        /// <summary>受け取る側: 確かめたファイルを保存する（中身・送った人の名前 → 保存したパス。保存できなければ null）。</summary>
        public Func<byte[], string, string> Store { get; set; }

        /// <summary>受け取る側: 保存したファイルのパス（Received のとき）。</summary>
        public string SavedPath { get; private set; } = string.Empty;

        /// <summary>file を name の名前で送り始める（コードを作る）。作れなければ false（Problem・Detail）。</summary>
        public async Task<bool> Send(byte[] file, string name)
        {
            Stop();
            IsSender = true;
            Sender = new ReplayShareSender(file, name);
            Status = ReplayShareStatus.Requesting;
            int request = _request;
            KeyValuePair<TransportLink, string> hosted;
            try
            {
                hosted = await _links.HostAsync(MaxReceivers);
            }
            catch (Exception e) when (IsServiceError(e))
            {
                return FailRequest(request, e);
            }
            if (request != _request)
            {
                // 待っている間にやめた（または別の共有を始めた）。
                hosted.Key?.Dispose();
                return false;
            }
            _link = hosted.Key;
            Code = hosted.Value;
            Status = ReplayShareStatus.Active;
            return true;
        }

        /// <summary>コード code の相手から受け取り始める。つなげなければ false（Problem・Detail）。</summary>
        public async Task<bool> Receive(string code)
        {
            Stop();
            IsSender = false;
            Receiver = new ReplayShareReceiver();
            string joinCode = JoinCodes.Normalize(code);
            if (joinCode.Length == 0)
            {
                Fail(ReplayShareProblem.ServiceFailed, Loc.T("Enter the share code from your friend.", "友だちの共有コードを入れてください。"));
                return false;
            }
            Code = joinCode;
            Status = ReplayShareStatus.Requesting;
            int request = _request;
            TransportLink link;
            try
            {
                link = await _links.JoinAsync(joinCode);
            }
            catch (Exception e) when (IsServiceError(e))
            {
                return FailRequest(request, e);
            }
            if (request != _request)
            {
                link?.Dispose();
                return false;
            }
            _link = link;
            _idle = 0f;
            Status = ReplayShareStatus.Active;
            return true;
        }

        /// <summary>送受信を進める（毎フレーム）。</summary>
        public void Update(float deltaTime)
        {
            if (_link == null)
            {
                return;
            }
            _events.Clear();
            _link.Update(_events);
            foreach (TransportLink.Event e in _events)
            {
                if (IsSender)
                {
                    HandleSender(e);
                }
                else
                {
                    HandleReceiver(e);
                }
            }
            if (_link == null)
            {
                return;
            }
            if (IsSender)
            {
                Sender.Pump((peer, data) => _link.Send(peer, data, true));
                return;
            }
            Receiver.Pump(data => _connected && _link.Send(0, data, true));
            if (Status == ReplayShareStatus.Active)
            {
                _idle += deltaTime;
                float limit = _connected ? StallTimeoutSeconds : ConnectTimeoutSeconds;
                if (_idle > limit)
                {
                    Receiver.Fail(ReplayShareProblem.Timeout);
                    Fail(ReplayShareProblem.Timeout, string.Empty);
                    return;
                }
            }
            if (Receiver.Closed)
            {
                // 終わりの知らせを送った。相手が切るのを少し待ってから閉じる（すぐ閉じると知らせが届かないことがある）。
                if (_closing < 0f)
                {
                    _closing = 0f;
                }
                _closing += deltaTime;
                if (_closing > CloseGraceSeconds)
                {
                    CloseLink();
                }
            }
        }

        /// <summary>やめる（送っていればコードを閉じる）。</summary>
        public void Stop()
        {
            _request++;
            CloseLink();
            Status = ReplayShareStatus.Idle;
            Problem = ReplayShareProblem.None;
            Detail = string.Empty;
            Code = string.Empty;
            Sender = null;
            Receiver = null;
            SavedPath = string.Empty;
            _connected = false;
            _idle = 0f;
            _closing = -1f;
        }

        public void Dispose()
        {
            Stop();
        }

        private void HandleSender(TransportLink.Event e)
        {
            switch (e.Kind)
            {
                case TransportLink.EventKind.Connected:
                    Sender.Connected(e.Peer);
                    break;
                case TransportLink.EventKind.Data:
                    if (Sender.Received(e.Peer, e.Data))
                    {
                        // 受け取り終えた（か断られた）。この相手とは切る。
                        Sender.Disconnected(e.Peer);
                        _link.Disconnect(e.Peer);
                    }
                    break;
                case TransportLink.EventKind.Disconnected:
                    Sender.Disconnected(e.Peer);
                    break;
            }
        }

        private void HandleReceiver(TransportLink.Event e)
        {
            switch (e.Kind)
            {
                case TransportLink.EventKind.Connected:
                    _connected = true;
                    _idle = 0f;
                    break;
                case TransportLink.EventKind.Data:
                    _idle = 0f;
                    Receiver.Received(e.Data);
                    if (Receiver.State == ReplayShareReceiveState.Complete)
                    {
                        // 保存してから、受け取ったと知らせる（Pump。保存できなければ、受け取れなかったと知らせる）。
                        string path = Store != null ? Store(Receiver.File, Receiver.SenderName) : null;
                        if (!string.IsNullOrEmpty(path))
                        {
                            SavedPath = path;
                            Status = ReplayShareStatus.Received;
                        }
                        else
                        {
                            Receiver.SaveFailed();
                            Fail(ReplayShareProblem.SaveFailed, string.Empty, keepLink: true);
                        }
                    }
                    else if (Receiver.State == ReplayShareReceiveState.Failed)
                    {
                        Fail(Receiver.Problem, string.Empty, keepLink: true);
                    }
                    break;
                case TransportLink.EventKind.Disconnected:
                    _connected = false;
                    if (Status == ReplayShareStatus.Active)
                    {
                        Receiver.Fail(ReplayShareProblem.Disconnected);
                        Fail(ReplayShareProblem.Disconnected, string.Empty);
                    }
                    else
                    {
                        // 受け取り終えた・うまくいかなかった後に、相手が切った。
                        CloseLink();
                    }
                    break;
            }
        }

        private bool FailRequest(int request, Exception error)
        {
            if (request == _request)
            {
                Debug.LogWarning($"リプレイの共有: サービスに断られました: {error.Message}");
                Fail(ReplayShareProblem.ServiceFailed, error.Message);
            }
            return false;
        }

        private void Fail(ReplayShareProblem problem, string detail, bool keepLink = false)
        {
            Problem = problem;
            Detail = detail ?? string.Empty;
            Status = ReplayShareStatus.Failed;
            if (!keepLink)
            {
                CloseLink();
            }
        }

        private void CloseLink()
        {
            _link?.Dispose();
            _link = null;
            _connected = false;
        }

        // サービスの問い合わせで起こりうる失敗（ネットワーク対戦の参加コードと同じ。docs/15 T6-10）と、通信路を作れない失敗。
        private static bool IsServiceError(Exception e)
        {
            return e is RequestFailedException || e is ServicesInitializationException || e is ArgumentException
                || e is InvalidOperationException;
        }
    }
}
