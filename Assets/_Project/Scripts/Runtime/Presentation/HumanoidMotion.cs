using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Airerage.Runtime.Presentation.Vfx;
using UnityEngine;

namespace Airerage.Runtime.Presentation
{
    /// <summary>
    /// 人型のキャラクターの動きのデータ（docs/27 12 章）。tools/characters/kit/motion.py が書き出したファイル（AMOT）を読む。読むだけで、中身は変えない。
    /// 回転は、親の骨から見た「元の姿勢からの差」を、モデルの軸（右 +X・上 +Y・前 +Z）で持つ。骨の元の向きに依存しないので、FBX の
    /// 取り込み方が変わっても同じ動きになる。右を向いているときの動きだけを持ち、左向きは HumanoidPose.Mirror で左右を入れ替えて作る。
    /// </summary>
    public sealed class HumanoidMotion
    {
        private const int Version = 4;

        /// <summary>アニメ調（コマ打ち）の動きの名前の終わり。「rise」の代わりに見せる「rise_anime」のように付ける（docs/26 8.8）。</summary>
        public const string AnimeTail = "_anime";

        /// <summary>骨 1 本の、伸び縮み（Along は先の骨の向き、Thick は太さ。足の骨は同じ値で全体の大きさ）。</summary>
        public struct Size
        {
            public int Bone;
            public float Along;
            public float Thick;
        }

        /// <summary>コマ打ちの動きの絵 1 枚（docs/26 8.8）。次の絵の Start まで、止めたまま見せる。</summary>
        public sealed class Cell
        {
            internal Cell(float start, Vector2 squash, Size[] sizes, SmearSweep[] sweeps)
            {
                Start = start;
                Squash = squash;
                Sizes = sizes;
                Sweeps = sweeps;
            }

            /// <summary>見せ始めるコマ。</summary>
            public float Start { get; }

            /// <summary>体全体を画面の中でつぶす・伸ばす倍率（横、縦）。</summary>
            public Vector2 Squash { get; }

            public Size[] Sizes { get; }

            /// <summary>この絵に添えるオバケ。</summary>
            public SmearSweep[] Sweeps { get; }
        }

        /// <summary>表情 1 つ（形の名前と強さの組）。</summary>
        public sealed class Face
        {
            public Face(string name, KeyValuePair<string, float>[] shapes)
            {
                Name = name;
                Shapes = shapes;
            }

            public string Name { get; }
            public KeyValuePair<string, float>[] Shapes { get; }
        }

        /// <summary>動き 1 つ。1 コマは 1/60 秒。</summary>
        public sealed class Clip
        {
            private readonly int _step;     // 何コマごとに持つか（ゆっくりした長い動きは、間を省いてある）
            private readonly Vector3[] _hips;
            private readonly Quaternion[][] _tracks;
            private readonly KeyValuePair<string, float>[] _marks;
            private readonly KeyValuePair<float, Face>[] _faces;
            private readonly Cell[] _cells;

            internal Clip(string name, int step, bool loop, float turn, float stride, Vector2 param, KeyValuePair<string, float>[] marks,
                KeyValuePair<float, Face>[] faces, Vector3[] hips, Quaternion[][] tracks, Cell[] cells, int length)
            {
                Name = name;
                _step = step;
                _cells = cells;
                Frames = cells.Length > 0 ? (loop ? length : length + 1) : loop ? hips.Length * step : (hips.Length - 1) * step + 1;
                Loop = loop;
                Turn = turn;
                Stride = stride;
                Param = param;
                _marks = marks;
                _faces = faces;
                _hips = hips;
                _tracks = tracks;
            }

            public string Name { get; }

            /// <summary>この動きの代わりに見せる、アニメ調の動き（名前の終わりが AnimeTail の動き。なければ null）。</summary>
            public Clip Anime { get; internal set; }

            /// <summary>コマの数。繰り返す動きは 1 周の長さ（Frames コマ目は 0 コマ目と同じ）。</summary>
            public int Frames { get; }

            public bool Loop { get; }

