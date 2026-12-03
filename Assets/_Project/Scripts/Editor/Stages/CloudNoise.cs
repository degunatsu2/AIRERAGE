using System;
using UnityEditor;
using UnityEngine;

namespace Airerage.Editor.Stages
{
    /// <summary>
    /// 体積の雲（シェーダー Airerage/VolumeClouds）の形の元になる、くり返してつながる 3D の雑音（64 × 64 × 64、RGBA。2026-12-03）。
    /// Guerrilla Games の Horizon Zero Dawn の雲（Nubis。SIGGRAPH 2015「The Real-time Volumetric Cloudscapes of Horizon Zero Dawn」）と
    /// 同じ組み立て:
    /// - r: パーリン・ウォーリー（なめらかなパーリン雑音を、ウォーリー雑音（細胞の中心ほど 1）で持ち上げた雑音。綿のかたまりが寄り集まった形）。
    /// - g・b・a: 細かさの違うウォーリー雑音の重ね（g が粗く、a が細かい）。形の縁を削って、もこもこと、ちぎれた煙のような縁にする。
    /// 形の式と乱数の種を決めてあるので、作り直しても同じ雑音になる（Assets/_Project/Textures/Clouds/CloudNoise.asset。Git LFS）。
    /// </summary>
    internal static class CloudNoise
    {
        public const string AssetPath = "Assets/_Project/Textures/Clouds/CloudNoise.asset";

        private const int Size = 64;

        /// <summary>雑音を読み込む。なければ作る。</summary>
        public static Texture3D LoadOrCreate()
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture3D>(AssetPath);
            if (texture != null)
            {
                return texture;
            }
            SandboxWireSceneBuilder.EnsureFolder(System.IO.Path.GetDirectoryName(AssetPath).Replace('\\', '/'));
            texture = new Texture3D(Size, Size, Size, TextureFormat.RGBA32, true)
            {
                name = "CloudNoise",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 0,
            };
            var pixels = new Color32[Size * Size * Size];
            int index = 0;
            for (int z = 0; z < Size; z++)
            {
                for (int y = 0; y < Size; y++)
                {
                    for (int x = 0; x < Size; x++)
                    {
                        var p = new Vector3((x + 0.5f) / Size, (y + 0.5f) / Size, (z + 0.5f) / Size);
                        // パーリン雑音（4 つの格子から 3 段）と、同じ粗さのウォーリー雑音（3 段）。
                        float perlin = Mathf.Clamp01(PerlinFbm(p, 4, 3) * 0.5f + 0.5f);
                        float worleyBase = WorleyFbm(p, 4, 101);
                        float perlinWorley = Remap(perlin, 0f, 1f, worleyBase, 1f);
                        float g = WorleyFbm(p, 4, 211);
                        float b = WorleyFbm(p, 8, 307);
                        float a = WorleyFbm(p, 16, 401);
                        pixels[index++] = new Color(perlinWorley, g, b, a);
                    }
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            AssetDatabase.CreateAsset(texture, AssetPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"雲の雑音を作った: {AssetPath}");
            return AssetDatabase.LoadAssetAtPath<Texture3D>(AssetPath);
        }

        private static float Remap(float value, float fromMin, float fromMax, float toMin, float toMax)
        {
            return toMin + (value - fromMin) / (fromMax - fromMin) * (toMax - toMin);
        }

        private static int Wrap(int value, int period)
        {
            int m = value % period;
            return m < 0 ? m + period : m;
        }

        // 整数の座標から 0〜1 の値（決まった式。乱数の状態を持たない）。
        private static float Hash(int x, int y, int z, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 73856093) ^ (uint)(y * 19349663) ^ (uint)(z * 83492791) ^ (uint)(salt * 2654435761u);
                h ^= h >> 16;
                h *= 0x7feb352dU;
                h ^= h >> 15;
                h *= 0x846ca68bU;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        // くり返してつながるパーリン雑音（period ごとに同じ。−1〜1 くらい）。
        private static float Perlin(Vector3 p, int period)
        {
            Vector3 q = p * period;
            int x0 = Mathf.FloorToInt(q.x);
            int y0 = Mathf.FloorToInt(q.y);
            int z0 = Mathf.FloorToInt(q.z);
            Vector3 f = q - new Vector3(x0, y0, z0);
            Vector3 u = new Vector3(Fade(f.x), Fade(f.y), Fade(f.z));
            float Corner(int dx, int dy, int dz)
            {
                int cx = Wrap(x0 + dx, period);
                int cy = Wrap(y0 + dy, period);
                int cz = Wrap(z0 + dz, period);
                // 勾配は球面上のほぼ均一な向き。
                float theta = Hash(cx, cy, cz, 17) * Mathf.PI * 2f;
                float cosPhi = Hash(cx, cy, cz, 29) * 2f - 1f;
                float sinPhi = Mathf.Sqrt(1f - cosPhi * cosPhi);
                var gradient = new Vector3(sinPhi * Mathf.Cos(theta), sinPhi * Mathf.Sin(theta), cosPhi);
                return Vector3.Dot(gradient, f - new Vector3(dx, dy, dz));
            }
            float x00 = Mathf.Lerp(Corner(0, 0, 0), Corner(1, 0, 0), u.x);
            float x10 = Mathf.Lerp(Corner(0, 1, 0), Corner(1, 1, 0), u.x);
            float x01 = Mathf.Lerp(Corner(0, 0, 1), Corner(1, 0, 1), u.x);
            float x11 = Mathf.Lerp(Corner(0, 1, 1), Corner(1, 1, 1), u.x);
            return Mathf.Lerp(Mathf.Lerp(x00, x10, u.y), Mathf.Lerp(x01, x11, u.y), u.z) * 1.6f;
        }

        private static float Fade(float t)
        {
            return t * t * t * (t * (t * 6f - 15f) + 10f);
        }

        private static float PerlinFbm(Vector3 p, int period, int octaves)
        {
            float sum = 0f;
            float amplitude = 1f;
            float total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Perlin(p, period << i) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
            }
            return sum / total;
        }

        // くり返してつながるウォーリー雑音（細胞の中心ほど 1、境目ほど 0）。cells は 1 辺の細胞の数。
        private static float Worley(Vector3 p, int cells, int salt)
        {
            Vector3 q = p * cells;
            int x0 = Mathf.FloorToInt(q.x);
            int y0 = Mathf.FloorToInt(q.y);
            int z0 = Mathf.FloorToInt(q.z);
            float nearest = float.MaxValue;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int cx = x0 + dx;
                        int cy = y0 + dy;
                        int cz = z0 + dz;
                        int wx = Wrap(cx, cells);
                        int wy = Wrap(cy, cells);
                        int wz = Wrap(cz, cells);
                        var feature = new Vector3(cx + Hash(wx, wy, wz, salt), cy + Hash(wx, wy, wz, salt + 1), cz + Hash(wx, wy, wz, salt + 2));
                        nearest = Mathf.Min(nearest, (feature - q).sqrMagnitude);
                    }
                }
            }
            return 1f - Mathf.Clamp01(Mathf.Sqrt(nearest));
        }

        // ウォーリー雑音を 3 段（細胞の数を 2 倍ずつ）重ねる（0.625・0.25・0.125）。
        private static float WorleyFbm(Vector3 p, int cells, int salt)
        {
            return Worley(p, cells, salt) * 0.625f + Worley(p, cells * 2, salt + 10) * 0.25f + Worley(p, cells * 4, salt + 20) * 0.125f;
        }
    }
}
