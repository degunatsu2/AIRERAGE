using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Airerage.Core.Ai;
using Airerage.Core.Match;
using Airerage.Core.Simulation;
using Airerage.Runtime;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Profile;
using Airerage.Runtime.Simulation;
using Airerage.Runtime.Social;
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Experimental.Rendering;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 台本の social の命令: ネットワークにつながずに、エモート・ピン・再戦の投票の印の描くところ（SocialHud）だけを、試合の画面に重ねる。
    /// </summary>
    public sealed class FilmSocial : MonoBehaviour
    {
        private readonly List<SocialEvent> _events = new List<SocialEvent>();
        private readonly List<float> _at = new List<float>();
        private readonly List<SocialEvent> _now = new List<SocialEvent>();

        /// <summary>social emote 人 番号 ／ social ping 人 種類の番号 x y ／ social vote 人 0。</summary>
        public static void Add(string[] a)
        {
            FilmSocial film = Object.FindFirstObjectByType<FilmSocial>();
            if (film == null)
            {
                film = new GameObject("FilmSocial").AddComponent<FilmSocial>();
            }
            Vector2 at = a.Length > 5 ? new Vector2(float.Parse(a[4], CultureInfo.InvariantCulture), float.Parse(a[5], CultureInfo.InvariantCulture)) : Vector2.zero;
            CommsKind kind = a[1] == "ping" ? CommsKind.Ping : a[1] == "vote" ? CommsKind.Chat : CommsKind.Emote;
            film._events.Add(new SocialEvent(kind, int.Parse(a[2]), byte.Parse(a[3]), at, 0f, film._events.Count, $"P{int.Parse(a[2]) + 1}", true));
            film._at.Add(Time.time);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
            {
                return;
            }
            LocalMatchRunner runner = Object.FindFirstObjectByType<LocalMatchRunner>();
            Camera view = Camera.main;
            if (runner == null || view == null)
            {
                return;
            }
            _now.Clear();
            for (int i = 0; i < _events.Count; i++)
            {
                _now.Add(_events[i].WithAge(Time.time - _at[i]));
            }
            ISimulationFeed feed = runner;
            SocialHud.DrawPings(_now, view, 0, feed.ColorOf, new Vector2(feed.GetState(0).Position.X, feed.GetState(0).Position.Y));
            foreach (SocialEvent e in _now)
            {
                CharacterState state = feed.GetState(e.Player);
                Vector3 head = view.WorldToScreenPoint(new Vector3(state.Position.X, state.Position.Y + 2.4f, 0f));
                var tail = new Vector2(head.x, Screen.height - head.y);
                SocialHud.DrawEmoteBubble(tail, e);
                if (e.Kind == CommsKind.Chat)
                {
                    SocialHud.DrawVoteMark(tail, 34f, e.Age);
                }
            }
        }
    }

    /// <summary>
    /// 台本（1 行に 1 つの命令。film_ui.py の説明）のとおりに画面を操作しながら、1 コマずつ PNG に撮る。写しのプロジェクトの中だけで使う。
    /// </summary>
    public sealed class FilmUi
    {
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private int _width = 960;
        private int _height = 540;
        private int _every = 2;
        private bool _hud;
        private string _folder;
        private int _shot;
        private int _step;
        private RenderTexture _target;
        private Texture2D _image;
        private MethodInfo _render;
        private Keyboard _keyboard;
        private Mouse _mouse;

        [UnityTest]
        [Timeout(3600000)]
        public IEnumerator Run()
        {
            LogAssert.ignoreFailingMessages = true;
            // 撮らないコマは描かない（描くのは Shoot だけ）。1080p で 1 コマ 0.5 秒かかっていたのが、0.01 秒になる。
            OnDemandRendering.renderFrameInterval = int.MaxValue;
            string root = Environment.GetEnvironmentVariable("AIRERAGE_FILM_OUT");
            foreach (string raw in File.ReadAllLines(Environment.GetEnvironmentVariable("AIRERAGE_FILM_SCRIPT")))
            {
                string line = raw.Split('#')[0].Trim();
                if (line.Length == 0)
                {
                    continue;
                }
                string[] a = line.Split(' ');
                switch (a[0])
                {
                    case "size":
                        _width = int.Parse(a[1]);
                        _height = int.Parse(a[2]);
                        break;
                    case "every":
                        _every = int.Parse(a[1]);
                        break;
                    case "hud":
                        _hud = a[1] == "on";
                        break;
                    case "boot":
                        Directory.CreateDirectory(root);
                        OnGuiCapture.SetScreen(_width, _height);
                        yield return null;
                        FilmClock.Begin(1f / 60f, root);
                        _keyboard = InputSystem.AddDevice<Keyboard>();
                        _mouse = InputSystem.AddDevice<Mouse>();
                        SceneManager.LoadScene("App");
                        yield return null;
                        break;
                    case "menu":
                        // メニューの最初の画面が出るまで待つ（出た最初のコマは次の命令で撮る）。
                        while (Object.FindFirstObjectByType<MenuScreens>() == null || Flow.IsLoading)
                        {
                            yield return Frame();
                        }
                        break;
                    case "loaded":
                        yield return Frame();
                        while (Flow.IsLoading)
                        {
                            yield return Frame();
                        }
                        break;
                    case "rec":
                        _folder = Path.Combine(root, a[1]);
                        Directory.CreateDirectory(_folder);
                        _shot = 0;
                        _step = 0;
                        FilmClock.Take(a[1], _every);
                        break;
                    case "stop":
                        _folder = null;
                        break;
                    case "wait":
                        for (int i = Mathf.RoundToInt(float.Parse(a[1], CultureInfo.InvariantCulture) * 60f); i > 0; i--)
                        {
                            yield return Frame();
                        }
                        break;
                    case "any":
                        Mark(line);
                        Menu.ContinueFromTitle();
                        break;
                    case "title":
                        Menu.ShowTitle();
                        break;
                    case "select":
                        Mark(line);
                        Select(a[1]);
                        break;
                    case "submit":
                        Mark(line);
                        ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, new BaseEventData(EventSystem.current), ExecuteEvents.submitHandler);
                        break;
                    case "cancel":
                        Mark(line);
                        ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, new BaseEventData(EventSystem.current), ExecuteEvents.cancelHandler);
                        break;
                    case "move":
                        Mark(line);
                        Move(a[1]);
                        break;
                    case "key":
                        Mark(line);
                        InputSystem.QueueStateEvent(_keyboard, new KeyboardState((Key)Enum.Parse(typeof(Key), a[1])));
                        yield return Frame();
                        yield return Frame();
                        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                        yield return Frame();
                        break;
                    case "hold":
                        // hold キー 秒: キーを押し続ける。
                        Mark(line);
                        InputSystem.QueueStateEvent(_keyboard, new KeyboardState((Key)Enum.Parse(typeof(Key), a[1])));
                        for (int i = Mathf.RoundToInt(float.Parse(a[2], CultureInfo.InvariantCulture) * 60f); i > 0; i--)
                        {
                            yield return Frame();
                        }
                        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                        yield return Frame();
                        break;
                    case "press":
                        // press 秒: マウスの右ボタン（攻撃）を、その間押し続ける（ためる技）。
                        Mark(line);
                        InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(Screen.width * 0.7f, Screen.height * 0.5f) }.WithButton(MouseButton.Right));
                        for (int i = Mathf.RoundToInt(float.Parse(a[1], CultureInfo.InvariantCulture) * 60f); i > 0; i--)
                        {
                            yield return Frame();
                        }
                        InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(Screen.width * 0.7f, Screen.height * 0.5f) });
                        yield return Frame();
                        break;
                    case "click":
                    {
                        // click [キー]: マウスの右ボタン（攻撃）を押す（キーを付けると、押したまま攻撃する。S なら下の攻撃）。
                        Mark(line);
                        if (a.Length > 1)
                        {
                            InputSystem.QueueStateEvent(_keyboard, new KeyboardState((Key)Enum.Parse(typeof(Key), a[1])));
                        }
                        InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(Screen.width * 0.7f, Screen.height * 0.5f) }.WithButton(MouseButton.Right));
                        for (int i = 0; i < 4; i++)
                        {
                            yield return Frame();
                        }
                        InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                        InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(Screen.width * 0.7f, Screen.height * 0.5f) });
                        break;
                    }
                    case "coin":
                    {
                        // coin 枚数: 1 人目を、その枚数のコインの左へ移して、右へ走らせる。
                        Mark(line);
                        LocalMatchRunner runner = Object.FindFirstObjectByType<LocalMatchRunner>();
                        var coin = ((ISimulationFeed)runner).Coins.Coins.First(c => c.Value == int.Parse(a[1]));
                        CharacterState state = runner.GetState(0);
                        state.Position = new System.Numerics.Vector3(coin.Position.X - 2.4f, coin.Position.Y + 0.3f, 0f);
                        state.Velocity = new System.Numerics.Vector3(11f, 1f, 0f);
                        runner.World.SetState(0, state);
                        break;
                    }
                    case "tobank":
                    {
                        // tobank 枚数 [連鎖]: 1 人目に所持コインを持たせて、今の拠点の輪の手前へ移す。
                        Mark(line);
                        LocalMatchRunner runner = Object.FindFirstObjectByType<LocalMatchRunner>();
                        ISimulationFeed feed = runner;
                        var spot = feed.BankSpots[Airerage.Core.Economy.BankRules.SpotAt(runner.World.Rules, feed.BankSpots.Count, runner.CurrentTick)].Position;
                        CharacterState state = runner.GetState(0);
                        state.Position = new System.Numerics.Vector3(spot.X - 3.2f, spot.Y - 0.4f, 0f);
                        state.Velocity = new System.Numerics.Vector3(12f, 1f, 0f);
                        state.Coins.Held = int.Parse(a[1]);
                        if (a.Length > 2)
                        {
                            state.CoinChain = int.Parse(a[2]);
                            state.CoinChainTick = runner.CurrentTick;
                        }
                        runner.World.SetState(0, state);
                        break;
                    }
                    case "camera":
                    {
                        // camera x y 距離: 全体を映すカメラを止めて、寄りのカメラにする（1 人用の画面の大きさは 30）。
                        Object.FindFirstObjectByType<Airerage.Runtime.Presentation.SharedCamera>().enabled = false;
                        float[] v = a.Skip(1).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                        ((Behaviour)Camera.main.GetComponent("CinemachineBrain")).enabled = false;
                        Camera.main.transform.position = new Vector3(v[0], v[1], -v[2]);
                        break;
                    }
                    case "anime":
                        // anime on|off: アニメ調の動き（docs/26 8.8）を見せるか。
                        Airerage.Runtime.Settings.MotionSettings.Anime = a[1] == "on";
                        break;
                    case "rules":
                        // rules 番号: オプションの RULES のプリセット（1 がミッション）。
                        PlayerPrefs.SetInt("Rules.Preset2", int.Parse(a[1]));
                        break;
                    case "match":
                    {
                        // match ステージのシーン 人数 [時間を計るか]: CPU だけの試合。
                        StageDefinition stage = Flow.Stages.Stages.First(s => s.SceneName == a[1]);
                        int count = int.Parse(a[2]);
                        Flow.StartLocal(stage, Enumerable.Range(0, count).Select(i => LocalPlayerSetup.Cpu(i % 9, (CpuLevel)3)).ToArray(), timed: true, single: true);
                        break;
                    }
                    case "play":
                    {
                        // play ステージのシーン 人数 キャラクターの番号 [チームの数]: 1 人目はキーボード（key で動かす）、ほかは CPU（弱い）。
                        StageDefinition stage = Flow.Stages.Stages.First(s => s.SceneName == a[1]);
                        int own = a.Length > 3 ? int.Parse(a[3]) : 0;
                        int teams = a.Length > 4 ? int.Parse(a[4]) : 0;
                        Flow.StartLocal(stage, Enumerable.Range(0, int.Parse(a[2])).Select(i =>
                        {
                            LocalPlayerSetup one = i == 0
                                ? new LocalPlayerSetup(new InputDevice[] { _keyboard, _mouse }, "KEYBOARD", own) : LocalPlayerSetup.Cpu((own + i) % 8, (CpuLevel)0);
                            one.Team = (byte)(teams > 0 ? 1 + i % teams : 0);
                            return one;
                        }).ToArray(), timed: true, single: true);
                        break;
                    }
                    case "timeattack":
                        // timeattack ステージのシーン キャラクターの番号: タイムアタック（1 人）を始める。
                        Flow.StartLocal(Flow.Stages.Stages.First(s => s.SceneName == a[1]),
                            new[] { new LocalPlayerSetup(new InputDevice[] { _keyboard, _mouse }, "KEYBOARD", int.Parse(a[2])) }, timed: false, single: true, timeAttack: true);
                        break;
                    case "sweep":
                    {
                        // sweep [残す枚数]: 1 人目をコインの所へ順に移して、全部（残す枚数まで）拾う。
                        LocalMatchRunner runner = Object.FindFirstObjectByType<LocalMatchRunner>();
                        int keep = a.Length > 1 ? int.Parse(a[1]) : 0;
                        for (int guard = 0; guard < 6000 && !runner.World.Match.HasEnded; guard++)
                        {
                            var coins = ((ISimulationFeed)runner).Coins.Coins.Where(c => c.Value > 0).ToArray();
                            if (coins.Length <= keep)
                            {
                                break;
                            }
                            CharacterState state = runner.GetState(0);
                            state.Position = new System.Numerics.Vector3(coins[0].Position.X, coins[0].Position.Y, 0f);
                            state.Velocity = System.Numerics.Vector3.Zero;
                            runner.World.SetState(0, state);
                            yield return Frame();
                        }
                        break;
                    }
                    case "tutorial":
                        // tutorial: チュートリアルを始める。
                        Flow.StartTutorial();
                        break;
                    case "social":
                        // social 種類 人 番号 [x y]: 届いたエモート・定型文・ピンを出す（ネットワークにはつながず、描くところだけ）。
                        FilmSocial.Add(a);
                        break;
                    case "state":
                    {
                        // state 番号 名前=値 …: 試合の中の人の状態を書き換える（gauge x y vx vy by〈最後に攻撃した人〉 combo〈受けているコンボの数〉 bank held fatal〈FATAL を受けた数を足す〉 back〈復帰までのティック〉 cool1 cool2〈技が使えるまでのティック〉 item〈アイテムの番号。拾ったことにする〉 mission〈0 まだ・1 達成・2 失敗〉 out〈1 で脱落〉）。
                        Mark(line);
                        LocalMatchRunner runner = Object.FindFirstObjectByType<LocalMatchRunner>();
                        int who = int.Parse(a[1]);
                        CharacterState state = runner.GetState(who);
                        foreach (string pair in a.Skip(2))
                        {
                            string[] kv = pair.Split('=');
                            float v = float.Parse(kv[1], CultureInfo.InvariantCulture);
                            switch (kv[0])
                            {
                                case "gauge": state.Combat.Gauge = (int)v; break;
                                case "x": state.Position.X = v; break;
                                case "y": state.Position.Y = v; break;
                                case "vx": state.Velocity.X = v; break;
                                case "vy": state.Velocity.Y = v; break;
                                case "by": state.Combat.HasLastAttacker = true; state.Combat.LastAttacker = (byte)v; break;
                                case "bank": state.Coins.Banked = (int)v; break;
                                case "fatal": state.Combat.FatalHitCount += (int)v; break;
                                case "parry": state.Combat.JustGuardCount += (int)v; break;
                                case "combo": state.Combat.ComboCount = (int)v; state.Combat.ComboDamage = (int)v * 6; break;
                                case "back": state.Combat.RespawnTicksLeft = (int)v; break;
                                case "held": state.Coins.Held = (int)v; break;
                                case "cool1": state.Combat.Special1CooldownTicksLeft = (int)v; break;
                                case "cool2": state.Combat.Special2CooldownTicksLeft = (int)v; break;
                                case "item": state.Items.Item0 = state.Items.LastPicked = (byte)v; state.Items.PickupCount++; break;
                                case "mission": state.Mission.Result = (MissionResult)(int)v; break;
                                case "out": state.Combat.Eliminated = v > 0f; break;
                                default: Assert.Fail($"知らない名前: {pair}"); break;
                            }
                        }
                        runner.World.SetState(who, state);
                        break;
                    }
                    case "toast":
                    {
                        // toast 種類 数 名前: 実績などの知らせを出す（種類は RewardNoticeKind の名前。数はレベルかポイント）。
                        Mark(line);
                        RewardToastHud.Find().Show(new[]
                        {
                            new RewardNotice
                            {
                                Kind = (RewardNoticeKind)Enum.Parse(typeof(RewardNoticeKind), a[1]), Key = "film", Level = int.Parse(a[2]), Points = int.Parse(a[2]),
                                NameEn = string.Join(" ", a.Skip(3)), NameJa = string.Join(" ", a.Skip(3)),
                            },
                        });
                        break;
                    }
                    case "skip":
                    {
                        // skip 秒: 試合の時計だけを進める（始まりのティックを前へずらす。拠点の移動やホットエリアの予定が早く来る。残り時間は変わらない）。
                        MatchRules rules = Object.FindFirstObjectByType<LocalMatchRunner>().World.Rules;
                        rules.CountdownTicks -= Mathf.RoundToInt(float.Parse(a[1], CultureInfo.InvariantCulture) * 60f);
                        break;
                    }
                    case "ends":
                    {
                        // ends 秒: 試合の残り時間を変える。
                        LocalMatchRunner runner = Object.FindFirstObjectByType<LocalMatchRunner>();
                        MatchRules rules = runner.World.Rules;
                        rules.DurationTicks = runner.CurrentTick - rules.CountdownTicks + Mathf.RoundToInt(float.Parse(a[1], CultureInfo.InvariantCulture) * 60f);
                        break;
                    }
                    case "until":
                        // until 部品 メンバー 値 [最大の秒数]: 部品のメンバーが値になるまで進める。
                        for (int i = (a.Length > 4 ? int.Parse(a[4]) : 60) * 60; i > 0 && !Reached(a[1], a[2], a[3]); i--)
                        {
                            yield return Frame();
                        }
                        break;
                    case "set":
                    {
                        // set 部品 メンバー 値（数）
                        Component target = Find(a[1]);
                        MemberInfo member = (MemberInfo)target.GetType().GetProperty(a[2], Any) ?? target.GetType().GetField(a[2], Any);
                        SetMember(target, member, a[3]);
                        break;
                    }
                    case "call":
                    {
                        Component target = Find(a[1]);
                        MethodInfo method = target.GetType().GetMethods(Any).First(m => m.Name == a[2] && m.GetParameters().Length == a.Length - 3);
                        ParameterInfo[] parameters = method.GetParameters();
                        method.Invoke(target, parameters.Select((p, i) => Parse(p.ParameterType, a[i + 3])).ToArray());
                        break;
                    }
                    default:
                        Assert.Fail($"知らない命令: {line}");
                        break;
                }
            }
            FilmClock.Write(Path.Combine(root, "events.tsv"));
            FilmClock.End();
            OnDemandRendering.renderFrameInterval = 1;
            InputSystem.RemoveDevice(_keyboard);
            InputSystem.RemoveDevice(_mouse);
        }

        private static GameFlow Flow => Object.FindFirstObjectByType<GameFlow>();
        private static MenuScreens Menu => Object.FindFirstObjectByType<MenuScreens>();

        private static void Mark(string line) => Debug.Log($"FILM {FilmClock.Elapsed:F3} {line}");

        private static Component Find(string type)
        {
            Component found = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.GetType().Name == type);
            Assert.That(found, Is.Not.Null, $"部品が見つからない: {type}");
            return found;
        }

        private static object Parse(Type type, string text)
        {
            if (type == typeof(string))
            {
                return text;
            }
            if (type.IsEnum)
            {
                return Enum.Parse(type, text);
            }
            return text == "null" ? null : Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
        }

        private static void SetMember(object target, MemberInfo member, string text)
        {
            if (member is PropertyInfo property)
            {
                property.SetValue(target, Parse(property.PropertyType, text));
            }
            else if (member is FieldInfo field)
            {
                field.SetValue(target, Parse(field.FieldType, text));
            }
            else
            {
                Assert.Fail("メンバーが見つからない");
            }
        }

        private static bool Reached(string type, string name, string value)
        {
            Component target = Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.GetType().Name == type);
            if (target == null)
            {
                return false;
            }
            object current = target.GetType().GetProperty(name, Any)?.GetValue(target) ?? target.GetType().GetField(name, Any)?.GetValue(target);
            return string.Equals(Convert.ToString(current, CultureInfo.InvariantCulture), value, StringComparison.OrdinalIgnoreCase);
        }

        private static void Select(string name)
        {
            Selectable found = Object.FindObjectsByType<Selectable>(FindObjectsSortMode.None).FirstOrDefault(s => s.gameObject.name == name && s.isActiveAndEnabled);
            Assert.That(found, Is.Not.Null, $"項目が見つからない: {name}（あるもの: {string.Join(", ", Object.FindObjectsByType<Selectable>(FindObjectsSortMode.None).Select(s => s.gameObject.name))}）");
            EventSystem.current.SetSelectedGameObject(found.gameObject);
        }

        private static void Move(string way)
        {
            var data = new AxisEventData(EventSystem.current)
            {
                moveDir = way == "up" ? MoveDirection.Up : way == "down" ? MoveDirection.Down : way == "left" ? MoveDirection.Left : MoveDirection.Right,
            };
            data.moveVector = way == "up" ? Vector2.up : way == "down" ? Vector2.down : way == "left" ? Vector2.left : Vector2.right;
            ExecuteEvents.Execute(EventSystem.current.currentSelectedGameObject, data, ExecuteEvents.moveHandler);
        }

        // 絵に写すカメラ（メニューに立つ本人・技の見本）は、描く間隔の設定が効かず毎コマ描かれる。撮るとき（Shoot）だけ中身を描かせる。
        private readonly Dictionary<Camera, int> _offscreen = new Dictionary<Camera, int>();

        private void DrawOffscreen(bool draw)
        {
            foreach (Camera camera in Camera.allCameras)
            {
                if (camera.targetTexture == null)
                {
                    continue;
                }
                if (camera.cullingMask != 0)
                {
                    _offscreen[camera] = camera.cullingMask;
                }
                if (draw && _offscreen.TryGetValue(camera, out int mask))
                {
                    // Game ビューの描画の口は、絵に写すカメラを描かない。
                    camera.cullingMask = mask;
                    camera.Render();
                }
                camera.cullingMask = 0;
            }
        }

        // 1 コマ進めて、撮っている間なら保存する。
        private IEnumerator Frame()
        {
            DrawOffscreen(false);
            yield return null;
            if (_folder == null)
            {
                yield break;
            }
            if (_step++ % _every != 0)
            {
                PassHud();
                yield break;
            }
            Shoot(Path.Combine(_folder, $"{_shot++:00000}.jpg"));
        }

        // 残さないコマも、OnGUI だけは描く。札の場所の取り合いや、OnGUI の中で進む動きは、毎コマ描かれる前提で書いてあるため
        // （描かないと、札がほかの表示をよけなかったり、動きが半分の速さになったりする）。3D の絵は描かない。
        private void PassHud()
        {
            if (!_hud || _target == null)
            {
                return;
            }
            Camera[] cameras = Camera.allCameras;
            foreach (Camera camera in cameras)
            {
                camera.enabled = false;
            }
            _render.Invoke(null, new object[] { _target, 0, new Vector2(-1000f, -1000f), false, true });
            foreach (Camera camera in cameras)
            {
                camera.enabled = true;
            }
        }

        // 遊んでいるときと同じ描き方で撮る: エディタの Game ビューの描画（カメラ → 画面に重ねる uGUI → OnGUI）を、画面のないバッチモードで呼ぶ。
        // （前は自分で重ねていたが、OnGUI の切り取る範囲や重なる順が本物と違うことがあった。）
        private void Shoot(string path)
        {
            if (_target == null)
            {
                // シェーダーの用意ができるまで待つ（裏で用意する間は、空などが灰色の代わりの絵になる）。
                ShaderUtil.allowAsyncCompilation = false;
                _target = new RenderTexture(_width, _height, 24, SystemInfo.GetGraphicsFormat(DefaultFormat.LDR));
                // 作っておかないと、描画の口がエディタごと落ちる。
                _target.Create();
                _image = new Texture2D(_width, _height, TextureFormat.RGB24, false);
                _render = typeof(EditorGUIUtility).GetMethod("RenderPlayModeViewCamerasInternal", Any);
                Assert.That(_render, Is.Not.Null, "Game ビューの描画の口がない（Unity の版が変わった）");
            }
            // 骨で動く網は、描く前に今の骨の位置で計算し直させる（しないと、画面のないバッチモードでは、体だけが古い姿勢のまま写る）。
            foreach (SkinnedMeshRenderer skin in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
            {
                skin.forceMatrixRecalculationPerRender = true;
            }
            DrawOffscreen(true);
            _render.Invoke(null, new object[] { _target, 0, new Vector2(-1000f, -1000f), false, _hud });
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = _target;
            _image.ReadPixels(new Rect(0f, 0f, _width, _height), 0, 0);
            _image.Apply(false);
            RenderTexture.active = previous;
            File.WriteAllBytes(path, _image.EncodeToJPG(97));
        }
    }
}
