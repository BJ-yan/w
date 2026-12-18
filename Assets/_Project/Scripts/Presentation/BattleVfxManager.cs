using System.Collections.Generic;
using UnityEngine;
using W.Core;

namespace W.Presentation
{
    /// <summary>
    /// 战场视觉反馈层：曳光弹轨迹、炮击/集束手榴弹爆炸粒子、跳弹火花与战术右键地面指令环。
    /// 所有颜色严格取自 BattlefieldPalette，杜绝默认白球或杂色粒子。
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

        private readonly List<TimedBeam> _beams = new List<TimedBeam>();
        private readonly List<TimedRing> _rings = new List<TimedRing>();

        private Material _tracerMat;
        private Material _mortarArcMat;
        private Material _orderMoveMat;
        private Material _orderAttackMat;
        private Material _smokeMat;
        private Material _sparkMat;

        private void Awake()
        {
            _tracerMat = BattlefieldMaterials.GetSolidUnlit("VfxTracer", BattlefieldPalette.TracerAccent);
            _mortarArcMat = BattlefieldMaterials.GetSolidUnlit("VfxMortar", BattlefieldPalette.SelectionGold);
            _orderMoveMat = BattlefieldMaterials.GetSolidUnlit("VfxOrderMove", BattlefieldPalette.CoverHeavyGreen);
            _orderAttackMat = BattlefieldMaterials.GetSolidUnlit("VfxOrderAttack", BattlefieldPalette.PinnedDangerRed);
            _smokeMat = BattlefieldMaterials.GetSolidUnlit("VfxSmoke", BattlefieldPalette.TrenchEarth);
            _sparkMat = BattlefieldMaterials.GetSolidUnlit("VfxSpark", BattlefieldPalette.SelectionGold);
        }

        public void SpawnTracer(Vector3 from, Vector3 to, bool isHeavyShell)
        {
            Vector3 diff = to - from;
            float dist = diff.magnitude;
            if (dist < 0.2f) return;

            var beam = GameObject.CreatePrimitive(PrimitiveType.Cube);
            beam.name = "TracerBeam";
            Destroy(beam.GetComponent<Collider>());
            beam.transform.SetParent(transform, false);
            beam.transform.position = (from + to) * 0.5f;
            beam.transform.rotation = Quaternion.LookRotation(diff.normalized, Vector3.up);
            float thickness = isHeavyShell ? 0.16f : 0.075f;
            beam.transform.localScale = new Vector3(thickness, thickness, dist);
            beam.GetComponent<MeshRenderer>().sharedMaterial = isHeavyShell ? _mortarArcMat : _tracerMat;

            _beams.Add(new TimedBeam
            {
                Transform = beam.transform,
                Remaining = isHeavyShell ? 0.24f : 0.12f,
                Duration = isHeavyShell ? 0.24f : 0.12f
            });
        }

        public void SpawnExplosion(Vector3 pos, float radius)
        {
            // 冲击波环
            SpawnOrderRing(pos, true, Mathf.Max(1.8f, radius));

            // 炮火橙光与战壕泥烟粒子（全套色板着色，绝不使用默认白色粒子）
            var go = new GameObject("ExplosionBurst");
            go.transform.SetParent(transform, false);
            go.transform.position = pos + Vector3.up * 0.35f;

            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.duration = 0.6f;
            main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3.5f, 8.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 1.15f);
            main.startColor = new ParticleSystem.MinMaxGradient(BattlefieldPalette.TracerAccent, BattlefieldPalette.TrenchEarth);
            main.gravityModifier = 0.85f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp((int)(radius * 7), 16, 40)) });

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = Mathf.Max(0.4f, radius * 0.28f);

            var psr = go.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = _smokeMat;
            psr.renderMode = ParticleSystemRenderMode.Mesh;
            psr.mesh = GetCachedCubeMesh();
            ps.Play();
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
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
            main.startSize = 0.16f;
            main.startColor = BattlefieldPalette.SelectionGold;
            main.gravityModifier = 1.2f;
            main.stopAction = ParticleSystemStopAction.Destroy;

            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 10) });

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
