using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Airerage.Net
{
    /// <summary>
    /// ホストの公開の部屋を一覧のサービスに載せておく（docs/23_quality_up_plan.md T10-24。O-1）。毎フレーム「今載せたい中身」（載せない
    /// ときは null）を渡すと、載せる・変わったら載せ直す・生きていることを知らせる・外す、をサービスの回数の制限の中で行う。
    /// - 問い合わせは同時に 1 つだけ。結果はメインのスレッドで毎フレーム見る（Unity のサービスはメインのスレッドから呼ぶ）。
    /// - 失敗したら少し待ってやり直す（2 秒から倍にして 30 秒まで）。載せている部屋への知らせが 3 回続けて失敗したら、部屋が消えたとみなして
    ///   載せ直す（古い部屋は知らせが来ないので、サービスがしばらくして一覧から外す）。
    /// - 外すのは、載せたくなくなった次のフレーム。ゲームを終えるときは Abandon で外す求めだけを送る。
    /// </summary>
    public sealed class PublicRoom
    {
        /// <summary>生きていることを知らせる間隔（サービスは 30 秒に 5 回まで。知らせがないと一覧に出なくなる）【仮】。</summary>
        public const float HeartbeatSeconds = 10f;

        /// <summary>中身の載せ直しの最短の間隔（サービスは 1 分に 60 回まで）【仮】。</summary>
        public const float UpdateSeconds = 2f;

        /// <summary>失敗したときに待つ時間の初め（失敗が続くと倍にする）。</summary>
        public const float RetryFirstSeconds = 2f;

        /// <summary>失敗したときに待つ時間の上限。</summary>
        public const float RetryMaxSeconds = 30f;

        /// <summary>載せている部屋への知らせが続けて失敗したら載せ直す回数。</summary>
        public const int FailuresBeforeReopen = 3;

        private enum Request
        {
            None,
            Open,
            Update,
            Heartbeat,
            Close,
        }

        private readonly IRoomDirectory _directory;
        private Task _pending;
        private Task<string> _opening;
        private Request _request;
        private RoomListing _sending;
        private string _id = string.Empty;
        private RoomListing _listed;
        private float _sinceUpdate;
        private float _sinceHeartbeat;
        private float _retryWait;
        private float _retryDelay = RetryFirstSeconds;
        private int _failures;

        public PublicRoom(IRoomDirectory directory)
        {
            _directory = directory ?? throw new ArgumentNullException(nameof(directory));
        }

        /// <summary>一覧に載っているか（載せる求めが通った）。</summary>
        public bool IsListed => _id.Length > 0;

        /// <summary>載っている部屋の ID（載っていなければ空）。</summary>
        public string Id => _id;

        /// <summary>載っている中身（載っていなければ既定）。</summary>
        public RoomListing Listed => _listed;

        /// <summary>問い合わせの途中か。</summary>
        public bool Busy => _pending != null;

        /// <summary>最後の失敗の理由（うまくいったら空）。</summary>
        public string Problem { get; private set; } = string.Empty;

        /// <summary>
        /// 進める（毎フレーム）。desired は今載せたい中身（載せないなら null。満員でも載せる。満員の部屋は一覧で選べない）。
        /// </summary>
        public void Update(float deltaTime, RoomListing? desired)
        {
            float dt = Math.Max(0f, deltaTime);
            _sinceUpdate += dt;
            _sinceHeartbeat += dt;
            if (_pending != null)
            {
                if (!_pending.IsCompleted)
                {
                    return;
                }
                Finish();
            }
            if (_retryWait > 0f)
            {
                _retryWait -= dt;
                // 待っている間でも、載せたくなくなったら外しにいく（ホストが部屋をやめた）。
                if (desired.HasValue || !IsListed)
                {
                    return;
                }
            }
            if (!desired.HasValue)
            {
                if (IsListed)
                {
                    Start(Request.Close, _directory.CloseAsync(_id), _listed);
                }
                return;
            }
            RoomListing want = desired.Value;
            if (!IsListed)
            {
                _opening = _directory.OpenAsync(want);
                Start(Request.Open, _opening, want);
                return;
            }
            if (!want.SameContent(_listed) && _sinceUpdate >= UpdateSeconds)
            {
                Start(Request.Update, _directory.UpdateAsync(_id, want), want);
                return;
            }
            if (_sinceHeartbeat >= HeartbeatSeconds)
            {
                Start(Request.Heartbeat, _directory.HeartbeatAsync(_id), _listed);
            }
        }

        /// <summary>
        /// ゲームを終える・部屋をやめる: 載っている部屋を外す求めだけを送り、結果は待たない（届かなくても、知らせが止まった部屋はサービスが
        /// しばらくして一覧から外す）。
        /// </summary>
        public void Abandon()
        {
            string id = _id;
            Task<string> opening = _request == Request.Open ? _opening : null;
            _id = string.Empty;
            _listed = default;
            _pending = null;
            _opening = null;
            _request = Request.None;
            if (id.Length > 0)
            {
                Forget(_directory.CloseAsync(id), id);
            }
            else if (opening != null)
            {
                // 載せる途中なら、載ったところで外す。
                opening.ContinueWith(t =>
                {
                    if (t.Status == TaskStatus.RanToCompletion && !string.IsNullOrEmpty(t.Result))
                    {
                        Forget(_directory.CloseAsync(t.Result), t.Result);
                    }
                }, MainScheduler());
            }
        }

        private void Start(Request request, Task task, RoomListing sending)
        {
            _request = request;
            _pending = task ?? Task.CompletedTask;
            _sending = sending;
            if (_pending.IsCompleted)
            {
                // 偽物の一覧などで、すぐに終わった。
                Finish();
            }
        }

        private void Finish()
        {
            Task task = _pending;
            Request request = _request;
            _pending = null;
            _request = Request.None;
            if (task.Status != TaskStatus.RanToCompletion)
            {
                if (request == Request.Open)
                {
                    _opening = null;
                }
                Exception error = task.Exception?.GetBaseException();
                Problem = error != null ? error.Message : "canceled";
                Debug.LogWarning($"PublicRoom: 部屋の一覧の {request} に失敗しました（{_retryDelay:0} 秒後にやり直す）: {error}");
                _retryWait = _retryDelay;
                _retryDelay = Math.Min(RetryMaxSeconds, _retryDelay * 2f);
                if (request == Request.Update || request == Request.Heartbeat)
                {
                    if (++_failures >= FailuresBeforeReopen)
                    {
                        // 部屋が消えた（期限切れなど）とみなして、次は載せ直す。
                        Debug.LogWarning($"PublicRoom: 部屋 {_id} への知らせが {_failures} 回続けて失敗したので、載せ直します");
                        Forget(_directory.CloseAsync(_id), _id);
                        _id = string.Empty;
                        _listed = default;
                        _failures = 0;
                    }
                }
                else if (request == Request.Close)
                {
                    // 外せなくても、こちらでは載っていないことにする（知らせが止まれば、サービスがしばらくして一覧から外す）。
                    _id = string.Empty;
                    _listed = default;
                }
                return;
            }
            Problem = string.Empty;
            _retryDelay = RetryFirstSeconds;
            _failures = 0;
            switch (request)
            {
                case Request.Open:
                    string id = _opening != null ? _opening.Result : string.Empty;
                    _opening = null;
                    _id = id ?? string.Empty;
                    _listed = _sending.WithId(_id, DateTime.UtcNow.Ticks);
                    _sinceUpdate = 0f;
                    _sinceHeartbeat = 0f;
                    break;
                case Request.Update:
                    _listed = _sending.WithId(_id, _listed.CreatedTicks);
                    _sinceUpdate = 0f;
                    // 載せ直しも生きている知らせになる。
                    _sinceHeartbeat = 0f;
                    break;
                case Request.Heartbeat:
                    _sinceHeartbeat = 0f;
                    break;
                case Request.Close:
                    _id = string.Empty;
                    _listed = default;
                    break;
            }
        }

        // 続きを走らせる所（Unity のメインのスレッド。テストなどで同期の文脈がなければ今の所）。
        private static TaskScheduler MainScheduler()
        {
            return System.Threading.SynchronizationContext.Current != null
                ? TaskScheduler.FromCurrentSynchronizationContext()
                : TaskScheduler.Current;
        }

        // 結果を待たない求め（失敗は記録だけ残す）。
        private static void Forget(Task task, string id)
        {
            if (task == null)
            {
                return;
            }
            task.ContinueWith(t => Debug.LogWarning($"PublicRoom: 部屋 {id} を一覧から外せませんでした: {t.Exception?.GetBaseException()}"),
                TaskContinuationOptions.OnlyOnFaulted);
        }
    }
}
