using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using W.Core;

namespace W.Presentation
{
    /// <summary>
    /// 集中生成并缓存基于 BattlefieldPalette 的 URP Lit / Unlit 材质与微妙程序化地表/砖墙纹理，
    /// 保证场景与单位绝不出现 Default-Material 或杂色。
    /// </summary>
    public static class BattlefieldMaterials
    {
        private static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();
        private static readonly Dictionary<int, Mesh> RingMeshCache = new Dictionary<int, Mesh>();

        public static void ClearCache()
        {
            Cache.Clear();
            RingMeshCache.Clear();
        }

        /// <summary>
        /// 生成扁平空心圆环 Mesh（用于战略据点、补给光环、选中环、指令圈，避免实心圆柱遮挡地面石板）。
        /// </summary>
        public static Mesh GetHollowRingMesh(float innerRadiusRatio = 0.88f, int segments = 48)
        {
            int key = Mathf.RoundToInt(innerRadiusRatio * 1000f) * 100 + segments;
            if (RingMeshCache.TryGetValue(key, out var cached) && cached != null)
            {
                return cached;
            }

            var mesh = BuildHollowRingMesh(innerRadiusRatio, segments);
            RingMeshCache[key] = mesh;
            return mesh;
        }

        public static Mesh BuildHollowRingMesh(float innerRadiusRatio = 0.88f, int segments = 48)
        {
            float innerR = Mathf.Clamp(innerRadiusRatio, 0.1f, 0.98f) * 0.5f;
            const float outerR = 0.5f;

            var mesh = new Mesh { name = $"HollowRing_{Mathf.RoundToInt(innerRadiusRatio * 100)}" };
            var verts = new Vector3[segments * 2];
            var norms = new Vector3[segments * 2];
            var uvs = new Vector2[segments * 2];
            var tris = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float angle = (i / (float)segments) * Mathf.PI * 2f;
                float cos = Mathf.Cos(angle);
                float sin = Mathf.Sin(angle);

                int v0 = i * 2;
                int v1 = v0 + 1;
                verts[v0] = new Vector3(cos * innerR, 0f, sin * innerR);
                verts[v1] = new Vector3(cos * outerR, 0f, sin * outerR);
                norms[v0] = Vector3.up;
                norms[v1] = Vector3.up;
                uvs[v0] = new Vector2(i / (float)segments, 0f);
                uvs[v1] = new Vector2(i / (float)segments, 1f);

                int next = (i + 1) % segments;
                int n0 = next * 2;
                int n1 = n0 + 1;
                int t = i * 6;
                tris[t] = v0;
                tris[t + 1] = n1;
                tris[t + 2] = v1;
                tris[t + 3] = v0;
                tris[t + 4] = n0;
                tris[t + 5] = n1;
            }

            mesh.vertices = verts;
            mesh.normals = norms;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            return mesh;
        }

        public static Shader GetUrpLitShader()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null && GraphicsSettings.currentRenderPipeline != null &&
                GraphicsSettings.currentRenderPipeline.defaultMaterial != null)
            {
                shader = GraphicsSettings.currentRenderPipeline.defaultMaterial.shader;
            }
            return shader;
        }

        public static Shader GetUrpUnlitShader()
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            return shader != null ? shader : GetUrpLitShader();
        }

        public static Material GetSolidLit(string key, Color color, float smoothness = 0.22f, float metallic = 0.05f)
        {
            if (Cache.TryGetValue(key, out var mat) && mat != null)
            {
                return mat;
            }

            mat = new Material(GetUrpLitShader()) { name = $"Mat_{key}" };
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", metallic);
            mat.enableInstancing = true;
            Cache[key] = mat;
            return mat;
        }

        public static Material GetSolidUnlit(string key, Color color, bool transparent = false)
        {
            if (Cache.TryGetValue(key, out var mat) && mat != null)
            {
                return mat;
            }

            mat = new Material(GetUrpUnlitShader()) { name = $"MatUnlit_{key}" };
            mat.SetColor("_BaseColor", color);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Blend", 0f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            mat.enableInstancing = true;
            Cache[key] = mat;
            return mat;
        }

        public static Material GetTexturedLit(
            string key,
            Color baseColor,
            Color accentColor,
            int patternMode,
            float tiling = 1f,
            float smoothness = 0.18f)
        {
            if (Cache.TryGetValue(key, out var mat) && mat != null)
            {
                return mat;
            }

            var tex = BuildProceduralTexture(key, baseColor, accentColor, patternMode);
            mat = new Material(GetUrpLitShader()) { name = $"MatTex_{key}" };
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", new Vector2(tiling, tiling));
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetFloat("_Metallic", 0.02f);
            mat.enableInstancing = true;
            Cache[key] = mat;
            return mat;
        }

        /// <summary>
        /// patternMode: 0 = 战地泥土颗粒, 1 = 青砖砌筑纹理, 2 = 石板路方格, 3 = 沙袋编织纹, 4 = 运河水波纹
        /// </summary>
        public static Texture2D BuildProceduralTexture(string key, Color baseColor, Color accentColor, int patternMode)
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = $"Tex_{key}",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float h = Hash01(x, y);
                    float blend = 0.12f * h;

                    if (patternMode == 1) // 砖石墙缝
                    {
                        bool mortarY = (y % 16) <= 1;
                        int rowOffset = ((y / 16) % 2) * 16;
                        bool mortarX = ((x + rowOffset) % 32) <= 1;
                        blend = (mortarX || mortarY) ? 0.55f : (0.14f * h);
                    }
                    else if (patternMode == 2) // 古城石板路
                    {
                        bool seam = (x % 16) == 0 || (y % 16) == 0;
                        blend = seam ? 0.42f : (0.16f * h);
                    }
                    else if (patternMode == 3) // 沙袋横向堆叠纹
                    {
                        bool seamY = (y % 12) <= 1;
                        int rowOffset = ((y / 12) % 2) * 16;
                        bool seamX = ((x + rowOffset) % 32) == 0;
                        blend = (seamY || seamX) ? 0.45f : (0.15f * h);
                    }
                    else if (patternMode == 4) // 运河水波纹
                    {
                        float wave = Mathf.Sin((x * 0.25f) + Mathf.Sin(y * 0.35f) * 1.4f) * 0.5f + 0.5f;
                        blend = wave * 0.22f + h * 0.06f;
                    }

                    pixels[y * size + x] = Color.Lerp(baseColor, accentColor, Mathf.Clamp01(blend));
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(true, false);
            return tex;
        }

        private static float Hash01(int x, int y)
        {
            uint n = (uint)(x * 374761393 + y * 668265263);
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0xFFFFu) / 65535f;
        }
    }
}
