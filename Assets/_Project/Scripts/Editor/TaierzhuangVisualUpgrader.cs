using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using W.Core;
using W.Presentation;

namespace W.Editor
{
    /// <summary>
    /// 1938 台儿庄写实 PBR 材质与 URP 渲染管线升级器：
    /// 1) 清理缺失嵌套引用的第三方包装 Prefab（保留干净 FBX/动画/贴图）；
    /// 2) 将所有导入的第三方 Built-in 材质升级为 URP Lit；
    /// 3) 从 2K 历史写实 Albedo 贴图自动生成无缝切线空间 Normal、Metallic/Smoothness Mask 与 Cavity AO；
    /// 4) 生成带平滑径向透明边缘的炮击弹坑 Decal（含法线）与体积硝烟粒子贴图；
    /// 5) 为 PC_Renderer 启用 URP DecalRendererFeature、调优 SSAO 与 4 级联阴影，并修复 BattlefieldVolumeProfile ACES 后处理子资产。
    /// </summary>
    public static class TaierzhuangVisualUpgrader
    {
        private const string PbrTexDir = "Assets/_Project/Art/Textures/PBR";
        private const string VfxTexDir = "Assets/_Project/Art/Textures/VFX";
        private const string PbrMatDir = "Assets/_Project/Art/Materials/PBR";
        private const string PcRendererPath = "Assets/_Project/Settings/Rendering/PC_Renderer.asset";
        private const string PcRpAssetPath = "Assets/_Project/Settings/Rendering/PC_RPAsset.asset";
        private const string VolumeProfilePath = "Assets/_Project/Settings/Rendering/BattlefieldVolumeProfile.asset";

        [MenuItem("W/Upgrade 1938 Taierzhuang PBR & URP Pipeline")]
        public static void RunFullUpgradeMenu()
        {
            Debug.Log(RunFullUpgrade());
        }

        public static string RunFullUpgrade()
        {
            var sb = new StringBuilder();
            Directory.CreateDirectory(PbrTexDir);
            Directory.CreateDirectory(VfxTexDir);
            Directory.CreateDirectory(PbrMatDir);

            sb.AppendLine("=== 1. Clean Broken Wrapper Prefabs ===");
            sb.AppendLine(CleanBrokenImportedPrefabs());

            sb.AppendLine("=== 2. Upgrade Third-Party Materials to URP Lit ===");
            sb.AppendLine(UpgradeThirdPartyMaterialsToUrp());

            sb.AppendLine("=== 3. Bake 1938 Taierzhuang PBR Maps & Materials ===");
            sb.AppendLine(BakePbrTexturesAndMaterials());

            sb.AppendLine("=== 4. Upgrade URP Renderer (Decal + SSAO + ACES PostProcess) ===");
            sb.AppendLine(UpgradeUrpRendererAndPostProcessing());

            sb.AppendLine("=== 5. Inspect Imported FBX Bounds & Hierarchy ===");
            sb.AppendLine(InspectImportedFbxMetrics());

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return sb.ToString();
        }

        private static string CleanBrokenImportedPrefabs()
        {
            string[] brokenPrefabs =
            {
                "Assets/ThirdParty/VehiclesAndWeapons/LowPolyWeaponsV4/Prefabs/Low Poly Series V 4 New/Weapons/PreSet/WWII_LMG_B_PreSet.prefab",
                "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Unity Demo Scenes/Human Soldier Animations/Prefabs/SoldierRifleM.prefab",
                "Assets/ThirdParty/Environment/Erbeilo3D/Houses/Bridge.prefab"
            };

            int deleted = 0;
            foreach (string path in brokenPrefabs)
            {
                if (AssetDatabase.LoadMainAssetAtPath(path) != null || File.Exists(path))
                {
                    if (AssetDatabase.DeleteAsset(path))
                    {
                        deleted++;
                    }
                }
            }
            return $"DeletedBrokenWrapperPrefabs={deleted}";
        }

        private static string UpgradeThirdPartyMaterialsToUrp()
        {
            string[] searchRoots =
            {
                "Assets/ThirdParty/Props/Bags",
                "Assets/ThirdParty/Environment/WorldWar1Pack",
                "Assets/ThirdParty/Environment/Erbeilo3D",
                "Assets/ThirdParty/Props/BoxesPack",
                "Assets/ThirdParty/Animations/Kevin Iglesias",
                "Assets/ThirdParty/VehiclesAndWeapons/WW2ArmedForces",
                "Assets/ThirdParty/Props/DefensiveProps",
                "Assets/ThirdParty/Environment/EmbersStorm",
                "Assets/ThirdParty/VehiclesAndWeapons/LowPolyWeaponsV4"
            };

            var existingRoots = new List<string>();
            foreach (var r in searchRoots)
            {
                if (AssetDatabase.IsValidFolder(r)) existingRoots.Add(r);
            }
            if (existingRoots.Count == 0) return "UpgradedMaterials=0";

            Shader urpLit = BattlefieldMaterials.GetUrpLitShader();
            string[] guids = AssetDatabase.FindAssets("t:Material", existingRoots.ToArray());
            int upgraded = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null || mat.shader == null) continue;

