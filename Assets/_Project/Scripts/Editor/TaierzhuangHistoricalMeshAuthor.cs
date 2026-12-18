using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace W.Editor
{
    /// <summary>
    /// 1938 台儿庄战役史料自研高精度 3D 模型生成与服装雕塑管线：
    /// 1) 基于 10,644 面平滑人体骨骼网，程序化雕塑出真实 1938 军服（立领、束腰衣摆、灯笼马裤、螺旋绑腿、重型军靴、真实五官头手）的 6 子网格蒙皮模型；
    /// 2) 自研史料帽盔：德制 M35 钢盔、西北军布军帽、日军九〇式铁兜+三片垂布、日军略帽；
    /// 3) 自研史料单兵装具与武器：Y/X 武装背带、弹药盒、斜挎被卷、日军毛皮背囊+毛毯马蹄卷+饭盒、抗战大刀+红绸刀穗、中正式/三八式步枪+刺刀、ZB-26/九六式轻机枪、驳壳枪、九八式军刀；
    /// 4) 按 1938 蓝图从零建模真实日军九五式轻战车（Ha-Go）：铆接斜面车体、偏移圆锥炮塔、37mm 战车炮+后置机枪、四对摇臂负重轮与履带、右翼消音器；
    /// 5) 按参考图自研战损枯树模型（取代卡通绿球树）。
    /// </summary>
    public static class TaierzhuangHistoricalMeshAuthor
    {
        private const string OutDir = "Assets/_Project/Art/Models/Historical1938";
        private const string CharModelDir = "Assets/_Project/Art/Models/Characters";
        private const string BaseHumanFbx = "Assets/ThirdParty/Animations/Kevin Iglesias/Human Animations/Models/HumanM_Model.fbx";
        private const string SurvivalistFbx = "Assets/ThirdParty/Characters/Survivalist/Basemesh/SK_Military_Survivalist.fbx";

        public const string SoldierBodyMeshPath = OutDir + "/Mesh_1938Soldier_Body.asset";
        public const string PutteesPantsMeshPath = CharModelDir + "/Mesh_1938_PutteesPants.asset";
        public const string TunicSkirtMeshPath = OutDir + "/Mesh_1938_TunicSkirt.asset";
        public const string StandCollarMeshPath = OutDir + "/Mesh_1938_StandCollar.asset";
        public const string RiceRollMeshPath = OutDir + "/Mesh_1938_RiceRoll.asset";
        public const string RocM35HelmetMeshPath = OutDir + "/Mesh_Head_ROC_M35Helmet.asset";
        public const string RocClothCapMeshPath = OutDir + "/Mesh_Head_ROC_ClothCap.asset";
        public const string IjaType90HelmetMeshPath = OutDir + "/Mesh_Head_IJA_Type90Helmet.asset";
        public const string IjaNeckFlapsMeshPath = OutDir + "/Mesh_Head_IJA_NeckFlaps.asset";
        public const string IjaOfficerCapMeshPath = OutDir + "/Mesh_Head_IJA_OfficerCap.asset";
        public const string DadaoBladeMeshPath = OutDir + "/Mesh_Weapon_DadaoBlade.asset";
        public const string Type95TurretMeshPath = OutDir + "/Mesh_Type95_ConicalTurret.asset";
        public const string WarTornTreeAMeshPath = OutDir + "/Mesh_WarTornTree_A.asset";
        public const string WarTornTreeBMeshPath = OutDir + "/Mesh_WarTornTree_B.asset";

        public static void EnsureAllHistoricalMeshes()
        {
            Directory.CreateDirectory(OutDir);
            Directory.CreateDirectory(CharModelDir);
            Build1938PutteesPantsSkinnedMesh();
            SaveMeshAsset(BuildTunicSkirtMesh(), TunicSkirtMeshPath);
            SaveMeshAsset(BuildStandCollarMesh(), StandCollarMeshPath);
            SaveMeshAsset(BuildRiceRollMesh(), RiceRollMeshPath);
            SaveMeshAsset(BuildM35HelmetMesh(), RocM35HelmetMeshPath);
            SaveMeshAsset(BuildRocClothCapMesh(), RocClothCapMeshPath);
            SaveMeshAsset(BuildIjaType90HelmetMesh(), IjaType90HelmetMeshPath);
            SaveMeshAsset(BuildIjaNeckFlapsMesh(), IjaNeckFlapsMeshPath);
            SaveMeshAsset(BuildIjaOfficerCapMesh(), IjaOfficerCapMeshPath);
            SaveMeshAsset(BuildCurvedDadaoBladeMesh(), DadaoBladeMeshPath);
            SaveMeshAsset(BuildConicalTurretMesh(), Type95TurretMeshPath);
            SaveMeshAsset(BuildWarTornTreeMesh(17), WarTornTreeAMeshPath);
            SaveMeshAsset(BuildWarTornTreeMesh(43), WarTornTreeBMeshPath);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// 克隆 44K Survivalist 裤腿蒙皮网格（100% 保留 Humanoid BoneWeights 与 Bindposes）：
        /// 1) 平滑压平现代战术护膝凸块；2) 将小腿下段收束为 1938 紧致绑腿轮廓，彻底消除现代特种兵裤型！
        /// </summary>
        private static void Build1938PutteesPantsSkinnedMesh()
        {
            var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(SurvivalistFbx);
            if (srcGo == null) return;
            Mesh srcPants = null;
            foreach (var smr in srcGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.gameObject.name == "SK_Military_Pants2" && smr.sharedMesh != null)
                {
                    srcPants = smr.sharedMesh;
                    break;
                }
            }
            if (srcPants == null) return;

            var mesh = UnityEngine.Object.Instantiate(srcPants);
            mesh.name = "Mesh_1938_PutteesPants";
            var verts = mesh.vertices;
            var uvs = mesh.uv;

            // 先检测左右膝盖与小腿的轴线高度（Survivalist 网格局部空间 Y 为高度，单位米）
            Bounds b = mesh.bounds;
            float minY = b.min.y;
            float maxY = b.max.y;
            float hSpan = Mathf.Max(0.4f, maxY - minY);

            // 左右腿中心 X 约在 ±0.105m；膝盖大约在裤腿高度 45% 处，小腿绑腿在 8%..42% 处
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 v = verts[i];
                float tY = (v.y - minY) / hSpan;
                float legCx = v.x >= 0f ? 0.102f : -0.102f;
                float dx = v.x - legCx;
                float dz = v.z;
                float r = Mathf.Sqrt(dx * dx + dz * dz);

                // 1) UV 落在右上/中下现代战术护膝岛区域，或空间落在膝前突出区：向小腿骨轴温和收拢，压平护膝硬壳！
                bool isKneePadUv = (i < uvs.Length) && (
                    (uvs[i].x > 0.44f && uvs[i].y > 0.72f) ||
                    (uvs[i].x > 0.28f && uvs[i].x < 0.56f && uvs[i].y < 0.36f));
                if (isKneePadUv && r > 0.062f)
                {
                    float shrink = Mathf.Lerp(1.0f, 0.80f, Mathf.Clamp01((r - 0.062f) / 0.038f));
                    v.x = legCx + dx * shrink;
                    v.z = dz * shrink;
                }

                // 2) 小腿段（脚踝到膝下）收束成紧致螺旋布绑腿，微幅波浪环纹
                if (tY > 0.04f && tY < 0.44f && r > 0.052f)
                {
                    float shinMask = Mathf.Sin(Mathf.Clamp01((tY - 0.04f) / 0.40f) * Mathf.PI);
                    float putteeScale = Mathf.Lerp(1.0f, 0.87f, shinMask * 0.85f);
                    float wrapRidge = 1.0f + Mathf.Sin(v.y * 135f + Mathf.Atan2(dz, dx) * 0.5f) * 0.014f * shinMask;
                    v.x = legCx + (v.x - legCx) * putteeScale * wrapRidge;
                    v.z = v.z * putteeScale * wrapRidge;
                }
                verts[i] = v;
            }
            mesh.vertices = verts;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveMeshAsset(mesh, PutteesPantsMeshPath);
        }

        /// <summary>1938 中山装/昭五式军服自然下垂衣摆（腰带下方覆盖胯部，彻底告别“扎进裤腰的现代秋衣”！）</summary>
        private static Mesh BuildTunicSkirtMesh()
        {
            var mb = new MeshBuilder();
            int radial = 28, rows = 6;
            var grid = new Vector3[(rows + 1) * (radial + 1)];
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                float y = Mathf.Lerp(0.015f, -0.225f, v);
                float flare = Mathf.Pow(v, 0.85f);
                float rx = Mathf.Lerp(0.184f, 0.214f, flare);
                float rz = Mathf.Lerp(0.132f, 0.160f, flare);
                for (int c = 0; c <= radial; c++)
                {
                    float u = c / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    float s = Mathf.Sin(ang), co = Mathf.Cos(ang);
                    float pleat = Mathf.Sin(ang * 6f) * 0.005f * v;
                    grid[r * (radial + 1) + c] = new Vector3(s * (rx + pleat), y, co * (rz + pleat) + 0.006f);
                }
            }
            mb.AddDoubleSidedGrid(grid, rows, radial);
            return mb.Build("Mesh_1938_TunicSkirt");
        }

        /// <summary>1938 中山装/昭五式立翻领（贴合颈根闭合现代圆领衫，附带正面红领章挂位）</summary>
        private static Mesh BuildStandCollarMesh()
        {
            var mb = new MeshBuilder();
            int radial = 24, rows = 4;
            var grid = new Vector3[(rows + 1) * (radial + 1)];
            for (int r = 0; r <= rows; r++)
            {
                float v = r / (float)rows;
                float y = Mathf.Lerp(-0.012f, 0.048f, v);
                float rx = Mathf.Lerp(0.094f, 0.074f, v);
                float rz = Mathf.Lerp(0.096f, 0.078f, v);
                for (int c = 0; c <= radial; c++)
                {
                    float u = c / (float)radial;
                    float ang = u * Mathf.PI * 2f;
                    grid[r * (radial + 1) + c] = new Vector3(Mathf.Sin(ang) * rx, y, Mathf.Cos(ang) * rz + 0.006f);
                }
            }
            mb.AddDoubleSidedGrid(grid, rows, radial);
            return mb.Build("Mesh_1938_StandCollar");
        }

        /// <summary>1938 中国士兵极具历史辨识度的斜挎干粮米袋（贴胸背自然弯弧圆筒）</summary>
        private static Mesh BuildRiceRollMesh()
        {
            var mb = new MeshBuilder();
            int segs = 22, radial = 10;
            var rings = new Vector3[segs + 1][];
            for (int s = 0; s <= segs; s++)
            {
                float t = s / (float)segs;
                float a = t * Mathf.PI * 2f;
                // 从左肩斜跨至右肋并绕回背部
                float x = Mathf.Sin(a) * 0.165f;
                float y = Mathf.Cos(a) * 0.225f + 0.02f;
                float z = Mathf.Sin(a) * 0.04f + (Mathf.Cos(a - 0.8f) > 0f ? 0.168f : -0.172f) * Mathf.Abs(Mathf.Cos(a - 0.8f));
                // 简洁椭圆形斜挎环路径
                float cx = Mathf.Lerp(-0.14f, 0.17f, 0.5f - 0.5f * Mathf.Cos(a));
                float cy = Mathf.Lerp(0.24f, -0.16f, 0.5f - 0.5f * Mathf.Cos(a));
                float cz = Mathf.Sin(a) * 0.178f;
                Vector3 center = new Vector3(cx, cy, cz);

                float aNext = ((s + 1) % (segs + 1)) / (float)segs * Mathf.PI * 2f;
                Vector3 nextC = new Vector3(
                    Mathf.Lerp(-0.14f, 0.17f, 0.5f - 0.5f * Mathf.Cos(aNext)),
                    Mathf.Lerp(0.24f, -0.16f, 0.5f - 0.5f * Mathf.Cos(aNext)),
                    Mathf.Sin(aNext) * 0.178f);
                Vector3 tan = (nextC - center).sqrMagnitude > 1e-6f ? (nextC - center).normalized : Vector3.forward;
                Vector3 nrm = Vector3.Cross(tan, Vector3.up);
                if (nrm.sqrMagnitude < 1e-4f) nrm = Vector3.right;
                nrm.Normalize();
                Vector3 binrm = Vector3.Cross(tan, nrm).normalized;

                float rad = 0.044f * (0.88f + 0.16f * Mathf.Sin(t * Mathf.PI * 6f));
                rings[s] = new Vector3[radial];
                for (int k = 0; k < radial; k++)
                {
                    float ka = (k / (float)radial) * Mathf.PI * 2f;
                    rings[s][k] = center + (nrm * Mathf.Cos(ka) + binrm * Mathf.Sin(ka)) * rad;
                }
            }
            for (int s = 0; s < segs; s++) mb.AddRingStrip(rings[s], rings[s + 1]);
            return mb.Build("Mesh_1938_RiceRoll");
        }

        /// <summary>
        /// 围绕 HumanM 原生 52 根骨骼从零无缝放样 100% 密闭的 1938 剪裁军服蒙皮模型（彻底告别肌肉紧身衣与分缝断层！）：
        /// - Submesh 0: 原生平滑雕刻头面部与双手（保留真实手指与五官）
        /// - Submesh 1: 1938 立领宽松军衣 + 连续垂坠衣摆 + 宽松圆筒长袖（无缝平滑）
        /// - Submesh 2: 宽松灯笼马裤（自然罩在绑腿上方，参考图同款比例）
        /// - Submesh 3: 1938 螺旋缠绕布绑腿（7 道清晰缠布浮雕）
        /// - Submesh 4: 重型厚底军靴（带立体鞋头与鞋跟）
        /// - Submesh 5: 立体束腰武装皮带
        /// </summary>
        private static void BuildSculpted1938SoldierMesh()
        {
            var srcGo = AssetDatabase.LoadAssetAtPath<GameObject>(BaseHumanFbx);
            if (srcGo == null)
            {
                Debug.LogError("[HistoricalMeshAuthor] Missing HumanM_Model.fbx");
                return;
            }

            var temp = UnityEngine.Object.Instantiate(srcGo);
            var anim = temp.GetComponent<Animator>();
            var smr = temp.GetComponentInChildren<SkinnedMeshRenderer>();
            var srcMesh = smr.sharedMesh;
            var bones = smr.bones;

            int BoneIdx(HumanBodyBones hb, int fallback = 0)
            {
                var t = anim != null ? anim.GetBoneTransform(hb) : null;
                int idx = t != null ? Array.IndexOf(bones, t) : -1;
                return idx >= 0 ? idx : fallback;
            }

            int bHips = BoneIdx(HumanBodyBones.Hips);
            int bSpine = BoneIdx(HumanBodyBones.Spine, bHips);
            int bChest = BoneIdx(HumanBodyBones.Chest, bSpine);
            int bNeck = BoneIdx(HumanBodyBones.Neck, bChest);
            int bLSh = BoneIdx(HumanBodyBones.LeftShoulder, bChest);
            int bLUA = BoneIdx(HumanBodyBones.LeftUpperArm, bLSh);
            int bLLA = BoneIdx(HumanBodyBones.LeftLowerArm, bLUA);
            int bLHand = BoneIdx(HumanBodyBones.LeftHand, bLLA);
            int bRSh = BoneIdx(HumanBodyBones.RightShoulder, bChest);
            int bRUA = BoneIdx(HumanBodyBones.RightUpperArm, bRSh);
            int bRLA = BoneIdx(HumanBodyBones.RightLowerArm, bRUA);
            int bRHand = BoneIdx(HumanBodyBones.RightHand, bRLA);
            int bLUL = BoneIdx(HumanBodyBones.LeftUpperLeg, bHips);
            int bLLL = BoneIdx(HumanBodyBones.LeftLowerLeg, bLUL);
            int bLFoot = BoneIdx(HumanBodyBones.LeftFoot, bLLL);
            int bLToe = BoneIdx(HumanBodyBones.LeftToes, bLFoot);
            int bRUL = BoneIdx(HumanBodyBones.RightUpperLeg, bHips);
            int bRLL = BoneIdx(HumanBodyBones.RightLowerLeg, bRUL);
            int bRFoot = BoneIdx(HumanBodyBones.RightFoot, bRLL);
            int bRToe = BoneIdx(HumanBodyBones.RightToes, bRFoot);

            var allVerts = new List<Vector3>(6000);
            var allUvs = new List<Vector2>(6000);
            var allWeights = new List<BoneWeight>(6000);
            var subTris = new List<int>[6];
            for (int s = 0; s < 6; s++) subTris[s] = new List<int>(4000);

            BoneWeight MakeW(int i0, float w0, int i1 = 0, float w1 = 0f, int i2 = 0, float w2 = 0f)
            {
                float sum = w0 + w1 + w2;
                if (sum < 0.0001f) return new BoneWeight { boneIndex0 = i0, weight0 = 1f };
                return new BoneWeight
                {
                    boneIndex0 = i0, weight0 = w0 / sum,
                    boneIndex1 = i1, weight1 = w1 / sum,
                    boneIndex2 = i2, weight2 = w2 / sum
                };
            }

            // ---------- 1. 提取原 HumanM 平滑头面部与双手（Submesh 0，100% 保留精细手掌与头颅！） ----------
            {
                var sv = srcMesh.vertices;
                var sw = srcMesh.boneWeights;
                var st = srcMesh.triangles;
                var remap = new Dictionary<int, int>(2048);

                bool IsHeadOrHand(Vector3 p) => p.y >= 1.545f || Mathf.Abs(p.x) >= 0.605f;

                for (int t = 0; t < st.Length; t += 3)
                {
                    int a = st[t], b = st[t + 1], c = st[t + 2];
                    if (!IsHeadOrHand(sv[a]) || !IsHeadOrHand(sv[b]) || !IsHeadOrHand(sv[c])) continue;
                    int[] idx = { a, b, c };
                    for (int k = 0; k < 3; k++)
                    {
                        int orig = idx[k];
                        if (!remap.TryGetValue(orig, out int mapped))
                        {
                            Vector3 p = sv[orig];
                            mapped = allVerts.Count;
                            remap[orig] = mapped;
                            allVerts.Add(p);
                            if (p.y >= 1.545f)
                            {
                                float ang = Mathf.Atan2(p.x, Mathf.Max(-0.3f, p.z - 0.02f));
                                allUvs.Add(new Vector2(0.5f + ang / (Mathf.PI * 2f), Mathf.Clamp01((p.y - 1.545f) / 0.275f)));
                            }
                            else
                            {
                                allUvs.Add(new Vector2(0.50f, 0.16f));
                            }
                            allWeights.Add(sw[orig]);
                        }
                        subTris[0].Add(mapped);
                    }
                }
            }

            // 通用密闭无缝放样辅助函数（自动焊接接缝 + 平滑法线 + 精准蒙皮！）
            void AddSkinnedTube(
                int submesh, int radialSegs, int rows,
                Func<int, int, (Vector3 pos, Vector2 uv, BoneWeight bw)> sample,
                bool capStart = false, bool capEnd = false)
            {
                int stride = radialSegs + 1;
                int baseIdx = allVerts.Count;
                for (int r = 0; r <= rows; r++)
                {
                    for (int c = 0; c <= radialSegs; c++)
                    {
                        var s = sample(r, c % radialSegs);
                        allVerts.Add(s.pos);
                        allUvs.Add(new Vector2(c / (float)radialSegs, s.uv.y));
                        allWeights.Add(s.bw);
                    }
                }
                var tris = subTris[submesh];
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < radialSegs; c++)
                    {
                        int i0 = baseIdx + r * stride + c;
                        int i1 = i0 + 1;
                        int i2 = i0 + stride;
                        int i3 = i2 + 1;
                        // 保证 Unity 左手系标准朝外法线
                        tris.Add(i0); tris.Add(i3); tris.Add(i1);
                        tris.Add(i0); tris.Add(i2); tris.Add(i3);
                    }
                }
                if (capStart)
                {
                    Vector3 center = Vector3.zero;
                    BoneWeight cbw = allWeights[baseIdx];
                    for (int c = 0; c < radialSegs; c++) center += allVerts[baseIdx + c];
                    center /= radialSegs;
                    int cIdx = allVerts.Count;
                    allVerts.Add(center); allUvs.Add(new Vector2(0.5f, 0.5f)); allWeights.Add(cbw);
                    for (int c = 0; c < radialSegs; c++)
                    {
                        tris.Add(cIdx); tris.Add(baseIdx + c); tris.Add(baseIdx + c + 1);
                    }
                }
                if (capEnd)
                {
                    int topStart = baseIdx + rows * stride;
                    Vector3 center = Vector3.zero;
                    BoneWeight cbw = allWeights[topStart];
                    for (int c = 0; c < radialSegs; c++) center += allVerts[topStart + c];
                    center /= radialSegs;
                    int cIdx = allVerts.Count;
                    allVerts.Add(center); allUvs.Add(new Vector2(0.5f, 0.5f)); allWeights.Add(cbw);
                    for (int c = 0; c < radialSegs; c++)
                    {
                        tris.Add(cIdx); tris.Add(topStart + c + 1); tris.Add(topStart + c);
                    }
                }
            }

            // ---------- 2. 1938 宽松立领军服上衣 + 垂坠军装下摆（Submesh 1，从 y=0.74 下摆直通 y=1.575 立领，100% 密闭！） ----------
            {
                float[] ys = { 0.74f, 0.78f, 0.85f, 0.93f, 1.00f, 1.045f, 1.11f, 1.20f, 1.30f, 1.39f, 1.465f, 1.505f, 1.535f, 1.572f };
                float[] rxs = { 0.232f, 0.228f, 0.214f, 0.198f, 0.180f, 0.172f, 0.188f, 0.205f, 0.220f, 0.236f, 0.218f, 0.118f, 0.082f, 0.078f };
                float[] rzs = { 0.168f, 0.164f, 0.154f, 0.144f, 0.132f, 0.126f, 0.136f, 0.146f, 0.152f, 0.150f, 0.134f, 0.096f, 0.084f, 0.080f };
                float[] zOffs = { 0.014f, 0.014f, 0.015f, 0.016f, 0.018f, 0.018f, 0.018f, 0.018f, 0.016f, 0.012f, 0.010f, 0.012f, 0.014f, 0.016f };

                AddSkinnedTube(1, 24, ys.Length - 1, (r, c) =>
                {
                    float ang = (c / 24f) * Mathf.PI * 2f;
                    float y = ys[r];
                    float cosA = Mathf.Cos(ang); // +1=右, -1=左
                    float sinA = Mathf.Sin(ang); // +1=前, -1=后
                    // 柔和自然毛呢衣褶（无任何肌肉感，纯粹布料垂感）
                    float drape = (r < 11) ? (Mathf.Sin(ang * 6f + y * 9f) * 0.0055f + Mathf.Cos(ang * 4f - y * 6f) * 0.004f) : 0f;
                    // 肩背略平、衣摆自然外张
                    float x = cosA * (rxs[r] + drape);
                    float z = zOffs[r] + sinA * (rzs[r] + drape);

                    BoneWeight bw;
                    if (y < 0.96f)
                    {
                        // 衣摆平滑混合 Hips 与左右大腿，单膝跪射/奔跑时自然随腿部弯折不撕裂！
                        float legAmt = Mathf.InverseLerp(0.96f, 0.74f, y) * 0.62f;
                        int legBone = x < 0f ? bLUL : bRUL;
                        float sideFactor = Mathf.SmoothStep(0.01f, 0.10f, Mathf.Abs(x));
                        bw = MakeW(bHips, 1f - legAmt * sideFactor, legBone, legAmt * sideFactor);
                    }
                    else if (y < 1.10f)
                    {
                        float t = Mathf.InverseLerp(0.96f, 1.10f, y);
                        bw = MakeW(bHips, 1f - t, bSpine, t);
                    }
                    else if (y < 1.32f)
                    {
                        float t = Mathf.InverseLerp(1.10f, 1.32f, y);
                        bw = MakeW(bSpine, 1f - t, bChest, t);
                    }
                    else if (y < 1.51f)
                    {
                        bw = MakeW(bChest, 1f);
                    }
                    else
                    {
                        float t = Mathf.InverseLerp(1.51f, 1.572f, y);
                        bw = MakeW(bChest, 1f - t, bNeck, t);
                    }
                    return (new Vector3(x, y, z), new Vector2(0f, y * 2.0f), bw);
                }, capStart: true, capEnd: true);
            }

            // ---------- 3. 立体束腰武装皮带（Submesh 5，无缝环绕束腰处） ----------
            {
                float[] by = { 1.008f, 1.045f, 1.080f };
                float[] brx = { 0.184f, 0.188f, 0.186f };
                float[] brz = { 0.138f, 0.142f, 0.140f };
                AddSkinnedTube(5, 24, 2, (r, c) =>
                {
                    float ang = (c / 24f) * Mathf.PI * 2f;
                    return (new Vector3(Mathf.Cos(ang) * brx[r], by[r], 0.018f + Mathf.Sin(ang) * brz[r]),
                            new Vector2(0f, r * 0.5f),
                            MakeW(bHips, 0.45f, bSpine, 0.55f));
                });
            }

            // ---------- 4. 左右宽松军服长袖（Submesh 1，从胸肩内侧无断层直连至手腕袖口！） ----------
            for (int side = -1; side <= 1; side += 2)
            {
                int bSh = side < 0 ? bLSh : bRSh;
                int bUA = side < 0 ? bLUA : bRUA;
                int bLA = side < 0 ? bLLA : bRLA;
                int bHd = side < 0 ? bLHand : bRHand;

                // 沿 X 轴从肩窝 0.14m 放样到手腕 0.625m（100% 平滑宽松毛呢袖筒！）
                float[] xs = { 0.14f, 0.19f, 0.25f, 0.33f, 0.42f, 0.50f, 0.57f, 0.618f };
                float[] rads = { 0.096f, 0.092f, 0.082f, 0.075f, 0.071f, 0.064f, 0.058f, 0.050f };
                float[] cy = { 1.435f, 1.445f, 1.445f, 1.442f, 1.438f, 1.432f, 1.425f, 1.420f };
                float[] cz = { -0.005f, -0.015f, -0.018f, -0.016f, -0.012f, -0.010f, -0.010f, -0.010f };

                AddSkinnedTube(1, 16, xs.Length - 1, (r, c) =>
                {
                    // 保证左右对称朝外法线
                    float ang = (c / 16f) * Mathf.PI * 2f * (side > 0 ? -1f : 1f);
                    float ax = xs[r];
                    float wrinkle = Mathf.Sin(ang * 4f + ax * 18f) * 0.003f;
                    float rad = rads[r] + wrinkle;
                    Vector3 pos = new Vector3(side * ax, cy[r] + Mathf.Cos(ang) * rad, cz[r] + Mathf.Sin(ang) * rad);

                    BoneWeight bw;
                    if (ax < 0.21f)
                    {
                        float t = Mathf.InverseLerp(0.14f, 0.21f, ax);
                        bw = MakeW(bChest, 1f - t, bSh, t * 0.5f, bUA, t * 0.5f);
                    }
                    else if (ax < 0.43f)
                    {
                        float t = Mathf.InverseLerp(0.36f, 0.43f, ax);
                        bw = MakeW(bUA, 1f - t * 0.5f, bLA, t * 0.5f);
                    }
                    else if (ax < 0.58f)
                    {
                        float t = Mathf.InverseLerp(0.43f, 0.50f, ax);
                        bw = MakeW(bUA, (1f - t) * 0.45f, bLA, 1f - (1f - t) * 0.45f);
                    }
                    else
                    {
                        float t = Mathf.InverseLerp(0.58f, 0.618f, ax);
                        bw = MakeW(bLA, 1f - t * 0.6f, bHd, t * 0.6f);
                    }
                    return (pos, new Vector2(0f, ax * 3.0f), bw);
                }, capStart: true, capEnd: true);
            }

            // ---------- 5. 左右宽松灯笼马裤（Submesh 2）+ 螺旋布绑腿（Submesh 3）+ 重型作战军靴（Submesh 4） ----------
            for (int side = -1; side <= 1; side += 2)
            {
                int bUL = side < 0 ? bLUL : bRUL;
                int bLL = side < 0 ? bLLL : bRLL;
                int bFt = side < 0 ? bLFoot : bRFoot;
                int bTo = side < 0 ? bLToe : bRToe;

                // 5a. 宽松灯笼军裤（从衣摆内侧 y=0.90 延续到膝下绑腿口 y=0.45，圆润宽松无紧身感！）
                float[] py = { 0.45f, 0.49f, 0.55f, 0.65f, 0.76f, 0.85f, 0.92f };
                float[] pr = { 0.082f, 0.106f, 0.112f, 0.110f, 0.112f, 0.114f, 0.106f };
                float[] px = { 0.120f, 0.118f, 0.116f, 0.110f, 0.104f, 0.098f, 0.094f };
                float[] pz = { 0.025f, 0.026f, 0.024f, 0.020f, 0.016f, 0.014f, 0.014f };

                AddSkinnedTube(2, 18, py.Length - 1, (r, c) =>
                {
                    float ang = (c / 18f) * Mathf.PI * 2f;
                    float y = py[r];
                    float fold = Mathf.Sin(ang * 5f + y * 14f) * 0.0045f;
                    float rad = pr[r] + fold;
                    Vector3 pos = new Vector3(side * px[r] + Mathf.Cos(ang) * rad, y, pz[r] + Mathf.Sin(ang) * rad);
                    BoneWeight bw;
                    if (y > 0.84f)
                    {
                        float t = Mathf.InverseLerp(0.92f, 0.84f, y);
                        bw = MakeW(bHips, (1f - t) * 0.55f, bUL, 0.45f + t * 0.55f);
                    }
                    else if (y > 0.56f)
                    {
                        bw = MakeW(bUL, 1f);
                    }
                    else
                    {
                        float t = Mathf.InverseLerp(0.56f, 0.45f, y);
                        bw = MakeW(bUL, 1f - t * 0.72f, bLL, t * 0.72f);
                    }
                    return (pos, new Vector2(0f, y * 2.8f), bw);
                }, capStart: true, capEnd: true);

                // 5b. 1938 标志性螺旋缠绕布绑腿（y=0.14..0.48，紧实小腿+清晰螺旋缠布浮雕！）
                int putteeRows = 12;
                AddSkinnedTube(3, 18, putteeRows, (r, c) =>
                {
                    float t = r / (float)putteeRows;
                    float y = Mathf.Lerp(0.135f, 0.475f, t);
                    float ang = (c / 18f) * Mathf.PI * 2f;
                    float baseR = Mathf.Lerp(0.056f, 0.074f, t);
                    float spiral = Mathf.Sin(t * Mathf.PI * 14f + ang) * 0.0035f;
                    float cx = side * 0.120f;
                    float cz = Mathf.Lerp(-0.005f, 0.025f, t);
                    Vector3 pos = new Vector3(cx + Mathf.Cos(ang) * (baseR + spiral), y, cz + Mathf.Sin(ang) * (baseR + spiral));
                    BoneWeight bw = y < 0.18f ? MakeW(bLL, 0.65f, bFt, 0.35f) : MakeW(bLL, 1f);
                    return (pos, new Vector2(0f, y * 4.0f), bw);
                }, capStart: true, capEnd: true);

                // 5c. 厚底作战军靴（y=0.00..0.155，带前伸立体鞋头与鞋跟！）
                float[] fty = { 0.000f, 0.028f, 0.068f, 0.112f, 0.155f };
                float[] ftrx = { 0.056f, 0.060f, 0.058f, 0.055f, 0.058f };
                float[] ftrzBack = { 0.065f, 0.068f, 0.064f, 0.058f, 0.058f };
                float[] ftrzFront = { 0.185f, 0.192f, 0.155f, 0.088f, 0.062f };
                AddSkinnedTube(4, 16, fty.Length - 1, (r, c) =>
                {
                    float ang = (c / 16f) * Mathf.PI * 2f;
                    float cosA = Mathf.Cos(ang);
                    float sinA = Mathf.Sin(ang);
                    float rz = sinA >= 0f ? ftrzFront[r] : ftrzBack[r];
                    Vector3 pos = new Vector3(side * 0.120f + cosA * ftrx[r], fty[r], 0.002f + sinA * rz);
                    BoneWeight bw = pos.z > 0.095f ? MakeW(bFt, 0.45f, bTo, 0.55f) : MakeW(bFt, 1f);
                    return (pos, new Vector2(0f, r * 0.3f), bw);
                }, capStart: true, capEnd: true);
            }

            var outMesh = new Mesh { name = "Mesh_1938Soldier_Body" };
            outMesh.SetVertices(allVerts);
            outMesh.SetUVs(0, allUvs);
            outMesh.boneWeights = allWeights.ToArray();
            outMesh.bindposes = srcMesh.bindposes;
            outMesh.subMeshCount = 6;
            for (int s = 0; s < 6; s++) outMesh.SetTriangles(subTris[s], s);
            outMesh.RecalculateNormals();
            outMesh.RecalculateTangents();
            outMesh.RecalculateBounds();

            SaveMeshAsset(outMesh, SoldierBodyMeshPath);
            UnityEngine.Object.DestroyImmediate(temp);
        }

        // ==================== 1938 史料头盔与布军帽自研网格 ====================

        /// <summary>精准史料比例德制 M35 钢盔（紧贴眉弓与耳颈、利落折角裙边，绝非膨胀蘑菇头！）</summary>
        private static Mesh BuildM35HelmetMesh()
        {
            return BuildLatheHelmet("Mesh_Head_ROC_M35Helmet", 32, 14, (u, v) =>
            {
                // u: 0=+Z正前, 0.25=+X右侧, 0.5=-Z后脑, 0.75=-X左侧(青天白日徽位置)
                float ang = u * Mathf.PI * 2f;
                float sinA = Mathf.Sin(ang);
                float cosA = Mathf.Cos(ang);

                // 精准贴合 Survivalist Head 颅骨（冠顶 y=0.256, 眉弓 y=0.160, 护耳后颈下垂至 y=0.104）
                float domeT = Mathf.Clamp01(v / 0.62f);
                float skirtT = Mathf.Clamp01((v - 0.62f) / 0.38f);
                float theta = domeT * Mathf.PI * 0.48f;
                float baseR = Mathf.Sin(theta);
                float y = 0.164f + Mathf.Cos(theta) * 0.092f;

                float rearMask = Mathf.SmoothStep(0.32f, -0.25f, cosA);
                float dropY = skirtT * (0.012f + rearMask * 0.048f);
                float flare = skirtT * (0.008f + rearMask * 0.013f);
                float frontVisor = (skirtT > 0.1f && cosA > 0.35f) ? skirtT * (cosA - 0.35f) * 0.022f : 0f;

                float rx = baseR * 0.106f + flare;
                float rz = baseR * 0.120f + flare + frontVisor;
                return new Vector3(sinA * rx, y - dropY, cosA * rz + 0.008f);
            });
        }

        /// <summary>精准史料比例日军九〇式铁兜（贴头圆钟形、利落窄外翻盔沿，绝不浮肿！）</summary>
        private static Mesh BuildIjaType90HelmetMesh()
        {
            return BuildLatheHelmet("Mesh_Head_IJA_Type90Helmet", 32, 13, (u, v) =>
            {
                float ang = u * Mathf.PI * 2f;
                float sinA = Mathf.Sin(ang);
                float cosA = Mathf.Cos(ang);

                float domeT = Mathf.Clamp01(v / 0.72f);
                float brimT = Mathf.Clamp01((v - 0.72f) / 0.28f);
                float theta = domeT * Mathf.PI * 0.49f;
                float baseR = Mathf.Sin(theta);
                float y = 0.158f + Mathf.Cos(theta) * 0.094f - brimT * 0.016f;

                float flare = brimT * 0.013f;
                float rx = baseR * 0.105f + flare;
                float rz = baseR * 0.118f + flare;
                return new Vector3(sinA * rx, y, cosA * rz + 0.008f);
            });
        }

        /// <summary>日军九〇盔内紧贴耳颈自然垂坠的四片布质防暑垂布（柔软褶皱、绝非僵硬外扩方板！）</summary>
        private static Mesh BuildIjaNeckFlapsMesh()
        {
            var mb = new MeshBuilder();
            float[] centers = { -112f, -158f, 158f, 112f };
            float[] widths = { 34f, 38f, 38f, 34f };
            for (int f = 0; f < 4; f++)
            {
                int cols = 5, rows = 6;
                var grid = new Vector3[(rows + 1) * (cols + 1)];
                for (int r = 0; r <= rows; r++)
                {
                    float rt = r / (float)rows;
                    float y = Mathf.Lerp(0.152f, 0.018f, rt);
                    float rad = Mathf.Lerp(0.106f, 0.118f, rt);
                    for (int c = 0; c <= cols; c++)
                    {
                        float ct = c / (float)cols - 0.5f;
                        float ang = (centers[f] + ct * widths[f]) * Mathf.Deg2Rad;
                        float ripple = Mathf.Sin(ct * 7f + f * 1.7f) * 0.0035f * rt;
                        grid[r * (cols + 1) + c] = new Vector3(
                            Mathf.Sin(ang) * (rad + ripple),
                            y,
                            Mathf.Cos(ang) * (rad + ripple) + 0.004f);
                    }
                }
                mb.AddDoubleSidedGrid(grid, rows, cols);
            }
            return mb.Build("Mesh_Head_IJA_NeckFlaps");
        }

        /// <summary>1938 西北军第31师 M1935 粗布野战军帽（贴头略收平顶、护耳折带与短软帽檐，严格对齐设定原图！）</summary>
        private static Mesh BuildRocClothCapMesh()
        {
            var mb = new MeshBuilder();
            int segs = 28;
            var ringBot = new Vector3[segs];
            var ringMid = new Vector3[segs];
            var ringTop = new Vector3[segs];
            Vector3 topCenter = new Vector3(0f, 0.246f, 0.010f);
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float s = Mathf.Sin(ang), c = Mathf.Cos(ang);
                ringBot[i] = new Vector3(s * 0.106f, 0.146f, c * 0.118f + 0.008f);
                ringMid[i] = new Vector3(s * 0.110f, 0.200f, c * 0.123f + 0.010f);
                ringTop[i] = new Vector3(s * 0.098f, 0.242f, c * 0.110f + 0.010f);
            }
            mb.AddRingStrip(ringBot, ringMid, doubleSided: true);
            mb.AddRingStrip(ringMid, ringTop, doubleSided: true);
            mb.AddCapFan(ringTop, topCenter, flip: true);
            mb.AddCapFan(ringTop, topCenter, flip: false);

            int vCols = 10, vRows = 3;
            var visor = new Vector3[(vRows + 1) * (vCols + 1)];
            for (int r = 0; r <= vRows; r++)
            {
                float rt = r / (float)vRows;
                for (int c = 0; c <= vCols; c++)
                {
                    float ct = c / (float)vCols - 0.5f;
                    float ang = ct * 105f * Mathf.Deg2Rad;
                    float ext = Mathf.Cos(ct * Mathf.PI) * 0.056f * rt;
                    float rx = 0.106f + ext * 0.35f;
                    float rz = 0.118f + ext;
                    float y = 0.154f - rt * 0.020f - Mathf.Abs(ct) * 0.008f;
                    visor[r * (vCols + 1) + c] = new Vector3(Mathf.Sin(ang) * rx, y, Mathf.Cos(ang) * rz + 0.008f);
                }
            }
            mb.AddDoubleSidedGrid(visor, vRows, vCols);
            return mb.Build("Mesh_Head_ROC_ClothCap");
        }

        /// <summary>日军分队长九八式略帽（前高后斜软布战斗帽 + 短帽檐）</summary>
        private static Mesh BuildIjaOfficerCapMesh()
        {
            var mb = new MeshBuilder();
            int segs = 24;
            var ringBot = new Vector3[segs];
            var ringTop = new Vector3[segs];
            Vector3 topCenter = new Vector3(0f, 0.228f, 0.018f);
            for (int i = 0; i < segs; i++)
            {
                float ang = (i / (float)segs) * Mathf.PI * 2f;
                float s = Mathf.Sin(ang), c = Mathf.Cos(ang);
                ringBot[i] = new Vector3(s * 0.126f, 0.122f, c * 0.142f + 0.012f);
                float crownSlope = c * 0.016f;
                ringTop[i] = new Vector3(s * 0.112f, 0.218f + crownSlope, c * 0.128f + 0.016f);
            }
            mb.AddRingStrip(ringBot, ringTop, doubleSided: true);
            mb.AddCapFan(ringTop, topCenter, flip: true);
            mb.AddCapFan(ringTop, topCenter, flip: false);

            int vCols = 8, vRows = 2;
            var visor = new Vector3[(vRows + 1) * (vCols + 1)];
            for (int r = 0; r <= vRows; r++)
            {
                float rt = r / (float)vRows;
                for (int c = 0; c <= vCols; c++)
                {
                    float ct = c / (float)vCols - 0.5f;
                    float ang = ct * 100f * Mathf.Deg2Rad;
                    float ext = Mathf.Cos(ct * Mathf.PI) * 0.068f * rt;
                    visor[r * (vCols + 1) + c] = new Vector3(
                        Mathf.Sin(ang) * (0.124f + ext * 0.4f),
                        0.126f - rt * 0.022f,
                        Mathf.Cos(ang) * (0.140f + ext) + 0.012f);
                }
            }
            mb.AddDoubleSidedGrid(visor, vRows, vCols);
            return mb.Build("Mesh_Head_IJA_OfficerCap");
        }

        /// <summary>1938 西北军抗战大刀真弧度厚背阔刃刀身（窄根->阔腹->斜削大刀尖，绝非直板白条！）</summary>
        private static Mesh BuildCurvedDadaoBladeMesh()
        {
            var mb = new MeshBuilder();
            // 沿 +Y 方向构建 0.72m 弯弧厚背大刀身：刀背厚 8mm，刃口薄 1.5mm，中后部宽至 10.5cm
            int segs = 12;
            var spineL = new Vector3[segs + 1];
            var spineR = new Vector3[segs + 1];
            var edgeM = new Vector3[segs + 1];
            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float y = t * 0.72f;
                // 经典大刀前弯弧线
                float curveZ = Mathf.Pow(t, 1.85f) * 0.085f;
                // 经典大刀前宽后窄、刀尖斜切轮廓
                float width;
                if (t < 0.78f)
                    width = Mathf.Lerp(0.036f, 0.102f, Mathf.Pow(t / 0.78f, 0.75f));
                else
                    width = Mathf.Lerp(0.102f, 0.008f, (t - 0.78f) / 0.22f);

                float halfThick = Mathf.Lerp(0.0055f, 0.0032f, t);
                spineL[i] = new Vector3(-halfThick, y, curveZ);
                spineR[i] = new Vector3(halfThick, y, curveZ);
                edgeM[i] = new Vector3(0f, y, curveZ + width);
            }

            // 左侧面、右侧面、厚刀背
            for (int i = 0; i < segs; i++)
            {
                mb.AddQuad(spineL[i], spineL[i + 1], edgeM[i + 1], edgeM[i]);
                mb.AddQuad(edgeM[i], edgeM[i + 1], spineR[i + 1], spineR[i]);
                mb.AddQuad(spineR[i], spineR[i + 1], spineL[i + 1], spineL[i]);
            }
            // 刀尖封口与刀根封口
            mb.AddTri(spineL[segs], spineR[segs], edgeM[segs]);
            mb.AddTri(spineR[0], spineL[0], edgeM[0]);
            return mb.Build("Mesh_Weapon_DadaoBlade");
        }

        /// <summary>参考图同款战损枯枝冬树（多级扭曲树干与碎裂枯枝，彻底取代卡通大绿球！）</summary>
        private static Mesh BuildWarTornTreeMesh(int seed)
        {
            var mb = new MeshBuilder();
            var rng = new System.Random(seed);

            void AddBranch(Vector3 start, Vector3 dir, float length, float rStart, float rEnd, int segs, int depth)
            {
                Vector3 cur = start;
                Vector3 d = dir.normalized;
                int radial = depth == 0 ? 9 : (depth == 1 ? 6 : 5);
                Vector3[] prevRing = null;

                for (int s = 0; s <= segs; s++)
                {
                    float t = s / (float)segs;
                    float rad = Mathf.Lerp(rStart, rEnd, t);
                    Vector3 right = Vector3.Cross(d, Mathf.Abs(d.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
                    Vector3 fwd = Vector3.Cross(right, d).normalized;

                    var ring = new Vector3[radial];
                    for (int k = 0; k < radial; k++)
                    {
                        float a = (k / (float)radial) * Mathf.PI * 2f;
                        float knot = 1f + (float)(rng.NextDouble() - 0.5) * 0.16f;
                        ring[k] = cur + (right * Mathf.Cos(a) + fwd * Mathf.Sin(a)) * (rad * knot);
                    }
                    if (prevRing != null) mb.AddRingStrip(prevRing, ring);
                    prevRing = ring;

                    if (s < segs)
                    {
                        // 树枝自然弯曲
                        Vector3 bend = new Vector3((float)(rng.NextDouble() - 0.5) * 0.28f, (float)(rng.NextDouble() * 0.12f), (float)(rng.NextDouble() - 0.5) * 0.28f);
                        d = (d + bend).normalized;
                        cur += d * (length / segs);

                        // 向上分叉出主枝与细枯枝
                        if (depth < 2 && s >= 2 && (s == segs - 1 || rng.NextDouble() < 0.62))
                        {
                            int twigs = depth == 0 ? 2 : 1;
                            for (int b = 0; b < twigs; b++)
                            {
                                float yaw = (float)(rng.NextDouble() * Mathf.PI * 2f);
                                Vector3 bDir = (d * 0.65f + new Vector3(Mathf.Cos(yaw) * 0.65f, 0.45f, Mathf.Sin(yaw) * 0.65f)).normalized;
                                AddBranch(cur, bDir, length * (0.58f + (float)rng.NextDouble() * 0.22f), rad * 0.72f, rad * 0.18f, 4, depth + 1);
                            }
                        }
                    }
                }
            }

            AddBranch(Vector3.zero, new Vector3(0.05f, 1f, -0.03f), 3.6f, 0.26f, 0.10f, 6, 0);
            // 顶端炸断残枝分叉
            for (int i = 0; i < 4; i++)
            {
                float a = (i / 4f) * Mathf.PI * 2f + (float)rng.NextDouble() * 0.5f;
                Vector3 d = new Vector3(Mathf.Cos(a) * 0.52f, 0.85f, Mathf.Sin(a) * 0.52f).normalized;
                AddBranch(new Vector3(0.08f, 3.1f, -0.04f), d, 2.5f + (float)rng.NextDouble() * 0.8f, 0.11f, 0.022f, 5, 1);
            }

            return mb.Build($"Mesh_WarTornTree_{seed}");
        }

        // ==================== 单兵装具与 1938 武器装配辅助 ====================

        public static void AttachRocCentralWebbing(
            Transform chest, Transform hips,
            Material darkLeatherMat, Material canvasMat, Material blanketMat, Material metalMat, Material brassMat,
            bool isOfficer)
        {
            if (chest != null)
            {
                // 德械 Y 型武装背带（贴合胸背，像参考图士兵一样立体丰富！）
                AddPart("StrapFrontL", PrimitiveType.Cube, chest, new Vector3(-0.085f, 0.03f, 0.135f), new Vector3(0.036f, 0.34f, 0.016f), new Vector3(4f, 0f, -6f), darkLeatherMat);
                AddPart("StrapFrontR", PrimitiveType.Cube, chest, new Vector3(0.085f, 0.03f, 0.135f), new Vector3(0.036f, 0.34f, 0.016f), new Vector3(4f, 0f, 6f), darkLeatherMat);
                AddPart("StrapBackL", PrimitiveType.Cube, chest, new Vector3(-0.065f, 0.08f, -0.140f), new Vector3(0.036f, 0.24f, 0.016f), new Vector3(-5f, 0f, 18f), darkLeatherMat);
                AddPart("StrapBackR", PrimitiveType.Cube, chest, new Vector3(0.065f, 0.08f, -0.140f), new Vector3(0.036f, 0.24f, 0.016f), new Vector3(-5f, 0f, -18f), darkLeatherMat);
                AddPart("StrapBackStem", PrimitiveType.Cube, chest, new Vector3(0f, -0.10f, -0.142f), new Vector3(0.042f, 0.22f, 0.016f), Vector3.zero, darkLeatherMat);
                AddPart("StrapDRing", PrimitiveType.Cylinder, chest, new Vector3(0f, -0.01f, -0.148f), new Vector3(0.032f, 0.008f, 0.032f), new Vector3(90f, 0f, 0f), metalMat);

                if (isOfficer)
                {
                    // 班长望远镜 + 武装斜皮带
                    AddPart("SamBrowneBelt", PrimitiveType.Cube, chest, new Vector3(0f, 0.02f, 0.142f), new Vector3(0.038f, 0.44f, 0.016f), new Vector3(0f, 0f, 34f), darkLeatherMat);
                    AddPart("BinocularL", PrimitiveType.Cylinder, chest, new Vector3(-0.034f, 0.05f, 0.175f), new Vector3(0.042f, 0.06f, 0.042f), new Vector3(82f, 0f, 0f), metalMat);
                    AddPart("BinocularR", PrimitiveType.Cylinder, chest, new Vector3(0.034f, 0.05f, 0.175f), new Vector3(0.042f, 0.06f, 0.042f), new Vector3(82f, 0f, 0f), metalMat);
                }
                else
                {
                    // 1938 中国士兵极具辨识度的斜挎浅灰绿棉被卷（从左肩斜挎至右肋！）
                    AddPart("BlanketRollFront", PrimitiveType.Capsule, chest, new Vector3(0.01f, 0.02f, 0.155f), new Vector3(0.095f, 0.25f, 0.095f), new Vector3(0f, 0f, 38f), blanketMat);
                    AddPart("BlanketRollBack", PrimitiveType.Capsule, chest, new Vector3(0.01f, 0.02f, -0.165f), new Vector3(0.105f, 0.26f, 0.105f), new Vector3(0f, 0f, 38f), blanketMat);
                }
            }

            if (hips != null)
            {
                // 德制三联毛瑟弹药盒 x2 + 铝制军用水壶 + 帆布杂物干粮袋 + 铜腰带扣
                AddPart("BeltBuckle", PrimitiveType.Cube, hips, new Vector3(0f, 0.06f, 0.155f), new Vector3(0.062f, 0.052f, 0.022f), Vector3.zero, brassMat);
                AddPart("AmmoPouchL", PrimitiveType.Cube, hips, new Vector3(-0.115f, 0.05f, 0.152f), new Vector3(0.115f, 0.095f, 0.052f), new Vector3(0f, -18f, 0f), darkLeatherMat);
                AddPart("AmmoPouchR", PrimitiveType.Cube, hips, new Vector3(0.115f, 0.05f, 0.152f), new Vector3(0.115f, 0.095f, 0.052f), new Vector3(0f, 18f, 0f), darkLeatherMat);
                AddPart("BreadBag", PrimitiveType.Cube, hips, new Vector3(-0.10f, -0.02f, -0.175f), new Vector3(0.18f, 0.16f, 0.085f), new Vector3(6f, 12f, 0f), canvasMat);
                AddPart("Canteen", PrimitiveType.Sphere, hips, new Vector3(0.145f, -0.02f, -0.125f), new Vector3(0.105f, 0.135f, 0.075f), new Vector3(0f, -25f, 0f), canvasMat);
                AddPart("CanteenCap", PrimitiveType.Cylinder, hips, new Vector3(0.145f, 0.052f, -0.125f), new Vector3(0.028f, 0.022f, 0.028f), Vector3.zero, metalMat);
                if (!isOfficer)
                {
                    // 腰后斜插木柄手榴弹
                    AddStickGrenade(hips, new Vector3(0.02f, 0.02f, -0.178f), new Vector3(12f, 0f, -22f), metalMat, darkLeatherMat);
                }
            }
        }

        public static void AttachRocNorthwestDadaoGear(
            Transform chest, Transform hips,
            Material bladeMat, Material metalMat, Material woodMat, Material grenadeWoodMat, Material tasselMat, Material canvasMat, Material leatherMat)
        {
            if (chest != null)
            {
                // 胸前宽布子弹带 + 3 枚醒目的巩县木柄手榴弹！
                AddPart("ClothBandolier", PrimitiveType.Cube, chest, new Vector3(0f, 0.03f, 0.150f), new Vector3(0.068f, 0.44f, 0.022f), new Vector3(0f, 0f, -35f), canvasMat);
                for (int g = -1; g <= 1; g++)
                {
                    AddStickGrenade(chest, new Vector3(g * 0.072f, -0.02f, 0.178f), new Vector3(-8f, 0f, g * 12f), metalMat, grenadeWoodMat);
                }

                // 背负真弧度锻钢抗战大刀（宽阔刀身平贴背后，一眼辨识厚背大刀轮廓与鲜红绸带！）
                var dadao = new GameObject("BackDadaoSword");
                dadao.transform.SetParent(chest, false);
                dadao.transform.localPosition = new Vector3(-0.02f, -0.04f, -0.178f);
                dadao.transform.localRotation = Quaternion.Euler(8f, 88f, -36f);

                var bladeMesh = AssetDatabase.LoadAssetAtPath<Mesh>(DadaoBladeMeshPath);
                var bladeGo = new GameObject("CurvedDadaoBlade");
                bladeGo.transform.SetParent(dadao.transform, false);
                bladeGo.transform.localPosition = new Vector3(0f, -0.14f, 0f);
                bladeGo.AddComponent<MeshFilter>().sharedMesh = bladeMesh;
                bladeGo.AddComponent<MeshRenderer>().sharedMaterial = bladeMat;

                AddPart("IronGuard", PrimitiveType.Cube, dadao.transform, new Vector3(0f, -0.145f, 0.02f), new Vector3(0.048f, 0.022f, 0.11f), Vector3.zero, metalMat);
                AddPart("CordHilt", PrimitiveType.Cylinder, dadao.transform, new Vector3(0f, -0.265f, 0.012f), new Vector3(0.034f, 0.125f, 0.044f), Vector3.zero, woodMat);
                AddPart("RingPommel", PrimitiveType.Cylinder, dadao.transform, new Vector3(0f, -0.40f, 0.012f), new Vector3(0.052f, 0.014f, 0.052f), new Vector3(0f, 0f, 90f), metalMat);
                // 刀环系深红绸带（醒目双飘带垂于背侧衣摆外缘！）
                AddPart("RedSilkRibbonA", PrimitiveType.Cube, dadao.transform, new Vector3(-0.045f, -0.44f, 0.020f), new Vector3(0.052f, 0.28f, 0.016f), new Vector3(12f, 0f, 18f), tasselMat);
                AddPart("RedSilkRibbonB", PrimitiveType.Cube, dadao.transform, new Vector3(-0.058f, -0.41f, -0.010f), new Vector3(0.044f, 0.22f, 0.014f), new Vector3(-14f, 0f, 28f), tasselMat);
            }

            if (hips != null)
            {
                AddPart("BeltPouchL", PrimitiveType.Cube, hips, new Vector3(-0.12f, 0.04f, 0.148f), new Vector3(0.10f, 0.09f, 0.05f), new Vector3(0f, -18f, 0f), leatherMat);
                AddPart("Haversack", PrimitiveType.Cube, hips, new Vector3(-0.11f, -0.02f, -0.172f), new Vector3(0.17f, 0.15f, 0.08f), Vector3.zero, canvasMat);
                AddPart("Canteen", PrimitiveType.Sphere, hips, new Vector3(0.145f, -0.02f, -0.12f), new Vector3(0.10f, 0.13f, 0.07f), Vector3.zero, canvasMat);
            }
        }

        public static void AttachIjaSeyaWebbing(
            Transform chest, Transform hips,
            Material russetLeatherMat, Material cowhidePackMat, Material coatRollMat, Material metalMat, Material brassMat,
            bool isOfficer)
        {
            if (chest != null)
            {
                // 日军标志性交叉 X 型棕皮背带（与参考图士兵背部交叉皮带质感完全呼应！）
                AddPart("XStrapA", PrimitiveType.Cube, chest, new Vector3(0f, 0.03f, 0.138f), new Vector3(0.034f, 0.42f, 0.015f), new Vector3(0f, 0f, 32f), russetLeatherMat);
                AddPart("XStrapB", PrimitiveType.Cube, chest, new Vector3(0f, 0.03f, 0.138f), new Vector3(0.034f, 0.42f, 0.015f), new Vector3(0f, 0f, -32f), russetLeatherMat);
                AddPart("BackStrapL", PrimitiveType.Cube, chest, new Vector3(-0.085f, 0.03f, -0.142f), new Vector3(0.034f, 0.36f, 0.015f), Vector3.zero, russetLeatherMat);
                AddPart("BackStrapR", PrimitiveType.Cube, chest, new Vector3(0.085f, 0.03f, -0.142f), new Vector3(0.034f, 0.36f, 0.015f), Vector3.zero, russetLeatherMat);

                if (!isOfficer)
                {
                    // 1938 日军经典棕色牛毛方形背囊（昭五式背囊）+ 环绕马蹄形毛毯大衣卷 + 椭圆深橄榄铝饭盒！
                    AddPart("CowhideKnapsack", PrimitiveType.Cube, chest, new Vector3(0f, 0.02f, -0.205f), new Vector3(0.28f, 0.31f, 0.115f), Vector3.zero, cowhidePackMat);
                    AddPart("GreatcoatTop", PrimitiveType.Capsule, chest, new Vector3(0f, 0.195f, -0.205f), new Vector3(0.088f, 0.17f, 0.088f), new Vector3(0f, 0f, 90f), coatRollMat);
                    AddPart("GreatcoatL", PrimitiveType.Capsule, chest, new Vector3(-0.155f, 0.02f, -0.205f), new Vector3(0.082f, 0.16f, 0.082f), Vector3.zero, coatRollMat);
                    AddPart("GreatcoatR", PrimitiveType.Capsule, chest, new Vector3(0.155f, 0.02f, -0.205f), new Vector3(0.082f, 0.16f, 0.082f), Vector3.zero, coatRollMat);
                    // 背囊中央铝制饭盒（汉堡形椭圆盒）
                    AddPart("IjaMessTin", PrimitiveType.Cylinder, chest, new Vector3(0f, -0.02f, -0.275f), new Vector3(0.145f, 0.068f, 0.095f), Vector3.zero, metalMat);
                }
                else
                {
                    // 日军分队长望远镜盒 + 地图包
                    AddPart("OfficerMapCase", PrimitiveType.Cube, chest, new Vector3(-0.15f, -0.14f, 0.04f), new Vector3(0.055f, 0.22f, 0.16f), Vector3.zero, russetLeatherMat);
                }
            }

            if (hips != null)
            {
                // 日军标志性前二后一方形棕皮三八式弹药盒 + 水壶
                AddPart("IjaBeltBuckle", PrimitiveType.Cube, hips, new Vector3(0f, 0.06f, 0.155f), new Vector3(0.056f, 0.048f, 0.020f), Vector3.zero, brassMat);
                AddPart("ArisakaPouchL", PrimitiveType.Cube, hips, new Vector3(-0.105f, 0.05f, 0.158f), new Vector3(0.095f, 0.088f, 0.058f), new Vector3(0f, -15f, 0f), russetLeatherMat);
                AddPart("ArisakaPouchR", PrimitiveType.Cube, hips, new Vector3(0.105f, 0.05f, 0.158f), new Vector3(0.095f, 0.088f, 0.058f), new Vector3(0f, 15f, 0f), russetLeatherMat);
                AddPart("RearAmmoBox", PrimitiveType.Cube, hips, new Vector3(0f, 0.04f, -0.175f), new Vector3(0.125f, 0.082f, 0.068f), Vector3.zero, russetLeatherMat);
                AddPart("IjaCanteen", PrimitiveType.Sphere, hips, new Vector3(0.150f, -0.02f, -0.105f), new Vector3(0.105f, 0.140f, 0.075f), Vector3.zero, coatRollMat);
            }
        }

        // ==================== 自研 1938 步兵枪械模型（精确史料比例） ====================

        public static void BuildHistoricalRifle(Transform mount, Material woodMat, Material metalMat, Material bladeMat, bool isLongType38)
        {
            // 中正式步枪 (~1.11m) vs 日军三八大盖 (~1.28m + 超长 40cm 刺刀，从轮廓一眼看出长度差异!)
            float lenScale = isLongType38 ? 1.18f : 0.98f;
            float barrelLen = 0.72f * lenScale;
            float stockLen = 0.56f * lenScale;

            // 胡桃木枪托与护木
            AddPart("ButtStock", PrimitiveType.Cube, mount, new Vector3(0f, -0.032f, -0.19f), new Vector3(0.038f, 0.095f, 0.28f), new Vector3(11f, 0f, 0f), woodMat);
            AddPart("ForeStock", PrimitiveType.Cube, mount, new Vector3(0f, -0.004f, 0.16f * lenScale), new Vector3(0.036f, 0.052f, stockLen), Vector3.zero, woodMat);
            // 钢制机匣与拉机柄（三八式带标志性圆弧防尘盖）
            AddPart("Receiver", PrimitiveType.Cylinder, mount, new Vector3(0f, 0.018f, 0.02f), new Vector3(0.036f, 0.11f, 0.036f), new Vector3(90f, 0f, 0f), metalMat);
            AddPart("BoltHandle", PrimitiveType.Cylinder, mount, new Vector3(0.032f, 0.015f, -0.02f), new Vector3(0.014f, 0.034f, 0.014f), new Vector3(0f, 0f, 75f), metalMat);
            // 长枪管与箍环、准星
            AddPart("Barrel", PrimitiveType.Cylinder, mount, new Vector3(0f, 0.022f, 0.18f + barrelLen * 0.42f), new Vector3(0.020f, barrelLen * 0.5f, 0.020f), new Vector3(90f, 0f, 0f), metalMat);
            AddPart("BarrelBand", PrimitiveType.Cube, mount, new Vector3(0f, 0.008f, 0.36f * lenScale), new Vector3(0.042f, 0.058f, 0.028f), Vector3.zero, metalMat);
            AddPart("FrontSight", PrimitiveType.Cube, mount, new Vector3(0f, 0.040f, 0.18f + barrelLen * 0.86f), new Vector3(0.012f, 0.030f, 0.020f), Vector3.zero, metalMat);

            // 紧贴枪管下缘安装的发蓝钢刺刀（绝不悬空发白！）
            float bayoLen = isLongType38 ? 0.38f : 0.25f;
            float muzzleZ = 0.18f + barrelLen * 0.90f;
            AddPart("BayonetLug", PrimitiveType.Cube, mount, new Vector3(0f, 0.002f, muzzleZ - 0.04f), new Vector3(0.022f, 0.036f, 0.09f), Vector3.zero, metalMat);
            AddPart("BayonetBlade", PrimitiveType.Cube, mount, new Vector3(0f, 0.000f, muzzleZ + bayoLen * 0.5f), new Vector3(0.010f, 0.022f, bayoLen), Vector3.zero, bladeMat);
        }

        public static void BuildHistoricalLmg(Transform mount, Material woodMat, Material metalMat, bool isType96Curved)
        {
            // 国军 ZB-26 捷克式（散热片枪管 + 顶部直插 20 发方弹匣 + 两脚架） vs 日军九六式（顶部弯月 30 发弹匣 + 提把）
            AddPart("LmgStock", PrimitiveType.Cube, mount, new Vector3(0f, -0.028f, -0.22f), new Vector3(0.048f, 0.105f, 0.30f), new Vector3(8f, 0f, 0f), woodMat);
            AddPart("LmgReceiver", PrimitiveType.Cube, mount, new Vector3(0f, 0.014f, 0.08f), new Vector3(0.062f, 0.086f, 0.36f), Vector3.zero, metalMat);
            AddPart("LmgGrip", PrimitiveType.Cube, mount, new Vector3(0f, -0.068f, -0.04f), new Vector3(0.036f, 0.10f, 0.048f), new Vector3(-18f, 0f, 0f), woodMat);
            // 粗壮散热片枪管 + 喇叭口消焰器
            AddPart("LmgFinnedBarrel", PrimitiveType.Cylinder, mount, new Vector3(0f, 0.022f, 0.44f), new Vector3(0.040f, 0.24f, 0.040f), new Vector3(90f, 0f, 0f), metalMat);
            AddPart("LmgMuzzleCone", PrimitiveType.Cylinder, mount, new Vector3(0f, 0.022f, 0.72f), new Vector3(0.034f, 0.055f, 0.034f), new Vector3(90f, 0f, 0f), metalMat);
            // 标志性顶部弹匣（ZB-26 直匣 / 九六式弯匣）
            if (!isType96Curved)
            {
                AddPart("ZB26_TopMag", PrimitiveType.Cube, mount, new Vector3(0f, 0.155f, 0.13f), new Vector3(0.034f, 0.23f, 0.072f), new Vector3(4f, 0f, 0f), metalMat);
            }
            else
            {
                AddPart("T96_TopMagBase", PrimitiveType.Cube, mount, new Vector3(0f, 0.135f, 0.13f), new Vector3(0.034f, 0.15f, 0.068f), new Vector3(-6f, 0f, 0f), metalMat);
                AddPart("T96_TopMagCurve", PrimitiveType.Cube, mount, new Vector3(0f, 0.235f, 0.165f), new Vector3(0.032f, 0.13f, 0.066f), new Vector3(22f, 0f, 0f), metalMat);
            }
            // 提把与前伸两脚架
            AddPart("CarryHandle", PrimitiveType.Cube, mount, new Vector3(0.046f, 0.075f, 0.26f), new Vector3(0.018f, 0.065f, 0.11f), new Vector3(0f, 0f, -25f), woodMat);
            AddPart("BipodL", PrimitiveType.Cylinder, mount, new Vector3(-0.075f, -0.11f, 0.56f), new Vector3(0.014f, 0.15f, 0.014f), new Vector3(12f, 0f, -24f), metalMat);
            AddPart("BipodR", PrimitiveType.Cylinder, mount, new Vector3(0.075f, -0.11f, 0.56f), new Vector3(0.014f, 0.15f, 0.014f), new Vector3(12f, 0f, 24f), metalMat);
        }

        public static void BuildC96MauserPistol(Transform mount, Material woodMat, Material metalMat)
        {
            // 驳壳枪（盒子炮）：扳机前方标志性方形弹仓 + 细长枪管 + 圆木扫帚柄
            AddPart("C96_Frame", PrimitiveType.Cube, mount, new Vector3(0f, 0.025f, 0.07f), new Vector3(0.032f, 0.056f, 0.16f), Vector3.zero, metalMat);
            AddPart("C96_FrontMag", PrimitiveType.Cube, mount, new Vector3(0f, -0.022f, 0.105f), new Vector3(0.030f, 0.088f, 0.052f), Vector3.zero, metalMat);
            AddPart("C96_Barrel", PrimitiveType.Cylinder, mount, new Vector3(0f, 0.034f, 0.21f), new Vector3(0.018f, 0.085f, 0.018f), new Vector3(90f, 0f, 0f), metalMat);
            AddPart("C96_BroomGrip", PrimitiveType.Cylinder, mount, new Vector3(0f, -0.048f, -0.015f), new Vector3(0.034f, 0.062f, 0.040f), new Vector3(-22f, 0f, 0f), woodMat);
        }

        public static void BuildGuntoKatana(Transform handMount, Material bladeMat, Material brassMat, Material darkLeatherMat)
        {
            // 日军分队长九八式指挥刀（斜向前上方举持，绝不呆板垂地！）
            var katana = new GameObject("IJA_GuntoKatana");
            katana.transform.SetParent(handMount, false);
            katana.transform.localPosition = new Vector3(0f, 0.01f, 0.04f);
            katana.transform.localRotation = Quaternion.Euler(48f, -12f, 8f);

            AddPart("Tsuka", PrimitiveType.Cylinder, katana.transform, new Vector3(0f, -0.10f, 0f), new Vector3(0.028f, 0.115f, 0.036f), Vector3.zero, darkLeatherMat);
            AddPart("BrassTsuba", PrimitiveType.Cylinder, katana.transform, new Vector3(0f, 0.015f, 0f), new Vector3(0.072f, 0.008f, 0.058f), Vector3.zero, brassMat);
            AddPart("BladeLower", PrimitiveType.Cube, katana.transform, new Vector3(0f, 0.24f, 0.005f), new Vector3(0.010f, 0.44f, 0.030f), new Vector3(3f, 0f, 0f), bladeMat);
            AddPart("BladeUpper", PrimitiveType.Cube, katana.transform, new Vector3(0f, 0.62f, 0.038f), new Vector3(0.008f, 0.36f, 0.024f), new Vector3(9f, 0f, 0f), bladeMat);
        }

        // ==================== 按 1938 蓝图从零建模日军九五式轻战车（Ha-Go） ====================

        public static void BuildTrueType95HaGoTank(
            Transform root, Material camoArmorMat, Material trackMat, Material gunMetalMat, Material exhaustMat, Material brassMat)
        {
            // 1938 日军九五式轻战车实尺比例：长 4.30m × 宽 2.07m × 高 2.28m（彻底告别套壳意大利坦克！）
            // 1. 下车体装甲底盘与首下斜甲
            AddPart("LowerHull", PrimitiveType.Cube, root, new Vector3(0f, 0.64f, 0.0f), new Vector3(1.24f, 0.56f, 3.82f), Vector3.zero, camoArmorMat);
            AddPart("GlacisFront", PrimitiveType.Cube, root, new Vector3(0f, 0.72f, 1.98f), new Vector3(1.24f, 0.52f, 0.48f), new Vector3(34f, 0f, 0f), camoArmorMat);
            AddPart("RearPlate", PrimitiveType.Cube, root, new Vector3(0f, 0.72f, -1.96f), new Vector3(1.24f, 0.52f, 0.44f), new Vector3(-26f, 0f, 0f), camoArmorMat);

            // 2. 九五式标志性非对称战斗室：左侧突出驾驶员瞭望窗 + 右侧球形 7.7mm 车体航向机枪鼓包！
            AddPart("Superstructure", PrimitiveType.Cube, root, new Vector3(0f, 1.12f, 0.12f), new Vector3(1.42f, 0.46f, 2.35f), Vector3.zero, camoArmorMat);
            AddPart("DriverHoodL", PrimitiveType.Cube, root, new Vector3(-0.34f, 1.16f, 1.38f), new Vector3(0.56f, 0.38f, 0.55f), new Vector3(12f, 0f, 0f), camoArmorMat);
            AddPart("DriverVisorSlit", PrimitiveType.Cube, root, new Vector3(-0.34f, 1.22f, 1.66f), new Vector3(0.32f, 0.07f, 0.05f), Vector3.zero, trackMat);
            AddPart("BowMgBulgeR", PrimitiveType.Sphere, root, new Vector3(0.38f, 1.14f, 1.36f), new Vector3(0.46f, 0.36f, 0.48f), Vector3.zero, camoArmorMat);
            AddPart("BowMgBarrel", PrimitiveType.Cylinder, root, new Vector3(0.38f, 1.14f, 1.72f), new Vector3(0.05f, 0.24f, 0.05f), new Vector3(90f, 0f, 0f), gunMetalMat);
            // 后部散热百叶发动机舱（略低于战斗室）
            AddPart("EngineDeck", PrimitiveType.Cube, root, new Vector3(0f, 1.00f, -1.32f), new Vector3(1.36f, 0.30f, 1.12f), new Vector3(-8f, 0f, 0f), camoArmorMat);
            AddPart("EngineLouvers", PrimitiveType.Cube, root, new Vector3(0f, 1.16f, -1.34f), new Vector3(0.95f, 0.05f, 0.68f), new Vector3(-8f, 0f, 0f), trackMat);

            // 3. 左右翼子板 + 右侧标志性装甲隔热罩圆筒排气管 + 车灯
            AddPart("FenderL", PrimitiveType.Cube, root, new Vector3(-0.84f, 0.92f, 0.05f), new Vector3(0.38f, 0.06f, 4.05f), Vector3.zero, camoArmorMat);
            AddPart("FenderR", PrimitiveType.Cube, root, new Vector3(0.84f, 0.92f, 0.05f), new Vector3(0.38f, 0.06f, 4.05f), Vector3.zero, camoArmorMat);
            AddPart("ExhaustMufflerR", PrimitiveType.Cylinder, root, new Vector3(0.86f, 1.10f, -0.78f), new Vector3(0.22f, 0.64f, 0.22f), new Vector3(90f, 0f, 0f), exhaustMat);
            AddPart("Headlamp", PrimitiveType.Cylinder, root, new Vector3(-0.12f, 1.02f, 1.88f), new Vector3(0.14f, 0.12f, 0.14f), new Vector3(90f, 0f, 0f), brassMat);

            // 4. 九五式标志性圆锥倾斜炮塔（轻微左偏）+ 37mm 九四式战车炮 + 炮塔右后方自卫机枪 + 车长指挥塔！
            var turret = new GameObject("Turret_Type95");
            turret.transform.SetParent(root, false);
            turret.transform.localPosition = new Vector3(-0.08f, 1.35f, 0.26f);

            var turretMesh = AssetDatabase.LoadAssetAtPath<Mesh>(Type95TurretMeshPath);
            var turretGo = new GameObject("ConicalTurretHull");
            turretGo.transform.SetParent(turret.transform, false);
            turretGo.AddComponent<MeshFilter>().sharedMesh = turretMesh;
            turretGo.AddComponent<MeshRenderer>().sharedMaterial = camoArmorMat;

            AddPart("GunMantlet", PrimitiveType.Cube, turret.transform, new Vector3(0f, 0.34f, 0.60f), new Vector3(0.36f, 0.28f, 0.24f), Vector3.zero, camoArmorMat);
            AddPart("Type94_37mmGun", PrimitiveType.Cylinder, turret.transform, new Vector3(0f, 0.35f, 1.24f), new Vector3(0.082f, 0.68f, 0.082f), new Vector3(90f, 0f, 0f), gunMetalMat);
            AddPart("RecoilSleeve", PrimitiveType.Cylinder, turret.transform, new Vector3(0f, 0.35f, 0.80f), new Vector3(0.135f, 0.24f, 0.135f), new Vector3(90f, 0f, 0f), camoArmorMat);
            // 九五式独有：炮塔右后方球形机枪！
            AddPart("RearTurretMgMount", PrimitiveType.Sphere, turret.transform, new Vector3(0.38f, 0.34f, -0.44f), new Vector3(0.24f, 0.22f, 0.24f), Vector3.zero, camoArmorMat);
            AddPart("RearTurretMg", PrimitiveType.Cylinder, turret.transform, new Vector3(0.56f, 0.34f, -0.64f), new Vector3(0.042f, 0.22f, 0.042f), new Vector3(90f, 138f, 0f), gunMetalMat);
            // 车长指挥塔与顶盖
            AddPart("CommanderCupola", PrimitiveType.Cylinder, turret.transform, new Vector3(0f, 0.78f, -0.05f), new Vector3(0.54f, 0.16f, 0.54f), Vector3.zero, camoArmorMat);
            AddPart("CupolaHatch", PrimitiveType.Cylinder, turret.transform, new Vector3(0f, 0.94f, -0.05f), new Vector3(0.48f, 0.04f, 0.48f), Vector3.zero, gunMetalMat);

            // 5. 完整日式摇臂式四对负重轮 + 主动轮 + 诱导轮 + 托带轮 + 金属履带总成！
            for (int side = -1; side <= 1; side += 2)
            {
                float sx = side * 0.82f;
                // 前主动轮、后诱导轮（外侧加迷彩金属轮毂盖，让机械结构清晰可见！）
                AddPart($"DriveSprocket_{side}", PrimitiveType.Cylinder, root, new Vector3(sx, 0.56f, 1.72f), new Vector3(0.56f, 0.17f, 0.56f), new Vector3(0f, 0f, 90f), gunMetalMat);
                AddPart($"DriveHub_{side}", PrimitiveType.Cylinder, root, new Vector3(sx + side * 0.10f, 0.56f, 1.72f), new Vector3(0.32f, 0.08f, 0.32f), new Vector3(0f, 0f, 90f), camoArmorMat);
                AddPart($"IdlerWheel_{side}", PrimitiveType.Cylinder, root, new Vector3(sx, 0.54f, -1.72f), new Vector3(0.52f, 0.17f, 0.52f), new Vector3(0f, 0f, 90f), gunMetalMat);
                AddPart($"IdlerHub_{side}", PrimitiveType.Cylinder, root, new Vector3(sx + side * 0.10f, 0.54f, -1.72f), new Vector3(0.30f, 0.08f, 0.30f), new Vector3(0f, 0f, 90f), camoArmorMat);
                // 四对负重轮（每侧 4 个橡胶轮缘负重轮 + 凸起金属轮毂！）
                float[] wheelZs = { 1.02f, 0.44f, -0.44f, -1.02f };
                for (int w = 0; w < 4; w++)
                {
                    AddPart($"RoadWheel_{side}_{w}", PrimitiveType.Cylinder, root, new Vector3(sx, 0.30f, wheelZs[w]), new Vector3(0.46f, 0.18f, 0.46f), new Vector3(0f, 0f, 90f), trackMat);
                    AddPart($"WheelHub_{side}_{w}", PrimitiveType.Cylinder, root, new Vector3(sx + side * 0.10f, 0.30f, wheelZs[w]), new Vector3(0.28f, 0.08f, 0.28f), new Vector3(0f, 0f, 90f), camoArmorMat);
                }
                // 两组经典日式纵置弹簧悬架筒 + 两个托带轮
                AddPart($"BogieSpringF_{side}", PrimitiveType.Cylinder, root, new Vector3(sx - side * 0.08f, 0.52f, 0.73f), new Vector3(0.16f, 0.42f, 0.16f), new Vector3(90f, 0f, 0f), camoArmorMat);
                AddPart($"BogieSpringR_{side}", PrimitiveType.Cylinder, root, new Vector3(sx - side * 0.08f, 0.52f, -0.73f), new Vector3(0.16f, 0.42f, 0.16f), new Vector3(90f, 0f, 0f), camoArmorMat);
                AddPart($"ReturnRollerF_{side}", PrimitiveType.Cylinder, root, new Vector3(sx, 0.76f, 0.72f), new Vector3(0.20f, 0.15f, 0.20f), new Vector3(0f, 0f, 90f), gunMetalMat);
                AddPart($"ReturnRollerR_{side}", PrimitiveType.Cylinder, root, new Vector3(sx, 0.76f, -0.72f), new Vector3(0.20f, 0.15f, 0.20f), new Vector3(0f, 0f, 90f), gunMetalMat);

                // 上下与前后包覆式钢铁履带环（带履带齿纹，厚重扎实接地！）
                AddPart($"TrackBottom_{side}", PrimitiveType.Cube, root, new Vector3(sx, 0.055f, 0f), new Vector3(0.32f, 0.11f, 3.05f), Vector3.zero, trackMat);
                AddPart($"TrackTop_{side}", PrimitiveType.Cube, root, new Vector3(sx, 0.86f, 0f), new Vector3(0.32f, 0.09f, 3.45f), Vector3.zero, trackMat);
                AddPart($"TrackFrontSlope_{side}", PrimitiveType.Cube, root, new Vector3(sx, 0.34f, 1.78f), new Vector3(0.32f, 0.09f, 0.66f), new Vector3(-52f, 0f, 0f), trackMat);
                AddPart($"TrackRearSlope_{side}", PrimitiveType.Cube, root, new Vector3(sx, 0.34f, -1.78f), new Vector3(0.32f, 0.09f, 0.66f), new Vector3(52f, 0f, 0f), trackMat);
            }
        }

        private static Mesh BuildConicalTurretMesh()
        {
            var mb = new MeshBuilder();
            int segs = 16;
            var bot = new Vector3[segs];
            var top = new Vector3[segs];
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float s = Mathf.Sin(a), c = Mathf.Cos(a);
                // 九五式炮塔呈微椭圆形圆锥（后部略长以容纳后置机枪）
                float rzBot = c < 0f ? 0.68f : 0.60f;
                float rzTop = c < 0f ? 0.52f : 0.45f;
                bot[i] = new Vector3(s * 0.58f, 0f, c * rzBot);
                top[i] = new Vector3(s * 0.44f, 0.68f, c * rzTop);
            }
            mb.AddRingStrip(bot, top, doubleSided: true);
            mb.AddCapFan(top, new Vector3(0f, 0.72f, -0.02f), flip: true);
            mb.AddCapFan(top, new Vector3(0f, 0.72f, -0.02f), flip: false);
            return mb.Build("Mesh_Type95_ConicalTurret");
        }

        // ==================== 底层网格工具与通用构建器 ====================

        private static void AddStickGrenade(Transform parent, Vector3 localPos, Vector3 localEuler, Material metalMat, Material woodMat)
        {
            var g = new GameObject("StickGrenade");
            g.transform.SetParent(parent, false);
            g.transform.localPosition = localPos;
            g.transform.localRotation = Quaternion.Euler(localEuler);
            AddPart("Head", PrimitiveType.Cylinder, g.transform, new Vector3(0f, 0.07f, 0f), new Vector3(0.056f, 0.044f, 0.056f), Vector3.zero, metalMat);
            AddPart("Handle", PrimitiveType.Cylinder, g.transform, new Vector3(0f, -0.05f, 0f), new Vector3(0.026f, 0.088f, 0.026f), Vector3.zero, woodMat);
        }

        private static GameObject AddPart(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Mesh BuildLatheHelmet(string name, int radialSegs, int vertSegs, Func<float, float, Vector3> eval)
        {
            var mb = new MeshBuilder();
            var grid = new Vector3[(vertSegs + 1) * (radialSegs + 1)];
            for (int r = 0; r <= vertSegs; r++)
            {
                float v = r / (float)vertSegs;
                for (int c = 0; c <= radialSegs; c++)
                {
                    float u = c / (float)radialSegs;
                    grid[r * (radialSegs + 1) + c] = eval(u, v);
                }
            }
            mb.AddDoubleSidedGrid(grid, vertSegs, radialSegs);
            return mb.Build(name);
        }

        private static void SaveMeshAsset(Mesh mesh, string path)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
        }

        private sealed class MeshBuilder
        {
            private readonly List<Vector3> _verts = new List<Vector3>();
            private readonly List<Vector2> _uvs = new List<Vector2>();
            private readonly List<int> _tris = new List<int>();

            public void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int i = _verts.Count;
                _verts.Add(a); _verts.Add(b); _verts.Add(c);
                _uvs.Add(new Vector2(0f, 0f)); _uvs.Add(new Vector2(1f, 0f)); _uvs.Add(new Vector2(0.5f, 1f));
                _tris.Add(i); _tris.Add(i + 1); _tris.Add(i + 2);
            }

            public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int i = _verts.Count;
                _verts.Add(a); _verts.Add(b); _verts.Add(c); _verts.Add(d);
                _uvs.Add(new Vector2(0f, 0f)); _uvs.Add(new Vector2(0f, 1f));
                _uvs.Add(new Vector2(1f, 1f)); _uvs.Add(new Vector2(1f, 0f));
                _tris.Add(i); _tris.Add(i + 1); _tris.Add(i + 2);
                _tris.Add(i); _tris.Add(i + 2); _tris.Add(i + 3);
            }

            public void AddRingStrip(Vector3[] r0, Vector3[] r1, bool doubleSided = false)
            {
                int n = r0.Length;
                int baseIdx = _verts.Count;
                for (int i = 0; i <= n; i++)
                {
                    int k = i % n;
                    float u = i / (float)n;
                    _verts.Add(r0[k]); _uvs.Add(new Vector2(u, 0f));
                    _verts.Add(r1[k]); _uvs.Add(new Vector2(u, 1f));
                }
                for (int i = 0; i < n; i++)
                {
                    int i0 = baseIdx + i * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    int i3 = i0 + 3;
                    _tris.Add(i0); _tris.Add(i2); _tris.Add(i3);
                    _tris.Add(i0); _tris.Add(i3); _tris.Add(i1);
                }
                if (doubleSided)
                {
                    int b2 = _verts.Count;
                    for (int i = 0; i <= n; i++)
                    {
                        int k = i % n;
                        float u = i / (float)n;
                        _verts.Add(r0[k]); _uvs.Add(new Vector2(u, 0f));
                        _verts.Add(r1[k]); _uvs.Add(new Vector2(u, 1f));
                    }
                    for (int i = 0; i < n; i++)
                    {
                        int i0 = b2 + i * 2;
                        int i1 = i0 + 1;
                        int i2 = i0 + 2;
                        int i3 = i0 + 3;
                        _tris.Add(i0); _tris.Add(i1); _tris.Add(i3);
                        _tris.Add(i0); _tris.Add(i3); _tris.Add(i2);
                    }
                }
            }

            public void AddCapFan(Vector3[] ring, Vector3 center, bool flip)
            {
                int n = ring.Length;
                int cIdx = _verts.Count;
                _verts.Add(center); _uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < n; i++)
                {
                    _verts.Add(ring[i]);
                    float a = (i / (float)n) * Mathf.PI * 2f;
                    _uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < n; i++)
                {
                    int next = (i + 1) % n;
                    if (!flip) { _tris.Add(cIdx); _tris.Add(cIdx + 1 + next); _tris.Add(cIdx + 1 + i); }
                    else { _tris.Add(cIdx); _tris.Add(cIdx + 1 + i); _tris.Add(cIdx + 1 + next); }
                }
            }

            public void AddDoubleSidedGrid(Vector3[] grid, int rows, int cols)
            {
                int stride = cols + 1;
                // 正面
                int fBase = _verts.Count;
                for (int r = 0; r <= rows; r++)
                    for (int c = 0; c <= cols; c++)
                    {
                        _verts.Add(grid[r * stride + c]);
                        _uvs.Add(new Vector2(c / (float)cols, r / (float)rows));
                    }
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        int i0 = fBase + r * stride + c;
                        int i1 = i0 + 1;
                        int i2 = i0 + stride;
                        int i3 = i2 + 1;
                        _tris.Add(i0); _tris.Add(i2); _tris.Add(i3);
                        _tris.Add(i0); _tris.Add(i3); _tris.Add(i1);
                    }
                // 背面（薄盔沿/垂布/帽檐双面可见）
                int bBase = _verts.Count;
                for (int r = 0; r <= rows; r++)
                    for (int c = 0; c <= cols; c++)
                    {
                        _verts.Add(grid[r * stride + c]);
                        _uvs.Add(new Vector2(c / (float)cols, r / (float)rows));
                    }
                for (int r = 0; r < rows; r++)
                    for (int c = 0; c < cols; c++)
                    {
                        int i0 = bBase + r * stride + c;
                        int i1 = i0 + 1;
                        int i2 = i0 + stride;
                        int i3 = i2 + 1;
                        _tris.Add(i0); _tris.Add(i3); _tris.Add(i2);
                        _tris.Add(i0); _tris.Add(i1); _tris.Add(i3);
                    }
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                m.SetVertices(_verts);
                m.SetUVs(0, _uvs);
                m.SetTriangles(_tris, 0);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }
    }
}
