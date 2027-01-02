using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Airerage.Core.Ai;
using Airerage.Core.Combat;
using Airerage.Core.Common;
using Airerage.Core.Input;
using Airerage.Core.Items;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.DebugTools;
using Airerage.Runtime.Flow;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Settings;
using Airerage.Runtime.Simulation;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NVector2 = System.Numerics.Vector2;
using NVector3 = System.Numerics.Vector3;
using Object = UnityEngine.Object;
using SimInput = Airerage.Core.Input.PlayerInput;

namespace Airerage.PlayMode.Tests
{
    /// <summary>
    /// 人型の 3D モデルの動きを、本物のシミュレーションを台本の入力で動かして 1 ティックずつ撮る（docs/27 12 章。見た目の確認用で、名前で
    /// 選んだときだけ動く）。1 フレームを 1/60 秒に決めて進めるので、描くのが遅い PC で撮っても動きの速さは変わらない。
    /// 環境変数: AIRERAGE_FILM_TAKES = 撮る場面（カンマ区切り。なければ全部）、AIRERAGE_FILM_SIZE = 幅x高さ（なければ 640x480）、
    /// AIRERAGE_FILM_ZOOM = 寄り具合（なければ 1）、AIRERAGE_FILM_TURN = カメラを縦の軸の周りに回す角度（なければ 0。右を向いた人の正面は -90）、AIRERAGE_FILM_RISE = 見る高さをずらす長さ（m。足もとは -0.7）、AIRERAGE_FILM_EVERY = 何ティックごとに撮るか（なければ 1）、AIRERAGE_FILM_FULL = 1 なら試合と同じ画質（影・画面の効果）で描く、
    /// AIRERAGE_FILM_AA = 縁をなめらかにする倍数（なければ 4。1 にすると、GPU のない PC では数倍速い。2 は、GPU のないクラウドでは真っ黒に写る）、
    /// AIRERAGE_FILM_CLEAN = 1 なら検証用の枠と線を写さない、AIRERAGE_FILM_SMOOTH = 1 ならアニメ調の動き（docs/26 8.8）を使わない。
    /// 絵は Logs/Film/場面/0000.png（番号はティック）。xvfb-run と -force-glcore で動かす。
    /// </summary>
    [Explicit("動きを撮るときだけ")]
    public sealed class MotionFilmTests
    {
        private const string Folder = "Logs/Film";
        private const string Character = "StormRunner";

        // ATHLETIC の床の上の、障害物のない所（m）。
        private static readonly NVector3 Floor = new NVector3(0f, 0.9f, 0f);

        /// <summary>台本の 1 区切り: Ticks の間、同じ操作を続ける。</summary>
        private readonly struct Beat
        {
            public readonly int Ticks;
            public readonly float Move;
            public readonly float Up;
            public readonly InputButtons Buttons;
            public readonly Vector2 Aim;
            public readonly Action<SimulationRunner> Before;

            public Beat(int ticks, float move = 0f, InputButtons buttons = InputButtons.None, float up = 0f, Vector2 aim = default, Action<SimulationRunner> before = null)
            {
                Ticks = ticks;
                Move = move;
                Up = up;
                Buttons = buttons;
                Aim = aim;
                Before = before;
            }

            public SimInput Input
            {
                get
                {
                    SimInput input = SimInput.FromAxes(Move, Up, Buttons);
                    return Aim == Vector2.zero ? input : input.WithAim(new NVector2(Aim.x, Aim.y));
                }
            }
        }

        private sealed class Take
        {
            public string Name;

            /// <summary>撮る場所のステージのシーン（なければ練習場）。</summary>
            public string Stage;
            public NVector3 Start = Floor;

            /// <summary>画面の高さ（m）。</summary>
            public float Height = 3.4f;
            public Beat[] Beats;
        }