            /// <summary>体をカメラの方へ回す角度（度。0 なら真横）。</summary>
            public float Turn { get; }

            /// <summary>走り・はしごの 1 周で進む長さ（m。身長 1.60 m の寸法）。0 なら進まない動き。</summary>
            public float Stride { get; }

            /// <summary>時間ではなく値（速さや角度）でコマを選ぶ動きの、始めと終わりの値。同じ値なら、ふつうの動き。</summary>
            public Vector2 Param { get; }

            /// <summary>最後のコマの番号（繰り返す動きでは、次の周の始まり）。</summary>
            public float Length => Loop ? Frames : Frames - 1;

            /// <summary>コマ打ちの動きの絵（なめらかに動く動きは空）。</summary>
            public IReadOnlyList<Cell> Cells => _cells;

            /// <summary>frame コマ目に見せる絵（なめらかに動く動きは null）。</summary>
            public Cell CellAt(float frame) => _cells.Length > 0 ? _cells[IndexOfCell(Wrap(frame))] : null;

            private int IndexOfCell(float frame)
            {
                int found = 0;
                for (int i = 1; i < _cells.Length && _cells[i].Start <= frame + 1e-4f; i++)
                {
                    found = i;
                }
                return found;
            }

            /// <summary>印（攻撃の判定が出るコマなど）のコマ。なければ false。</summary>
            public bool TryGetMark(string name, out float frame)
            {
                foreach (KeyValuePair<string, float> mark in _marks)
                {
                    if (mark.Key == name)
                    {
                        frame = mark.Value;
                        return true;
                    }
                }
                frame = 0f;
                return false;
            }

            /// <summary>値 value のときのコマ（Param を使う動き）。</summary>
            public float FrameOf(float value)
            {
                return Mathf.InverseLerp(Param.x, Param.y, value) * Length;
            }

            /// <summary>frame コマ目の表情（決めていなければ null）。</summary>
            public Face FaceAt(float frame)
            {
                Face shown = _faces.Length > 0 ? _faces[0].Value : null;
                frame = Wrap(frame);
                foreach (KeyValuePair<float, Face> key in _faces)
                {
                    if (key.Key <= frame)
                    {
                        shown = key.Value;
                    }
                }
                return shown;
            }

            /// <summary>frame コマ目（端数は前後のコマの間。コマ打ちなら、そのとき見せる絵）の姿勢を pose に書く。</summary>
            public void Sample(float frame, HumanoidPose pose)
            {
                frame = _cells.Length > 0 ? IndexOfCell(Wrap(frame)) : Wrap(frame) / _step;
                int from = Mathf.Min((int)frame, _hips.Length - 1);
                int to = from + 1 < _hips.Length ? from + 1 : Loop ? 0 : from;
                float t = frame - from;
                pose.Hips = Vector3.LerpUnclamped(_hips[from], _hips[to], t);
                pose.Turn = Turn;
                for (int i = 0; i < _tracks.Length; i++)
                {
                    Quaternion[] track = _tracks[i];
                    pose.Rotations[i] = track.Length == 0 ? Quaternion.identity
                        : track.Length == 1 ? track[0]
                        : HumanoidPose.Blend(track[from], track[to], t);
                }
            }

            private float Wrap(float frame)
            {
                if (float.IsNaN(frame))
                {
                    return 0f;
                }
                return Loop ? Mathf.Repeat(frame, Frames) : Mathf.Clamp(frame, 0f, Frames - 1);
            }
        }

        private readonly Dictionary<string, Clip> _clips = new Dictionary<string, Clip>(StringComparer.Ordinal);
        private readonly Dictionary<string, Face> _faces = new Dictionary<string, Face>(StringComparer.Ordinal);

