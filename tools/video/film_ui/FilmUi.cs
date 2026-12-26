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
using Airerage.Runtime.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 台本（1 行に 1 つの命令。film_ui.py の説明）のとおりに画面を操作しながら、1 コマずつ PNG に撮る。写しのプロジェクトの中だけで使う。
    /// </summary>
    public sealed class FilmUi
    {
        private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private int _width = 960;
        private int _height = 540;
        private int _every = 2;
        private bool _world = true;
        private bool _hud;
        private string _folder;
        private int _shot;
        private int _step;
        private Camera _camera;
        private RenderTexture _back;
        private Texture2D _backImage;
        private RenderTexture _target;
        private Texture2D _image;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private bool _fresh;

        [UnityTest]
        [Timeout(3600000)]
        public IEnumerator Run()
        {
            LogAssert.ignoreFailingMessages = true;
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
                    case "world":
                        _world = a[1] == "on";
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
                        FilmClock.Zero();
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
                        // play ステージのシーン 人数 キャラクターの番号: 1 人目はキーボード（key で動かす）、ほかは CPU（弱い）。
                        StageDefinition stage = Flow.Stages.Stages.First(s => s.SceneName == a[1]);
                        int own = a.Length > 3 ? int.Parse(a[3]) : 0;
                        Flow.StartLocal(stage, Enumerable.Range(0, int.Parse(a[2])).Select(i => i == 0
                            ? new LocalPlayerSetup(new InputDevice[] { _keyboard, _mouse }, "KEYBOARD", own) : LocalPlayerSetup.Cpu((own + i) % 9, (CpuLevel)0)).ToArray(), timed: true, single: true);
                        break;
                    }
                    case "state":
                    {
                        // state 番号 名前=値 …: 試合の中の人の状態を書き換える（gauge x y vx vy by〈最後に攻撃した人〉 bank held fatal〈FATAL を受けた数を足す〉 back〈復帰までのティック〉 cool1 cool2〈技が使えるまでのティック〉 item〈アイテムの番号。拾ったことにする〉）。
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
                                case "back": state.Combat.RespawnTicksLeft = (int)v; break;
                                case "held": state.Coins.Held = (int)v; break;
                                case "cool1": state.Combat.Special1CooldownTicksLeft = (int)v; break;
                                case "cool2": state.Combat.Special2CooldownTicksLeft = (int)v; break;
                                case "item": state.Items.Item0 = state.Items.LastPicked = (byte)v; state.Items.PickupCount++; break;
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

        // 1 コマ進めて、撮っている間なら保存する。
        private IEnumerator Frame()
        {
            yield return null;
            if (_folder == null || _step++ % _every != 0)
            {
                yield break;
            }
            Shoot(Path.Combine(_folder, $"{_shot++:00000}.jpg"));
        }

        private void Shoot(string path)
        {
            if (_back == null)
            {
#if UNITY_EDITOR
                // シェーダーの用意ができるまで待つ（裏で用意する間は、空などが灰色の代わりの絵になる）。
                UnityEditor.ShaderUtil.allowAsyncCompilation = false;
#endif
                _back = new RenderTexture(_width, _height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _target = new RenderTexture(_width, _height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                _image = new Texture2D(_width, _height, TextureFormat.RGB24, false);
                _camera = new GameObject("FilmCamera").AddComponent<Camera>();
                Object.DontDestroyOnLoad(_camera.gameObject);
                _camera.enabled = false;
                _camera.clearFlags = CameraClearFlags.SolidColor;
                _camera.backgroundColor = Color.black;
                _camera.orthographic = true;
                _camera.nearClipPlane = 0.1f;
                _camera.farClipPlane = 50f;
                _camera.cullingMask = 0;
                _camera.targetTexture = _target;
                _camera.transform.position = new Vector3(0f, 5000f, 0f);
                var picture = new GameObject("FilmBack", typeof(RectTransform)).AddComponent<Canvas>();
                Object.DontDestroyOnLoad(picture.gameObject);
                picture.gameObject.layer = 5;
                // 作ったばかりの Canvas は「ワールド空間」なので、撮影のカメラに付ける。
                picture.renderMode = RenderMode.ScreenSpaceCamera;
                picture.worldCamera = _camera;
                picture.planeDistance = 10f;
                picture.sortingOrder = -30000;
                var image = new GameObject("Picture", typeof(RectTransform)).AddComponent<RawImage>();
                image.gameObject.layer = 5;
                image.rectTransform.SetParent(picture.transform, false);
                image.rectTransform.anchorMin = Vector2.zero;
                image.rectTransform.anchorMax = Vector2.one;
                image.rectTransform.offsetMin = Vector2.zero;
                image.rectTransform.offsetMax = Vector2.zero;
                // 透明度のない絵に写してから重ねる（カメラが透明度 0 で描いた所も見えるように）。
                _backImage = new Texture2D(_width, _height, TextureFormat.RGB24, false);
                image.texture = _backImage;
                image.raycastTarget = false;
            }
            Camera world = Camera.main;
            if (world == null)
            {
                world = Camera.allCameras.Where(c => c != _camera && c.targetTexture == null).OrderBy(c => c.depth).LastOrDefault();
            }
            if (world != null && (_world || !_fresh))
            {
                _fresh = true;
                RenderTexture before = world.targetTexture;
                world.targetTexture = _back;
                world.Render();
                world.targetTexture = before;
                RenderTexture active = RenderTexture.active;
                RenderTexture.active = _back;
                _backImage.ReadPixels(new Rect(0f, 0f, _width, _height), 0, 0);
                _backImage.Apply(false);
                RenderTexture.active = active;
            }
            foreach (Canvas canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (canvas.isRootCanvas && canvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = _camera;
                    canvas.planeDistance = 10f;
                }
                if (canvas.isRootCanvas && canvas.worldCamera == _camera)
                {
                    _camera.cullingMask |= 1 << canvas.gameObject.layer;
                }
            }
            Canvas.ForceUpdateCanvases();
            _camera.Render();
            RenderTexture previous = RenderTexture.active;
            RenderTexture final = _target;
            if (_hud)
            {
                final = PaintHud();
            }
            RenderTexture.active = final;
            _image.ReadPixels(new Rect(0f, 0f, _width, _height), 0, 0);
            _image.Apply(false);
            RenderTexture.active = previous;
            File.WriteAllBytes(path, _image.EncodeToJPG(97));
        }

        private RenderTexture _hudTarget;
        private readonly Dictionary<Type, bool> _hasGui = new Dictionary<Type, bool>();

        // OnGUI の表示を、奥から（GUI.depth の大きい順に）重ねる。
        private RenderTexture PaintHud()
        {
            if (_hudTarget == null)
            {
                _hudTarget = new RenderTexture(_width, _height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
            }
            Graphics.CopyTexture(_target, _hudTarget);
            RenderTexture.active = _hudTarget;
            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, _width, _height, 0f);
            GL.Viewport(new Rect(0f, 0f, _width, _height));
            try
            {
                var found = new List<(int Depth, MonoBehaviour Behaviour)>();
                foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.InstanceID))
                {
                    Type type = behaviour.GetType();
                    if (!_hasGui.TryGetValue(type, out bool has))
                    {
                        has = type.Namespace != null && type.Namespace.StartsWith("Airerage", StringComparison.Ordinal) && type.GetMethod("OnGUI", Any) != null;
                        _hasGui[type] = has;
                    }
                    if (has && behaviour.isActiveAndEnabled)
                    {
                        found.Add((Paint(behaviour, EventType.Layout), behaviour));
                    }
                }
                foreach ((int _, MonoBehaviour behaviour) in found.OrderByDescending(f => f.Depth))
                {
                    Paint(behaviour, EventType.Repaint);
                }
            }
            finally
            {
                GL.PopMatrix();
            }
            return _hudTarget;
        }

        private int Paint(MonoBehaviour behaviour, EventType type)
        {
            Type utility = typeof(GUIUtility);
            object state = Activator.CreateInstance(typeof(GUI).Assembly.GetType("UnityEngine.ObjectGUIState", true), true);
            Event before = Event.current;
            int depth = 0;
            utility.GetMethod("BeginContainer", Any).Invoke(null, new[] { state });
            try
            {
                Event.current = new Event { type = type, mousePosition = new Vector2(-1000f, -1000f) };
                utility.GetMethod("ResetGlobalState", Any).Invoke(null, null);
                GUI.depth = 0;
                Type clip = typeof(GUI).Assembly.GetType("UnityEngine.GUIClip", true);
                MethodInfo push = clip.GetMethod("Internal_Push", Any, null, new[] { typeof(Rect), typeof(Vector2), typeof(Vector2), typeof(bool) }, null);
                push.Invoke(null, new object[] { new Rect(0f, 0f, _width, _height), Vector2.zero, Vector2.zero, true });
                try
                {
                    behaviour.GetType().GetMethod("OnGUI", Any).Invoke(behaviour, null);
                    depth = GUI.depth;
                }
                catch (TargetInvocationException e) when (type == EventType.Layout)
                {
                    Debug.LogWarning($"OnGUI の並べ方を読めない: {behaviour.GetType().Name} {e.InnerException?.Message}");
                }
                finally
                {
                    clip.GetMethod("Internal_Pop", Any).Invoke(null, null);
                }
            }
            finally
            {
                utility.GetMethod("Internal_EndContainer", Any).Invoke(null, null);
                Event.current = before;
            }
            return depth;
        }
    }
}