        private static readonly Take[] Takes =
        {
            new Take { Name = "run", Start = new NVector3(-8f, 0.9f, 0f), Beats = new[] { new Beat(30), new Beat(60, 1f), new Beat(45, -1f), new Beat(40), new Beat(30, -0.3f), new Beat(20) } },
            new Take
            {
                Name = "jump", Start = new NVector3(-8f, 0.9f, 0f), Height = 5f,
                Beats = new[]
                {
                    new Beat(20), new Beat(20, 1f), new Beat(18, 1f, InputButtons.Jump), new Beat(12, 1f), new Beat(18, 1f, InputButtons.Jump), new Beat(60, 1f),
                    new Beat(30), new Beat(6, 0f, InputButtons.Jump), new Beat(60),
                },
            },
            new Take
            {
                Name = "wire", Start = new NVector3(-10f, 0.9f, 0f), Height = 8f,
                Beats = new[]
                {
                    new Beat(10), new Beat(20, 1f), new Beat(16, 1f, InputButtons.Jump), new Beat(60, 1f, InputButtons.Wire, 0f, new Vector2(0.7f, 0.72f)),
                    new Beat(30, 1f), new Beat(50, -1f, InputButtons.Wire, 0f, new Vector2(-0.6f, 0.8f)), new Beat(60),
                },
            },
            new Take { Name = "dash", Start = new NVector3(-10f, 0.9f, 0f), Beats = new[] { new Beat(20), new Beat(50, 1f, InputButtons.Attack), new Beat(30, -1f, InputButtons.Attack), new Beat(40) } },
            new Take { Name = "neutral", Start = new NVector3(0f, 6f, 0f), Beats = new[] { new Beat(4), new Beat(40, 0f, InputButtons.Attack), new Beat(30) } },
            new Take { Name = "side", Start = new NVector3(-4f, 6f, 0f), Beats = new[] { new Beat(4, 1f), new Beat(36, 1f, InputButtons.Attack), new Beat(30) } },
            new Take { Name = "sideleft", Start = new NVector3(4f, 6f, 0f), Beats = new[] { new Beat(4, -1f), new Beat(36, -1f, InputButtons.Attack), new Beat(30) } },
            new Take { Name = "up", Start = new NVector3(0f, 6f, 0f), Beats = new[] { new Beat(4), new Beat(36, 0f, InputButtons.Attack, 1f), new Beat(30) } },
            new Take { Name = "down", Start = new NVector3(-4f, 9f, 0f), Height = 5f, Beats = new[] { new Beat(4), new Beat(4, 0f, InputButtons.Attack, -1f), new Beat(70) } },
            new Take { Name = "downhold", Start = new NVector3(-4f, 11f, 0f), Height = 5f, Beats = new[] { new Beat(4), new Beat(28, 0f, InputButtons.Attack, -1f), new Beat(60) } },
            new Take
            {
                Name = "gust", Start = new NVector3(0f, 0.9f, 0f),
                Beats = new[]
                {
                    new Beat(20), new Beat(4, 0f, InputButtons.Special1), new Beat(30), new Beat(4, 0f, InputButtons.Special1, 0f, new Vector2(0.9f, 0.4f)), new Beat(50),
                },
            },
            new Take
            {
                Name = "rocket", Start = new NVector3(0f, 0.9f, 0f),
                Beats = new[] { new Beat(15), new Beat(40, 0f, InputButtons.Special2, 0f, new Vector2(0.6f, 0.8f)), new Beat(40, 0f, InputButtons.None, 0f, new Vector2(0.6f, 0.8f)) },
            },
            new Take
            {
                Name = "castle", Start = new NVector3(-8f, 0.9f, 0f),
                Beats = new[] { new Beat(15, before: runner => Change(runner, (ref CharacterState s) => s.Combat.Gauge = CombatTuning.MaxGauge)), new Beat(4, 0f, InputButtons.Super), new Beat(55), new Beat(45, 1f), new Beat(6, 1f, InputButtons.Jump), new Beat(34, 1f), new Beat(6, -1f, InputButtons.Jump),
                    new Beat(44, -1f), new Beat(20), new Beat(70, before: runner => Change(runner, (ref CharacterState s) => s.Combat.SkyBoostTicksLeft = 26)) },
            },
            new Take
            {
                Name = "guard", Start = new NVector3(0f, 0.9f, 0f), Beats = new[] { new Beat(15), new Beat(30, 0f, InputButtons.Guard), new Beat(30) },
            },
            new Take
            {
                Name = "hurt", Start = new NVector3(0f, 3f, 0f), Height = 6f,
                Beats = new[]
                {
                    new Beat(10), new Beat(70, before: runner => Hurt(runner, new NVector3(-12f, 9f, 0f), 10, 40)),
                    new Beat(80, before: runner => Hurt(runner, new NVector3(6f, 8f, 0f), 10, 40)),
                },
            },
            new Take
            {
                // アイテム: 照準の方向へ投げる → 自分に使う。
                Name = "item", Start = new NVector3(0f, 0.9f, 0f),
                Beats = new[]
                {
                    new Beat(10, before: runner => Change(runner, (ref CharacterState s) =>
                    {
                        s.Items.Set(0, ItemId.GrappleBomb);
                        s.Items.Set(1, ItemId.BubbleBarrier);
                    })),
                    new Beat(16, 0f, InputButtons.Item1, 0f, new Vector2(0.8f, 0.6f)), new Beat(40, 0f, InputButtons.None, 0f, new Vector2(0.8f, 0.6f)),
                    new Beat(3, 0f, InputButtons.Item2), new Beat(40),
                },
            },
            new Take { Name = "idle", Start = new NVector3(0f, 0.9f, 0f), Beats = new[] { new Beat(130) } },
            // 長く待つ: 伸び・屈伸・その場駆け足が、順に出る
            new Take { Name = "warmup", Start = new NVector3(0f, 0.9f, 0f), Beats = new[] { new Beat(3000) } },
            new Take
            {
                Name = "wall", Start = new NVector3(6.5f, 0.9f, 0f), Height = 5f,
                Beats = new[] { new Beat(6, 1f), new Beat(20, 1f, InputButtons.Jump), new Beat(70, 1f), new Beat(6, 0f, InputButtons.Jump), new Beat(40, -1f) },
            },
            new Take
            {
                Name = "ladder", Stage = "Stage_Alley", Start = new NVector3(-37.4f, 0.9f, 0f),
                Beats = new[] { new Beat(10), new Beat(34, 0f, InputButtons.None, 1f), new Beat(16), new Beat(20, 0f, InputButtons.None, -1f), new Beat(6, 1f, InputButtons.Jump), new Beat(30, 1f) },
            },
            new Take
            {
                Name = "swim", Stage = "Stage_SnowSea", Start = new NVector3(6f, -6.5f, 0f),
                Beats = new[] { new Beat(50), new Beat(50, 1f), new Beat(30, -1f), new Beat(6, -1f, InputButtons.Jump), new Beat(30, -1f) },
            },
        };