        private HumanoidMotion(string[] bones, Vector3 restHips)
        {
            Bones = bones;
            RestHips = restHips;
            Opposite = new int[bones.Length];
            for (int i = 0; i < bones.Length; i++)
            {
                string other = bones[i].EndsWith(".L", StringComparison.Ordinal) ? bones[i].Substring(0, bones[i].Length - 2) + ".R"
                    : bones[i].EndsWith(".R", StringComparison.Ordinal) ? bones[i].Substring(0, bones[i].Length - 2) + ".L" : bones[i];
                Opposite[i] = Array.IndexOf(bones, other);
                if (Opposite[i] < 0)
                {
                    throw new InvalidDataException($"動きのデータ: 骨 {bones[i]} の反対側の {other} がない");
                }
            }
        }

        /// <summary>動かす骨の名前（親が先）。姿勢の配列はこの順。</summary>
        public string[] Bones { get; }

        /// <summary>左右を入れ替えた骨の番号。</summary>
        public int[] Opposite { get; }

        /// <summary>元の姿勢の腰の位置（m。足もとが原点、身長 1.60 m の寸法）。</summary>
        public Vector3 RestHips { get; }

        public IEnumerable<Clip> Clips => _clips.Values;

        public IEnumerable<Face> Faces => _faces.Values;

        /// <summary>アニメ調の動きを 1 つでも持っているか。</summary>
        public bool HasAnime { get; private set; }

        public int IndexOf(string bone)
        {
            return Array.IndexOf(Bones, bone);
        }

        /// <summary>名前の動き。なければ例外。</summary>
        public Clip this[string name]
        {
            get
            {
                if (name == null || !_clips.TryGetValue(name, out Clip clip))
                {
                    throw new KeyNotFoundException($"動きのデータに「{name}」がない");
                }
                return clip;
            }
        }

        public bool Has(string name)
        {
            return name != null && _clips.ContainsKey(name);
        }

        /// <summary>書き出したファイルを読む。形が違えば例外（どこが違うかを書く）。</summary>
        public static HumanoidMotion Read(byte[] data)
        {
            if (data == null || data.Length < 8 || data[0] != 'A' || data[1] != 'M' || data[2] != 'O' || data[3] != 'T')
            {
                throw new InvalidDataException("動きのデータではない（先頭が AMOT でない）");
            }
            using var reader = new BinaryReader(new MemoryStream(data, 4, data.Length - 4), Encoding.UTF8);
            try
            {
                return Read(reader);
            }
            catch (EndOfStreamException e)
            {
                throw new InvalidDataException($"動きのデータが途中で切れている（{data.Length} バイト）", e);
            }
        }

        private static HumanoidMotion Read(BinaryReader reader)
        {
            int version = reader.ReadUInt16();
            if (version != Version)
            {
                throw new InvalidDataException($"動きのデータの版が違う（{version}。読めるのは {Version}）");
            }
            var bones = new string[reader.ReadUInt16()];
            for (int i = 0; i < bones.Length; i++)
            {
                bones[i] = Text(reader);
            }
            var motion = new HumanoidMotion(bones, Vector(reader));
            int faces = reader.ReadUInt16();
            for (int i = 0; i < faces; i++)
            {
                string name = Text(reader);
                var shapes = new KeyValuePair<string, float>[reader.ReadByte()];
                for (int k = 0; k < shapes.Length; k++)
                {
                    shapes[k] = new KeyValuePair<string, float>(Text(reader), reader.ReadSingle());
                }
                motion._faces.Add(name, new Face(name, shapes));
            }
            int clips = reader.ReadUInt16();
            for (int i = 0; i < clips; i++)
            {
                Clip clip = motion.ReadClip(reader);
                motion._clips.Add(clip.Name, clip);
            }
            foreach (Clip clip in motion._clips.Values)
            {
                if (motion._clips.TryGetValue(clip.Name + AnimeTail, out Clip anime))
                {
                    clip.Anime = anime;
                    motion.HasAnime = true;
                }
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length)
            {
                throw new InvalidDataException($"動きのデータの終わりに {reader.BaseStream.Length - reader.BaseStream.Position} バイト余った");
            }
            return motion;
        }

