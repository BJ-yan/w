using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using W.Core;

namespace W.Presentation
{
    /// <summary>
    /// 写实战场视觉反馈层（参考《英雄连3》特效层次）：
    /// 曳光弹轨迹、枪口焰、多层体积硝烟云、炽热核心闪光、抛飞碎砖泥块、跳弹火花、持久 URP 弹坑贴花与地面指令环。
    /// </summary>
    public class BattleVfxManager : MonoBehaviour
    {
        private struct TimedBeam
        {
            public Transform Transform;
            public float Remaining;
            public float Duration;
        }

        private struct TimedRing
        {
            public Transform Transform;
            public float Remaining;
            public float Duration;
            public float StartScale;
            public float EndScale;
        }

        [SerializeField] private BattlefieldVisualLibrary _visualLibrary;

        private readonly List<TimedBeam> _beams = new List<TimedBeam>();
        private readonly List<TimedRing> _rings = new List<TimedRing>();
        private readonly Queue<GameObject> _dynamicCraters = new Queue<GameObject>();
        private const int MaxDynamicCraters = 24;

        private Material _tracerMat;
        private Material _mortarArcMat;
        private Material _orderMoveMat;
        private Material _orderAttackMat;
        private Material _debrisMat;
        private Material _sparkMat;
        private Material _muzzleFlashMat;
        private Material _smokeBillboardMat;
        private Mesh _craterDiscMesh;
        private Material _craterDiscMat;

        public void ConfigureVisualLibrary(BattlefieldVisualLibrary library)
        {
            if (library != null)
            {
                _visualLibrary = library;
                if (_visualLibrary.BattleSmokeMaterial != null)
                {
                    _smokeBillboardMat = _visualLibrary.BattleSmokeMaterial;
                }
                if (_visualLibrary.CraterDiscMesh != null)
                {
                    _craterDiscMesh = _visualLibrary.CraterDiscMesh;
                }
                if (_visualLibrary.CraterDiscMaterial != null)
                {
                    _craterDiscMat = _visualLibrary.CraterDiscMaterial;
                }
            }
        }

        private void Awake()
        {
            _tracerMat = BattlefieldMaterials.GetSolidUnlit("VfxTracer", new Color(1.0f, 0.78f, 0.32f, 1f));
            _mortarArcMat = BattlefieldMaterials.GetSolidUnlit("VfxMortar", new Color(1.0f, 0.56f, 0.16f, 1f));
            _orderMoveMat = BattlefieldMaterials.GetSolidUnlit("VfxOrderMove", BattlefieldPalette.CoverHeavyGreen);
            _orderAttackMat = BattlefieldMaterials.GetSolidUnlit("VfxOrderAttack", BattlefieldPalette.PinnedDangerRed);
            _debrisMat = BattlefieldMaterials.GetSolidLit("VfxDebris", new Color(0.24f, 0.21f, 0.18f, 1f), 0.1f, 0f);
            _sparkMat = BattlefieldMaterials.GetSolidUnlit("VfxSpark", new Color(1.0f, 0.88f, 0.48f, 1f));
            _muzzleFlashMat = BattlefieldMaterials.GetSolidUnlit("VfxMuzzleFlash", new Color(1.0f, 0.72f, 0.26f, 1f));

            if (_visualLibrary != null)
            {
                ConfigureVisualLibrary(_visualLibrary);
            }
        }

        public void SpawnTracer(Vector3 from, Vector3 to, bool isHeavyShell)
        {
            Vector3 diff = to - from;
            float dist = diff.magnitude;
            if (dist < 0.2f) return;

            // 1. 枪口/炮口瞬时火光与小股硝烟
            SpawnMuzzleFlash(from, diff.normalized, isHeavyShell);

            // 2. 高速曳光弹道
            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = "TracerBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.transform.position = (from + to) * 0.5f;
            beam.transform.rotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
            float thickness = isHeavyShell ? 0.14f : 0.055f;
            beam.transform.localScale = new Vector3(thickness, thickness, dist);
            var mr = beam.GetComponent<MeshRenderer>();
            mr.sharedMaterial = isHeavyShell ? _mortarArcMat : _tracerMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _beams.Add(new TimedBeam
            {
                Transform = beam.transform,
                Remaining = isHeavyShell ? 0.20f : 0.095f,
                Duration = isHeavyShell ? 0.20f : 0.095f
            });
        }