        private delegate void Edit(ref CharacterState state);

        private static void Change(SimulationRunner runner, Edit edit)
        {
            CharacterState state = runner.PlayerState;
            edit(ref state);
            runner.SetPlayerState(state);
        }

        // 攻撃を受けた直後の状態にする（ヒットストップの後に velocity で飛ぶ）。
        private static void Hurt(SimulationRunner runner, NVector3 velocity, int stop, int stun)
        {
            Change(runner, (ref CharacterState s) =>
            {
                s.Action = default;
                s.Action.Kind = ActionKind.Hitstun;
                s.Action.Duration = stun;
                s.Combat.HitstopTicksLeft = stop;
                s.Combat.LastDamagedTick = runner.CurrentTick;
                s.Velocity = velocity;
                s.Grounded = false;
            });
        }

        private sealed class Script : ITickInputSource
        {
            private readonly Beat[] _beats;
            private int _beat;
            private int _tick;

            public Script(Beat[] beats)
            {
                _beats = beats;
            }

            /// <summary>次のティックで始まる区切り（始まりでなければ −1）。</summary>
            public int Starting => _tick == 0 && _beat < _beats.Length ? _beat : -1;

            public bool TryGetNext(out SimInput input)
            {
                if (_beat >= _beats.Length)
                {
                    input = default;
                    return true;
                }
                input = _beats[_beat].Input;
                if (++_tick >= _beats[_beat].Ticks)
                {
                    _beat++;
                    _tick = 0;
                }
                return true;
            }
        }

        /// <summary>
        /// 撮る瞬間を、すべての部品の LateUpdate の後にする（コルーチンの yield return null は LateUpdate の前に戻るので、そこで撮ると、
        /// LateUpdate で描く技のエフェクトだけが 1 コマ前の位置で写る）。
        /// </summary>
        [DefaultExecutionOrder(20000)]
        private sealed class Shutter : MonoBehaviour
        {
            public Action Press;

            private void LateUpdate()
            {
                Action press = Press;
                Press = null;
                press?.Invoke();
            }
        }

        /// <summary>撮る道具: 絵の大きさを決めて、カメラで 1 枚描いて保存する。</summary>
        private sealed class Studio
        {
            private readonly RenderTexture _texture;
            private readonly Texture2D _image;
            private readonly float _zoom = float.Parse(Setting("ZOOM", "1"), CultureInfo.InvariantCulture);
            private readonly float _rise = float.Parse(Setting("RISE", "0"), CultureInfo.InvariantCulture);
            private readonly float _turn = float.Parse(Setting("TURN", "0"), CultureInfo.InvariantCulture);