                string shaderName = mat.shader.name;
                if (shaderName == "Universal Render Pipeline/Lit" ||
                    shaderName.StartsWith("Universal Render Pipeline/"))
                {
                    continue;
                }

                // 保存 Built-in Standard 属性后无缝切换到 URP Lit
                Texture mainTex = mat.HasProperty("_MainTex") ? mat.GetTexture("_MainTex") : null;
                Color baseCol = mat.HasProperty("_Color") ? mat.GetColor("_Color") : Color.white;
                Texture bumpTex = mat.HasProperty("_BumpMap") ? mat.GetTexture("_BumpMap") : null;
                float bumpScale = mat.HasProperty("_BumpScale") ? mat.GetFloat("_BumpScale") : 1f;
                Texture metalTex = mat.HasProperty("_MetallicGlossMap") ? mat.GetTexture("_MetallicGlossMap") : null;
                float metallic = mat.HasProperty("_Metallic") ? mat.GetFloat("_Metallic") : 0.05f;
                float smoothness = mat.HasProperty("_Glossiness") ? mat.GetFloat("_Glossiness") : 0.28f;
                Texture occTex = mat.HasProperty("_OcclusionMap") ? mat.GetTexture("_OcclusionMap") : null;
                Vector2 tiling = mat.HasProperty("_MainTex") ? mat.GetTextureScale("_MainTex") : Vector2.one;

                mat.shader = urpLit;
                mat.SetColor("_BaseColor", baseCol);
                if (mainTex != null)
                {
                    mat.SetTexture("_BaseMap", mainTex);
                    mat.SetTextureScale("_BaseMap", tiling);
                }
                if (bumpTex != null)
                {
                    mat.SetTexture("_BumpMap", bumpTex);
                    mat.SetFloat("_BumpScale", bumpScale);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (metalTex != null)
                {
                    mat.SetTexture("_MetallicGlossMap", metalTex);
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                mat.SetFloat("_Metallic", metallic);
                mat.SetFloat("_Smoothness", smoothness);
                if (occTex != null)
                {
                    mat.SetTexture("_OcclusionMap", occTex);
                    mat.SetFloat("_OcclusionStrength", 0.85f);
                }
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                upgraded++;
            }

            return $"UpgradedThirdPartyMaterials={upgraded} (scanned {guids.Length})";
        }

        private struct PbrSpec
        {
            public string Name;
            public string SourceJpg;
            public float NormalStrength;
            public float BaseMetallic;
            public float SmoothMin;
            public float SmoothMax;
            public float AoStrength;
            public Vector2 Tiling;
            public Color Tint;
            public bool IsMetalArmor;
        }

