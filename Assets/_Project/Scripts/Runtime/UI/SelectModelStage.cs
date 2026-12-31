using System;
using Airerage.Core.Simulation;
using Airerage.Runtime.Data;
using Airerage.Runtime.Presentation;
using Airerage.Runtime.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace Airerage.Runtime.UI
{
    /// <summary>
    /// キャラクター選択の、大きな 3D モデル（docs/15 6.78。ユーザーの要望、2026-12-25）。画面から遠く離れた所に置いたモデルを専用のカメラで透明な絵に
    /// 写し、名前・ロゴ・技の札の後ろに重ねる。人型のモデルは、カーソルを合わせている間は準備運動（rest・rest2・rest3 … のうちあるもの。間に少し立つ）、
    /// 決めたら decide、終わったら decided をくり返す。動きの名前だけの約束なので、キャラクターごとのコードは要らない。人型でないモデル（戦車）は、
    /// 立っている状態を見せる。色は選んでいる色違い。画面（CharacterSelectScreen）が Show・Decide を呼ぶ。
    /// メインメニューの主役（MenuHero。docs/15 6.84）は、Pose で決めた姿をくり返して見せ、切り絵の影（_shadow）を後ろに敷く。
    /// </summary>
    public sealed class SelectModelStage : MonoBehaviour
    {
        /// <summary>モデル 1 体（見た目の番号と、試合と同じプレハブ）。</summary>
        [Serializable]
        public struct Entry
        {
            public CharacterCostume Costume;
            public CharacterModelView Prefab;

            [Tooltip("体の正面をカメラの側へ向ける角度（度。0 = 右向き、90 = 正面）。人型は、カーソルを合わせている間だけ")]
            public float Turn;

            [Tooltip("絵の中での大きさ（1 で、試合の大きさ）")]
            public float Scale;
        }

        public const string DecideClip = "decide";
        public const string DecidedClip = "decided";
        private const string IdleClip = "idle";

        /// <summary>舞台の場所（足もとの真ん中。メニューの背景のステージと、技の見本の部屋から離す）。</summary>
        public static readonly Vector3 Origin = new Vector3(0f, 900f, 0f);

        // 動きの間に立っている時間と、姿勢をつなぐ長さ（コマ）。
        private const float StandFrames = 100f;
        private const float WarmupEase = 22f;
        private const float DecideEase = 9f;
        private const float DecidedEase = 14f;
        private const float PoseEase = 7f;

        // メインメニューで向きを変える速さ（1 秒あたりの割合）。
        private const float TurnRate = 11f;

        // キャラクターが変わったときに、右から滑り込んで現れる（秒・画面の幅）。
        private const float EnterSeconds = 0.26f;
        private const float EnterTravel = 90f;

        // メインメニューで、右へ滑り出て消える（秒・px）。
        private const float LeaveSeconds = 0.16f;
        private const float LeaveTravel = 760f;

        // メインメニューで、写す範囲を次の姿へ移す速さ（1 秒あたりの割合）。
        private const float FrameRate = 13f;

        // 決めたときのカメラの寄り引き（1 = いつもの大きさ）。回るときは少し引き、ピースでは少し寄る。
        private const float FlipZoom = 0.84f;
        private const float PoseZoom = 1.03f;

        // 手を高く上げる動き（伸び）では、手の先が絵の上に収まるまで引く（手のひらから指の先までと余白。m）。
        private const float HandRoom = 0.2f;

        // 舞台の環境の光（昼の屋外くらい）。
        private static readonly Color Ambient = new Color(0.5f, 0.51f, 0.53f);

        [SerializeField] private Entry[] _models = Array.Empty<Entry>();
        [SerializeField] private GameObject _rig;
        [SerializeField] private Camera _camera;
        [Tooltip("舞台だけの光（写す間だけ点ける。メニューの背景のステージの明るさに左右されない）")]
        [SerializeField] private Light _light;
        [SerializeField] private RawImage _picture;
        [Tooltip("絵の高さに写す長さ（m）と、足もとの高さ（絵の下から。割合）")]
        [SerializeField] private float _viewHeight = 2.2f;
        [SerializeField] private float _footLine = 0.075f;
        [Tooltip("モデルの形を 1 色で塗って、後ろへずらして敷く影（切り絵。メインメニューだけ。なくてもよい）")]
        [SerializeField] private RawImage _shadow;
        [Tooltip("現れるときに右から滑り込む長さ（px）と、濃さも一緒に変えるか")]
        [SerializeField] private float _enterTravel = EnterTravel;
        [SerializeField] private bool _fadesIn = true;

        private CharacterModelView[] _made = Array.Empty<CharacterModelView>();
        private RenderTexture _texture;
        private int _index = -1;
        private CharacterConfigAsset _character;
        private string[] _warmups = Array.Empty<string>();
        private string _clip = string.Empty;
        private float _frame;
        private int _warmup;
        private bool _standing;
        private bool _starts;
        private float _ease;
        private float _zoom = 1f;
        // 決めたときの風（STORM RUNNER だけ。docs/28 3 章）と、decide を始めてからのコマ（負なら出さない）。
        private StormWind _wind;
        private float _windFrame = -1f;

        /// <summary>今出している、決定の風の部品の数（テスト用）。</summary>
        public int WindParts => _wind != null ? _wind.Shown : 0;
        private float _entered;
        private Vector2 _home;
        private bool _homeKnown;
        // メインメニューの姿（Pose）: 決めた動き（空なら準備運動）と、今の向き・写す範囲（向かう先は _pose の値）。
        private bool _posed;
        private MenuPose _pose;
        private string _poseClip = string.Empty;
        private float _turn;
        private float _view;
        private float _foot;
        private float _side;
        private float _leaving = -1f;
        private Vector2 _shadowOffset;
        private Light _sunBefore;
        private bool _fogBefore;
        private SphericalHarmonicsL2 _ambientBefore;

        /// <summary>モデルを見せているか。</summary>
        public bool Shown => _index >= 0;

        /// <summary>見せているモデル（なければ null）。</summary>
        public CharacterModelView Current => _index >= 0 && _index < _made.Length ? _made[_index] : null;

        /// <summary>今の動きの名前（人型だけ。テスト用）。</summary>
        public string Clip => _clip;
        public float Frame => _frame;

        /// <summary>決めた後の動き（decide と decided）を見せているか。</summary>
        public bool Decided { get; private set; }

        /// <summary>時計で進めず、Advance を呼んだ分だけ進め、RenderNow で写す（動きを 1 コマずつ撮るときだけ）。</summary>
        public bool Manual { get; set; }

        public RawImage Picture => _picture;
        public RenderTexture Texture => _texture;

        /// <summary>シーンのビルダー用: 部品をつなぐ。</summary>
        public void Configure(Entry[] models, GameObject rig, Camera camera, Light key, RawImage picture, float viewHeight, float footLine,
            RawImage shadow = null, float enterTravel = EnterTravel, bool fadesIn = true)
        {
            _shadow = shadow;
            _enterTravel = enterTravel;
            _fadesIn = fadesIn;
            _models = models;
            _rig = rig;
            _camera = camera;
            _light = key;
            _picture = picture;
            _viewHeight = viewHeight;
            _footLine = footLine;
        }

        /// <summary>そのキャラクターの 3D モデルがあるか。</summary>
        public bool HasModel(CharacterConfigAsset character) => IndexOf(character) >= 0;

        /// <summary>そのキャラクターに、決めた姿（Pose）を取れる人型の 3D モデルがあるか。</summary>
        public bool HasPoses(CharacterConfigAsset character)
        {
            int index = IndexOf(character);
            return index >= 0 && _models[index].Prefab is HumanoidModelView;
        }

        /// <summary>決めたときの動きの長さ（秒。動きのないキャラクターは 0）。</summary>
        public float DecideSeconds(CharacterConfigAsset character)
        {
            int index = IndexOf(character);
            return index >= 0 && _models[index].Prefab is HumanoidModelView human && human.HasClip(DecideClip) ? human.LengthOf(DecideClip) / 60f : 0f;
        }

        /// <summary>
        /// このキャラクターを、色違い palette で見せる（モデルがなければ何も出さない）。decided なら決めた後の動きにする。毎回呼んでよい（変わったときだけ効く）。
        /// </summary>
        public void Show(CharacterConfigAsset character, int palette, bool decided)
        {
            int index = IndexOf(character);
            if (index < 0)
            {
                Hide();
                return;
            }
            bool changed = index != _index || _posed;
            _posed = false;
            _leaving = -1f;
            _character = character;
            if (changed)
            {
                Select(index);
                _entered = 0f;
            }
            _made[index].Paint(palette);
            if (changed || decided != Decided)
            {
                Decided = decided;
                Begin(changed);
            }
        }

        /// <summary>
        /// 決めた姿 pose をくり返して見せる（メインメニュー。動きの名前が空か、その動きのないキャラクターなら準備運動）。前の姿からは、つないで移る。
        /// </summary>
        public void Pose(CharacterConfigAsset character, int palette, in MenuPose pose)
        {
            int index = IndexOf(character);
            if (index < 0)
            {
                Hide();
                return;
            }
            bool changed = index != _index || !_posed || _leaving >= 0f;
            _character = character;
            _posed = true;
            Decided = false;
            _pose = pose;
            _leaving = -1f;
            if (changed)
            {
                Select(index);
                _entered = 0f;
                _turn = pose.Turn;
                _view = pose.View;
                _foot = pose.Foot;
                _side = pose.Side;
            }
            _made[index].Paint(palette);
            string clip = Current is HumanoidModelView human && !string.IsNullOrEmpty(pose.Clip) && human.HasClip(pose.Clip) ? pose.Clip : string.Empty;
            if (!changed && clip == _poseClip)
            {
                return;
            }
            _poseClip = clip;
            if (clip.Length > 0)
            {
                Play(clip, changed ? 0f : PoseEase);
                _frame = pose.Start;
            }
            else
            {
                Begin(changed);
            }
        }

        /// <summary>今のモデルの登場の動き（横からの滑り込み）を、はじめから見せる。</summary>
        public void Enter()
        {
            _entered = 0f;
        }

        /// <summary>右へ滑り出て消える（メインメニュー）。</summary>
        public void Dismiss()
        {
            if (_index >= 0 && _leaving < 0f)
            {
                _leaving = 0f;
            }
        }

        /// <summary>何も出さない。</summary>
        public void Hide()
        {
            if (_index >= 0 && _made[_index] != null)
            {
                _made[_index].gameObject.SetActive(false);
            }
            _index = -1;
            _posed = false;
            _leaving = -1f;
            Decided = false;
            _clip = string.Empty;
            _windFrame = -1f;
            _wind?.Hide();
            if (_picture != null)
            {
                _picture.enabled = false;
            }
            if (_shadow != null)
            {
                _shadow.enabled = false;
            }
            if (_rig != null)
            {
                _rig.SetActive(false);
            }
        }

        private int IndexOf(CharacterConfigAsset character)
        {
            return character == null ? -1 : Array.FindIndex(_models, m => m.Costume == character.Costume && m.Prefab != null);
        }

        private void Select(int index)
        {
            if (_made.Length != _models.Length)
            {
                _made = new CharacterModelView[_models.Length];
            }
            if (_index >= 0 && _made[_index] != null)
            {
                _made[_index].gameObject.SetActive(false);
            }
            _index = index;
            _rig.SetActive(true);
            if (_made[index] == null)
            {
                _made[index] = Instantiate(_models[index].Prefab, _rig.transform, false);
                _made[index].name = _models[index].Prefab.name;
            }
            CharacterModelView model = _made[index];
            Entry entry = _models[index];
            // 試合のプレハブは体の真ん中が原点なので、足もとが舞台の床に着くように上げる。
            float half = _character.Config.Movement.HalfHeight;
            model.transform.localPosition = new Vector3(0f, half * entry.Scale, 0f);
            model.transform.localScale = Vector3.one * entry.Scale;
            model.transform.localRotation = model is HumanoidModelView ? Quaternion.identity : Quaternion.Euler(0f, entry.Turn, 0f);
            model.gameObject.SetActive(true);
        }

        // 今の段階（カーソルを合わせている間か、決めた後か）の動きを始める。
        private void Begin(bool snap)
        {
            if (!(Current is HumanoidModelView human))
            {
                _clip = string.Empty;
                return;
            }
            if (Decided && human.HasClip(DecideClip))
            {
                Play(DecideClip, snap ? 0f : DecideEase);
                return;
            }
            if (snap || _warmups.Length == 0)
            {
                _warmups = Warmups(human);
                _warmup = 0;
            }
            // 選んだらすぐ体を動かし始める。
            _standing = false;
            Play(_warmups.Length > 0 ? _warmups[_warmup] : IdleClip, snap ? 0f : WarmupEase);
        }

        // 準備運動の順: いちばん軽快なもの（最後）から。あるだけをくり返す。
        private static string[] Warmups(HumanoidModelView human)
        {
            int count = 0;
            for (string name = "rest"; human.HasClip(name); name = "rest" + (count + 1))
            {
                count++;
            }
            var names = new string[count];
            for (int i = 0; i < count; i++)
            {
                int number = count - i;
                names[i] = number == 1 ? "rest" : "rest" + number;
            }
            return names;
        }

        private void Play(string clip, float ease)
        {
            _clip = clip;
            _windFrame = clip == DecideClip ? 0f : clip == DecidedClip ? _windFrame : -1f;
            _frame = 0f;
            _ease = ease;
            _starts = true;
        }

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            Hide();
        }

        private void OnDestroy()
        {
            _wind?.Dispose();
            _wind = null;
            if (_texture != null)
            {
                _texture.Release();
                Destroy(_texture);
                _texture = null;
            }
        }

        private void LateUpdate()
        {
            if (!Manual)
            {
                Advance(Time.unscaledDeltaTime);
            }
        }

        /// <summary>動きとカメラを seconds 秒進める（画面の撮影とテストでは直接呼ぶ）。</summary>
        public void Advance(float seconds)
        {
            if (_index < 0)
            {
                return;
            }
            if (_leaving >= 0f)
            {
                _leaving += Mathf.Min(seconds, 0.05f);
                if (_leaving >= LeaveSeconds)
                {
                    Hide();
                    return;
                }
            }
            // 重いフレームの後でも、動きが飛ばないようにする。
            float frames = Mathf.Min(seconds, 0.1f) * 60f;
            if (Current is HumanoidModelView human)
            {
                StepClip(human, frames);
            }
            else if (_character != null)
            {
                var state = new CharacterState { Facing = 1, Grounded = true };
                CharacterConfig config = _character.Config;
                Current.Render(state, config.Combat, config.Skills, 0f, Color.clear);
            }
            StepWind(frames);
            StepCamera(seconds);
            _entered += Mathf.Min(seconds, 0.05f);
            StepPicture();
        }

        private void StepClip(HumanoidModelView human, float frames)
        {
            bool starts = _starts;
            _starts = false;
            float length = human.LengthOf(_clip);
            _turn = Mathf.LerpAngle(_turn, _pose.Turn, 1f - Mathf.Exp(-TurnRate * frames / 60f));
            if (_posed && _poseClip.Length > 0)
            {
                // ゆっくり見せる動き（走りなど）では、髪と小物の揺れも同じ速さで進める。
                float step = frames * (_pose.Speed > 0f ? _pose.Speed : 1f);
                _frame = Mathf.Repeat(_frame + (starts ? 0f : step), length);
                human.Present(_clip, _frame, _turn, step, starts, _ease, Color.clear);
                return;
            }
            _frame += starts ? 0f : frames;
            if (_clip == DecideClip && _frame >= length)
            {
                Play(human.HasClip(DecidedClip) ? DecidedClip : IdleClip, DecidedEase);
                starts = true;
                _starts = false;
            }
            else if (!Decided && _standing && _frame >= StandFrames)
            {
                _standing = false;
                _warmup = (_warmup + 1) % Mathf.Max(1, _warmups.Length);
                Play(_warmups.Length > 0 ? _warmups[_warmup] : IdleClip, WarmupEase);
                starts = true;
                _starts = false;
            }
            else if (!Decided && !_standing && _clip != IdleClip && _frame >= length)
            {
                _standing = true;
                Play(IdleClip, WarmupEase);
                starts = true;
                _starts = false;
            }
            else if (_clip == DecidedClip || _clip == IdleClip)
            {
                _frame = Mathf.Repeat(_frame, length);
            }
            float turn = Decided ? human.TurnOf(_clip) : _posed ? _turn : _models[_index].Turn;
            human.Present(_clip, _frame, turn, frames, starts, _ease, Color.clear);
        }

        // 決めたときの風。動きと同じ時計で進める。
        private void StepWind(float frames)
        {
            if (_windFrame < 0f || _character == null || _character.DisplayName != CharacterPresets.StormRunnerName)
            {
                _wind?.Hide();
                return;
            }
            _windFrame = _clip == DecideClip ? _frame : _windFrame + frames;
            _wind ??= new StormWind("SelectWind");
            _wind.Begin();
            Vector3 center = _rig.transform.position + Vector3.up * (_character.Config.Movement.HalfHeight * _models[_index].Scale);
            _wind.Decide(WindTone.From(Current.CoreColor), center, _windFrame);
            _wind.End();
        }

        // カメラ: 足もとの線を動かさずに寄り引きする。
        private void StepCamera(float seconds)
        {
            if (_posed)
            {
                float k = 1f - Mathf.Exp(-FrameRate * seconds);
                _view = Mathf.Lerp(_view, _pose.View, k);
                _foot = Mathf.Lerp(_foot, _pose.Foot, k);
                _side = Mathf.Lerp(_side, _pose.Side, k);
                ApplyCamera();
                return;
            }
            float target = 1f;
            float rate = 9f;
            if (Decided && _clip == DecideClip)
            {
                // しゃがむ間は寄り、跳ぶ少し前から引いて、着地から寄る。
                float t = _frame / Mathf.Max(1f, ((HumanoidModelView)Current).LengthOf(DecideClip));
                target = t < 0.08f ? 1.02f : t < 0.62f ? FlipZoom : PoseZoom;
            }
            else if (Decided && _clip == DecidedClip)
            {
                target = PoseZoom;
            }
            else if (Current is HumanoidModelView human)
            {
                float top = human.TopOfHands + HandRoom - _rig.transform.position.y;
                target = Mathf.Min(1f, _viewHeight * (1f - _footLine) / Mathf.Max(0.1f, top));
                rate = 5f;
            }
            _zoom = Mathf.Lerp(_zoom, target, 1f - Mathf.Exp(-rate * seconds));
            ApplyCamera();
        }

        private void ApplyCamera()
        {
            if (_camera == null)
            {
                return;
            }
            float height = _posed && _view > 0.1f ? _view : _viewHeight / _zoom;
            float foot = _posed ? _foot : _footLine;
            float distance = height * 0.5f / Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _camera.transform.localPosition = new Vector3(_posed ? -_side : 0f, height * (0.5f - foot), -distance);
            _camera.transform.localRotation = Quaternion.identity;
        }

        private void StepPicture()
        {
            EnsureTexture();
            if (_picture == null)
            {
                return;
            }
            if (!_homeKnown)
            {
                _home = _picture.rectTransform.anchoredPosition;
                _homeKnown = true;
                _shadowOffset = _shadow != null ? _shadow.rectTransform.anchoredPosition - _home : Vector2.zero;
            }
            float t = Mathf.Clamp01(_entered / EnterSeconds);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            float leave = Mathf.Clamp01(_leaving / LeaveSeconds);
            var at = new Vector2((1f - eased) * _enterTravel + leave * leave * LeaveTravel, 0f);
            _picture.rectTransform.anchoredPosition = _home + at;
            _picture.color = new Color(1f, 1f, 1f, _fadesIn ? eased : 1f);
            _picture.enabled = _texture != null;
            if (_shadow != null)
            {
                _shadow.texture = _texture;
                _shadow.rectTransform.anchoredPosition = _home + at + _shadowOffset;
                _shadow.enabled = _picture.enabled;
            }
        }

        // 絵の大きさは、画面に出る大きさと同じピクセル数にする（窓の大きさが変わったら作り直す）。
        private void EnsureTexture()
        {
            if (_picture == null || _camera == null)
            {
                return;
            }
            Canvas canvas = _picture.canvas;
            float scale = canvas != null ? canvas.rootCanvas.scaleFactor : 1f;
            Vector2 size = _picture.rectTransform.rect.size * Mathf.Max(0.25f, scale);
            int width = Mathf.Clamp(Mathf.RoundToInt(size.x), 16, 4096);
            int height = Mathf.Clamp(Mathf.RoundToInt(size.y), 16, 4096);
            if (_texture == null || _texture.width != width || _texture.height != height)
            {
                if (_texture != null)
                {
                    _camera.targetTexture = null;
                    _texture.Release();
                    DestroyTexture(_texture);
                }
                _texture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "SelectModel", antiAliasing = 4 };
                _texture.Create();
            }
            _camera.targetTexture = _texture;
            _picture.texture = _texture;
            // 描く装置のない実行（-nographics のテスト）では写さない（SkillPreview と同じ）。
            _camera.enabled = SystemInfo.graphicsDeviceType != GraphicsDeviceType.Null && !Manual;
        }

        private static void DestroyTexture(RenderTexture texture)
        {
            if (Application.isPlaying)
            {
                Destroy(texture);
            }
            else
            {
                DestroyImmediate(texture);
            }
        }

        // 舞台を写す間だけ、霧を切り、主の光を舞台の光に替える（背景のステージの時刻や天気で、キャラクターの色が変わらないように）。
        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera && _camera != null)
            {
                Light(true);
            }
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == _camera && _camera != null)
            {
                Light(false);
            }
        }

        /// <summary>今すぐ写す（画面の撮影用。実行中はカメラが毎フレーム写す）。</summary>
        public void RenderNow()
        {
            EnsureTexture();
            Light(true);
            _camera.Render();
            Light(false);
        }

        private void Light(bool on)
        {
            if (!on)
            {
                RenderSettings.fog = _fogBefore;
                RenderSettings.sun = _sunBefore;
                RenderSettings.ambientProbe = _ambientBefore;
                if (_light != null)
                {
                    _light.enabled = false;
                }
                return;
            }
            _fogBefore = RenderSettings.fog;
            _sunBefore = RenderSettings.sun;
            _ambientBefore = RenderSettings.ambientProbe;
            var ambient = new SphericalHarmonicsL2();
            ambient.AddAmbientLight(Ambient);
            RenderSettings.fog = false;
            RenderSettings.ambientProbe = ambient;
            if (_light != null)
            {
                _light.enabled = true;
                RenderSettings.sun = _light;
            }
        }
    }
}