            public Studio(string size)
            {
                int[] pixels = Setting("SIZE", size).Split('x').Select(part => int.Parse(part, CultureInfo.InvariantCulture)).ToArray();
                _texture = new RenderTexture(pixels[0], pixels[1], 24) { antiAliasing = Number("AA", 4) };
                _image = new Texture2D(pixels[0], pixels[1], TextureFormat.RGB24, false);
            }

            /// <summary>center を画面の真ん中に、画面の高さを height（m）にして撮る。</summary>
            public void Shoot(Camera camera, Vector3 center, float height, string path)
            {
                // 骨で動く網は、ふつうはフレームの終わりに 1 回だけ計算される。Render で描く前に、今の骨の位置で計算し直させる
                // （しないと、体だけが 1 コマ前の姿勢で写る）。
                foreach (SkinnedMeshRenderer skin in Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None))
                {
                    skin.forceMatrixRecalculationPerRender = true;
                }
                float distance = height / _zoom * 0.5f / Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                Quaternion turn = Quaternion.Euler(0f, _turn, 0f);
                camera.transform.SetPositionAndRotation(center + Vector3.up * _rise + turn * Vector3.back * distance, turn);
                RenderTexture previous = camera.targetTexture;
                camera.targetTexture = _texture;
                camera.Render();
                camera.targetTexture = previous;
                RenderTexture.active = _texture;
                _image.ReadPixels(new Rect(0, 0, _image.width, _image.height), 0, 0);
                _image.Apply();
                RenderTexture.active = null;
                File.WriteAllBytes(path, _image.EncodeToPNG());
            }
        }

        private static string Setting(string name, string fallback)
        {
            return Environment.GetEnvironmentVariable("AIRERAGE_FILM_" + name) ?? fallback;
        }

        private static int Number(string name, int fallback)
        {
            string text = Environment.GetEnvironmentVariable("AIRERAGE_FILM_" + name);
            return text == null ? fallback : int.Parse(text, CultureInfo.InvariantCulture);
        }

        // AIRERAGE_FILM_CLEAN = 1 のとき: 検証用の枠と線（コースの枠・軌跡・判定の箱）と照準を、撮るカメラにだけ写らない層へ移す。
        private const int HiddenLayer = 31;

        private static void Hide(IEnumerable<Component> found)
        {
            foreach (Transform part in found.SelectMany(component => component.GetComponentsInChildren<Transform>(true)))
            {
                part.gameObject.layer = HiddenLayer;
            }
        }

        /// <summary>場面の絵を置くフォルダを空にして返す。</summary>
        private static string Clear(string take)
        {
            string folder = $"{Folder}/{take}";
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
            Directory.CreateDirectory(folder);
            return folder;
        }