        private static string BakePbrTexturesAndMaterials()
        {
            var specs = new[]
            {
                new PbrSpec { Name = "TaierzhuangBrick", SourceJpg = $"{PbrTexDir}/TaierzhuangBrick_Albedo.jpg", NormalStrength = 3.2f, BaseMetallic = 0.02f, SmoothMin = 0.06f, SmoothMax = 0.24f, AoStrength = 0.82f, Tiling = new Vector2(1.6f, 1.2f), Tint = Color.white },
                new PbrSpec { Name = "ChineseRoofTile", SourceJpg = $"{PbrTexDir}/ChineseRoofTile_Albedo.jpg", NormalStrength = 3.8f, BaseMetallic = 0.04f, SmoothMin = 0.12f, SmoothMax = 0.34f, AoStrength = 0.88f, Tiling = new Vector2(2.2f, 2.2f), Tint = Color.white },
                new PbrSpec { Name = "TaierzhuangCobble", SourceJpg = $"{PbrTexDir}/TaierzhuangCobble_Albedo.jpg", NormalStrength = 3.0f, BaseMetallic = 0.03f, SmoothMin = 0.10f, SmoothMax = 0.36f, AoStrength = 0.82f, Tiling = new Vector2(8f, 8f), Tint = Color.white },
                new PbrSpec { Name = "BattlefieldMud", SourceJpg = $"{PbrTexDir}/BattlefieldMud_Albedo.jpg", NormalStrength = 2.6f, BaseMetallic = 0.01f, SmoothMin = 0.08f, SmoothMax = 0.30f, AoStrength = 0.78f, Tiling = new Vector2(24f, 24f), Tint = Color.white },
                new PbrSpec { Name = "IjaTankCamo", SourceJpg = $"{PbrTexDir}/IjaTankCamo_Albedo.jpg", NormalStrength = 2.8f, BaseMetallic = 0.58f, SmoothMin = 0.24f, SmoothMax = 0.52f, AoStrength = 0.85f, Tiling = new Vector2(1.5f, 1.5f), Tint = Color.white, IsMetalArmor = true },
                new PbrSpec { Name = "BurlapSandbag", SourceJpg = $"{PbrTexDir}/BurlapSandbag_Albedo.jpg", NormalStrength = 3.4f, BaseMetallic = 0.0f, SmoothMin = 0.04f, SmoothMax = 0.16f, AoStrength = 0.85f, Tiling = new Vector2(1.8f, 1.4f), Tint = Color.white },
                new PbrSpec { Name = "UniformCloth", SourceJpg = $"{PbrTexDir}/UniformCloth_Albedo.jpg", NormalStrength = 2.2f, BaseMetallic = 0.0f, SmoothMin = 0.05f, SmoothMax = 0.18f, AoStrength = 0.72f, Tiling = new Vector2(3.5f, 3.5f), Tint = Color.white }
            };

            var builtMats = new List<string>();
            Texture2D clothAlbedo = null, clothNormal = null, clothMask = null, clothAo = null;

            foreach (var spec in specs)
            {
                if (!File.Exists(spec.SourceJpg)) continue;

                ConfigureColorImporter(spec.SourceJpg, 2048, true, TextureWrapMode.Repeat);

                string normalPath = $"{PbrTexDir}/{spec.Name}_Normal.png";
                string maskPath = $"{PbrTexDir}/{spec.Name}_Mask.png";
                string aoPath = $"{PbrTexDir}/{spec.Name}_AO.png";

                BakeDerivedMaps(spec.SourceJpg, normalPath, maskPath, aoPath, spec.NormalStrength, spec.BaseMetallic, spec.SmoothMin, spec.SmoothMax, spec.IsMetalArmor);

                ConfigureNormalImporter(normalPath, 1024, TextureWrapMode.Repeat);
                ConfigureLinearDataImporter(maskPath, 1024, TextureWrapMode.Repeat);
                ConfigureLinearDataImporter(aoPath, 1024, TextureWrapMode.Repeat);

                var albedoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(spec.SourceJpg);
                var normalTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
                var maskTex = AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath);
                var aoTex = AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);

                if (spec.Name == "UniformCloth")
                {
                    clothAlbedo = albedoTex;
                    clothNormal = normalTex;
                    clothMask = maskTex;
                    clothAo = aoTex;
                }
                else
                {
                    CreateOrUpdatePbrLitMat(
                        $"{PbrMatDir}/PBR_{spec.Name}.mat",
                        albedoTex, normalTex, maskTex, aoTex,
                        spec.Tint, spec.Tiling, 1.0f, spec.BaseMetallic, 0.85f, spec.AoStrength);
                    builtMats.Add(spec.Name);
                }
            }

            // 1938 历史考据双阵营军服材质（细密斜纹棉布法线/AO，近景与俯视皆自然柔和）
            if (clothAlbedo != null)
            {
                CreateOrUpdatePbrLitMat($"{PbrMatDir}/PBR_RocUniformOlive.mat", clothAlbedo, clothNormal, clothMask, clothAo,
                    new Color(0.76f, 0.84f, 0.60f, 1f), new Vector2(8f, 8f), 0.42f, 0f, 0.55f, 0.55f);
                CreateOrUpdatePbrLitMat($"{PbrMatDir}/PBR_RocUniformSlate.mat", clothAlbedo, clothNormal, clothMask, clothAo,
                    new Color(0.66f, 0.78f, 0.92f, 1f), new Vector2(8f, 8f), 0.42f, 0f, 0.55f, 0.55f);
                CreateOrUpdatePbrLitMat($"{PbrMatDir}/PBR_IjaUniformKhaki.mat", clothAlbedo, clothNormal, clothMask, clothAo,
                    new Color(0.98f, 0.87f, 0.62f, 1f), new Vector2(8f, 8f), 0.42f, 0f, 0.55f, 0.55f);
                CreateOrUpdatePbrLitMat($"{PbrMatDir}/PBR_FieldPackWebbing.mat", clothAlbedo, clothNormal, clothMask, clothAo,
                    new Color(0.56f, 0.52f, 0.40f, 1f), new Vector2(6f, 6f), 0.45f, 0f, 0.50f, 0.62f);
                builtMats.Add("Uniforms(4)");
            }

            // 钢盔、枪械蓝钢与胡桃木托 PBR 材质
            CreateSimplePbrMat($"{PbrMatDir}/PBR_RocHelmetSteel.mat", new Color(0.36f, 0.43f, 0.39f, 1f), 0.44f, 0.38f);
            CreateSimplePbrMat($"{PbrMatDir}/PBR_IjaHelmetSteel.mat", new Color(0.58f, 0.50f, 0.34f, 1f), 0.42f, 0.34f);
            CreateSimplePbrMat($"{PbrMatDir}/PBR_GunMetal.mat", new Color(0.20f, 0.21f, 0.22f, 1f), 0.82f, 0.52f);
            CreateSimplePbrMat($"{PbrMatDir}/PBR_RifleWood.mat", new Color(0.38f, 0.24f, 0.14f, 1f), 0.04f, 0.32f);
            CreateSimplePbrMat($"{PbrMatDir}/PBR_SkinTone.mat", new Color(0.76f, 0.60f, 0.47f, 1f), 0.0f, 0.22f);