        private void SpawnMuzzleFlash(Vector3 pos, Vector3 dir, bool isHeavy)
        {
            var flash = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            flash.name = "MuzzleFlash";
            Destroy(flash.GetComponent<Collider>());
            flash.transform.SetParent(transform, false);
            flash.transform.position = pos + dir * (isHeavy ? 0.25f : 0.12f);
            float size = isHeavy ? 0.52f : 0.20f;
            flash.transform.localScale = new Vector3(size, size, size * 1.6f);
            flash.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);
            var mr = flash.GetComponent<MeshRenderer>();
            mr.sharedMaterial = _muzzleFlashMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _beams.Add(new TimedBeam
            {
                Transform = flash.transform,
                Remaining = isHeavy ? 0.10f : 0.055f,
                Duration = isHeavy ? 0.10f : 0.055f
            });

            // 重炮开火附带炮口白烟团
            if (isHeavy && _smokeBillboardMat != null)
            {
                SpawnSmokePlume(pos + dir * 0.4f, 1.4f, 6, new Color(0.75f, 0.72f, 0.66f, 0.65f), 1.4f);
            }
        }

        public void SpawnExplosion(Vector3 pos, float radius)
        {
            // 1. 瞬时冲击波地面警示环
            SpawnOrderRing(pos, true, Mathf.Max(1.8f, radius));

            // 2. 落地持久化 URP 弹坑贴花（战火真正改造台儿庄街道）
            SpawnBattleCraterDecal(pos, Mathf.Clamp(radius * 0.95f, 2.2f, 5.2f));

            // 3. 写实多层体积硝烟云（火光核心 + 翻滚黑灰烟柱）
            if (_smokeBillboardMat != null)
            {
                // 炽热橙黄火球核心（短寿命高爆发）
                SpawnSmokePlume(
                    pos + Vector3.up * 0.45f,
                    Mathf.Max(1.6f, radius * 0.72f),
                    8,
                    new Color(1.0f, 0.52f, 0.16f, 0.92f),
                    0.55f);

                // 厚重翻滚的灰黑战壕烟柱（长寿命上升扩散）
                SpawnSmokePlume(
                    pos + Vector3.up * 0.55f,
                    Mathf.Max(2.4f, radius * 1.15f),
                    14,
                    new Color(0.28f, 0.26f, 0.24f, 0.82f),
                    2.6f);
            }

            // 4. 抛飞的碎砖与泥块弹片
            var go = new GameObject("ExplosionDebris");
            go.transform.SetParent(transform, false);
            go.transform.position = pos + Vector3.up * 0.30f;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.75f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4.5f, 11.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.12f, 0.30f);
            main.startRotation3D = true;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.32f, 0.28f, 0.24f, 1f),
                new Color(0.18f, 0.16f, 0.14f, 1f));
            main.gravityModifier = 1.65f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp((int)(radius * 6), 14, 34)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 36f;
            shape.radius = Mathf.Max(0.3f, radius * 0.22f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _debrisMat;
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.mesh = GetCachedCubeMesh();
            ps.Play();
        }

        private void SpawnSmokePlume(Vector3 pos, float maxSize, int count, Color tint, float lifetime)
        {
            var go = new GameObject("SmokePlume");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = lifetime;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.75f, lifetime * 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(maxSize * 0.45f, maxSize * 0.85f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = tint;
            main.gravityModifier = -0.14f; // 烟柱轻缓上升
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = Mathf.Max(0.25f, maxSize * 0.25f);

            var sizeOverLife = ps.sizeOverLifetime;
            sizeOverLife.enabled = true;
            sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
                new Keyframe(0f, 0.55f),
                new Keyframe(0.3f, 1.15f),
                new Keyframe(1f, 1.85f)));

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.52f, 0.50f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.95f, 0.12f), new GradientAlphaKey(0.55f, 0.65f), new GradientAlphaKey(0f, 1f) });
            colOverLife.color = grad;

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _smokeBillboardMat;
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            ps.Play();
        }

        private void SpawnBattleCraterDecal(Vector3 pos, float diameter)
        {
            if (_craterDiscMesh == null || _craterDiscMat == null) return;

            // 使用纯圆形径向羽化 Mesh 弹坑，从几何上彻底杜绝方形/菱形贴花边缘
            var craterGo = new GameObject("DynamicShellCrater");
            craterGo.transform.SetParent(transform, false);
            craterGo.transform.position = new Vector3(pos.x, 0.052f, pos.z);
            craterGo.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            craterGo.transform.localScale = new Vector3(diameter, 1f, diameter);

            var mf = craterGo.AddComponent<MeshFilter>();
            mf.sharedMesh = _craterDiscMesh;
            var mr = craterGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _craterDiscMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _dynamicCraters.Enqueue(craterGo);
            while (_dynamicCraters.Count > MaxDynamicCraters)
            {
                var oldest = _dynamicCraters.Dequeue();
                if (oldest != null) Destroy(oldest);
            }
        }

        public void SpawnRicochetSparks(Vector3 pos)
        {
            var go = new GameObject("RicochetSpark");
            go.transform.SetParent(transform, false);
            go.transform.position = pos + Vector3.up * 1.1f;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.25f;
            main.loop = false;
            main.startLifetime = 0.28f;
            main.startSpeed = new ParticleSystem.MinMaxCurve(5f, 11f);
            main.startSize = 0.14f;
            main.startColor = new Color(1f, 0.88f, 0.45f, 1f);
            main.gravityModifier = 1.4f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 14) });

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _sparkMat;
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.mesh = GetCachedCubeMesh();
            ps.Play();
        }

        public void SpawnOrderRing(Vector3 pos, bool isAttackOrDanger, float endRadius = 2.6f)
        {
            var ring = new GameObject(isAttackOrDanger ? "AttackOrderRing" : "MoveOrderRing");
            ring.transform.SetParent(transform, false);
            ring.transform.position = new Vector3(pos.x, 0.08f, pos.z);
            ring.transform.localScale = new Vector3(0.5f, 1f, 0.5f);
            var mf = ring.AddComponent<MeshFilter>();
            mf.sharedMesh = BattlefieldMaterials.GetHollowRingMesh(0.84f, 36);
            var mr = ring.AddComponent<MeshRenderer>();
            mr.sharedMaterial = isAttackOrDanger ? _orderAttackMat : _orderMoveMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;

            _rings.Add(new TimedRing
            {
                Transform = ring.transform,
                Remaining = 0.45f,
                Duration = 0.45f,
                StartScale = 0.45f,
                EndScale = endRadius
            });
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            for (int i = _beams.Count - 1; i >= 0; i--)
            {
                var b = _beams[i];
                b.Remaining -= dt;
                if (b.Remaining <= 0f || b.Transform == null)
                {
                    if (b.Transform != null) Destroy(b.Transform.gameObject);
                    _beams.RemoveAt(i);
                }
                else
                {
                    float u = b.Remaining / b.Duration;
                    var s = b.Transform.localScale;
                    s.x *= Mathf.Lerp(0.85f, 1f, u);
                    s.y = s.x;
                    b.Transform.localScale = s;
                    _beams[i] = b;
                }
            }

            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                var r = _rings[i];
                r.Remaining -= dt;
                if (r.Remaining <= 0f || r.Transform == null)
                {
                    if (r.Transform != null) Destroy(r.Transform.gameObject);
                    _rings.RemoveAt(i);
                }
                else
                {
                    float t = 1f - (r.Remaining / r.Duration);
                    float scale = Mathf.Lerp(r.StartScale, r.EndScale, Ease.OutCubic(t));
                    r.Transform.localScale = new Vector3(scale, 1f, scale);
                    _rings[i] = r;
                }
            }
        }

        private static Mesh _cachedCube;

        private static Mesh GetCachedCubeMesh()
        {
            if (_cachedCube != null) return _cachedCube;
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _cachedCube = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            return _cachedCube;
        }
    }
}