        [UnityTest, Timeout(1800000)]
        public IEnumerator Film()
        {
            LogAssert.ignoreFailingMessages = true;
            string[] wanted = Setting("TAKES", string.Empty).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            int every = Number("EVERY", 1);
            // バッチモードではカメラが自動では描かれないので、撮るカメラを別に置いて Render で描く。
            // 影と画面の効果を描かなければ、GPU のない PC でも 1 枚が短い時間で済む。
            int quality = QualitySettings.GetQualityLevel();
            if (Setting("FULL", "0") != "1")
            {
                QualitySettings.SetQualityLevel(Array.IndexOf(QualitySettings.names, "Mobile"), true);
            }
            var studio = new Studio("640x480");
            Time.captureDeltaTime = 1f / SimTime.TicksPerSecond;
            bool anime = MotionSettings.Anime;
            MotionSettings.Anime = Setting("SMOOTH", "0") != "1";
            var log = new List<string>();
            try
            {
                foreach (Take take in Takes.Where(t => wanted.Length == 0 || wanted.Contains(t.Name)))
                {
                    string folder = Clear(take.Name);
                    // 前の場面で置いた物やクールタイムが残らないように、場面ごとにシーンを読み直す。
                    if (take.Stage == null)
                    {
                        SceneManager.LoadScene("Sandbox_Wire");
                        yield return null;
                        yield return null;
                    }
                    else
                    {
                        yield return Enter(take.Stage, GameFlow.FlowScreen.Training, (flow, stage) => flow.StartTraining(stage));
                    }
                    var runner = Object.FindFirstObjectByType<SimulationRunner>();
                    for (int i = 0; i < runner.Roster.Count && runner.PlayerCharacter.name != Character; i++)
                    {
                        runner.CycleCharacter();
                    }
                    Assert.AreEqual(Character, runner.PlayerCharacter.name);
                    if (QualitySettings.GetQualityLevel() != quality)
                    {
                        foreach (Light light in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
                        {
                            light.shadows = LightShadows.None;
                        }
                    }
                    Camera camera = new GameObject("FilmCamera").AddComponent<Camera>();
                    camera.enabled = false;
                    camera.fieldOfView = 16f;
                    if (Setting("CLEAN", "0") == "1")
                    {
                        camera.cullingMask = ~(1 << HiddenLayer);
                        Hide(Object.FindObjectsByType<CourseZone>(FindObjectsSortMode.None));
                        Hide(Object.FindObjectsByType<TrailView>(FindObjectsSortMode.None));
                        Hide(Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None).Where(line => line.name.EndsWith("Hitbox", StringComparison.Ordinal)));
                        if (take.Name != "wire")
                        {
                            Hide(Object.FindObjectsByType<AimIndicatorView>(FindObjectsSortMode.None));
                        }
                    }
                    CharacterState start = CharacterState.Spawn(take.Start, 1);
                    start.Grounded = take.Start.Y < 1f;
                    runner.SetPlayerState(start);
                    var script = new Script(take.Beats);
                    runner.InputOverride = script;
                    var shutter = new GameObject("Shutter").AddComponent<Shutter>();
                    int total = take.Beats.Sum(b => b.Ticks);
                    Prepare(script, take, runner);
                    for (int frame = 0; frame < total; frame++)
                    {
                        yield return null;
                        log.Add($"{take.Name} {frame} {Describe(runner)}");
                        string path = frame % every == 0 ? $"{folder}/{frame:0000}.png" : null;
                        shutter.Press = () =>
                        {
                            if (path != null)
                            {
                                studio.Shoot(camera, runner.PlayerView.transform.position + new Vector3(0f, 0.1f, 0f), take.Height, path);
                            }
                            Prepare(script, take, runner);
                        };
                    }
                    yield return null;                      // 最後の 1 枚を撮り終えるまで待つ
                }
            }
            finally
            {
                Time.captureDeltaTime = 0f;
                MotionSettings.Anime = anime;
                QualitySettings.SetQualityLevel(quality, true);
                File.WriteAllLines($"{Folder}/log.txt", log);
            }
        }

        // 次の区切りの前の用意（状態の書き換え）。
        private static void Prepare(Script script, Take take, SimulationRunner runner)
        {
            if (script.Starting >= 0)
            {
                take.Beats[script.Starting].Before?.Invoke(runner);
            }
        }

        /// <summary>
        /// CPU どうしの試合で、本物のステージの上の動きを撮る（Logs/Film/match/。試合と同じ画質）。1 人目のキャラクターをカメラで追う。
        /// AIRERAGE_FILM_STAGE = ステージのシーン（なければ Stage_Athletic）、AIRERAGE_FILM_FROM = 試合が始まってから撮り始めるまで（ティック。なければ 60）、
        /// AIRERAGE_FILM_TICKS = 撮る長さ（なければ 240）。
        /// </summary>
        [UnityTest, Timeout(3600000)]
        public IEnumerator Match()
        {
            LogAssert.ignoreFailingMessages = true;
            int every = Number("EVERY", 2);
            int ticks = Number("TICKS", 240);
            string folder = Clear("match");
            yield return Begin(Setting("STAGE", "Stage_Athletic"), first => new[] { first, first, first + 1, first + 2 }, CpuLevel.Hell);
            var runner = Object.FindFirstObjectByType<LocalMatchRunner>();
            var studio = new Studio("960x540");
            var log = new List<string>();
            Time.captureDeltaTime = 1f / SimTime.TicksPerSecond;
            try
            {
                int from = runner.World.Rules.CountdownTicks + Number("FROM", 60);
                while (runner.CurrentTick < from)
                {
                    yield return null;
                }
                var shutter = new GameObject("Shutter").AddComponent<Shutter>();
                for (int frame = 0; frame < ticks; frame++)
                {
                    yield return null;
                    HumanoidModelView view = ViewOf(runner, 0);
                    log.Add($"match {frame} {Describe(runner.GetState(0), view)}");
                    if (frame % every == 0)
                    {
                        string path = $"{folder}/{frame:0000}.png";
                        shutter.Press = () => studio.Shoot(Camera.main, view.transform.position + new Vector3(0f, 0.3f, 0f), 6f, path);
                    }
                }
                yield return null;                          // 最後の 1 枚を撮り終えるまで待つ
            }
            finally
            {
                Time.captureDeltaTime = 0f;
                File.WriteAllLines($"{Folder}/match.txt", log);
            }
        }