            // 炮击弹坑 Decal（带平滑径向透明边缘 + 凹凸法线）
            string craterSrc = $"{VfxTexDir}/ShellCraterDecal_Src.jpg";
            string craterRgba = $"{VfxTexDir}/ShellCraterDecal_RGBA.png";
            string craterNorm = $"{VfxTexDir}/ShellCraterDecal_Normal.png";
            if (File.Exists(craterSrc))
            {
                BakeCraterDecalMaps(craterSrc, craterRgba, craterNorm);
                ConfigureColorImporter(craterRgba, 1024, true, TextureWrapMode.Clamp, true);
                ConfigureNormalImporter(craterNorm, 1024, TextureWrapMode.Clamp);

                var cTex = AssetDatabase.LoadAssetAtPath<Texture2D>(craterRgba);
                var cNorm = AssetDatabase.LoadAssetAtPath<Texture2D>(craterNorm);
                CreateOrUpdateCraterDecalMat($"{PbrMatDir}/PBR_ShellCraterDecal.mat", cTex, cNorm);
                builtMats.Add("ShellCraterDecal");
            }

            // 体积硝烟粒子云（平滑亮度透明）
            string smokeSrc = $"{VfxTexDir}/BattleSmokePuff_Src.jpg";
            string smokeRgba = $"{VfxTexDir}/BattleSmokePuff_RGBA.png";
            if (File.Exists(smokeSrc))
            {
                BakeSmokeSpriteMap(smokeSrc, smokeRgba);
                ConfigureColorImporter(smokeRgba, 512, true, TextureWrapMode.Clamp, true);

                var sTex = AssetDatabase.LoadAssetAtPath<Texture2D>(smokeRgba);
                CreateOrUpdateSmokeParticleMat($"{PbrMatDir}/PBR_BattleSmokeVfx.mat", sTex);
                builtMats.Add("BattleSmokeVfx");
            }

