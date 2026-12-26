using System.Collections;
using System.Collections.Generic;
using Eternius.World;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Eternius.Gameplay
{
    /// <summary>
    /// Version-2 signature attacks for Levels 18 (Anubis: The Scales Fall),
    /// 19 (Vali: The Hammer Comes Down), and 20 (Raven: Feathers Wait).
    /// Only invoked when the boss is fighting in its styled cave room; levels 1-14 are untouched.
    /// </summary>
    internal static class EterniusBossAttacks
    {
        private static readonly Color AnubisViolet = new Color(0.627f, 0.361f, 1f);  // #a05cff
        private static readonly Color ValiRed = new Color(1f, 0.231f, 0.231f);       // #ff3b3b
        private static readonly Color ValiIce = new Color(0.76f, 0.92f, 1.15f);
        private static readonly Color RavenRed = new Color(1f, 0.251f, 0.345f);      // #ff4058

        private static Material MakeUnlit(Color col)
        {
            var kept = Resources.Load<Material>("ShaderKeep/unlit");
            var mat = kept != null ? new Material(kept) : new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            mat.SetColor("_BaseColor", col);
            return mat;
        }

        private static Material MakeTransparentUnlit(Color col)
        {
            var kept = Resources.Load<Material>("ShaderKeep/unlit_clear");
            Material mat;
            if (kept != null)
            {
                mat = new Material(kept);
            }
            else
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                if (mat.HasProperty("_Surface"))
                {
                    mat.SetFloat("_Surface", 1f);
                    mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                    mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                    mat.SetInt("_ZWrite", 0);
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                }
            }
            mat.SetColor("_BaseColor", col);
            return mat;
        }

        // =====================================================================
        // LEVEL 18: Anubis — The Scales Fall
        // One pan sinks over 2 s while that half of the floor glows violet (#a05cff),
        // then it blasts. Then the other half. Below half health, three blasts in a row.
        // Standing on the dividing line does not count as safe.
        // =====================================================================
        public static IEnumerator RunScalesFall(EterniusBoss boss, float dmgBase, List<GameObject> activeTelegraphs, System.Action onDone)
        {
            int blasts = boss.IsPhase2 ? 3 : 2;
            int side = Random.value < 0.5f ? -1 : 1; // -1 left (x <= 0), +1 right (x >= 0)
            float radius = EterniusCaveLevel.Active != null ? EterniusCaveLevel.Active.Radius : 30f;
            const float warnSec = 2.0f;
            const float lineHalfWidth = 0.75f; // standing on the centre line is never safe

            for (int b = 0; b < blasts; b++)
            {
                if (boss == null || !boss.IsAlive) break;

                EterniusCaveLevel.Active?.TipScales(side, warnSec);
                var overlay = BuildHalfOctagonTelegraph(side, radius, lineHalfWidth, out var overlayMat, out var borderMat);
                activeTelegraphs.Add(overlay);

                float t = 0f;
                while (t < warnSec)
                {
                    if (boss == null || !boss.IsAlive) break;
                    t += Time.deltaTime;
                    float u = Mathf.Clamp01(t / warnSec);
                    float pulse = 0.55f + 0.45f * Mathf.Sin(t * (u > 0.75f ? 18f : 7f));
                    float alpha = Mathf.Lerp(0.20f, 0.52f, u) * (0.75f + 0.25f * pulse);
                    if (overlayMat != null)
                        overlayMat.SetColor("_BaseColor", new Color(AnubisViolet.r * 1.4f, AnubisViolet.g * 1.4f, AnubisViolet.b * 1.4f, alpha));
                    if (borderMat != null)
                        borderMat.SetColor("_BaseColor", AnubisViolet * Mathf.Lerp(1.6f, 3.0f, u));
                    yield return null;
                }

                if (overlay != null)
                {
                    activeTelegraphs.Remove(overlay);
                    Object.Destroy(overlay);
                }
                if (overlayMat != null) Object.Destroy(overlayMat);
                if (borderMat != null) Object.Destroy(borderMat);

                if (boss == null || !boss.IsAlive) break;

                // Detonate across that half
                for (int k = -1; k <= 1; k++)
                {
                    var burstPos = new Vector3(side * (radius * 0.46f), 0.25f, k * (radius * 0.44f));
                    EterniusVFX.SpawnNovaBurst(burstPos, radius * 0.42f, AnubisViolet);
                }
                EterniusAudio.Instance?.PlayNova();

                var hero = EterniusHeroController.Instance;
                if (hero != null)
                {
                    float hx = hero.transform.position.x;
                    bool onLine = Mathf.Abs(hx) <= lineHalfWidth;
                    bool onSide = side < 0 ? hx <= lineHalfWidth : hx >= -lineHalfWidth;
                    if (onLine || onSide)
                        hero.ReceiveEnemyHit(dmgBase * 1.45f);
                }

                side = -side;
                if (b + 1 < blasts)
                    yield return new WaitForSeconds(0.55f);
            }

            EterniusCaveLevel.Active?.TipScales(0, 0.85f);
            onDone?.Invoke();
        }

        private static GameObject BuildHalfOctagonTelegraph(int side, float apothem, float lineOverlap, out Material fillMat, out Material edgeMat)
        {
            var root = new GameObject("ScalesHalfTelegraph");
            float s = side < 0 ? -1f : 1f;
            float xInner = -s * lineOverlap; // crosses the dividing line so standing on it looks clearly unsafe
            float xOuter = s * apothem;
            float sideHalf = apothem * Mathf.Tan(Mathf.PI / 8f); // ~12.43 m for apothem 30 m

            // Half-octagon polygon vertices (clockwise in XZ)
            var poly = new List<Vector3>
            {
                new Vector3(xInner, 0.08f, -apothem),
                new Vector3(s * sideHalf, 0.08f, -apothem),
                new Vector3(xOuter, 0.08f, -sideHalf),
                new Vector3(xOuter, 0.08f, sideHalf),
                new Vector3(s * sideHalf, 0.08f, apothem),
                new Vector3(xInner, 0.08f, apothem),
            };

            var verts = new List<Vector3>();
            var tris = new List<int>();
            var center = new Vector3((xInner + xOuter) * 0.5f, 0.08f, 0f);
            verts.Add(center);
            for (int i = 0; i < poly.Count; i++) verts.Add(poly[i]);
            for (int i = 0; i < poly.Count; i++)
            {
                int a = 1 + i;
                int b = 1 + (i + 1) % poly.Count;
                if (Vector3.Dot(Vector3.Cross(verts[a] - center, verts[b] - center), Vector3.up) >= 0f)
                { tris.Add(0); tris.Add(a); tris.Add(b); }
                else
                { tris.Add(0); tris.Add(b); tris.Add(a); }
            }

            var mesh = new Mesh { name = "HalfArenaMesh" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();

            fillMat = MakeTransparentUnlit(new Color(AnubisViolet.r * 1.4f, AnubisViolet.g * 1.4f, AnubisViolet.b * 1.4f, 0.25f));
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(root.transform, false);
            fillGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = fillGo.AddComponent<MeshRenderer>();
            mr.sharedMaterial = fillMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;

            // Bright crisp violet border strip along the dividing line so players see the exact safe boundary
            edgeMat = MakeUnlit(AnubisViolet * 2.0f);
            var lineBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(lineBar.GetComponent<Collider>());
            lineBar.transform.SetParent(root.transform, false);
            lineBar.transform.localPosition = new Vector3(xInner, 0.11f, 0f);
            lineBar.transform.localScale = new Vector3(0.32f, 0.03f, apothem * 2f);
            var lr = lineBar.GetComponent<MeshRenderer>();
            lr.sharedMaterial = edgeMat;
            lr.shadowCastingMode = ShadowCastingMode.Off;

            root.AddComponent<OwnedMeshCleanup>().Mesh = mesh;
            return root;
        }

        // =====================================================================
        // LEVEL 19: Vali — The Hammer Comes Down
        // Leaps and strikes three times, each at the hero's last position.
        // Each strike shows a red (#ff3b3b) 5 m circle (>= 1.5 s), then sends out
        // one ring of ice that is dodged by moving through its gap.
        // =====================================================================
        public static IEnumerator RunHammerComesDown(EterniusBoss boss, NavMeshAgent agent, EterniusMixamoAnim anim, float dmgBase, List<GameObject> activeTelegraphs, System.Action onDone)
        {
            const int strikes = 3;
            const float warnSec = 1.6f;
            const float slamRadius = 5.0f;
            float arenaR = EterniusCaveLevel.Active != null ? EterniusCaveLevel.Active.Radius - 2.5f : 29f;

            for (int s = 0; s < strikes; s++)
            {
                if (boss == null || !boss.IsAlive) break;
                var hero = EterniusHeroController.Instance;
                if (hero == null) break;

                Vector3 target = hero.transform.position;
                target.y = 0f;
                Vector2 flat = new Vector2(target.x, target.z);
                if (flat.magnitude > arenaR)
                {
                    flat = flat.normalized * arenaR;
                    target = new Vector3(flat.x, 0f, flat.y);
                }
                if (Physics.Raycast(target + Vector3.up * 12f, Vector3.down, out var gHit, 30f, ~0, QueryTriggerInteraction.Ignore))
                    target.y = gHit.point.y;

                var circle = BuildRedCircleTelegraph(target, slamRadius, out var fillDisc, out var ringMat, out var fillMat);
                activeTelegraphs.Add(circle);

                Vector3 startPos = boss.transform.position;
                bool agentWasEnabled = agent != null && agent.enabled;
                if (agentWasEnabled && agent.isOnNavMesh) agent.isStopped = true;

                float t = 0f;
                bool jumped = false;
                while (t < warnSec)
                {
                    if (boss == null || !boss.IsAlive) break;
                    t += Time.deltaTime;
                    float u = Mathf.Clamp01(t / warnSec);

                    if (fillDisc != null)
                    {
                        float d = Mathf.Lerp(0.5f, slamRadius * 2f, u);
                        fillDisc.localScale = new Vector3(d, 0.03f, d);
                    }
                    if (ringMat != null)
                        ringMat.SetColor("_BaseColor", ValiRed * Mathf.Lerp(1.6f, 3.0f, u));
                    if (fillMat != null)
                        fillMat.SetColor("_BaseColor", new Color(ValiRed.r * 1.4f, ValiRed.g * 1.2f, ValiRed.b * 1.2f, Mathf.Lerp(0.18f, 0.45f, u)));

                    // Face target during wind-up, then leap in a high arc during the final 0.72 s
                    Vector3 toT = target - boss.transform.position;
                    toT.y = 0f;
                    if (toT.sqrMagnitude > 0.05f)
                        boss.transform.rotation = Quaternion.Slerp(boss.transform.rotation, Quaternion.LookRotation(toT.normalized), Time.deltaTime * 10f);

                    const float leapStart = 0.55f;
                    if (u >= leapStart)
                    {
                        if (!jumped)
                        {
                            jumped = true;
                            if (agent != null && agent.enabled) agent.enabled = false;
                            anim?.PlayAction("jump", 0.75f);
                        }
                        float lu = Mathf.Clamp01((u - leapStart) / (1f - leapStart));
                        Vector3 pos = Vector3.Lerp(startPos, target, lu);
                        pos.y = Mathf.Lerp(startPos.y, target.y, lu) + 4f * lu * (1f - lu) * 7.2f;
                        boss.transform.position = pos;
                    }

                    yield return null;
                }

                if (circle != null)
                {
                    activeTelegraphs.Remove(circle);
                    Object.Destroy(circle);
                }
                if (ringMat != null) Object.Destroy(ringMat);
                if (fillMat != null) Object.Destroy(fillMat);

                if (boss == null || !boss.IsAlive)
                {
                    if (agent != null && !agent.enabled && boss != null) agent.enabled = false;
                    break;
                }

                // Land & re-enable NavMeshAgent safely
                boss.transform.position = target;
                if (agent != null)
                {
                    agent.enabled = true;
                    if (NavMesh.SamplePosition(target, out var nmHit, 8f, NavMesh.AllAreas))
                        agent.Warp(nmHit.position);
                    if (agent.isOnNavMesh) agent.isStopped = true;
                }

                anim?.PlayAction("slash", 0.45f);
                EterniusVFX.SpawnNovaBurst(target + Vector3.up * 0.3f, slamRadius * 1.15f, ValiRed);
                EterniusAudio.Instance?.PlayNova();

                hero = EterniusHeroController.Instance;
                if (hero != null)
                {
                    float dist = Vector2.Distance(
                        new Vector2(hero.transform.position.x, hero.transform.position.z),
                        new Vector2(target.x, target.z));
                    if (dist <= slamRadius)
                        hero.ReceiveEnemyHit(dmgBase * 1.35f);
                }

                // Send out one expanding ring of ice with a clear safe gap
                float gapAngle = Random.Range(0f, 360f);
                if (hero != null)
                {
                    // Place the gap roughly near the hero's side (±45°) so running through it is always fair
                    Vector3 toHero = hero.transform.position - target;
                    if (toHero.sqrMagnitude > 0.25f)
                        gapAngle = Mathf.Atan2(toHero.z, toHero.x) * Mathf.Rad2Deg + Random.Range(-42f, 42f);
                }
                SpawnIceRingWave(target, gapAngle, 68f, dmgBase * 0.95f);

                if (s + 1 < strikes)
                    yield return new WaitForSeconds(0.55f);
            }

            if (agent != null && boss != null && boss.IsAlive && !agent.enabled)
            {
                agent.enabled = true;
                if (NavMesh.SamplePosition(boss.transform.position, out var h, 8f, NavMesh.AllAreas))
                    agent.Warp(h.position);
            }
            onDone?.Invoke();
        }

        private static GameObject BuildRedCircleTelegraph(Vector3 at, float radius, out Transform fillDisc, out Material ringMat, out Material fillMat)
        {
            var root = new GameObject("HammerRedTelegraph");
            root.transform.position = at + Vector3.up * 0.08f;

            ringMat = MakeUnlit(ValiRed * 2.2f);
            fillMat = MakeTransparentUnlit(new Color(ValiRed.r * 1.4f, ValiRed.g * 1.2f, ValiRed.b * 1.2f, 0.25f));

            // Outer sharp 5 m danger ring
            const int segs = 48;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            float inner = radius - 0.32f;
            for (int i = 0; i < segs; i++)
            {
                float a = i * Mathf.PI * 2f / segs;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(dir * inner);
                verts.Add(dir * radius);
                int n = i * 2, m = ((i + 1) % segs) * 2;
                tris.Add(n); tris.Add(m); tris.Add(n + 1);
                tris.Add(n + 1); tris.Add(m); tris.Add(m + 1);
            }
            var mesh = new Mesh { name = "HammerRingMesh" };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();

            var ringGo = new GameObject("OuterRing");
            ringGo.transform.SetParent(root.transform, false);
            ringGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var rr = ringGo.AddComponent<MeshRenderer>();
            rr.sharedMaterial = ringMat;
            rr.shadowCastingMode = ShadowCastingMode.Off;

            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(disc.GetComponent<Collider>());
            disc.name = "GrowingFill";
            disc.transform.SetParent(root.transform, false);
            disc.transform.localPosition = Vector3.down * 0.02f;
            disc.transform.localScale = new Vector3(0.5f, 0.03f, 0.5f);
            var dr = disc.GetComponent<MeshRenderer>();
            dr.sharedMaterial = fillMat;
            dr.shadowCastingMode = ShadowCastingMode.Off;
            fillDisc = disc.transform;

            root.AddComponent<OwnedMeshCleanup>().Mesh = mesh;
            return root;
        }

        private static void SpawnIceRingWave(Vector3 center, float gapCenterDeg, float gapWidthDeg, float damage)
        {
            var go = new GameObject("IceWaveRing");
            go.transform.position = center;
            var wave = go.AddComponent<IceWaveRing>();
            wave.Init(gapCenterDeg, gapWidthDeg, damage, ValiIce);
        }

        // =====================================================================
        // LEVEL 20: Raven — Feathers Wait
        // A ring of crimson-red (#ff4058) feathers appears round the hero and hangs
        // still for 1.5 s with one clear gap, then flies inwards.
        // Below half health, two rings one after another with gaps on different sides.
        // =====================================================================
        public static IEnumerator RunFeathersWait(EterniusBoss boss, float dmgBase, List<GameObject> activeTelegraphs, System.Action onDone)
        {
            int rings = boss.IsPhase2 ? 2 : 1;
            float firstGapDeg = Random.Range(0f, 360f);

            for (int r = 0; r < rings; r++)
            {
                if (boss == null || !boss.IsAlive) break;
                var hero = EterniusHeroController.Instance;
                if (hero == null) break;

                float gapDeg = r == 0 ? firstGapDeg : Mathf.Repeat(firstGapDeg + Random.Range(125f, 235f), 360f);
                Vector3 center = hero.transform.position;
                center.y = 0f;
                if (Physics.Raycast(center + Vector3.up * 12f, Vector3.down, out var gHit, 30f, ~0, QueryTriggerInteraction.Ignore))
                    center.y = gHit.point.y;

                var ringGo = new GameObject("HangingFeatherRing");
                ringGo.transform.position = center;
                var comp = ringGo.AddComponent<HangingFeatherRing>();
                comp.Init(8.5f, gapDeg, 76f, 1.55f, dmgBase * 1.15f, RavenRed);
                activeTelegraphs.Add(ringGo);

                if (r + 1 < rings)
                    yield return new WaitForSeconds(1.05f);
            }

            // Wait for the final ring's hang + launch before returning boss to Rest
            yield return new WaitForSeconds(2.15f);
            activeTelegraphs.RemoveAll(g => g == null);
            onDone?.Invoke();
        }

        // ---------------------------------------------------------------------
        // Helper components for expanding ice ring & hanging feather ring
        // ---------------------------------------------------------------------

        private sealed class OwnedMeshCleanup : MonoBehaviour
        {
            public Mesh Mesh;
            private void OnDestroy()
            {
                if (Mesh != null) Destroy(Mesh);
            }
        }

        private sealed class IceWaveRing : MonoBehaviour
        {
            private float _gapCenterDeg;
            private float _gapHalfDeg;
            private float _damage;
            private float _radius = 2.0f;
            private const float Speed = 9.2f;
            private const float MaxRadius = 29f;
            private bool _hitHero;
            private readonly List<Transform> _shards = new List<Transform>();
            private readonly List<float> _anglesRad = new List<float>();
            private Material _iceMat;
            private Material _glowMat;

            public void Init(float gapCenterDeg, float gapWidthDeg, float damage, Color iceCol)
            {
                _gapCenterDeg = gapCenterDeg;
                _gapHalfDeg = gapWidthDeg * 0.5f;
                _damage = damage;
                _iceMat = MakeUnlit(iceCol * 1.35f);
                _glowMat = MakeUnlit(new Color(0.55f, 0.85f, 1.3f));

                const int slots = 32;
                for (int i = 0; i < slots; i++)
                {
                    float deg = i * 360f / slots;
                    if (Mathf.Abs(Mathf.DeltaAngle(deg, _gapCenterDeg)) < _gapHalfDeg) continue;

                    float rad = deg * Mathf.Deg2Rad;
                    var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(shard.GetComponent<Collider>());
                    shard.name = $"IceShard_{i}";
                    shard.transform.SetParent(transform, false);
                    shard.transform.localScale = new Vector3(0.55f, 1.45f, 1.35f);
                    var r = shard.GetComponent<MeshRenderer>();
                    r.sharedMaterial = i % 2 == 0 ? _iceMat : _glowMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    _shards.Add(shard.transform);
                    _anglesRad.Add(rad);
                }
                PlaceShards();
            }

            private void PlaceShards()
            {
                float arcWidth = Mathf.Clamp(_radius * 0.21f, 0.65f, 2.2f);
                for (int i = 0; i < _shards.Count; i++)
                {
                    float a = _anglesRad[i];
                    var s = _shards[i];
                    s.localPosition = new Vector3(Mathf.Cos(a) * _radius, 0.72f, Mathf.Sin(a) * _radius);
                    s.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f);
                    s.localScale = new Vector3(0.55f, 1.35f, arcWidth);
                }
            }

            private void Update()
            {
                _radius += Speed * Time.deltaTime;
                PlaceShards();

                var hero = EterniusHeroController.Instance;
                if (!_hitHero && hero != null)
                {
                    Vector3 d = hero.transform.position - transform.position;
                    float dist = new Vector2(d.x, d.z).magnitude;
                    if (Mathf.Abs(dist - _radius) <= 0.95f && d.y < 1.35f)
                    {
                        float heroDeg = Mathf.Atan2(d.z, d.x) * Mathf.Rad2Deg;
                        if (Mathf.Abs(Mathf.DeltaAngle(heroDeg, _gapCenterDeg)) >= _gapHalfDeg - 4f)
                        {
                            _hitHero = true;
                            hero.ReceiveEnemyHit(_damage);
                        }
                    }
                }

                if (_radius >= MaxRadius)
                    Destroy(gameObject);
            }

            private void OnDestroy()
            {
                if (_iceMat != null) Destroy(_iceMat);
                if (_glowMat != null) Destroy(_glowMat);
            }
        }

        private sealed class HangingFeatherRing : MonoBehaviour
        {
            private struct Feather
            {
                public Transform Tf;
                public Vector3 BasePos;
                public Vector3 Dir;
                public bool Alive;
            }

            private readonly List<Feather> _feathers = new List<Feather>();
            private GameObject _arcObj;
            private Mesh _arcMesh;
            private Material _featherMat;
            private Material _arcMat;

            private float _hangDuration;
            private float _elapsed;
            private float _damage;
            private bool _launched;
            private bool _hitHero;
            private float _travelled;
            private const float FlySpeed = 17.5f;
            private const float MaxTravel = 18.0f;

            public void Init(float radius, float gapCenterDeg, float gapWidthDeg, float hangDuration, float damage, Color dangerCol)
            {
                _hangDuration = hangDuration;
                _damage = damage;
                _featherMat = MakeUnlit(dangerCol * 2.2f);
                _arcMat = MakeTransparentUnlit(new Color(dangerCol.r * 1.4f, dangerCol.g * 1.2f, dangerCol.b * 1.2f, 0.42f));

                float gapHalf = gapWidthDeg * 0.5f;
                const int slots = 18;
                for (int i = 0; i < slots; i++)
                {
                    float deg = i * 360f / slots;
                    if (Mathf.Abs(Mathf.DeltaAngle(deg, gapCenterDeg)) < gapHalf) continue;

                    float rad = deg * Mathf.Deg2Rad;
                    var outDir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                    var pos = outDir * radius + Vector3.up * 1.25f;

                    var fGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Destroy(fGo.GetComponent<Collider>());
                    fGo.name = $"RedFeather_{i}";
                    fGo.transform.SetParent(transform, false);
                    fGo.transform.localPosition = pos;
                    fGo.transform.localRotation = Quaternion.LookRotation(-outDir, Vector3.up);
                    fGo.transform.localScale = new Vector3(0.24f, 0.10f, 1.55f);
                    var r = fGo.GetComponent<MeshRenderer>();
                    r.sharedMaterial = _featherMat;
                    r.shadowCastingMode = ShadowCastingMode.Off;

                    _feathers.Add(new Feather { Tf = fGo.transform, BasePos = pos, Dir = -outDir, Alive = true });
                }

                BuildGroundArc(radius, gapCenterDeg, gapHalf);
            }

            private void BuildGroundArc(float radius, float gapCenterDeg, float gapHalfDeg)
            {
                var verts = new List<Vector3>();
                var tris = new List<int>();
                const int segs = 48;
                float inner = radius - 0.35f;
                float outer = radius + 0.15f;

                for (int i = 0; i < segs; i++)
                {
                    float d0 = i * 360f / segs;
                    float d1 = (i + 1) * 360f / segs;
                    float mid = d0 + 180f / segs;
                    if (Mathf.Abs(Mathf.DeltaAngle(mid, gapCenterDeg)) < gapHalfDeg) continue;

                    float a0 = d0 * Mathf.Deg2Rad, a1 = d1 * Mathf.Deg2Rad;
                    var dir0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0));
                    var dir1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                    int n = verts.Count;
                    verts.Add(dir0 * inner + Vector3.up * 0.08f);
                    verts.Add(dir0 * outer + Vector3.up * 0.08f);
                    verts.Add(dir1 * outer + Vector3.up * 0.08f);
                    verts.Add(dir1 * inner + Vector3.up * 0.08f);
                    tris.Add(n); tris.Add(n + 2); tris.Add(n + 1);
                    tris.Add(n); tris.Add(n + 3); tris.Add(n + 2);
                }

                _arcMesh = new Mesh { name = "FeatherArcMesh" };
                _arcMesh.SetVertices(verts);
                _arcMesh.SetTriangles(tris, 0);
                _arcMesh.RecalculateNormals();

                _arcObj = new GameObject("FeatherGroundArc");
                _arcObj.transform.SetParent(transform, false);
                _arcObj.AddComponent<MeshFilter>().sharedMesh = _arcMesh;
                var mr = _arcObj.AddComponent<MeshRenderer>();
                mr.sharedMaterial = _arcMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                if (!_launched)
                {
                    float u = Mathf.Clamp01(_elapsed / _hangDuration);
                    // Hang still, trembling slightly in the final 0.35 s before launch
                    if (u > 0.75f)
                    {
                        float shake = (u - 0.75f) * 0.55f;
                        for (int i = 0; i < _feathers.Count; i++)
                        {
                            var f = _feathers[i];
                            if (f.Tf != null)
                                f.Tf.localPosition = f.BasePos + new Vector3(Mathf.Sin(Time.time * 55f + i) * shake, 0f, Mathf.Cos(Time.time * 55f + i) * shake);
                        }
                    }
                    if (_elapsed >= _hangDuration)
                    {
                        _launched = true;
                        if (_arcObj != null) _arcObj.SetActive(false);
                        EterniusAudio.Instance?.PlayBolt();
                    }
                    return;
                }

                float step = FlySpeed * Time.deltaTime;
                _travelled += step;
                var hero = EterniusHeroController.Instance;
                Vector3 heroCenter = hero != null ? hero.transform.position + Vector3.up * 1.0f : Vector3.zero;

                for (int i = 0; i < _feathers.Count; i++)
                {
                    var f = _feathers[i];
                    if (!f.Alive || f.Tf == null) continue;
                    f.Tf.localPosition += f.Dir * step;

                    if (hero != null && (f.Tf.position - heroCenter).sqrMagnitude <= 1.05f * 1.05f)
                    {
                        f.Alive = false;
                        f.Tf.gameObject.SetActive(false);
                        _feathers[i] = f;
                        if (!_hitHero)
                        {
                            _hitHero = true;
                            hero.ReceiveEnemyHit(_damage);
                        }
                    }
                }

                if (_travelled >= MaxTravel)
                    Destroy(gameObject);
            }

            private void OnDestroy()
            {
                if (_arcMesh != null) Destroy(_arcMesh);
                if (_featherMat != null) Destroy(_featherMat);
                if (_arcMat != null) Destroy(_arcMat);
            }
        }
    }
}