        /// <summary>色違いを 1 色ずつ撮る（Logs/Film/colors/。番号は CharacterPalettes の番号）。同じキャラクターの 6 人は、全員が別の色になる。</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Colors()
        {
            LogAssert.ignoreFailingMessages = true;
            string folder = Clear("colors");
            yield return Begin(Setting("STAGE", "Stage_Athletic"), first => Enumerable.Repeat(first, CharacterPalettes.Count), CpuLevel.Easy);
            var runner = Object.FindFirstObjectByType<LocalMatchRunner>();
            var studio = new Studio("480x640");
            while (runner.CurrentTick < 60)                 // 始まる前。出現位置に立っている
            {
                yield return null;
            }
            for (int i = 0; i < runner.CharacterCount; i++)
            {
                studio.Shoot(Camera.main, ViewOf(runner, i).transform.position, 2.4f, $"{folder}/{runner.PaletteOf(i):0000}.png");
            }
        }

        /// <summary>CPU だけの試合を始める。characters は、撮るキャラクターの番号から、出る人の番号を決める。</summary>
        private static IEnumerator Begin(string scene, Func<int, IEnumerable<int>> characters, CpuLevel level)
        {
            yield return Enter(scene, GameFlow.FlowScreen.Local, (flow, stage) =>
            {
                CharacterRoster roster = Resources.FindObjectsOfTypeAll<CharacterRoster>()[0];
                int first = Enumerable.Range(0, roster.Count).First(i => roster.Get(i).name == Character);
                flow.StartLocal(stage, characters(first).Select(i => LocalPlayerSetup.Cpu(i, level)).ToList(), timed: true, single: true);
            });
            while (Object.FindFirstObjectByType<LocalMatchRunner>()?.World == null)
            {
                yield return null;
            }
        }

        /// <summary>ゲームを起動して、ステージ scene を start で始め、画面 screen になるまで待つ。</summary>
        private static IEnumerator Enter(string scene, GameFlow.FlowScreen screen, Action<GameFlow, StageDefinition> start)
        {
            SceneManager.LoadScene("App");
            yield return null;
            var flow = Object.FindFirstObjectByType<GameFlow>();
            while (flow.Current != GameFlow.FlowScreen.Menu || flow.IsLoading)
            {
                yield return null;
            }
            start(flow, flow.Stages.Stages.First(stage => stage.SceneName == scene));
            while (flow.Current != screen || flow.IsLoading || SceneManager.GetActiveScene().name != scene)
            {
                yield return null;
            }
        }

        // 人 index のモデル（その人の位置にいちばん近い物）。
        private static HumanoidModelView ViewOf(LocalMatchRunner runner, int index)
        {
            NVector3 at = runner.GetState(index).Position;
            var point = new Vector3(at.X, at.Y, at.Z);
            return Object.FindObjectsByType<HumanoidModelView>(FindObjectsSortMode.None).OrderBy(view => (view.transform.position - point).sqrMagnitude).First();
        }

        private static string Describe(SimulationRunner runner)
        {
            return Describe(runner.PlayerState, runner.PlayerView.Costume.Model as HumanoidModelView);
        }

        private static string Describe(in CharacterState s, HumanoidModelView view)
        {
            string pose = view == null ? "-" : FormattableString.Invariant(
                $"{view.Animator.Clip}@{view.Animator.Frame:0.0} +{view.Animator.OverClip}@{view.Animator.OverFrame:0.0} yaw {view.Animator.Yaw:0} roll {view.Animator.Shown.Roll:0}");
            return FormattableString.Invariant($"v {s.Velocity.X:0.0},{s.Velocity.Y:0.0} g{(s.Grounded ? 1 : 0)} f{s.Facing} {s.Action.Kind}/{s.Action.Attack}/{s.Action.Ticks} {pose}");
        }
    }
}