            return $"BakedPbrMaterials=[{string.Join(", ", builtMats)}]";
        }

        private static void BakeDerivedMaps(
            string srcPath,
            string normalOutPath,
            string maskOutPath,
            string aoOutPath,
            float normalStrength,
            float baseMetallic,
            float smoothMin,
            float smoothMax,
            bool isMetalArmor)
        {
            byte[] bytes = File.ReadAllBytes(srcPath);
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(bytes);

            int targetSize = Mathf.Min(1024, Mathf.NextPowerOfTwo(Mathf.Min(src.width, src.height)));
            if (targetSize < 512) targetSize = 512;

            Color[] srcPixels = src.GetPixels();
            int sw = src.width;
            int sh = src.height;
            float[] lum = new float[targetSize * targetSize];

            for (int y = 0; y < targetSize; y++)
            {
                int sy = Mathf.Clamp((y * sh) / targetSize, 0, sh - 1);
                for (int x = 0; x < targetSize; x++)
                {
                    int sx = Mathf.Clamp((x * sw) / targetSize, 0, sw - 1);
                    Color c = srcPixels[sy * sw + sx];
                    lum[y * targetSize + x] = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                }
            }

            // 预计算局部均值用于 Cavity AO
            float[] blur = new float[targetSize * targetSize];
            for (int y = 0; y < targetSize; y++)
            {
                for (int x = 0; x < targetSize; x++)
                {
                    float sum = 0f;
                    for (int dy = -2; dy <= 2; dy++)
                    {
                        int yy = (y + dy + targetSize) % targetSize;
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int xx = (x + dx + targetSize) % targetSize;
                            sum += lum[yy * targetSize + xx];
                        }
                    }
                    blur[y * targetSize + x] = sum / 25f;
                }
            }

            var normPixels = new Color[targetSize * targetSize];
            var maskPixels = new Color[targetSize * targetSize];
            var aoPixels = new Color[targetSize * targetSize];

            for (int y = 0; y < targetSize; y++)
            {
                int ym1 = (y - 1 + targetSize) % targetSize;
                int yp1 = (y + 1) % targetSize;
                int ym2 = (y - 2 + targetSize) % targetSize;
                int yp2 = (y + 2) % targetSize;

                for (int x = 0; x < targetSize; x++)
                {
                    int xm1 = (x - 1 + targetSize) % targetSize;
                    int xp1 = (x + 1) % targetSize;
                    int xm2 = (x - 2 + targetSize) % targetSize;
                    int xp2 = (x + 2) % targetSize;

                    // 3x3 Sobel + 5x5 宽频高度梯度混合，兼顾砖缝与细微颗粒
                    float tl = lum[yp1 * targetSize + xm1];
                    float t  = lum[yp1 * targetSize + x];
                    float tr = lum[yp1 * targetSize + xp1];
                    float l  = lum[y   * targetSize + xm1];
                    float r  = lum[y   * targetSize + xp1];
                    float bl = lum[ym1 * targetSize + xm1];
                    float b  = lum[ym1 * targetSize + x];
                    float br = lum[ym1 * targetSize + xp1];

                    float dx1 = (tr + 2f * r + br) - (tl + 2f * l + bl);
                    float dy1 = (tl + 2f * t + tr) - (bl + 2f * b + br);

                    float dx2 = lum[y * targetSize + xp2] - lum[y * targetSize + xm2];
                    float dy2 = lum[yp2 * targetSize + x] - lum[ym2 * targetSize + x];

                    float dX = (dx1 * 0.65f + dx2 * 0.35f) * normalStrength;
                    float dY = (dy1 * 0.65f + dy2 * 0.35f) * normalStrength;

                    Vector3 n = new Vector3(-dX, -dY, 1f).normalized;
                    int idx = y * targetSize + x;
                    normPixels[idx] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);

                    float hVal = lum[idx];
                    float cavity = Mathf.Clamp01(0.68f + (hVal - blur[idx]) * 1.65f + hVal * 0.32f);
                    aoPixels[idx] = new Color(cavity, cavity, cavity, 1f);

                    float smooth = Mathf.Lerp(smoothMin, smoothMax, Mathf.Clamp01(hVal * 1.15f));
                    float metal = baseMetallic;
                    if (isMetalArmor)
                    {
                        // 掉漆高亮边缘与铆钉金属度提升
                        float edgeHighlight = Mathf.Clamp01((hVal - blur[idx]) * 3.5f);
                        metal = Mathf.Clamp01(baseMetallic + edgeHighlight * 0.32f);
                        smooth = Mathf.Clamp01(smooth + edgeHighlight * 0.22f);
                    }
                    maskPixels[idx] = new Color(metal, metal, metal, smooth);
                }
            }

            WritePng(normalOutPath, targetSize, normPixels);
            WritePng(maskOutPath, targetSize, maskPixels);
            WritePng(aoOutPath, targetSize, aoPixels);
            UnityEngine.Object.DestroyImmediate(src);
        }

        private static void BakeCraterDecalMaps(string srcPath, string rgbaOutPath, string normOutPath)
        {
            byte[] bytes = File.ReadAllBytes(srcPath);
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(bytes);

            int size = 1024;
            Color[] srcPixels = src.GetPixels();
            int sw = src.width, sh = src.height;

            var rgbaPixels = new Color[size * size];
            float[] height = new float[size * size];

            for (int y = 0; y < size; y++)
            {
                int sy = Mathf.Clamp((y * sh) / size, 0, sh - 1);
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    int sx = Mathf.Clamp((x * sw) / size, 0, sw - 1);
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    Color c = srcPixels[sy * sw + sx];
                    float l = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;

                    // 中心焦坑保持实心不透明，外缘冲击波丝严格按二次径向距离柔和归零，杜绝任何方形贴花边
                    float coreMask = 1f - Mathf.SmoothStep(0.28f, 0.50f, dist);
                    float radialLimit = 1f - Mathf.SmoothStep(0.42f, 0.80f, dist);
                    radialLimit *= radialLimit;
                    float streakMask = Mathf.SmoothStep(0.11f, 0.30f, l) * radialLimit;
                    float alpha = dist >= 0.82f ? 0f : Mathf.Clamp01(Mathf.Max(coreMask * 0.96f, streakMask));

                    int idx = y * size + x;
                    rgbaPixels[idx] = new Color(c.r, c.g, c.b, alpha);
                    // 弹坑凹陷轮廓 + 碎石纹理高度（乘以 alpha^2 确保外缘法线绝对平整）
                    float bowl = -Mathf.Exp(-dist * dist * 10.5f) * 0.65f + Mathf.Exp(-Mathf.Pow(dist - 0.34f, 2f) * 32f) * 0.32f;
                    height[idx] = (bowl + l * 0.40f) * alpha * alpha;
                }
            }

            var normPixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int ym = Mathf.Max(0, y - 1);
                int yp = Mathf.Min(size - 1, y + 1);
                for (int x = 0; x < size; x++)
                {
                    int xm = Mathf.Max(0, x - 1);
                    int xp = Mathf.Min(size - 1, x + 1);
                    float dx = (height[y * size + xp] - height[y * size + xm]) * 6.5f;
                    float dy = (height[yp * size + x] - height[ym * size + x]) * 6.5f;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    normPixels[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }

            WritePng(rgbaOutPath, size, rgbaPixels);
            WritePng(normOutPath, size, normPixels);
            UnityEngine.Object.DestroyImmediate(src);
        }

        private static void BakeSmokeSpriteMap(string srcPath, string rgbaOutPath)
        {
            byte[] bytes = File.ReadAllBytes(srcPath);
            var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            src.LoadImage(bytes);

            int size = 512;
            Color[] srcPixels = src.GetPixels();
            int sw = src.width, sh = src.height;
            var rgba = new Color[size * size];

            for (int y = 0; y < size; y++)
            {
                int sy = Mathf.Clamp((y * sh) / size, 0, sh - 1);
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    int sx = Mathf.Clamp((x * sw) / size, 0, sw - 1);
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float dist = Mathf.Sqrt(nx * nx + ny * ny);

                    Color c = srcPixels[sy * sw + sx];
                    float maxCh = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                    float radial = 1f - Mathf.SmoothStep(0.75f, 0.98f, dist);
                    float alpha = Mathf.Clamp01(Mathf.SmoothStep(0.03f, 0.24f, maxCh) * radial);

                    // 提亮低值避免预乘暗边
                    float boost = alpha > 0.02f ? Mathf.Min(1.5f, 1f / Mathf.Sqrt(alpha)) : 1f;
                    rgba[y * size + x] = new Color(
                        Mathf.Clamp01(c.r * boost),
                        Mathf.Clamp01(c.g * boost),
                        Mathf.Clamp01(c.b * boost),
                        alpha);
                }
            }

            WritePng(rgbaOutPath, size, rgba);
            UnityEngine.Object.DestroyImmediate(src);
        }

        private static void WritePng(string path, int size, Color[] pixels)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply(false, false);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        }

        private static void ConfigureColorImporter(string path, int maxSize, bool srgb, TextureWrapMode wrap, bool alphaIsTransparency = false)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = srgb;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.wrapMode = wrap;
            imp.maxTextureSize = maxSize;
            imp.alphaIsTransparency = alphaIsTransparency;
            imp.SaveAndReimport();
        }

        private static void ConfigureNormalImporter(string path, int maxSize, TextureWrapMode wrap)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.NormalMap;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 8;
            imp.wrapMode = wrap;
            imp.maxTextureSize = maxSize;
            imp.SaveAndReimport();
        }

        private static void ConfigureLinearDataImporter(string path, int maxSize, TextureWrapMode wrap)
        {
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return;
            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = false;
            imp.mipmapEnabled = true;
            imp.anisoLevel = 6;
            imp.wrapMode = wrap;
            imp.maxTextureSize = maxSize;
            imp.SaveAndReimport();
        }

        private static Material CreateOrUpdatePbrLitMat(
            string matPath,
            Texture2D albedo,
            Texture2D normal,
            Texture2D mask,
            Texture2D ao,
            Color tint,
            Vector2 tiling,
            float bumpScale,
            float metallic,
            float smoothnessScale,
            float aoStrength)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(BattlefieldMaterials.GetUrpLitShader());
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = BattlefieldMaterials.GetUrpLitShader();
            }

            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", tiling);
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (mask != null)
            {
                mat.SetTexture("_MetallicGlossMap", mask);
                mat.SetTextureScale("_MetallicGlossMap", tiling);
                mat.SetFloat("_Smoothness", smoothnessScale);
                mat.SetFloat("_Metallic", metallic);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (ao != null)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetTextureScale("_OcclusionMap", tiling);
                mat.SetFloat("_OcclusionStrength", aoStrength);
            }
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void CreateSimplePbrMat(string matPath, Color color, float metallic, float smoothness)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(BattlefieldMaterials.GetUrpLitShader());
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = BattlefieldMaterials.GetUrpLitShader();
            }
            mat.SetColor("_BaseColor", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
        }

        private static void CreateOrUpdateCraterDecalMat(string matPath, Texture2D baseTex, Texture2D normTex)
        {
            Material baseDecalMat = UniversalRenderPipeline.asset != null ? UniversalRenderPipeline.asset.decalMaterial : null;
            Shader decalShader = baseDecalMat != null ? baseDecalMat.shader : Shader.Find("Shader Graphs/Decal");
            if (decalShader == null)
            {
                decalShader = BattlefieldMaterials.GetUrpLitShader();
            }

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = baseDecalMat != null ? new Material(baseDecalMat) : new Material(decalShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = decalShader;
            }

            if (mat.HasProperty("Base_Map")) mat.SetTexture("Base_Map", baseTex);
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", baseTex);
            if (mat.HasProperty("Normal_Map")) mat.SetTexture("Normal_Map", normTex);
            if (mat.HasProperty("_NormalMap")) mat.SetTexture("_NormalMap", normTex);
            if (mat.HasProperty("Normal_Blend")) mat.SetFloat("Normal_Blend", 0.75f);
            if (mat.HasProperty("_DrawOrder")) mat.SetFloat("_DrawOrder", 0f);
            EditorUtility.SetDirty(mat);
        }

        private static void CreateOrUpdateSmokeParticleMat(string matPath, Texture2D smokeTex)
        {
            Shader particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particleShader == null) particleShader = BattlefieldMaterials.GetUrpUnlitShader();

            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(particleShader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = particleShader;
            }

            mat.SetTexture("_BaseMap", smokeTex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Surface", 1f); // Transparent
            mat.SetFloat("_Blend", 0f);   // Alpha
            mat.SetFloat("_ColorMode", 0f); // Multiply with vertex color
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.EnableKeyword("_SOFTPARTICLES_OFF");
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
        }

        private static string UpgradeUrpRendererAndPostProcessing()
        {
            var sb = new StringBuilder();

            // 1. 启用 PC_Renderer 的 URP DecalRendererFeature 并强化 SSAO 接触阴影
            var rendererData = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(PcRendererPath);
            if (rendererData != null)
            {
                bool hasDecal = false;
                foreach (var f in rendererData.rendererFeatures)
                {
                    if (f is DecalRendererFeature)
                    {
                        f.SetActive(true);
                        hasDecal = true;
                    }
                    else if (f != null && f.name.Contains("AmbientOcclusion"))
                    {
                        var fso = new SerializedObject(f);
                        var settingsProp = fso.FindProperty("m_Settings");
                        if (settingsProp != null)
                        {
                            var intensity = settingsProp.FindPropertyRelative("Intensity");
                            var radius = settingsProp.FindPropertyRelative("Radius");
                            var direct = settingsProp.FindPropertyRelative("DirectLightingStrength");
                            if (intensity != null) intensity.floatValue = 0.55f;
                            if (radius != null) radius.floatValue = 0.45f;
                            if (direct != null) direct.floatValue = 0.28f;
                            fso.ApplyModifiedPropertiesWithoutUndo();
                            EditorUtility.SetDirty(f);
                        }
                    }
                }

                if (!hasDecal)
                {
                    var decalFeature = ScriptableObject.CreateInstance<DecalRendererFeature>();
                    decalFeature.name = "Decal";
                    AssetDatabase.AddObjectToAsset(decalFeature, rendererData);

                    var rso = new SerializedObject(rendererData);
                    var featProp = rso.FindProperty("m_RendererFeatures");
                    int idx = featProp.arraySize;
                    featProp.InsertArrayElementAtIndex(idx);
                    featProp.GetArrayElementAtIndex(idx).objectReferenceValue = decalFeature;

                    var mapProp = rso.FindProperty("m_RendererFeatureMap");
                    if (mapProp != null)
                    {
                        mapProp.InsertArrayElementAtIndex(idx);
                        if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(decalFeature, out _, out long localId))
                        {
                            mapProp.GetArrayElementAtIndex(idx).longValue = localId;
                        }
                    }

                    rso.ApplyModifiedPropertiesWithoutUndo();
                    rendererData.SetDirty();
                    EditorUtility.SetDirty(rendererData);
                    hasDecal = true;
                }
                sb.AppendLine($"PC_Renderer DecalActive={hasDecal}, FeatureCount={rendererData.rendererFeatures.Count}");
            }

            // 2. 调优 PC_RPAsset（HDR + 4 级联阴影 + 4x MSAA + 阴影分辨率）
            var rpAsset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PcRpAssetPath);
            if (rpAsset != null)
            {
                rpAsset.supportsHDR = true;
                rpAsset.shadowDistance = 155f;
                rpAsset.shadowCascadeCount = 4;
                rpAsset.msaaSampleCount = 4;
                var rpSo = new SerializedObject(rpAsset);
                var shadowRes = rpSo.FindProperty("m_MainLightShadowmapResolution");
                if (shadowRes != null) shadowRes.intValue = 4096;
                var softShadows = rpSo.FindProperty("m_SoftShadowsSupported");
                if (softShadows != null) softShadows.boolValue = true;
                rpSo.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(rpAsset);
                sb.AppendLine("PC_RPAsset HDR=true, Cascades=4, ShadowRes=4096, MSAA=4x");
            }

            // 3. 修复并持久化 BattlefieldVolumeProfile（ACES 电影色调 + 写实对比度 + 轻微暗角与火光泛光）
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, VolumeProfilePath);
            }

            // 清除空引用与旧子资产
            profile.components.Clear();
            var existingSubs = AssetDatabase.LoadAllAssetsAtPath(VolumeProfilePath);
            foreach (var sub in existingSubs)
            {
                if (sub != null && sub != profile)
                {
                    AssetDatabase.RemoveObjectFromAsset(sub);
                    UnityEngine.Object.DestroyImmediate(sub, true);
                }
            }

            var tonemapping = AddPersistedVolumeComponent<Tonemapping>(profile);
            tonemapping.mode.overrideState = true;
            tonemapping.mode.value = TonemappingMode.ACES;

            var colorAdj = AddPersistedVolumeComponent<ColorAdjustments>(profile);
            colorAdj.postExposure.overrideState = true;
            colorAdj.postExposure.value = 0.22f;
            colorAdj.contrast.overrideState = true;
            colorAdj.contrast.value = 12f;
            colorAdj.saturation.overrideState = true;
            colorAdj.saturation.value = -6f; // 1938 历史战地低饱和质感（参考 CoH3 + Robert Capa 色调）

            var whiteBal = AddPersistedVolumeComponent<WhiteBalance>(profile);
            whiteBal.temperature.overrideState = true;
            whiteBal.temperature.value = 5f; // 微暖午后沙尘阳光

            var bloom = AddPersistedVolumeComponent<Bloom>(profile);
            bloom.threshold.overrideState = true;
            bloom.threshold.value = 1.05f;
            bloom.intensity.overrideState = true;
            bloom.intensity.value = 0.30f;
            bloom.scatter.overrideState = true;
            bloom.scatter.value = 0.62f;

            var vignette = AddPersistedVolumeComponent<Vignette>(profile);
            vignette.intensity.overrideState = true;
            vignette.intensity.value = 0.15f;
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = 0.45f;

            EditorUtility.SetDirty(profile);
            sb.AppendLine($"BattlefieldVolumeProfile Repaired Components={profile.components.Count}");
            return sb.ToString();
        }

        private static T AddPersistedVolumeComponent<T>(VolumeProfile profile) where T : VolumeComponent
        {
            var comp = ScriptableObject.CreateInstance<T>();
            comp.name = typeof(T).Name;
            comp.active = true;
            AssetDatabase.AddObjectToAsset(comp, profile);
            profile.components.Add(comp);
            return comp;
        }

        public static string InspectImportedFbxMetrics()
        {
            string[] assetPaths =
            {
                "Assets/ThirdParty/VehiclesAndWeapons/WW2ArmedForces/Prefabs/Carro_Armato_M13_40.prefab",
                "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Models/HumanM_Model.fbx",
                "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Unity Demo Scenes/Human Soldier Animations/Models/Human_SoldierHelmet.fbx",
                "Assets/ThirdParty/VehiclesAndWeapons/LowPolyWeaponsV4/Models/Low Poly Series V 4 New/Weapons/WWII_Rifle_A.fbx",
                "Assets/ThirdParty/VehiclesAndWeapons/LowPolyWeaponsV4/Models/Low Poly Series V 4 New/Weapons/WWII_LMG_B.fbx",
                "Assets/ThirdParty/Props/DefensiveProps/Prefabs/defence/howitzer.prefab",
                "Assets/ThirdParty/Props/DefensiveProps/models/Defensive_props.fbx",
                "Assets/ThirdParty/Props/Bags/Bags - Props for Interior/models/prefab/bags_1.prefab",
                "Assets/ThirdParty/Environment/EmbersStorm/Prefabs/Walls/Ruins_BrokenWall_A.prefab",
                "Assets/ThirdParty/Environment/EmbersStorm/Prefabs/Walls/Ruins_Arch_A.prefab",
                "Assets/ThirdParty/Environment/EmbersStorm/Prefabs/Walls/Ruins_Wall_Plain_A.prefab",
                "Assets/ThirdParty/Environment/WorldWar1Pack/Prefabs/Destroyed_House_V1.prefab",
                "Assets/ThirdParty/Props/BoxesPack/Prefab/pbr_box_ammo.prefab",
                "Assets/ThirdParty/Environment/Erbeilo3D/3D Model/Bridge/Model/Bridge.fbx"
            };

            var sb = new StringBuilder();
            foreach (string path in assetPaths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null)
                {
                    sb.AppendLine($"MISSING: {path}");
                    continue;
                }

                var inst = UnityEngine.Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
                var renderers = inst.GetComponentsInChildren<Renderer>(true);
                Bounds b = new Bounds(Vector3.zero, Vector3.zero);
                bool hasBounds = false;
                var childNames = new List<string>();
                int tris = 0;

                foreach (var r in renderers)
                {
                    if (!hasBounds)
                    {
                        b = r.bounds;
                        hasBounds = true;
                    }
                    else
                    {
                        b.Encapsulate(r.bounds);
                    }
                    childNames.Add(r.gameObject.name);
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
                    var smr = r as SkinnedMeshRenderer;
                    if (smr != null && smr.sharedMesh != null) tris += smr.sharedMesh.triangles.Length / 3;
                }

                var anim = inst.GetComponentInChildren<Animator>(true);
                string rigInfo = anim != null && anim.avatar != null ? $"Avatar={anim.avatar.name}(Human={anim.avatar.isHuman})" : "NoAvatar";
                sb.AppendLine($"{Path.GetFileName(path)} | tris={tris} | size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) | minY={b.min.y:F2} | center=({b.center.x:F2},{b.center.y:F2},{b.center.z:F2}) | {rigInfo} | renderers=[{string.Join(",", childNames.GetRange(0, Math.Min(6, childNames.Count)))}]");
                UnityEngine.Object.DestroyImmediate(inst);
            }

            return sb.ToString();
        }
    }
}
