using System;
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
    /// 《英雄连3》暖阳战尘写实油画风 PBR 材质烘焙管线（严格对齐参考图）：
    /// - 放弃高饱和卡通色阶与粗黑漫画描边，全面采用 URP 标准 PBR Lit + 真实法线贴图 + 粗糙度/环境光遮蔽做旧；
    /// - 暖灰沙尘石板街、下砖上抹灰斑驳鲁南老房、亚光三色斑驳迷彩装甲、真实帆布沙袋织纹、1938 史料毛呢/粗布军装与皮具。
    /// </summary>
    public static class TaierzhuangComicStylizer
    {
        private const string PbrTexDir = "Assets/_Project/Art/Textures/PBR";
        private const string UnitTexDir = "Assets/_Project/Art/Textures/Units";
        private const string ComicTexDir = "Assets/_Project/Art/Textures/Comic";
        private const string ComicMatDir = "Assets/_Project/Art/Materials/Comic";
        private const string ModelDir = "Assets/_Project/Art/Models";
        private const string CraterMeshPath = "Assets/_Project/Art/Models/Mesh_CraterDisc.asset";
        private const string VolumeProfilePath = "Assets/_Project/Settings/Rendering/BattlefieldVolumeProfile.asset";

        [MenuItem("W/Bake CoH3 Painterly-PBR Materials & 1938 Uniforms")]
        public static void BakeMenu()
        {
            Debug.Log(BakeAllComicAssets());
        }

        public static string BakeAllComicAssets()
        {
            Directory.CreateDirectory(ComicTexDir);
            Directory.CreateDirectory(ComicMatDir);
            Directory.CreateDirectory(ModelDir);

            var sb = new StringBuilder();
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? BattlefieldMaterials.GetUrpLitShader();
            sb.AppendLine($"Shader={urpLit.name} (CoH3 Painterly-Realistic PBR)");

            // 1. 纯圆形径向柔和弹坑 Mesh（零方形边缘）
            EnsureCircularCraterMesh();

            // 2. 暖阳战尘写实 PBR 场景材质（带法线贴图与自然降饱和战尘调色，彻底去除卡通感）
            // 2a. 战尘暖灰石板路（与参考图完全一致的浅灰砂岩+尘土缝隙）
            BakeWeatheredPbrSurface(
                $"{PbrTexDir}/TaierzhuangCobble_Albedo.jpg",
                $"{ComicTexDir}/PBR_DustyCobble_Albedo.png",
                $"{ComicTexDir}/PBR_DustyCobble_Normal.png",
                size: 1024,
                desaturate: 0.48f,
                dustColor: new Color(0.73f, 0.68f, 0.60f),
                dustBlend: 0.34f,
                brightness: 1.06f,
                contrast: 1.08f,
                normalStrength: 2.2f);
            SaveUrpPbrMat("Comic_Cobble", $"{ComicTexDir}/PBR_DustyCobble_Albedo.png", $"{ComicTexDir}/PBR_DustyCobble_Normal.png",
                urpLit, Vector2.one * 6f, Color.white, metallic: 0.0f, smoothness: 0.14f, bumpScale: 0.9f);

            // 2b. 战尘黄土碎石地面
            BakeWeatheredPbrSurface(
                $"{PbrTexDir}/BattlefieldMud_Albedo.jpg",
                $"{ComicTexDir}/PBR_DustyEarth_Albedo.png",
                $"{ComicTexDir}/PBR_DustyEarth_Normal.png",
                size: 1024,
                desaturate: 0.42f,
                dustColor: new Color(0.72f, 0.65f, 0.54f),
                dustBlend: 0.40f,
                brightness: 1.12f,
                contrast: 0.96f,
                normalStrength: 1.8f);
            SaveUrpPbrMat("Comic_BattlefieldEarth", $"{ComicTexDir}/PBR_DustyEarth_Albedo.png", $"{ComicTexDir}/PBR_DustyEarth_Normal.png",
                urpLit, Vector2.one * 14f, Color.white, metallic: 0.0f, smoothness: 0.08f, bumpScale: 0.75f);

            // 2c. 鲁南青灰老砖墙（带深灰砖缝法线）
            BakeWeatheredPbrSurface(
                $"{PbrTexDir}/TaierzhuangBrick_Albedo.jpg",
                $"{ComicTexDir}/PBR_AgedBrick_Albedo.png",
                $"{ComicTexDir}/PBR_AgedBrick_Normal.png",
                size: 768,
                desaturate: 0.52f,
                dustColor: new Color(0.56f, 0.54f, 0.51f),
                dustBlend: 0.25f,
                brightness: 1.02f,
                contrast: 1.12f,
                normalStrength: 2.4f);
            SaveUrpPbrMat("Comic_GrayBrick", $"{ComicTexDir}/PBR_AgedBrick_Albedo.png", $"{ComicTexDir}/PBR_AgedBrick_Normal.png",
                urpLit, new Vector2(1.8f, 1.2f), Color.white, metallic: 0.0f, smoothness: 0.12f, bumpScale: 0.95f);

            // 2d. 鲁南老屋抹灰墙（下 36% 青砖勒脚 + 上 64% 日晒暖米白/赭黄剥落抹灰，Y 平铺严格=1.0 绝不倒置重复！）
            BakePlasterOverBrickWall(
                $"{PbrTexDir}/TaierzhuangBrick_Albedo.jpg",
                $"{ComicTexDir}/PBR_PlasterWarm_Albedo.png",
                $"{ComicTexDir}/PBR_PlasterWarm_Normal.png",
                plasterBase: new Color(0.79f, 0.74f, 0.65f),
                plasterDirty: new Color(0.62f, 0.56f, 0.48f),
                seed: 13);
            SaveUrpPbrMat("Comic_PlasterWall", $"{ComicTexDir}/PBR_PlasterWarm_Albedo.png", $"{ComicTexDir}/PBR_PlasterWarm_Normal.png",
                urpLit, new Vector2(1.5f, 1.0f), Color.white, metallic: 0.0f, smoothness: 0.10f, bumpScale: 0.85f);

            // 第二套微暖赭粉/风化灰土抹灰墙（参考图远景老房的层次变化！）
            BakePlasterOverBrickWall(
                $"{PbrTexDir}/TaierzhuangBrick_Albedo.jpg",
                $"{ComicTexDir}/PBR_PlasterOchre_Albedo.png",
                $"{ComicTexDir}/PBR_PlasterOchre_Normal.png",
                plasterBase: new Color(0.75f, 0.64f, 0.55f),
                plasterDirty: new Color(0.58f, 0.49f, 0.42f),
                seed: 37);
            SaveUrpPbrMat("Comic_PlasterWall_Ochre", $"{ComicTexDir}/PBR_PlasterOchre_Albedo.png", $"{ComicTexDir}/PBR_PlasterOchre_Normal.png",
                urpLit, new Vector2(1.5f, 1.0f), Color.white, metallic: 0.0f, smoothness: 0.10f, bumpScale: 0.85f);

            // 2e. 鲁南风化青灰筒瓦屋顶
            BakeWeatheredPbrSurface(
                $"{PbrTexDir}/ChineseRoofTile_Albedo.jpg",
                $"{ComicTexDir}/PBR_QingwaRoof_Albedo.png",
                $"{ComicTexDir}/PBR_QingwaRoof_Normal.png",
                size: 768,
                desaturate: 0.58f,
                dustColor: new Color(0.42f, 0.43f, 0.44f),
                dustBlend: 0.22f,
                brightness: 0.94f,
                contrast: 1.15f,
                normalStrength: 2.8f);
            SaveUrpPbrMat("Comic_ChineseRoof", $"{ComicTexDir}/PBR_QingwaRoof_Albedo.png", $"{ComicTexDir}/PBR_QingwaRoof_Normal.png",
                urpLit, new Vector2(2.4f, 2.2f), Color.white, metallic: 0.0f, smoothness: 0.18f, bumpScale: 1.0f);

            // 2f. 真实亚麻粗布沙袋贴图（单袋编织布纹 + 褶皱法线，彻底消除菠萝块畸变！）
            BakeBurlapFabric($"{ComicTexDir}/PBR_Burlap_Albedo.png", $"{ComicTexDir}/PBR_Burlap_Normal.png", 512);
            SaveUrpPbrMat("Comic_Sandbag", $"{ComicTexDir}/PBR_Burlap_Albedo.png", $"{ComicTexDir}/PBR_Burlap_Normal.png",
                urpLit, new Vector2(2.0f, 2.0f), Color.white, metallic: 0.0f, smoothness: 0.08f, bumpScale: 0.9f);

            // 2g. 1938 日军九五式轻坦写实亚光三色斑驳迷彩 + 铆钉钢板法线（对齐参考图战车质感！）
            BakeIjaType95Armor($"{ComicTexDir}/PBR_Type95Armor_Albedo.png", $"{ComicTexDir}/PBR_Type95Armor_Normal.png", 1024);
            SaveUrpPbrMat("Comic_IjaTankCamo", $"{ComicTexDir}/PBR_Type95Armor_Albedo.png", $"{ComicTexDir}/PBR_Type95Armor_Normal.png",
                urpLit, new Vector2(1.5f, 1.5f), Color.white, metallic: 0.24f, smoothness: 0.34f, bumpScale: 1.0f);

            // 2h. 风化深木梁、切石路缘、运河静水、枯树树皮
            BakeWeatheredWood($"{ComicTexDir}/PBR_Timber_Albedo.png", $"{ComicTexDir}/PBR_Timber_Normal.png", 512);
            SaveUrpPbrMat("Comic_ChineseTimber", $"{ComicTexDir}/PBR_Timber_Albedo.png", $"{ComicTexDir}/PBR_Timber_Normal.png",
                urpLit, Vector2.one, Color.white, metallic: 0.0f, smoothness: 0.14f, bumpScale: 0.9f);

            BakeWeatheredStoneCurb($"{ComicTexDir}/PBR_StoneCurb_Albedo.png", $"{ComicTexDir}/PBR_StoneCurb_Normal.png", 512);
            SaveUrpPbrMat("Comic_StoneCurb", $"{ComicTexDir}/PBR_StoneCurb_Albedo.png", $"{ComicTexDir}/PBR_StoneCurb_Normal.png",
                urpLit, new Vector2(3.5f, 1f), Color.white, metallic: 0.0f, smoothness: 0.16f, bumpScale: 0.85f);

            BakeCanalWater($"{ComicTexDir}/PBR_CanalWater_Albedo.png", $"{ComicTexDir}/PBR_CanalWater_Normal.png", 512);
            SaveUrpPbrMat("Comic_CanalWater", $"{ComicTexDir}/PBR_CanalWater_Albedo.png", $"{ComicTexDir}/PBR_CanalWater_Normal.png",
                urpLit, new Vector2(10f, 3f), Color.white, metallic: 0.10f, smoothness: 0.68f, bumpScale: 0.45f);

            // 3. 1938 史料士兵写实毛呢/粗布军装、绑腿、肤色面孔与装具 PBR 材质（平滑着色 + 布纹法线，绝非塑料火柴人！）
            BakeClothNormalMap($"{ComicTexDir}/PBR_WoolCloth_Normal.png", 512, isPuttee: false);
            BakeClothNormalMap($"{ComicTexDir}/PBR_Puttee_Normal.png", 512, isPuttee: true);
            BakeSoldierHeadSkinTexture($"{ComicTexDir}/PBR_SoldierHeadSkin_Albedo.png", 512);

            // 真实东亚战士肤色 + 深黑短发与五官阴影
            SaveUrpPbrMat("Mat_1938_SkinHead", $"{ComicTexDir}/PBR_SoldierHeadSkin_Albedo.png", null,
                urpLit, Vector2.one, Color.white, metallic: 0.0f, smoothness: 0.22f, bumpScale: 0.2f);

            // 国军中央军德械调整师（战尘橄榄灰绿军衣 + 深棕绿马裤 + 灰绿绑腿 + 暗钢 M35 德盔 + 棕皮武装带）
            BakeUniformFabric($"{ComicTexDir}/PBR_Uniform_ROC_Central.png", new Color(0.41f, 0.45f, 0.31f), new Color(0.32f, 0.35f, 0.24f), 11);
            SaveUrpPbrMat("Mat_1938_ROC_Central_Tunic", $"{ComicTexDir}/PBR_Uniform_ROC_Central.png", $"{ComicTexDir}/PBR_WoolCloth_Normal.png",
                urpLit, new Vector2(2f, 2f), Color.white, 0.0f, 0.14f, 0.7f);
            SaveSolidPbrMat("Mat_1938_ROC_Central_Trouser", urpLit, new Color(0.31f, 0.33f, 0.24f), $"{ComicTexDir}/PBR_WoolCloth_Normal.png", 0.0f, 0.12f, 0.7f);
            SaveSolidPbrMat("Mat_1938_ROC_Central_Puttee", urpLit, new Color(0.36f, 0.36f, 0.27f), $"{ComicTexDir}/PBR_Puttee_Normal.png", 0.0f, 0.10f, 0.9f);

            // 西北军第31师大刀敢死队（日晒战尘灰蓝粗布上衣 + 深蓝灰军裤 + 灰布绑腿）
            BakeUniformFabric($"{ComicTexDir}/PBR_Uniform_ROC_NW.png", new Color(0.38f, 0.45f, 0.52f), new Color(0.28f, 0.34f, 0.40f), 23);
            SaveUrpPbrMat("Mat_1938_ROC_NW_Tunic", $"{ComicTexDir}/PBR_Uniform_ROC_NW.png", $"{ComicTexDir}/PBR_WoolCloth_Normal.png",
                urpLit, new Vector2(2f, 2f), Color.white, 0.0f, 0.12f, 0.75f);
            SaveSolidPbrMat("Mat_1938_ROC_NW_Trouser", urpLit, new Color(0.28f, 0.33f, 0.39f), $"{ComicTexDir}/PBR_WoolCloth_Normal.png", 0.0f, 0.12f, 0.7f);
            SaveSolidPbrMat("Mat_1938_ROC_NW_Puttee", urpLit, new Color(0.37f, 0.40f, 0.42f), $"{ComicTexDir}/PBR_Puttee_Normal.png", 0.0f, 0.10f, 0.9f);

            // 侵华日军第10师团濑谷支队（昭五/九八式风化土黄茶褐军衣 + 偏深茶褐军裤 + 土黄绑腿）
            BakeUniformFabric($"{ComicTexDir}/PBR_Uniform_IJA_Seya.png", new Color(0.61f, 0.54f, 0.38f), new Color(0.49f, 0.43f, 0.29f), 41);
            SaveUrpPbrMat("Mat_1938_IJA_Tunic", $"{ComicTexDir}/PBR_Uniform_IJA_Seya.png", $"{ComicTexDir}/PBR_WoolCloth_Normal.png",
                urpLit, new Vector2(2f, 2f), Color.white, 0.0f, 0.14f, 0.7f);
            SaveSolidPbrMat("Mat_1938_IJA_Trouser", urpLit, new Color(0.45f, 0.39f, 0.27f), $"{ComicTexDir}/PBR_WoolCloth_Normal.png", 0.0f, 0.12f, 0.7f);
            SaveSolidPbrMat("Mat_1938_IJA_Puttee", urpLit, new Color(0.50f, 0.45f, 0.31f), $"{ComicTexDir}/PBR_Puttee_Normal.png", 0.0f, 0.10f, 0.9f);

            // 装备、钢盔、皮具、刀剑枪械、战损枯木写实 PBR 材质（含 M35 左侧青天白日徽、西北军帽徽、日军昭五式牛毛背囊）
            BakeM35HelmetWithEmblem($"{ComicTexDir}/PBR_Helmet_ROC_M35.png", 512);
            SaveUrpPbrMat("Comic_Helmet_ROC_M35", $"{ComicTexDir}/PBR_Helmet_ROC_M35.png", null, urpLit, Vector2.one, Color.white, 0.34f, 0.34f, 0.0f);
            BakeRocCapWithBadge($"{ComicTexDir}/PBR_Cap_ROC_NW.png", 512);
            SaveUrpPbrMat("Comic_Cap_ROC_Northwest", $"{ComicTexDir}/PBR_Cap_ROC_NW.png", $"{ComicTexDir}/PBR_WoolCloth_Normal.png", urpLit, Vector2.one, Color.white, 0.0f, 0.12f, 0.25f);
            SaveSolidPbrMat("Comic_Helmet_IJA_Type90", urpLit, new Color(0.45f, 0.40f, 0.28f), null, 0.32f, 0.32f, 0.0f);
            SaveSolidPbrMat("Comic_Cap_IJA_Officer", urpLit, new Color(0.58f, 0.51f, 0.35f), null, 0.0f, 0.12f, 0.0f);
            SaveSolidPbrMat("Mat_1938_NeckFlap", urpLit, new Color(0.62f, 0.55f, 0.39f), null, 0.0f, 0.10f, 0.0f);
            SaveSolidPbrMat("Mat_1938_LeatherDark", urpLit, new Color(0.26f, 0.17f, 0.11f), null, 0.06f, 0.34f, 0.0f);
            SaveSolidPbrMat("Mat_1938_LeatherRusset", urpLit, new Color(0.42f, 0.24f, 0.14f), null, 0.06f, 0.32f, 0.0f);
            SaveSolidPbrMat("Comic_Backpack_ROC", urpLit, new Color(0.50f, 0.46f, 0.36f), null, 0.0f, 0.10f, 0.0f);
            BakeCowhideFurTexture($"{ComicTexDir}/PBR_CowhideFur.png", 256);
            SaveUrpPbrMat("Comic_Backpack_IJA", $"{ComicTexDir}/PBR_CowhideFur.png", null, urpLit, new Vector2(2f, 2f), Color.white, 0.0f, 0.22f, 0.0f);
            SaveSolidPbrMat("Mat_1938_BlanketRoll", urpLit, new Color(0.54f, 0.51f, 0.42f), null, 0.0f, 0.10f, 0.0f);
            SaveSolidPbrMat("Mat_1938_RiceRoll", urpLit, new Color(0.76f, 0.72f, 0.62f), null, 0.0f, 0.08f, 0.0f);
            SaveSolidPbrMat("Mat_1938_DadaoScabbard", urpLit, new Color(0.32f, 0.19f, 0.12f), null, 0.05f, 0.28f, 0.0f);
            SaveSolidPbrMat("Mat_1938_CollarRed", urpLit, new Color(0.56f, 0.16f, 0.14f), null, 0.0f, 0.12f, 0.0f);
            SaveSolidPbrMat("Mat_1938_Aluminum", urpLit, new Color(0.56f, 0.58f, 0.57f), null, 0.62f, 0.38f, 0.0f);
            SaveSolidPbrMat("Mat_1938_MessTinBlack", urpLit, new Color(0.14f, 0.15f, 0.15f), null, 0.48f, 0.36f, 0.0f);
            SaveSolidPbrMat("Mat_1938_Brass", urpLit, new Color(0.70f, 0.57f, 0.28f), null, 0.74f, 0.50f, 0.0f);
            SaveSolidPbrMat("Comic_GunMetal", urpLit, new Color(0.21f, 0.23f, 0.26f), null, 0.64f, 0.44f, 0.0f);
            SaveSolidPbrMat("Comic_BladeSteel", urpLit, new Color(0.50f, 0.54f, 0.58f), null, 0.80f, 0.58f, 0.0f);
            SaveSolidPbrMat("Comic_RedTassel", urpLit, new Color(0.58f, 0.15f, 0.14f), null, 0.0f, 0.12f, 0.0f);
            SaveSolidPbrMat("Comic_RifleWood", urpLit, new Color(0.38f, 0.23f, 0.13f), $"{ComicTexDir}/PBR_Timber_Normal.png", 0.0f, 0.28f, 0.4f);
            SaveSolidPbrMat("Comic_GrenadeWood", urpLit, new Color(0.52f, 0.37f, 0.21f), null, 0.0f, 0.20f, 0.0f);
            SaveSolidPbrMat("Comic_DarkWindow", urpLit, new Color(0.11f, 0.12f, 0.14f), null, 0.10f, 0.22f, 0.0f);
            SaveSolidPbrMat("Mat_1938_DeadBark", urpLit, new Color(0.28f, 0.25f, 0.21f), $"{ComicTexDir}/PBR_Timber_Normal.png", 0.0f, 0.08f, 1.0f);
            SaveSolidPbrMat("Comic_FoliageGreen", urpLit, new Color(0.32f, 0.36f, 0.24f), null, 0.0f, 0.10f, 0.0f);
            SaveSolidPbrMat("Comic_FoliageOlive", urpLit, new Color(0.38f, 0.40f, 0.27f), null, 0.0f, 0.10f, 0.0f);
            SaveSolidPbrMat("Comic_RocCanvasTent", urpLit, new Color(0.42f, 0.45f, 0.35f), $"{ComicTexDir}/PBR_Burlap_Normal.png", 0.0f, 0.10f, 0.8f);
            SaveSolidPbrMat("Comic_IjaCanvasTent", urpLit, new Color(0.56f, 0.50f, 0.38f), $"{ComicTexDir}/PBR_Burlap_Normal.png", 0.0f, 0.10f, 0.8f);
            SaveSolidPbrMat("Mat_1938_AwningStripe", urpLit, new Color(0.36f, 0.40f, 0.46f), $"{ComicTexDir}/PBR_Burlap_Normal.png", 0.0f, 0.12f, 0.6f);
            SaveSolidPbrMat("Mat_1938_TankTrack", urpLit, new Color(0.24f, 0.22f, 0.19f), null, 0.46f, 0.28f, 0.0f);

            // 4. 基于 4.4万面写实 Survivalist 的真实 4K 法线/AO 贴图，无损重绘 1938 三套写实 PBR 军服材质！
            BakeSurvivalist1938PbrMaterials(urpLit, sb);

            // 5. 将新导入的高模写实废墟与街道碎石堆材质升级为标准 URP PBR Lit（保留全部真实法线与 AO 贴图！）
            UpgradeImportedRealisticPbrAssets(urpLit);

            // 6. 纯圆形写实战尘弹坑
            BuildCircularCraterMaterial();

            // 7. 对齐参考图的《英雄连3》暖阳战尘电影后处理（温和暖调、微降饱和、柔和暗角）
            UpgradeCoH3VolumeProfile();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            sb.AppendLine("CoH3_PBR_AssetsReady=True");
            return sb.ToString();
        }

        private static void BakeWeatheredPbrSurface(
            string srcPath, string outAlbedoPath, string outNormalPath, int size,
            float desaturate, Color dustColor, float dustBlend, float brightness, float contrast, float normalStrength)
        {
            var src = LoadReadableTexture(srcPath);
            var albedo = new Color[size * size];
            var height = new float[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    Color c = src != null ? src.GetPixelBilinear(u, v) : dustColor;
                    float l = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    // 温和对比与自然去饱和
                    c = Color.Lerp(c, new Color(l, l, l, 1f), desaturate);
                    c.r = Mathf.Clamp01(((c.r - 0.5f) * contrast + 0.5f) * brightness);
                    c.g = Mathf.Clamp01(((c.g - 0.5f) * contrast + 0.5f) * brightness);
                    c.b = Mathf.Clamp01(((c.b - 0.5f) * contrast + 0.5f) * brightness);

                    // 在暗缝和低频噪波处自然覆盖战尘（参考图石板缝隙的粉尘感）
                    float dustNoise = Mathf.PerlinNoise(u * 7.5f + 3.1f, v * 7.5f + 1.9f) * 0.65f
                                    + Mathf.PerlinNoise(u * 21f, v * 21f) * 0.35f;
                    float crevice = Mathf.Clamp01((0.55f - l) * 1.4f);
                    float dAmt = Mathf.Clamp01(dustBlend * (0.55f + 0.45f * dustNoise) + crevice * 0.16f);
                    c = Color.Lerp(c, dustColor, dAmt);
                    c.a = 1f;

                    albedo[y * size + x] = c;
                    height[y * size + x] = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                }
            }

            if (src != null) UnityEngine.Object.DestroyImmediate(src);
            WritePngAndImport(outAlbedoPath, size, size, albedo, isNormal: false);
            WriteNormalMapFromHeight(outNormalPath, size, size, height, normalStrength);
        }

        private static void BakePlasterOverBrickWall(
            string brickSrcPath, string outAlbedoPath, string outNormalPath,
            Color plasterBase, Color plasterDirty, int seed)
        {
            int size = 768;
            var src = LoadReadableTexture(brickSrcPath);
            var albedo = new Color[size * size];
            var height = new float[size * size];

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1); // v=0 为墙底，v=1 为墙顶（Unity Cube 侧面 V=0 在下！）
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    Color brick = src != null ? src.GetPixelBilinear(u * 2f, v * 2f) : new Color(0.45f, 0.45f, 0.46f);
                    float bl = brick.r * 0.299f + brick.g * 0.587f + brick.b * 0.114f;
                    brick = Color.Lerp(new Color(0.36f, 0.37f, 0.38f), new Color(0.62f, 0.60f, 0.57f), Mathf.Clamp01(bl * 1.15f));

                    // 粗糙日晒石灰抹面 + 雨水垂直污渍 + 零星炮击剥落露砖
                    float nLarge = Mathf.PerlinNoise(u * 5f + seed, v * 5f + seed * 0.7f);
                    float nFine = Mathf.PerlinNoise(u * 24f + seed * 2, v * 24f + seed);
                    float streak = Mathf.PerlinNoise(u * 18f + seed * 3, v * 2.2f);
                    Color plaster = Color.Lerp(plasterDirty, plasterBase, Mathf.Clamp01(nLarge * 0.72f + nFine * 0.28f));
                    plaster *= Mathf.Lerp(0.86f, 1.04f, streak);

                    // 整面风化石灰抹面 + 14% 随机炮击剥落露砖（底层青砖勒脚已改为实体3D砌筑裙墙，彻底杜绝Cube前后UV翻转！）
                    float chipNoise = Mathf.PerlinNoise(u * 8.5f + seed * 4.1f, v * 8.5f + seed * 1.7f);
                    bool chippedExpose = chipNoise > 0.74f;

                    Color col;
                    float hVal;
                    if (chippedExpose)
                    {
                        float blend = Mathf.SmoothStep(0.74f, 0.80f, chipNoise);
                        col = Color.Lerp(plaster * 0.88f, brick * 0.94f, blend);
                        hVal = Mathf.Lerp(0.55f, bl * 0.85f, blend);
                    }
                    else
                    {
                        col = plaster;
                        hVal = 0.62f + (nFine - 0.5f) * 0.14f;
                    }

                    col.a = 1f;
                    albedo[y * size + x] = col;
                    height[y * size + x] = hVal;
                }
            }

            if (src != null) UnityEngine.Object.DestroyImmediate(src);
            WritePngAndImport(outAlbedoPath, size, size, albedo, isNormal: false);
            WriteNormalMapFromHeight(outNormalPath, size, size, height, 2.0f);
        }

        private static void BakeBurlapFabric(string outAlbedoPath, string outNormalPath, int size)
        {
            var albedo = new Color[size * size];
            var height = new float[size * size];
            Color cBase = new Color(0.66f, 0.59f, 0.47f);
            Color cDark = new Color(0.46f, 0.40f, 0.31f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float weaveX = Mathf.Sin(u * Mathf.PI * 64f) * 0.5f + 0.5f;
                    float weaveY = Mathf.Sin(v * Mathf.PI * 64f) * 0.5f + 0.5f;
                    float weave = ((x / 4 + y / 4) % 2 == 0) ? weaveX : weaveY;
                    float wrinkle = Mathf.PerlinNoise(u * 6f + 2.1f, v * 6f + 4.3f);
                    float dirt = Mathf.PerlinNoise(u * 13f + 7.7f, v * 13f + 1.2f);
                    float h = weave * 0.38f + wrinkle * 0.45f + dirt * 0.17f;

                    Color c = Color.Lerp(cDark, cBase, Mathf.Clamp01(0.35f + wrinkle * 0.45f + weave * 0.22f));
                    c *= Mathf.Lerp(0.88f, 1.05f, dirt);
                    c.a = 1f;
                    albedo[y * size + x] = c;
                    height[y * size + x] = h;
                }
            }
            WritePngAndImport(outAlbedoPath, size, size, albedo, isNormal: false);
            WriteNormalMapFromHeight(outNormalPath, size, size, height, 2.4f);
        }

        private static void BakeIjaType95Armor(string outAlbedoPath, string outNormalPath, int size)
        {
            // 1938 日军九五式轻坦写实三色迷彩（草绿 + 栗棕 + 沙赭 + 经典淡黄破影条带 + 铆钉钢板 + 战尘划痕）
            var albedo = new Color[size * size];
            var height = new float[size * size];
            Color olive = new Color(0.37f, 0.42f, 0.28f);
            Color brown = new Color(0.44f, 0.29f, 0.19f);
            Color ochre = new Color(0.64f, 0.53f, 0.34f);
            Color stripe = new Color(0.76f, 0.67f, 0.36f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float p1 = Mathf.PerlinNoise(u * 3.8f + 1.2f, v * 3.8f + 2.7f);
                    float p2 = Mathf.PerlinNoise(u * 4.5f + 8.4f, v * 4.5f + 5.1f);
                    float band = Mathf.Abs(Mathf.Sin((u * 2.4f + v * 1.6f + p1 * 0.9f) * Mathf.PI));

                    Color c = p1 < 0.42f ? olive : (p2 < 0.50f ? brown : ochre);
                    if (band < 0.085f)
                    {
                        c = Color.Lerp(c, stripe, 0.85f);
                    }

                    // 战尘与装甲接缝/铆钉
                    float grime = Mathf.PerlinNoise(u * 14f, v * 14f);
                    float scratch = Mathf.PerlinNoise(u * 36f + 4f, v * 9f);
                    c *= Mathf.Lerp(0.84f, 1.06f, grime);
                    if (scratch > 0.82f) c = Color.Lerp(c, new Color(0.54f, 0.53f, 0.50f), 0.35f);

                    float gx = (u * 4f) % 1f;
                    float gy = (v * 4f) % 1f;
                    bool seam = gx < 0.015f || gy < 0.015f;
                    float hVal = 0.5f + (grime - 0.5f) * 0.12f;
                    if (seam)
                    {
                        c *= 0.62f;
                        hVal = 0.15f;
                    }
                    else
                    {
                        // 沿钢板边缘排布真实日军铆钉
                        float rx = ((u * 48f) % 1f) - 0.5f;
                        float ry = ((v * 48f) % 1f) - 0.5f;
                        bool nearEdge = (gx < 0.07f || gx > 0.93f || gy < 0.07f || gy > 0.93f);
                        if (nearEdge && (rx * rx + ry * ry) < 0.09f)
                        {
                            c *= 1.12f;
                            hVal = 0.92f;
                        }
                    }

                    c.a = 1f;
                    albedo[y * size + x] = c;
                    height[y * size + x] = hVal;
                }
            }
            WritePngAndImport(outAlbedoPath, size, size, albedo, isNormal: false);
            WriteNormalMapFromHeight(outNormalPath, size, size, height, 2.6f);
        }

        private static void BakeUniformFabric(string outPath, Color mid, Color dark, int seed)
        {
            int size = 512;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float twill = Mathf.Sin((u + v) * Mathf.PI * 96f) * 0.5f + 0.5f;
                    float fold = Mathf.PerlinNoise(u * 5.5f + seed, v * 5.5f + seed);
                    float dust = Mathf.PerlinNoise(u * 14f + seed * 2, v * 14f);
                    Color c = Color.Lerp(dark, mid, Mathf.Clamp01(0.30f + fold * 0.55f + twill * 0.15f));
                    // 战尘感（略带浅灰尘点，拒绝塑料纯色）
                    c = Color.Lerp(c, new Color(0.68f, 0.63f, 0.54f), Mathf.SmoothStep(0.64f, 0.95f, dust) * 0.22f);
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            WritePngAndImport(outPath, size, size, pixels, isNormal: false);
        }

        private static void BakeClothNormalMap(string outPath, int size, bool isPuttee)
        {
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    if (isPuttee)
                    {
                        float spiral = Mathf.Sin((v * 14f + u * 2f) * Mathf.PI * 2f) * 0.5f + 0.5f;
                        float weave = Mathf.Sin((u * 48f) * Mathf.PI) * 0.15f;
                        height[y * size + x] = Mathf.Clamp01(spiral * 0.85f + weave);
                    }
                    else
                    {
                        float twill = Mathf.Sin((u + v) * Mathf.PI * 80f) * 0.22f;
                        float wrinkle = Mathf.PerlinNoise(u * 7f + 2f, v * 7f + 5f) * 0.78f;
                        height[y * size + x] = Mathf.Clamp01(wrinkle + twill);
                    }
                }
            }
            WriteNormalMapFromHeight(outPath, size, size, height, isPuttee ? 2.6f : 1.5f);
        }

        private static void BakeSoldierHeadSkinTexture(string outPath, int size)
        {
            // 柱面/球面映射用于雕塑士兵头面部与双手：正面肤色+眉眼鼻阴影，后脑与头顶深黑短发
            var pixels = new Color[size * size];
            Color skinLight = new Color(0.79f, 0.63f, 0.49f);
            Color skinShadow = new Color(0.56f, 0.41f, 0.31f);
            Color hairDark = new Color(0.11f, 0.10f, 0.09f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1); // 0=下巴/颈部/手部，1=头顶
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1); // 0.5=正脸中心，0/1=后脑勺
                    float faceDist = Mathf.Abs(u - 0.5f);
                    float grain = Mathf.PerlinNoise(u * 18f, v * 18f);
                    Color c = Color.Lerp(skinShadow, skinLight, 0.65f + grain * 0.25f);

                    // 头顶及后脑深黑短发（留出干净自然颈后皮肤）
                    bool isHair = (v > 0.78f) || (faceDist > 0.28f && v > 0.62f);
                    if (isHair)
                    {
                        c = Color.Lerp(hairDark, new Color(0.18f, 0.16f, 0.14f), grain * 0.5f);
                    }
                    else if (faceDist < 0.22f && v > 0.25f && v < 0.75f)
                    {
                        // 眉弓、眼窝、鼻梁、嘴唇微阴影，近景面部自然立体
                        float eyeL = Vector2.Distance(new Vector2(u, v), new Vector2(0.435f, 0.56f));
                        float eyeR = Vector2.Distance(new Vector2(u, v), new Vector2(0.565f, 0.56f));
                        if (eyeL < 0.028f || eyeR < 0.028f) c = Color.Lerp(c, new Color(0.22f, 0.17f, 0.14f), 0.75f);
                        bool brow = Mathf.Abs(v - 0.61f) < 0.015f && faceDist > 0.03f && faceDist < 0.11f;
                        if (brow) c = Color.Lerp(c, hairDark, 0.70f);
                        bool mouth = Mathf.Abs(v - 0.39f) < 0.012f && faceDist < 0.055f;
                        if (mouth) c = Color.Lerp(c, new Color(0.46f, 0.30f, 0.24f), 0.55f);
                    }
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            WritePngAndImport(outPath, size, size, pixels, isNormal: false);
        }

        private static void BakeWeatheredWood(string outAlbedoPath, string outNormalPath, int size)
        {
            var albedo = new Color[size * size];
            var height = new float[size * size];
            Color dark = new Color(0.24f, 0.16f, 0.11f);
            Color warm = new Color(0.38f, 0.25f, 0.17f);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float grain = Mathf.PerlinNoise(u * 26f, v * 4f);
                    float fine = Mathf.PerlinNoise(u * 64f, v * 10f);
                    float h = grain * 0.65f + fine * 0.35f;
                    Color c = Color.Lerp(dark, warm, h);
                    c.a = 1f;
                    albedo[y * size + x] = c;
                    height[y * size + x] = h;
                }
            }
            WritePngAndImport(outAlbedoPath, size, size, albedo, isNormal: false);
            WriteNormalMapFromHeight(outNormalPath, size, size, height, 2.2f);
        }

        private static void BakeWeatheredStoneCurb(string outAlbedoPath, string outNormalPath, int size)
        {
            var albedo = new Color[size * size];
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float n = Mathf.PerlinNoise(u * 12f, v * 12f);
                    float joint = (u * 4f) % 1f;
                    bool isJoint = joint < 0.03f;
                    Color c = Color.Lerp(new Color(0.56f, 0.54f, 0.50f), new Color(0.71f, 0.68f, 0.62f), n);
                    float h = n;
                    if (isJoint) { c *= 0.62f; h = 0.1f; }
                    c.a = 1f;
                    albedo[y * size + x] = c;
                    height[y * size + x] = h;
                }
            }
            WritePngAndImport(outAlbedoPath, size, size, albedo, isNormal: false);
            WriteNormalMapFromHeight(outNormalPath, size, size, height, 2.0f);
        }

        private static void BakeCanalWater(string outAlbedoPath, string outNormalPath, int size)
        {
            var albedo = new Color[size * size];
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float w = Mathf.PerlinNoise(u * 10f, v * 22f) * 0.65f + Mathf.PerlinNoise(u * 24f, v * 48f) * 0.35f;
                    Color c = Color.Lerp(new Color(0.20f, 0.29f, 0.29f), new Color(0.32f, 0.42f, 0.40f), w);
                    c.a = 1f;
                    albedo[y * size + x] = c;
                    height[y * size + x] = w;
                }
            }
            WritePngAndImport(outAlbedoPath, size, size, albedo, isNormal: false);
            WriteNormalMapFromHeight(outNormalPath, size, size, height, 1.4f);
        }

        private static void EnsureCircularCraterMesh()
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(CraterMeshPath);
            if (existing != null) AssetDatabase.DeleteAsset(CraterMeshPath);

            int segs = 32;
            var verts = new Vector3[segs + 1];
            var uvs = new Vector2[segs + 1];
            var norms = new Vector3[segs + 1];
            var tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            norms[0] = Vector3.up;

            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float cx = Mathf.Cos(ang);
                float cz = Mathf.Sin(ang);
                verts[i + 1] = new Vector3(cx * 0.5f, 0f, cz * 0.5f);
                uvs[i + 1] = new Vector2(0.5f + cx * 0.5f, 0.5f + cz * 0.5f);
                norms[i + 1] = Vector3.up;

                int next = (i + 1) % segs;
                tris[i * 3 + 0] = 0;
                tris[i * 3 + 1] = next + 1;
                tris[i * 3 + 2] = i + 1;
            }

            var mesh = new Mesh { name = "Mesh_CraterDisc" };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.normals = norms;
            mesh.triangles = tris;
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, CraterMeshPath);
        }

        private static void BakeSurvivalist1938PbrMaterials(Shader urpLit, StringBuilder sb)
        {
            const string sTex = "Assets/ThirdParty/Characters/Survivalist/Texture";
            Directory.CreateDirectory(UnitTexDir);

            // 直接接入像素级 UV 对齐的 1938 东亚无须面孔、中山装/昭五式五扣双兜红领章军服与螺旋绑腿军裤贴图！
            string headEastAsian = $"{UnitTexDir}/UV_1938_EastAsian_Head.jpg";
            string headNrm = $"{sTex}/Body/T_Military_Head1_nmap.png";
            string headAo = $"{sTex}/Body/T_Military_Head1_ao.png";

            string rocTunicSrc = $"{UnitTexDir}/UV_1938_ROC_Central_Tunic.jpg";
            string nwTunicSrc = $"{UnitTexDir}/UV_1938_ROC_NW_Tunic.jpg";
            string putteePantsSrc = $"{UnitTexDir}/UV_1938_Puttees_Pants_Base.jpg";
            string shirtAo = $"{sTex}/Top/T_Military_Shirt3_ao.png";
            string pantsAo = $"{sTex}/Bottom/T_Military_Pants2_ao.png";
            string capSrc = $"{sTex}/Top/T_Military_Caps1_Skin1_color.png";
            string capNrm = $"{sTex}/Top/T_Military_Caps1_nmap.png";
            string capAo = $"{sTex}/Top/T_Military_Caps1_ao.png";

            EnsureUnitTextureImport(headEastAsian);
            EnsureUnitTextureImport(rocTunicSrc);
            EnsureUnitTextureImport(nwTunicSrc);
            EnsureUnitTextureImport(putteePantsSrc);

            // 从 UV 锁定的 1938 军服与绑腿原图直接烘焙高精切线法线贴图（真实纽扣/风琴口袋/车缝线/绑腿层叠凹凸，彻底根除毛衣斜纹！）
            string rocTunicNrm = $"{ComicTexDir}/UV_1938_ROC_Central_Tunic_Nrm.png";
            string nwTunicNrm = $"{ComicTexDir}/UV_1938_ROC_NW_Tunic_Nrm.png";
            string ijaTunicAlb = $"{ComicTexDir}/UV_1938_IJA_Seya_Tunic.png";
            string ijaTunicNrm = $"{ComicTexDir}/UV_1938_IJA_Seya_Tunic_Nrm.png";
            string putteeNrm = $"{ComicTexDir}/UV_1938_Puttees_Pants_Nrm.png";

            BakeNormalFromAlbedo(rocTunicSrc, rocTunicNrm, 1024, 2.2f);
            BakeNormalFromAlbedo(nwTunicSrc, nwTunicNrm, 1024, 2.2f);
            BakeIjaShowaTunicFromRoc(rocTunicSrc, ijaTunicAlb, 1024);
            BakeNormalFromAlbedo(ijaTunicAlb, ijaTunicNrm, 1024, 2.2f);
            BakeNormalFromAlbedo(putteePantsSrc, putteeNrm, 1024, 2.4f);

            // 三阵营 1938 螺旋绑腿军裤（保留布纹与螺旋绑腿层次，彻底消除黑色战术护膝！）
            string rocPantsOut = $"{ComicTexDir}/Surv1938_ROC_Central_Pants.png";
            string nwPantsOut = $"{ComicTexDir}/Surv1938_ROC_NW_Pants.png";
            string ijaPantsOut = $"{ComicTexDir}/Surv1938_IJA_Pants.png";
            BakeTintedPutteePants(putteePantsSrc, rocPantsOut, new Color(0.68f, 0.66f, 0.50f));
            BakeTintedPutteePants(putteePantsSrc, nwPantsOut, new Color(0.55f, 0.63f, 0.71f));
            BakeTintedPutteePants(putteePantsSrc, ijaPantsOut, new Color(0.84f, 0.74f, 0.54f));

            // 1. 国军中央军德械调整师
            SaveSurvivalistPbrMat("Mat_Surv1938_ROC_Central_Shirt", rocTunicSrc, rocTunicNrm, shirtAo, urpLit, 0.11f, 1.0f, 0.75f);
            SaveSurvivalistPbrMat("Mat_Surv1938_ROC_Central_Pants", rocPantsOut, putteeNrm, pantsAo, urpLit, 0.10f, 1.0f, 0.85f);
            SaveSolidPbrMat("Mat_Surv1938_ROC_Central_Pack", urpLit, new Color(0.49f, 0.45f, 0.35f), null, 0.0f, 0.10f, 0.0f);

            // 2. 西北军第31师大刀队
            SaveSurvivalistPbrMat("Mat_Surv1938_ROC_NW_Shirt", nwTunicSrc, nwTunicNrm, shirtAo, urpLit, 0.11f, 1.0f, 0.75f);
            SaveSurvivalistPbrMat("Mat_Surv1938_ROC_NW_Pants", nwPantsOut, putteeNrm, pantsAo, urpLit, 0.10f, 1.0f, 0.85f);
            BakeRetintedCloth(capSrc, $"{ComicTexDir}/Surv1938_ROC_NW_Cap.png", new Color(0.24f, 0.29f, 0.35f), new Color(0.52f, 0.60f, 0.68f), smoothKnit: false);
            SaveSurvivalistPbrMat("Mat_Surv1938_ROC_NW_Cap", $"{ComicTexDir}/Surv1938_ROC_NW_Cap.png", capNrm, capAo, urpLit, 0.12f, 1.0f, 0.6f);

            // 3. 侵华日军第10师团濑谷支队
            SaveSurvivalistPbrMat("Mat_Surv1938_IJA_Shirt", ijaTunicAlb, ijaTunicNrm, shirtAo, urpLit, 0.11f, 1.0f, 0.75f);
            SaveSurvivalistPbrMat("Mat_Surv1938_IJA_Pants", ijaPantsOut, putteeNrm, pantsAo, urpLit, 0.10f, 1.0f, 0.85f);
            SaveUrpPbrMat("Mat_Surv1938_IJA_Pack", $"{ComicTexDir}/PBR_CowhideFur.png", null, urpLit, new Vector2(2f, 2f), Color.white, 0.0f, 0.22f, 0.0f);
            BakeRetintedCloth(capSrc, $"{ComicTexDir}/Surv1938_IJA_Cap.png", new Color(0.36f, 0.31f, 0.21f), new Color(0.74f, 0.66f, 0.48f), smoothKnit: false);
            SaveSurvivalistPbrMat("Mat_Surv1938_IJA_Cap", $"{ComicTexDir}/Surv1938_IJA_Cap.png", capNrm, capAo, urpLit, 0.12f, 1.0f, 0.6f);

            // 4. 东亚无须青年士兵头部（彻底移除西方大胡子！）、真实眼睛、战尘双手、棕褐军靴
            if (File.Exists(headEastAsian))
            {
                SaveSurvivalistPbrMat("Mat_Surv1938_Head", headEastAsian, headNrm, headAo, urpLit, 0.22f, 1.0f, 0.55f);
            }
            else
            {
                CloneToStandardUrpLit("Assets/ThirdParty/Characters/Survivalist/Materials URP/URP_Head1.mat", "Mat_Surv1938_Head", urpLit, 0.22f);
            }
            CloneToStandardUrpLit("Assets/ThirdParty/Characters/Survivalist/Materials URP/URP_Eyes1.mat", "Mat_Surv1938_Eyes", urpLit, 0.72f);
            CloneToStandardUrpLit("Assets/ThirdParty/Characters/Survivalist/Materials URP/URP_Hands1_Skin1.mat", "Mat_Surv1938_Hands", urpLit, 0.22f);
            CloneToStandardUrpLit("Assets/ThirdParty/Characters/Survivalist/Materials URP/URP_Boots3_Skin1.mat", "Mat_Surv1938_Boots", urpLit, 0.26f);

            sb.AppendLine("1938_UVLocked_EastAsian_Uniforms_PBR=Ready");
        }

        private static void EnsureUnitTextureImport(string path)
        {
            if (!File.Exists(path)) return;
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.textureType = TextureImporterType.Default;
                ti.maxTextureSize = 2048;
                ti.anisoLevel = 8;
                ti.SaveAndReimport();
            }
        }

        private static void BakeNormalFromAlbedo(string srcPath, string outNrmPath, int size, float strength)
        {
            var src = LoadReadableTexture(srcPath);
            if (src == null) return;
            var height = new float[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    Color c = src.GetPixelBilinear(x / (float)(size - 1), v);
                    height[y * size + x] = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                }
            }
            UnityEngine.Object.DestroyImmediate(src);
            WriteNormalMapFromHeight(outNrmPath, size, size, height, strength);
        }

        private static void BakeIjaShowaTunicFromRoc(string rocTunicPath, string outPath, int size)
        {
            var src = LoadReadableTexture(rocTunicPath);
            if (src == null) return;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    Color c = src.GetPixelBilinear(x / (float)(size - 1), v);
                    // 保留红领章的鲜红特征，将橄榄灰绿军衣暖化为 1938 昭和五式/九八式土黄茶褐呢布！
                    bool isRedCollar = (c.r > c.g * 1.25f && c.r > c.b * 1.30f);
                    if (isRedCollar)
                    {
                        pixels[y * size + x] = new Color(Mathf.Clamp01(c.r * 1.12f), c.g * 0.88f, c.b * 0.85f, 1f);
                    }
                    else
                    {
                        float lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                        Color ochre = new Color(lum * 1.24f, lum * 1.07f, lum * 0.72f, 1f);
                        pixels[y * size + x] = Color.Lerp(c, ochre, 0.82f);
                    }
                }
            }
            UnityEngine.Object.DestroyImmediate(src);
            WritePngAndImport(outPath, size, size, pixels, isNormal: false);
        }

        private static void BakeTintedPutteePants(string basePath, string outPath, Color clothTint)
        {
            var src = LoadReadableTexture(basePath);
            if (src == null) return;
            int size = 1024;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    Color c = src.GetPixelBilinear(x / (float)(size - 1), v);
                    // 保留腰带棕色皮革区域，其余裤腿与螺旋绑腿全部自然染成对应阵营军装色
                    bool isBelt = (c.r > c.b * 1.35f && c.r > 0.24f && c.g < c.r * 0.85f && v > 0.70f);
                    if (isBelt)
                    {
                        pixels[y * size + x] = c;
                    }
                    else
                    {
                        float lum = Mathf.Clamp01((c.r * 0.299f + c.g * 0.587f + c.b * 0.114f) * 1.35f);
                        pixels[y * size + x] = new Color(lum * clothTint.r, lum * clothTint.g, lum * clothTint.b, 1f);
                    }
                }
            }
            UnityEngine.Object.DestroyImmediate(src);
            WritePngAndImport(outPath, size, size, pixels, isNormal: false);
        }

        private static void BakeM35HelmetWithEmblem(string outPath, int size)
        {
            var pixels = new Color[size * size];
            Color baseSteel = new Color(0.28f, 0.32f, 0.26f);
            Color wearSteel = new Color(0.39f, 0.42f, 0.35f);
            Color kmtBlue = new Color(0.11f, 0.22f, 0.46f);
            Color kmtWhite = new Color(0.88f, 0.87f, 0.82f);

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1); // 0=顶 1=底沿
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1); // u=0.75 为头盔左侧（-X）
                    float n = Mathf.PerlinNoise(u * 16f + 2f, v * 16f + 4f) * 0.6f + Mathf.PerlinNoise(u * 42f, v * 42f) * 0.4f;
                    Color c = Color.Lerp(baseSteel, wearSteel, Mathf.SmoothStep(0.35f, 0.85f, n) * 0.55f);
                    // 边缘轻度灰尘与金属磨白
                    float rimDust = Mathf.SmoothStep(0.78f, 0.98f, v) * 0.22f;
                    c = Color.Lerp(c, new Color(0.54f, 0.50f, 0.43f), rimDust);

                    // 左侧精确压印 12 道光芒青天白日徽（u=0.75, v=0.60）
                    float du = (u - 0.75f) * 2.2f;
                    float dv = (v - 0.60f) * 1.15f;
                    float r = Mathf.Sqrt(du * du + dv * dv);
                    if (r < 0.095f)
                    {
                        c = kmtBlue;
                        float ang = Mathf.Atan2(dv, du);
                        float rayWave = Mathf.Abs(Mathf.Cos(ang * 6f));
                        float rayTip = 0.044f + Mathf.Pow(rayWave, 2.2f) * 0.040f;
                        if (r < 0.036f || (r >= 0.042f && r <= rayTip))
                        {
                            c = kmtWhite;
                        }
                        // 徽章轻微战尘做旧
                        c = Color.Lerp(c, wearSteel, 0.16f * n);
                    }
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            WritePngAndImport(outPath, size, size, pixels, isNormal: false);
        }

        private static void BakeRocCapWithBadge(string outPath, int size)
        {
            var pixels = new Color[size * size];
            Color capDark = new Color(0.30f, 0.37f, 0.44f);
            Color capLight = new Color(0.45f, 0.53f, 0.60f);
            Color kmtBlue = new Color(0.12f, 0.24f, 0.50f);
            Color kmtWhite = new Color(0.88f, 0.87f, 0.82f);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float n = Mathf.PerlinNoise(u * 20f, v * 20f);
                    Color c = Color.Lerp(capDark, capLight, n * 0.65f);
                    // 正前方居中（u=0 或 u=1, v=0.55）绘青天白日圆帽徽
                    float duRaw = Mathf.Min(u, 1f - u);
                    float du = duRaw * 2.4f;
                    float dv = (v - 0.56f) * 1.1f;
                    float r = Mathf.Sqrt(du * du + dv * dv);
                    if (r < 0.088f)
                    {
                        c = kmtBlue;
                        if (r < 0.045f) c = kmtWhite;
                    }
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            WritePngAndImport(outPath, size, size, pixels, isNormal: false);
        }

        private static void BakeCowhideFurTexture(string outPath, int size)
        {
            var pixels = new Color[size * size];
            Color darkFur = new Color(0.24f, 0.14f, 0.08f);
            Color warmFur = new Color(0.48f, 0.30f, 0.17f);
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float streak = Mathf.PerlinNoise(u * 48f, v * 10f) * 0.65f + Mathf.PerlinNoise(u * 14f, v * 6f) * 0.35f;
                    Color c = Color.Lerp(darkFur, warmFur, streak);
                    c.a = 1f;
                    pixels[y * size + x] = c;
                }
            }
            WritePngAndImport(outPath, size, size, pixels, isNormal: false);
        }

        private static void UpgradeImportedRealisticPbrAssets(Shader urpLit)
        {
            // 1. 写实街道碎石瓦砾堆（Rubble_Big_Sample）升级为暖灰战尘 URP Lit（提亮融进阳光石板街，告别黑泥团！）
            var rubbleMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/ThirdParty/Environment/RubbleAndDebrisSample/Material/Rubble_Big_Sample.mat");
            if (rubbleMat != null)
            {
                string rubbleLightPath = $"{ComicTexDir}/PBR_RubbleDusty_Albedo.png";
                BakeRetintedCloth("Assets/ThirdParty/Environment/RubbleAndDebrisSample/Textures/Rubble_Big_Albedo_Sample.tga", rubbleLightPath,
                    new Color(0.42f, 0.39f, 0.35f), new Color(0.84f, 0.79f, 0.70f), smoothKnit: false);
                var alb = AssetDatabase.LoadAssetAtPath<Texture2D>(rubbleLightPath);
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Environment/RubbleAndDebrisSample/Textures/Rubble_Big_NM_Sample.tga");
                var ao = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ThirdParty/Environment/RubbleAndDebrisSample/Textures/Rubble_Big_AO_Sample.tga");
                rubbleMat.shader = urpLit;
                rubbleMat.SetTexture("_BaseMap", alb);
                rubbleMat.SetColor("_BaseColor", Color.white);
                rubbleMat.SetFloat("_Metallic", 0f);
                rubbleMat.SetFloat("_Smoothness", 0.12f);
                if (nrm != null) { rubbleMat.SetTexture("_BumpMap", nrm); rubbleMat.SetFloat("_BumpScale", 1.15f); rubbleMat.EnableKeyword("_NORMALMAP"); }
                if (ao != null) { rubbleMat.SetTexture("_OcclusionMap", ao); rubbleMat.SetFloat("_OcclusionStrength", 0.78f); }
                EditorUtility.SetDirty(rubbleMat);
            }

            // 1b. 强化 PC_Renderer 的 SSAO 屏幕空间环境光遮蔽（瞬间拉出 3A 接地重量感与建筑/人物缝隙阴影！）
            var pcRenderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>("Assets/_Project/Settings/Rendering/PC_Renderer.asset");
            if (pcRenderer != null)
            {
                foreach (var feat in pcRenderer.rendererFeatures)
                {
                    if (feat != null && feat.GetType().Name.Contains("ScreenSpaceAmbientOcclusion"))
                    {
                        feat.SetActive(true);
                        var so = new SerializedObject(feat);
                        var settingsProp = so.FindProperty("m_Settings");
                        if (settingsProp != null)
                        {
                            var pInt = settingsProp.FindPropertyRelative("Intensity"); if (pInt != null) pInt.floatValue = 0.72f;
                            var pRad = settingsProp.FindPropertyRelative("Radius"); if (pRad != null) pRad.floatValue = 0.42f;
                            var pDir = settingsProp.FindPropertyRelative("DirectLightingStrength"); if (pDir != null) pDir.floatValue = 0.38f;
                        }
                        so.ApplyModifiedPropertiesWithoutUndo();
                        EditorUtility.SetDirty(feat);
                    }
                }
                EditorUtility.SetDirty(pcRenderer);
            }

            // 1c. 生成柔和脚底接触阴影透明材质（彻底消除任何角度的视觉浮空感！）
            BuildContactShadowMaterial();

            // 2. 写实老屋（NikolayFedorov/OldVillage）所有 Built-in Standard 材质自动转为 URP Lit
            var timberFallback = AssetDatabase.LoadAssetAtPath<Material>($"{ComicMatDir}/Comic_ChineseTimber.mat");
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/ThirdParty/Environment/NikolayFedorov" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null || m.shader == null || m.shader.name.StartsWith("Universal Render Pipeline/")) continue;
                Texture mainTex = m.HasProperty("_MainTex") ? m.GetTexture("_MainTex") : null;
                Texture bumpTex = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                m.shader = urpLit;
                if (mainTex != null)
                {
                    m.SetTexture("_BaseMap", mainTex);
                    m.SetColor("_BaseColor", new Color(0.88f, 0.84f, 0.78f));
                }
                else if (timberFallback != null)
                {
                    m.SetTexture("_BaseMap", timberFallback.GetTexture("_BaseMap"));
                    m.SetColor("_BaseColor", new Color(0.75f, 0.70f, 0.64f));
                }
                if (bumpTex != null) { m.SetTexture("_BumpMap", bumpTex); m.SetFloat("_BumpScale", 0.9f); m.EnableKeyword("_NORMALMAP"); }
                m.SetFloat("_Metallic", 0f);
                m.SetFloat("_Smoothness", 0.14f);
                EditorUtility.SetDirty(m);
            }
        }

        private static string FindFirstExistingTexture(string preferred, string nameContains)
        {
            if (File.Exists(preferred)) return preferred;
            foreach (var g in AssetDatabase.FindAssets($"t:Texture2D {nameContains}", new[] { "Assets/ThirdParty/Characters/Survivalist" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(g);
                if (File.Exists(p)) return p;
            }
            return preferred;
        }

        private static void BakeRetintedCloth(string srcPath, string outPath, Color darkCol, Color lightCol, bool smoothKnit = false)
        {
            var src = LoadReadableTexture(srcPath);
            if (src == null) return;
            int size = 1024;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)(size - 1);
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)(size - 1);
                    float lum;
                    if (smoothKnit)
                    {
                        // 宽核平滑过滤掉现代针织毛衣的细竖条纹，只保留宏观军服光影褶皱，还原 1938 粗呢野战服！
                        float acc = 0f;
                        const float d = 0.0045f;
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                Color s = src.GetPixelBilinear(u + ox * d, v + oy * d);
                                acc += s.r * 0.299f + s.g * 0.587f + s.b * 0.114f;
                            }
                        lum = acc / 9f;
                    }
                    else
                    {
                        Color c = src.GetPixelBilinear(u, v);
                        lum = c.r * 0.299f + c.g * 0.587f + c.b * 0.114f;
                    }
                    float t = Mathf.Clamp01((lum - 0.10f) / 0.62f);
                    Color tinted = Color.Lerp(darkCol, lightCol, t);
                    float dust = Mathf.PerlinNoise(u * 14f, v * 14f);
                    tinted = Color.Lerp(tinted, new Color(0.66f, 0.61f, 0.52f), Mathf.SmoothStep(0.68f, 0.96f, dust) * 0.20f);
                    tinted.a = 1f;
                    pixels[y * size + x] = tinted;
                }
            }
            UnityEngine.Object.DestroyImmediate(src);
            WritePngAndImport(outPath, size, size, pixels, isNormal: false);
        }

        private static void SaveSurvivalistPbrMat(string matName, string albedoPath, string normalPath, string aoPath, Shader urpLit, float smoothness, float normalTiling = 1f, float bumpScale = 0.85f)
        {
            var mat = SaveUrpPbrMat(matName, albedoPath, normalPath, urpLit, Vector2.one, Color.white, 0f, smoothness, bumpScale);
            if (normalTiling > 1.01f && mat.HasProperty("_BumpMap"))
            {
                mat.SetTextureScale("_BumpMap", new Vector2(normalTiling, normalTiling));
            }
            var ao = !string.IsNullOrEmpty(aoPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath) : null;
            if (ao != null)
            {
                mat.SetTexture("_OcclusionMap", ao);
                mat.SetFloat("_OcclusionStrength", 0.72f);
                EditorUtility.SetDirty(mat);
            }
        }

        private static void BuildContactShadowMaterial()
        {
            int size = 128;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.18f, 0.96f, r)) * 0.52f;
                    pixels[y * size + x] = new Color(0.06f, 0.05f, 0.04f, a);
                }
            }
            string texPath = $"{ComicTexDir}/PBR_ContactShadow.png";
            WritePngAndImport(texPath, size, size, pixels, isNormal: false, hasAlpha: true);

            string matPath = $"{ComicMatDir}/Mat_ContactShadow.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null) { mat = new Material(unlit); AssetDatabase.CreateAsset(mat, matPath); }
            else mat.shader = unlit;
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 2995;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
        }

        private static void CloneToStandardUrpLit(string srcMatPath, string outMatName, Shader urpLit, float smoothness)
        {
            var src = AssetDatabase.LoadAssetAtPath<Material>(srcMatPath);
            if (src == null) return;
            Texture alb = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : (src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : null);
            Texture nrm = src.HasProperty("_BumpMap") ? src.GetTexture("_BumpMap") : null;
            Texture ao = src.HasProperty("_OcclusionMap") ? src.GetTexture("_OcclusionMap") : null;

            string outPath = $"{ComicMatDir}/{outMatName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(outPath);
            if (mat == null) { mat = new Material(urpLit); AssetDatabase.CreateAsset(mat, outPath); }
            else mat.shader = urpLit;

            mat.SetTexture("_BaseMap", alb);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0f);
            mat.SetFloat("_Smoothness", smoothness);
            if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 0.9f); mat.EnableKeyword("_NORMALMAP"); }
            if (ao != null) { mat.SetTexture("_OcclusionMap", ao); mat.SetFloat("_OcclusionStrength", 0.8f); }
            EditorUtility.SetDirty(mat);
        }

        private static void BuildCircularCraterMaterial()
        {
            int size = 512;
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float ang = Mathf.Atan2(ny, nx);
                    float jag = Mathf.PerlinNoise(Mathf.Cos(ang) * 2.5f + 5f, Mathf.Sin(ang) * 2.5f + 5f);
                    float grain = Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                    float rDist = r + (jag - 0.5f) * 0.14f;

                    float alpha = 1f - Mathf.SmoothStep(0.58f, 0.94f, rDist);
                    Color soot = new Color(0.12f, 0.11f, 0.10f);
                    Color pit = new Color(0.26f, 0.22f, 0.18f);
                    Color rim = new Color(0.54f, 0.48f, 0.40f);
                    Color col = rDist < 0.34f
                        ? Color.Lerp(soot, pit, rDist / 0.34f)
                        : Color.Lerp(pit, rim, Mathf.Clamp01((rDist - 0.34f) / 0.44f));
                    col *= Mathf.Lerp(0.84f, 1.12f, grain);
                    col.a = Mathf.Clamp01(alpha * 0.88f);
                    pixels[y * size + x] = col;
                }
            }

            string texPath = $"{ComicTexDir}/Comic_CraterDisc_Albedo.png";
            WritePngAndImport(texPath, size, size, pixels, isNormal: false, hasAlpha: true);

            string matPath = $"{ComicMatDir}/Comic_CraterDisc.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (mat == null)
            {
                mat = new Material(unlit);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = unlit;
            }
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            mat.SetInt("_ZWrite", 0);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            mat.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(mat);
        }

        private static void UpgradeCoH3VolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (profile == null) return;

            if (!profile.TryGet(out Tonemapping tone)) tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);

            if (!profile.TryGet(out ColorAdjustments adj)) adj = profile.Add<ColorAdjustments>(true);
            // 参考图核心影调：暖阳微灰、适度胶片对比、轻微去饱和以突出战争厚重感
            adj.postExposure.Override(0.06f);
            adj.contrast.Override(12f);
            adj.saturation.Override(-10f);
            adj.colorFilter.Override(new Color(1.0f, 0.985f, 0.955f, 1f));

            if (!profile.TryGet(out WhiteBalance wb)) wb = profile.Add<WhiteBalance>(true);
            wb.temperature.Override(11f);
            wb.tint.Override(2f);

            if (!profile.TryGet(out Bloom bloom)) bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(1.05f);
            bloom.intensity.Override(0.24f);
            bloom.scatter.Override(0.62f);

            if (!profile.TryGet(out Vignette vig)) vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.48f);

            EditorUtility.SetDirty(profile);
        }

        private static Material SaveUrpPbrMat(
            string matName, string albedoPath, string normalPath, Shader shader,
            Vector2 tiling, Color tint, float metallic, float smoothness, float bumpScale)
        {
            string matPath = $"{ComicMatDir}/{matName}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, matPath);
            }
            else
            {
                mat.shader = shader;
            }

            var albedo = !string.IsNullOrEmpty(albedoPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath) : null;
            var normal = !string.IsNullOrEmpty(normalPath) ? AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath) : null;

            mat.SetColor("_BaseColor", tint);
            mat.SetTexture("_BaseMap", albedo);
            mat.SetTextureScale("_BaseMap", tiling);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);

            if (normal != null && bumpScale > 0.01f)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetTextureScale("_BumpMap", tiling);
                mat.SetFloat("_BumpScale", bumpScale);
                mat.EnableKeyword("_NORMALMAP");
            }
            else
            {
                mat.SetTexture("_BumpMap", null);
                mat.DisableKeyword("_NORMALMAP");
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static Material SaveSolidPbrMat(
            string matName, Shader shader, Color tint, string normalPath, float metallic, float smoothness, float bumpScale)
        {
            return SaveUrpPbrMat(matName, null, normalPath, shader, new Vector2(2f, 2f), tint, metallic, smoothness, bumpScale);
        }

        private static Texture2D LoadReadableTexture(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            tex.LoadImage(File.ReadAllBytes(path));
            return tex;
        }

        private static void WriteNormalMapFromHeight(string outPath, int w, int h, float[] height, float strength)
        {
            var normals = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                int ym = (y - 1 + h) % h;
                int yp = (y + 1) % h;
                for (int x = 0; x < w; x++)
                {
                    int xm = (x - 1 + w) % w;
                    int xp = (x + 1) % w;
                    float dx = (height[y * w + xp] - height[y * w + xm]) * strength;
                    float dy = (height[yp * w + x] - height[ym * w + x]) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    normals[y * w + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            WritePngAndImport(outPath, w, h, normals, isNormal: true);
        }

        private static void WritePngAndImport(string path, int w, int h, Color[] pixels, bool isNormal, bool hasAlpha = false)
        {
            var tex = new Texture2D(w, h, hasAlpha ? TextureFormat.RGBA32 : TextureFormat.RGB24, false);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.alphaIsTransparency = hasAlpha;
                ti.wrapMode = hasAlpha ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                ti.filterMode = FilterMode.Trilinear;
                ti.anisoLevel = 6;
                ti.maxTextureSize = 1024;
                ti.SaveAndReimport();
            }
        }
    }
}