        private Clip ReadClip(BinaryReader reader)
        {
            string name = Text(reader);
            int frames = reader.ReadUInt16();
            int step = reader.ReadByte();
            bool loop = reader.ReadByte() != 0;
            float turn = reader.ReadSingle();
            float stride = reader.ReadSingle();
            var param = new Vector2(reader.ReadSingle(), reader.ReadSingle());
            int length = reader.ReadUInt16();       // 0 でなければ、コマ打ちの動き（長さはコマ、frames は絵の数）
            Cell[] cells = length > 0 ? ReadCells(reader, frames, name) : Array.Empty<Cell>();
            var marks = new KeyValuePair<string, float>[reader.ReadByte()];
            for (int i = 0; i < marks.Length; i++)
            {
                marks[i] = new KeyValuePair<string, float>(Text(reader), reader.ReadSingle());
            }
            var faces = new KeyValuePair<float, Face>[reader.ReadByte()];
            for (int i = 0; i < faces.Length; i++)
            {
                float at = reader.ReadSingle();
                string face = Text(reader);
                if (!_faces.TryGetValue(face, out Face found))
                {
                    throw new InvalidDataException($"動き {name} の表情 {face} がない");
                }
                faces[i] = new KeyValuePair<float, Face>(at, found);
            }
            if (frames < 1 || step < 1)
            {
                throw new InvalidDataException($"動き {name} にコマがない（{frames} コマ、間隔 {step}）");
            }
            var hips = new Vector3[frames];
            for (int i = 0; i < frames; i++)
            {
                hips[i] = Vector(reader);
            }
            var tracks = new Quaternion[Bones.Length][];
            for (int b = 0; b < tracks.Length; b++)
            {
                byte kind = reader.ReadByte();
                if (kind > 2)
                {
                    throw new InvalidDataException($"動き {name} の骨 {Bones[b]} の持ち方 {kind} が読めない");
                }
                tracks[b] = new Quaternion[kind == 0 ? 0 : kind == 1 ? 1 : frames];
                for (int i = 0; i < tracks[b].Length; i++)
                {
                    const float Unit = 1f / 32767f;
                    tracks[b][i] = new Quaternion(reader.ReadInt16() * Unit, reader.ReadInt16() * Unit, reader.ReadInt16() * Unit, reader.ReadInt16() * Unit)
                        .normalized;
                }
            }
            return new Clip(name, step, loop, turn, stride, param, marks, faces, hips, tracks, cells, length);
        }

        private Cell[] ReadCells(BinaryReader reader, int count, string clip)
        {
            var cells = new Cell[count];
            for (int i = 0; i < count; i++)
            {
                float start = reader.ReadSingle();
                var squash = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                var sizes = new Size[reader.ReadByte()];
                var sweeps = new SmearSweep[reader.ReadByte()];
                for (int k = 0; k < sizes.Length; k++)
                {
                    sizes[k] = new Size { Bone = reader.ReadByte(), Along = reader.ReadSingle(), Thick = reader.ReadSingle() };
                    if (sizes[k].Bone >= Bones.Length)
                    {
                        throw new InvalidDataException($"動き {clip} の {i} 枚目の骨の番号 {sizes[k].Bone} が読めない");
                    }
                }
                for (int k = 0; k < sweeps.Length; k++)
                {
                    byte limb = reader.ReadByte();
                    byte kind = reader.ReadByte();
                    if (limb > 3 || kind > (byte)SmearKind.Rush)
                    {
                        throw new InvalidDataException($"動き {clip} の {i} 枚目のオバケ（手足 {limb}・種類 {kind}）が読めない");
                    }
                    sweeps[k] = new SmearSweep
                    {
                        Limb = limb, Kind = (SmearKind)kind, Degrees = reader.ReadSingle(), Gone = reader.ReadSingle(), Reach = reader.ReadSingle(),
                        Flat = reader.ReadSingle(), Seed = reader.ReadByte(),
                    };
                }
                cells[i] = new Cell(start, squash, sizes, sweeps);
            }
            return cells;
        }

        private static string Text(BinaryReader reader)
        {
            return Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadByte()));
        }

        private static Vector3 Vector(BinaryReader reader)
        {
            return new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        }
    }
}
