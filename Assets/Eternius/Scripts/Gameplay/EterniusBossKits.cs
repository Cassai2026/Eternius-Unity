using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Random = UnityEngine.Random;
using Mark = Eternius.Gameplay.EterniusBossMark;
using Bolt = Eternius.Gameplay.EterniusBossBolt;
using Wave = Eternius.Gameplay.EterniusBossWave;
using E = Eternius.Gameplay.BossElement;

namespace Eternius.Gameplay
{
    /// <summary>What a boss's ability needs to know about the fight it is in.</summary>
    public class BossFight
    {
        public EterniusBoss Boss;
        public NavMeshAgent Agent;
        public EterniusMixamoAnim Anim;
        public List<GameObject> Marks;
        public Vector3 Home;     // the middle of its court
        public float Damage;
        public const float Reach = 24f;

        /// <summary>For anything smaller than a boss that wants to paint a warning on the floor.</summary>
        public static BossFight At_(Vector3 floor) => new BossFight { Home = floor, Marks = new List<GameObject>() };

        public bool Angry => Boss.IsPhase2;
        public EterniusHeroController Hero => EterniusHeroController.Instance;
        public Vector3 At => Boss.transform.position;
        public Vector3 HeroAt => Hero != null ? Hero.transform.position : At + Boss.transform.forward * 5f;
        public Vector3 ToHero { get { var d = HeroAt - At; d.y = 0f; return d.sqrMagnitude > 0.01f ? d.normalized : Boss.transform.forward; } }
        public Vector3 Hand => new Vector3(At.x, Mathf.Max(At.y + 1.2f, HeroAt.y + 1f), At.z);

        /// <summary>Floor height under a spot. Starts low, so it never lands on someone's head.</summary>
        public float Floor(Vector3 p) => Physics.Raycast(new Vector3(p.x, Home.y + 1.3f, p.z), Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : Home.y;

        public static Vector3 Turn(Vector3 way, float degrees) => Quaternion.Euler(0f, degrees, 0f) * way;
        public static Vector3 Way(float degrees) => Turn(Vector3.forward, degrees);

        /// <summary>Kept on the floor of the court.</summary>
        public Vector3 Inside(Vector3 p, float reach = 18f)
        {
            var o = p - Home; o.y = 0f;
            if (o.magnitude > reach) o = o.normalized * reach;
            p = Home + o;
            if (NavMesh.SamplePosition(p, out var hit, 6f, NavMesh.AllAreas)) p = hit.position;
            return p;
        }
    }

    /// <summary>Every boss fights its own way: three abilities each, none shared. They take turns, and get worse below half health.</summary>
    public static class EterniusBossKits
    {
        public class Move
        {
            public string Name, Clip;
            public float Cast;
            public Func<BossFight, IEnumerator> Run;
        }

        private static Move M(string name, float cast, string clip, Func<BossFight, IEnumerator> run) => new Move { Name = name, Cast = cast, Clip = clip, Run = run };
        private static WaitForSeconds W(float s) => new WaitForSeconds(s);

        public static Move[] For(string id) => id switch
        {
            "janus" => new[] { M("Two Faces", 0.8f, "cast", TwoFaces), M("Open and Shut", 0.8f, "cast", OpenAndShut), M("Trade Places", 0.7f, "cast", TradePlaces) },
            "jormungandr" => new[] { M("Venom Tide", 0.9f, "cast", VenomTide), M("The Coil Tightens", 0.9f, "cast", CoilTightens), M("Spit Venom", 0.7f, "cast", SpitVenom) },
            "anubis" => new[] { M("The Scales Fall", 0.9f, "cast", ScalesFall), M("Grasping Dead", 0.8f, "slash", GraspingDead), M("Judgement", 0.9f, "cast", Judgement) },
            "apep" => new[] { M("Sun Eater", 0.9f, "cast", SunEater), M("Swallow", 0.9f, "cast", Swallow), M("Burning Trail", 0.7f, "slash", BurningTrail) },
            "raven" => new[] { M("Feathers Wait", 0.8f, "cast", FeathersWait), M("Behind You", 0.6f, "slash", BehindYou), M("Stolen Thoughts", 0.9f, "cast", StolenThoughts) },
            "ravana" => new[] { M("Ten Blades", 0.9f, "slash", TenBlades), M("Ten Crowns", 0.8f, "cast", TenCrowns), M("Kneel", 0.9f, "slash", Kneel) },
            "vali" => new[] { M("The Hammer Comes Down", 0.7f, "jump", HammerDown), M("Fault Line", 0.8f, "slash", FaultLine), M("Avenger's Charge", 0.7f, "slash", AvengersCharge) },
            "vritra" => new[] { M("Lightning Web", 0.9f, "cast", LightningWeb), M("Thunder Follows", 0.7f, "cast", ThunderFollows), M("Held River", 0.9f, "cast", HeldRiver) },
            "iris" => new[] { M("Prism Cage", 0.8f, "cast", PrismCage), M("Seven Colours", 0.7f, "cast", SevenColours), M("Split Light", 0.9f, "cast", SplitLight) },
            "iblis" => new[] { M("Hell Opens", 0.8f, "cast", HellOpens), M("Whispers", 1.1f, "cast", Whispers), M("March of Pillars", 0.8f, "cast", MarchOfPillars) },
            "sigyn" => new[] { M("Falling Tears", 0.8f, "cast", FallingTears), M("The Bowl Spills", 1.0f, "cast", BowlSpills), M("Grief", 0.8f, "cast", Grief) },
            "set" => new[] { M("Beneath the Sand", 0.7f, "cast", BeneathTheSand), M("Sandstorm", 0.9f, "cast", Sandstorm), M("Three Knives", 0.7f, "slash", ThreeKnives) },
            "horus" => new[] { M("Gungnir", 0.8f, "slash", Gungnir), M("Raven Dive", 0.7f, "cast", RavenDive), M("The Wild Hunt", 0.9f, "cast", WildHunt) },
            "morrigan" => new[] { M("The Night Flock", 0.8f, "cast", NightFlock), M("Three Paths", 0.9f, "cast", ThreePaths), M("Witchfire", 0.8f, "cast", Witchfire) },
            "oak" => new[] { M("Root Snare", 0.8f, "slash", RootSnare), M("Falling Boughs", 0.8f, "cast", FallingBoughs), M("Old Anger", 0.9f, "slash", OldAnger) },
            _ => new[] { M("Volley", 0.9f, "cast", TwoFaces) },
        };

        // ------------------------------------------------------------------ Janus: everything twice

        private static IEnumerator TwoFaces(BossFight f)
        {
            var other = Double(f, Around(f, 150f, 9f), new Color(0.75f, 0.45f, 1f), 2.6f);
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                foreach (var (from, colour) in new[] { (f.Hand, Mark.Of(E.Light)), (other + Vector3.up * 1.2f, Mark.Of(E.Shadow)) })
                    for (int i = -2; i <= 2; i++)
                        Bolt.Fire(f, from, BossFight.Turn(f.HeroAt - from, i * 13f + (k % 2) * 6.5f), f.Damage * 0.8f, colour).Speed = 12f;
                yield return W(0.65f);
            }
        }

        private static IEnumerator OpenAndShut(BossFight f)
        {
            bool near = Random.value < 0.5f;
            for (int k = 0; k < (f.Angry ? 3 : 2); k++, near = !near)
            {
                if (near) Mark.Circle(f, f.At, 9f, 1.25f, f.Damage * 1.3f, E.Light);
                else Mark.Ring(f, f.At, 9f, BossFight.Reach, 1.25f, f.Damage * 1.3f, E.Shadow);
                yield return W(1.4f);
            }
        }

        private static IEnumerator TradePlaces(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                var old = f.At;
                var to = Around(f, Random.Range(90f, 270f), 8f);
                Double(f, to, new Color(0.75f, 0.45f, 1f), 1f);
                Mark.Circle(f, old, 5f, 1.1f, f.Damage * 1.2f, E.Shadow);
                Mark.Circle(f, to, 5f, 1.1f, f.Damage * 1.2f, E.Light);
                yield return W(0.95f);
                Blink(f, to);
                yield return W(0.45f);
            }
        }

        // ------------------------------------------------------------------ Jormungandr: poison and closing coils

        private static IEnumerator VenomTide(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                var way = f.ToHero;
                var side = Vector3.Cross(Vector3.up, way);
                int gap = Random.Range(2, 8);
                for (int i = 0; i < 11; i++)
                    if (i != gap && i != gap + 1) { var b = Bolt.Fire(f, f.Hand + side * ((i - 5) * 1.9f), way, f.Damage, Mark.Of(E.Venom), 0.3f); b.Speed = 9.5f; b.Life = 3.4f; }
                yield return W(1.05f);
            }
        }

        private static IEnumerator CoilTightens(BossFight f)
        {
            var middle = f.HeroAt;
            float open = Random.Range(0f, 360f);
            foreach (float r in new[] { 9f, 6f, 3f })
            {
                int n = Mathf.RoundToInt(r * 1.5f);
                for (int i = 0; i < n; i++)
                {
                    float a = open + 52f + 256f * i / Mathf.Max(1, n - 1); // one way out is always left open
                    Mark.Circle(f, middle + BossFight.Way(a) * r, r < 4f ? 1.5f : 1.9f, 1.1f, f.Damage * 0.9f, E.Venom, f.Angry ? 4f : 2.4f);
                }
                yield return W(0.7f);
            }
            Mark.Circle(f, middle, 2.6f, 1.2f, f.Damage * 1.5f, E.Venom, 2f); // and then the middle
            yield return W(1.2f);
        }

        private static IEnumerator SpitVenom(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 6 : 4); k++)
            {
                f.Anim?.PlayAction("cast", 0.4f);
                var at = k == 0 ? f.HeroAt : f.HeroAt + BossFight.Way(Random.Range(0f, 360f)) * Random.Range(0f, 4f);
                Lob(f, at, 0.85f, Mark.Of(E.Venom));
                Mark.Circle(f, at, 2.7f, 0.9f, f.Damage, E.Venom, 5f);
                yield return W(0.45f);
            }
        }

        // ------------------------------------------------------------------ Anubis: weigh, wait, sentence

        private static IEnumerator ScalesFall(BossFight f)
        {
            float side = Random.value < 0.5f ? 90f : -90f;
            for (int k = 0; k < (f.Angry ? 3 : 2); k++, side = -side)
            {
                Mark.Cone(f, f.Home, BossFight.Way(side), 178f, BossFight.Reach, 1.5f, f.Damage * 1.5f, E.Shadow);
                yield return W(1.65f);
            }
        }

        private static IEnumerator GraspingDead(BossFight f)
        {
            for (int k = 0; k < 2; k++)
            {
                int n = f.Angry ? 5 : 3;
                for (int i = 0; i < n; i++)
                    Mark.Line(f, f.At, BossFight.Turn(f.ToHero, (i - (n - 1) * 0.5f) * 24f + k * 12f), 20f, 2.4f, 1.05f, f.Damage * 1.1f, E.Shadow);
                yield return W(1.15f);
            }
        }

        private static IEnumerator Judgement(BossFight f)
        {
            Mark.Circle(f, f.HeroAt, 5.5f, 2.7f, f.Damage * 1.9f, E.Light).Chase(f.Hero.transform, 1.7f); // it follows you, then it is decided
            if (f.Angry) for (int i = 0; i < 4; i++) { Mark.Circle(f, f.HeroAt + BossFight.Way(i * 90f + 45f) * 9f, 3f, 2.7f, f.Damage, E.Shadow); }
            yield return W(2.8f);
        }

        // ------------------------------------------------------------------ Apep: the mouth that eats the sun

        private static IEnumerator SunEater(BossFight f)
        {
            float turn = Random.value < 0.5f ? 1f : -1f, begin = Mathf.Atan2(f.ToHero.x, f.ToHero.z) * Mathf.Rad2Deg - turn * 80f;
            int n = f.Angry ? 9 : 7;
            for (int i = 0; i < n; i++)
            {
                Mark.Cone(f, f.At, BossFight.Way(begin + turn * i * 27f), 34f, 19f, 0.75f, f.Damage * 1.1f, E.Fire);
                yield return W(0.27f);
            }
            yield return W(0.7f);
        }

        private static IEnumerator Swallow(BossFight f)
        {
            Mark.Circle(f, f.At, 7f, 2.1f, f.Damage * 1.9f, E.Fire);
            var body = f.Hero.GetComponent<CharacterController>();
            for (float t = 0f; t < 1.5f; t += Time.deltaTime) // drags you in; run or dash the other way
            {
                var pull = f.At - f.HeroAt; pull.y = 0f;
                if (body != null && body.enabled && pull.magnitude > 2f && pull.magnitude < BossFight.Reach) body.Move(pull.normalized * ((f.Angry ? 5f : 3.8f) * Time.deltaTime));
                yield return null;
            }
            yield return W(0.7f);
        }

        private static IEnumerator BurningTrail(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                var from = f.At;
                var to = f.Inside(f.HeroAt + f.ToHero * 4f);
                Face(f, to);
                Mark.Line(f, from, to - from, Vector3.Distance(from, to), 3.6f, 0.95f, f.Damage * 1.2f, E.Fire, 4.5f);
                yield return W(0.8f);
                yield return Travel(f, to, 0.4f, 0f);
                yield return W(0.4f);
            }
        }

        // ------------------------------------------------------------------ Raven: patience and tricks

        private static IEnumerator FeathersWait(BossFight f)
        {
            int n = f.Angry ? 12 : 8;
            for (int i = 0; i < n; i++)
            {
                var b = Bolt.Fire(f, f.HeroAt + BossFight.Way(i * 360f / n) * 7f, Vector3.forward, f.Damage * 0.85f, i % 2 == 0 ? Mark.Of(E.Blood) : new Color(0.45f, 0.25f, 0.6f), 0.22f);
                b.Around = f.Hero.transform; b.Orbit = 7f; b.OrbitAt = i * 360f / n;
                b.Wait = 1.2f + i * 0.28f; b.AimOnLaunch = true; b.Speed = 14f; b.Life = 1.1f;
            }
            yield return W(1.3f + n * 0.28f);
        }

        private static IEnumerator BehindYou(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                Blink(f, f.Inside(f.HeroAt - f.Hero.transform.forward * 4.5f));
                Face(f, f.HeroAt);
                Mark.Cone(f, f.At, f.ToHero, 100f, 9f, 0.75f, f.Damage * 1.25f, E.Blood);
                f.Anim?.PlayAction("slash", 0.8f);
                yield return W(1.2f);
            }
        }

        private static IEnumerator StolenThoughts(BossFight f)
        {
            for (int i = 0; i < (f.Angry ? 7 : 5); i++)
            {
                var b = Bolt.Fire(f, f.Hand, BossFight.Turn(f.ToHero, (i % 2 == 0 ? 1f : -1f) * (30f + i * 8f)), f.Damage * 0.9f, new Color(0.55f, 0.2f, 0.75f), 0.3f);
                b.Homing = 75f; b.Weave = 5f; b.Speed = 8f; b.Life = 4f;
                yield return W(0.3f);
            }
            yield return W(0.5f);
        }

        // ------------------------------------------------------------------ Ravana: ten of everything

        private static IEnumerator TenBlades(BossFight f)
        {
            float a = Random.Range(0f, 36f);
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                for (int i = 0; i < 10; i++) Mark.Line(f, f.At, BossFight.Way(a + i * 36f), 21f, 1.9f, 1.15f, f.Damage * 1.15f, E.Blood);
                yield return W(1.25f);
                a += 18f;
            }
        }

        private static IEnumerator TenCrowns(BossFight f)
        {
            for (int i = 0; i < 10; i++) // they fall along the way you are walking
            {
                var lead = f.Hero.transform.forward * (i % 2 == 0 ? 0f : 3.5f);
                Mark.Circle(f, f.HeroAt + lead, 2.8f, 0.8f, f.Damage * 0.95f, E.Light, f.Angry ? 1.5f : 0f);
                yield return W(0.27f);
            }
            yield return W(0.6f);
        }

        private static IEnumerator Kneel(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 4 : 3); k++)
            {
                f.Anim?.PlayAction("slash", 0.5f);
                Wave.Roll(f, f.At, BossFight.Reach, 11f, f.Damage * 1.05f, E.Blood);
                yield return W(0.85f);
            }
        }

        // ------------------------------------------------------------------ Vali: weight and rage

        private static IEnumerator HammerDown(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 4 : 3); k++)
            {
                var to = f.Inside(f.HeroAt);
                Mark.Circle(f, to, 5f, 1.15f, f.Damage * 1.35f, E.Ice);
                yield return W(0.45f);
                f.Anim?.PlayAction("jump", 0.7f);
                yield return Travel(f, to, 0.7f, 6f);
                f.Anim?.PlayAction("slash", 0.35f);
                yield return W(0.4f);
            }
        }

        private static IEnumerator FaultLine(BossFight f)
        {
            var way = f.ToHero;
            var from = f.At;
            Mark.Line(f, from, way, 22f, 3f, 0.9f, f.Damage * 1.3f, E.Ice);
            yield return W(0.95f);
            for (int i = 1; i <= 4; i++) // and cracks run out from it both ways
            {
                foreach (float s in new[] { -65f, 65f })
                    Mark.Line(f, from + way * (i * 4.6f), BossFight.Turn(way, s), f.Angry ? 13f : 9f, 1.8f, 0.8f, f.Damage * 0.95f, E.Ice);
                yield return W(0.22f);
            }
            yield return W(0.8f);
        }

        private static IEnumerator AvengersCharge(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 4 : 3); k++)
            {
                var from = f.At;
                var to = f.Inside(f.HeroAt + f.ToHero * 6f);
                Face(f, to);
                Mark.Line(f, from, to - from, Vector3.Distance(from, to), 3.2f, 0.7f, f.Damage * 1.15f, E.Blood);
                yield return W(0.55f);
                yield return Travel(f, to, 0.28f, 0f);
                yield return W(0.35f);
            }
        }

        // ------------------------------------------------------------------ Vritra: storm and dammed water

        private static IEnumerator LightningWeb(BossFight f)
        {
            float a = Random.Range(0f, 60f);
            for (int i = 0; i < 6; i++) Mark.Line(f, f.At, BossFight.Way(a + i * 60f), 21f, 1.8f, 1.2f, f.Damage * 1.1f, E.Storm);
            yield return W(0.5f);
            Mark.Ring(f, f.At, 6f, 8f, 1.2f, f.Damage, E.Storm);
            yield return W(0.4f);
            Mark.Ring(f, f.At, 13f, 15f, 1.2f, f.Damage, E.Storm);
            if (f.Angry) { yield return W(0.5f); for (int i = 0; i < 6; i++) Mark.Line(f, f.At, BossFight.Way(a + 30f + i * 60f), 21f, 1.8f, 1.1f, f.Damage * 1.1f, E.Storm); }
            yield return W(1.3f);
        }

        private static IEnumerator ThunderFollows(BossFight f)
        {
            for (int i = 0; i < (f.Angry ? 10 : 7); i++)
            {
                Mark.Circle(f, f.HeroAt, 2.5f, 0.65f, f.Damage, E.Storm); // keep moving
                yield return W(0.33f);
            }
            yield return W(0.5f);
        }

        private static IEnumerator HeldRiver(BossFight f)
        {
            var way = f.ToHero;
            var side = Vector3.Cross(Vector3.up, way);
            bool even = Random.value < 0.5f;
            for (int k = 0; k < (f.Angry ? 3 : 2); k++, even = !even) // the floods come down every other lane, then the rest
            {
                for (int i = -4; i <= 4; i++)
                    if ((i & 1) == 0 == even) Mark.Line(f, f.Home - way * 20f + side * (i * 4.4f), way, 40f, 4.2f, 1.35f, f.Damage * 1.25f, E.Water);
                yield return W(1.45f);
            }
        }

        // ------------------------------------------------------------------ Iris: light bent every way

        private static readonly Color[] Rainbow = { new Color(1f, 0.2f, 0.2f), new Color(1f, 0.55f, 0.1f), new Color(1f, 0.9f, 0.2f), new Color(0.3f, 0.95f, 0.35f), new Color(0.25f, 0.75f, 1f), new Color(0.35f, 0.35f, 1f), new Color(0.8f, 0.3f, 1f) };

        private static IEnumerator PrismCage(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                var middle = f.HeroAt;
                float open = Random.Range(0f, 360f);
                for (int i = 0; i < 20; i++)
                {
                    float a = open + 32f + 296f * i / 19f;
                    var b = Bolt.Fire(f, middle + BossFight.Way(a) * 10f + Vector3.up, -BossFight.Way(a), f.Damage * 0.85f, Rainbow[i % 7], 0.24f);
                    b.Wait = 0.75f; b.Speed = 6.5f; b.Life = 2.6f;
                }
                yield return W(1.7f);
            }
        }

        private static IEnumerator SevenColours(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                for (int i = 0; i < 7; i++)
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var b = Bolt.Fire(f, f.Hand, BossFight.Turn(f.ToHero, s * (20f + i * 13f)), f.Damage * 0.8f, Rainbow[i], 0.24f);
                        b.Curve = -s * (18f + i * 9f); b.Speed = 11f; b.Life = 2.8f;
                    }
                yield return W(0.9f);
            }
        }

        private static IEnumerator SplitLight(BossFight f)
        {
            int n = f.Angry ? 4 : 3;
            float a = Random.Range(0f, 360f);
            for (int i = 0; i < n; i++)
            {
                var at = Double(f, f.Inside(f.HeroAt + BossFight.Way(a + i * 360f / n) * 11f), Rainbow[(i * 2) % 7], 2.2f);
                Mark.Line(f, at, f.HeroAt - at, 24f, 2.2f, 1.2f + i * 0.35f, f.Damage * 1.15f, E.Light);
            }
            yield return W(1.4f + n * 0.35f);
        }

        // ------------------------------------------------------------------ Iblis: fire and company

        private static IEnumerator HellOpens(BossFight f)
        {
            int n = f.Angry ? 8 : 6;
            for (int i = 0; i < n; i++)
            {
                var at = i == 0 ? f.HeroAt : f.Inside(f.HeroAt + BossFight.Way(i * 137f) * (3f + i * 1.3f));
                Mark.Circle(f, at, 3.1f, 1.05f, f.Damage * 1.1f, E.Fire, 7f);
                yield return W(0.12f);
            }
            yield return W(1f);
        }

        private static IEnumerator Whispers(BossFight f)
        {
            int here = 0;
            foreach (var t in EterniusCombatTarget.ActiveTargets) if (t != null && t.IsAlive && !t.IsBoss) here++;
            for (int i = 0; i < (f.Angry ? 3 : 2) && here < 5; i++, here++)
            {
                var at = f.Inside(f.At + BossFight.Turn(f.ToHero, i * 120f - 90f) * 5f);
                EterniusVFX.SpawnTransformPillar(at, Mark.Of(E.Fire));
                var imp = EterniusEnemy.Spawn(f.Hero.catalog, EterniusGameLoop.Instance?.GetArchetype("imp"), "imp", at, false, null, 0.7f, 1f, null, f.Boss.transform.parent);
                if (imp != null) { imp.XpReward = 0; imp.CoinReward = 0; } // not something to farm
                yield return W(0.35f);
            }
            Mark.Cone(f, f.At, f.ToHero, 70f, 15f, 0.9f, f.Damage * 1.1f, E.Fire);
            yield return W(1f);
        }

        private static IEnumerator MarchOfPillars(BossFight f)
        {
            int lanes = f.Angry ? 3 : 1;
            var from = f.At;
            var way = f.ToHero;
            for (int i = 1; i <= 7; i++)
            {
                for (int l = 0; l < lanes; l++) Mark.Circle(f, from + BossFight.Turn(way, (l - (lanes - 1) * 0.5f) * 38f) * (i * 3f), 2.4f, 0.7f, f.Damage * 1.1f, E.Fire);
                way = Vector3.RotateTowards(way, (f.HeroAt - from).normalized, 0.22f, 0f); way.y = 0f; // it bends after you
                yield return W(0.24f);
            }
            yield return W(0.7f);
        }

        // ------------------------------------------------------------------ Sigyn: sorrow, and one safe place

        private static IEnumerator FallingTears(BossFight f)
        {
            int n = f.Angry ? 26 : 18;
            var middle = f.HeroAt;
            float a = Random.Range(0f, 360f);
            for (int i = 0; i < n; i++) // round and inward
            {
                Mark.Circle(f, middle + BossFight.Way(a + i * 40f) * Mathf.Lerp(10f, 0.5f, i / (n - 1f)), 1.9f, 0.9f, f.Damage * 0.85f, E.Water);
                yield return W(0.11f);
            }
            yield return W(0.9f);
        }

        private static IEnumerator BowlSpills(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 2 : 1); k++)
            {
                var safe = f.Inside(f.HeroAt + BossFight.Way(Random.Range(0f, 360f)) * 6f, 13f);
                Mark.Ring(f, safe, 3.6f, 34f, 2.2f, f.Damage * 1.7f, E.Venom); // everywhere except the clear circle
                var calm = new GameObject("Calm").AddComponent<Light>();
                calm.transform.position = safe + Vector3.up * 2.5f;
                calm.color = new Color(0.6f, 0.9f, 1f); calm.range = 9f; calm.intensity = 14f;
                f.Marks.Add(calm.gameObject);
                UnityEngine.Object.Destroy(calm.gameObject, 2.4f);
                yield return W(2.5f);
            }
        }

        private static IEnumerator Grief(BossFight f)
        {
            int n = f.Angry ? 6 : 4;
            for (int i = 0; i < n; i++)
            {
                var b = Bolt.Fire(f, f.Hand + BossFight.Way(i * 360f / n) * 2.5f, BossFight.Way(i * 360f / n), f.Damage * 1.2f, new Color(0.4f, 0.7f, 1f), 0.42f);
                b.Homing = 120f; b.Speed = 4.4f; b.Life = 6f; // slow, but it does not give up
            }
            yield return W(1.6f);
        }

        // ------------------------------------------------------------------ Set: knives and sand

        private static IEnumerator BeneathTheSand(BossFight f)
        {
            EterniusVFX.SpawnNovaBurst(f.At + Vector3.up * 0.4f, 4f, Mark.Of(E.Sand));
            f.Boss.Hide(true);
            var at = f.At;
            float next = 0f, run = f.Angry ? 3.4f : 2.6f;
            for (float t = 0f; t < run; t += Time.deltaTime)
            {
                var to = f.HeroAt - at; to.y = 0f;
                at += Vector3.ClampMagnitude(to, 1f) * (7.2f * Time.deltaTime);
                next -= Time.deltaTime;
                if (next <= 0f) { next = 0.26f; Mark.Circle(f, at, 1.7f, 0.45f, f.Damage * 0.6f, E.Sand); }
                yield return null;
            }
            at = f.Inside(at);
            Mark.Circle(f, at, 5.5f, 0.85f, f.Damage * 1.5f, E.Sand);
            yield return W(0.85f);
            Place(f, at);
            f.Boss.Hide(false);
            f.Anim?.PlayAction("slash", 0.4f);
            yield return W(0.4f);
        }

        private static IEnumerator Sandstorm(BossFight f)
        {
            float a = Random.Range(0f, 360f), turn = Random.value < 0.5f ? 1f : -1f;
            int arms = f.Angry ? 4 : 3;
            for (int i = 0; i < 20; i++)
            {
                for (int k = 0; k < arms; k++) { var b = Bolt.Fire(f, f.Hand, BossFight.Way(a + k * 360f / arms), f.Damage * 0.75f, Mark.Of(E.Sand), 0.25f); b.Speed = 9f; b.Life = 2.6f; b.Curve = turn * 24f; }
                a += turn * 13f;
                yield return W(0.13f);
            }
        }

        private static IEnumerator ThreeKnives(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 5 : 3); k++)
            {
                var way = f.ToHero;
                Mark.Line(f, f.At, way, 21f, 1.6f, 0.6f, f.Damage * 1.1f, E.Blood);
                yield return W(0.5f);
                f.Anim?.PlayAction("slash", 0.3f);
                var b = Bolt.Fire(f, f.Hand, way, 0f, Mark.Of(E.Blood), 0.3f); b.Speed = 45f; b.Life = 0.45f; // the knife itself; the line does the harm
                yield return W(0.15f);
            }
            yield return W(0.4f);
        }

        // ------------------------------------------------------------------ Odin: the spear, the ravens, the hunt

        private static IEnumerator Gungnir(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 2 : 1); k++)
            {
                var way = f.ToHero;
                var from = f.At;
                Mark.Line(f, from, way, 30f, 3.4f, 1f, f.Damage * 1.5f, E.Light);
                yield return W(0.9f);
                f.Anim?.PlayAction("slash", 0.4f);
                var spear = Bolt.Fire(f, f.Hand, way, f.Damage, Mark.Of(E.Light), 0.5f); spear.Speed = 34f; spear.Life = 1.7f; spear.Returns = true;
                yield return W(0.35f);
                Mark.Line(f, from + way * 28f, -way, 28f, 3.4f, 0.75f, f.Damage * 1.2f, E.Light); // it never misses twice, because it comes back
                yield return W(1f);
            }
        }

        private static IEnumerator RavenDive(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                yield return Rise(f, 12f, 0.45f);
                var to = f.Inside(f.HeroAt);
                Mark.Circle(f, to, 5.5f, 1f, f.Damage * 1.4f, E.Light);
                yield return W(0.75f);
                yield return Travel(f, to, 0.25f, 0f);
                for (int i = 0; i < 12; i++) { var b = Bolt.Fire(f, f.Hand, BossFight.Way(i * 30f + k * 15f), f.Damage * 0.8f, new Color(0.3f, 0.3f, 0.45f), 0.24f); b.Speed = 9f; b.Life = 2.2f; }
                yield return W(0.5f);
            }
        }

        private static IEnumerator WildHunt(BossFight f)
        {
            float a = Random.Range(0, 4) * 90f;
            for (int k = 0; k < (f.Angry ? 5 : 3); k++) // riders cross from one side, then another
            {
                var way = BossFight.Way(a + k * 90f);
                var side = Vector3.Cross(Vector3.up, way);
                float shift = Random.Range(-3f, 3f);
                for (int i = -2; i <= 2; i++)
                {
                    var from = f.Home - way * 21f + side * (i * 7.5f + shift);
                    var b = Bolt.Fire(f, new Vector3(from.x, f.HeroAt.y + 1f, from.z), way, f.Damage, Mark.Of(E.Storm), 0.4f); b.Speed = 15f; b.Life = 2.9f;
                    Mark.Line(f, from, way, 42f, 0.7f, 0.8f, 0f, E.Storm);
                }
                yield return W(0.85f);
            }
        }

        // ------------------------------------------------------------------ Hecate: crossroads and crows

        private static IEnumerator NightFlock(BossFight f)
        {
            float a = Mathf.Atan2(f.ToHero.x, f.ToHero.z) * Mathf.Rad2Deg + 90f;
            for (int k = 0; k < (f.Angry ? 4 : 3); k++, a += 180f)
            {
                var way = BossFight.Way(a);
                var side = Vector3.Cross(Vector3.up, way);
                float gap = Random.Range(-6f, 6f);
                for (int i = -7; i <= 7; i++)
                {
                    if (Mathf.Abs(i * 1.9f - gap) < 2.2f) continue;
                    var b = Bolt.Fire(f, new Vector3(f.HeroAt.x, f.HeroAt.y + 1f, f.HeroAt.z) - way * 13f + side * (i * 1.9f), way, f.Damage * 0.85f, i % 2 == 0 ? Mark.Of(E.Shadow) : new Color(0.3f, 0.15f, 0.4f), 0.24f);
                    b.Wait = 0.45f; b.Speed = 11f; b.Life = 2.4f; b.Weave = 1.2f;
                }
                yield return W(1.15f);
            }
        }

        private static IEnumerator ThreePaths(BossFight f)
        {
            float a = Random.Range(0f, 360f);
            for (int k = 0; k < (f.Angry ? 4 : 2); k++, a += 60f) // one crossroads burns, then the other
            {
                for (int i = 0; i < 3; i++) Mark.Cone(f, f.At, BossFight.Way(a + i * 120f), 62f, 21f, 1.15f, f.Damage * 1.3f, k % 2 == 0 ? E.Shadow : E.Venom);
                yield return W(1.25f);
            }
        }

        private static IEnumerator Witchfire(BossFight f)
        {
            int n = f.Angry ? 5 : 3;
            var lamps = new List<Vector3>();
            for (int i = 0; i < n; i++)
            {
                var at = f.Inside(f.Home + BossFight.Way(i * 360f / n + 30f) * 11f);
                lamps.Add(at + Vector3.up);
                Mark.Circle(f, at, 2f, 0.7f, f.Damage * 0.8f, E.Venom, 4.5f); // her torches, one at each end of the road
            }
            yield return W(0.8f);
            for (int k = 0; k < 4; k++)
            {
                foreach (var l in lamps) { var b = Bolt.Fire(f, l, f.HeroAt - l, f.Damage * 0.8f, Mark.Of(E.Venom), 0.3f); b.Homing = 25f; b.Speed = 8.5f; b.Life = 3f; }
                yield return W(0.75f);
            }
        }

        // ------------------------------------------------------------------ the Elder Oak: slow, huge, everywhere underfoot

        private static IEnumerator RootSnare(BossFight f)
        {
            for (int k = 0; k < (f.Angry ? 3 : 2); k++)
            {
                var at = f.HeroAt;
                float a = Random.Range(0f, 90f);
                for (int i = 0; i < 4; i++) Mark.Line(f, at - BossFight.Way(a + i * 45f) * 8f, BossFight.Way(a + i * 45f), 16f, 1.5f, 1.05f, f.Damage * 1.1f, E.Root);
                yield return W(1.1f);
            }
        }

        private static IEnumerator FallingBoughs(BossFight f)
        {
            for (int i = 0; i < (f.Angry ? 16 : 11); i++)
            {
                var at = i % 3 == 0 ? f.HeroAt : f.Inside(f.HeroAt + BossFight.Way(Random.Range(0f, 360f)) * Random.Range(2.5f, 9f), 20f);
                float size = Random.Range(1.8f, 3.6f);
                Lob(f, at, 1f, Mark.Of(E.Root), 14f);
                Mark.Circle(f, at, size, 1.05f, f.Damage, E.Root);
                yield return W(0.18f);
            }
            yield return W(0.9f);
        }

        private static IEnumerator OldAnger(BossFight f)
        {
            Mark.Circle(f, f.At, 6f, 0.9f, f.Damage * 1.4f, E.Root);
            yield return W(0.9f);
            for (int k = 0; k < (f.Angry ? 4 : 2); k++)
            {
                float gap = Mathf.Atan2(f.ToHero.x, f.ToHero.z) * Mathf.Rad2Deg + Random.Range(-60f, 60f);
                Wave.Roll(f, f.At, BossFight.Reach, 8.5f, f.Damage * 1.2f, E.Root, gap, 55f);
                yield return W(1f);
            }
        }

        // ------------------------------------------------------------------ what they share: how bodies move

        private static Vector3 Around(BossFight f, float turn, float far) => f.Inside(f.HeroAt + BossFight.Turn(f.ToHero, turn + 180f) * far);

        private static void Face(BossFight f, Vector3 at)
        {
            var d = at - f.At; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) f.Boss.transform.rotation = Quaternion.LookRotation(d);
        }

        private static void Place(BossFight f, Vector3 at)
        {
            f.Boss.transform.position = at;
            if (f.Agent == null) return;
            f.Agent.enabled = true;
            if (NavMesh.SamplePosition(at, out var hit, 8f, NavMesh.AllAreas)) f.Agent.Warp(hit.position);
            if (f.Agent.isOnNavMesh) f.Agent.isStopped = true;
        }

        private static void Blink(BossFight f, Vector3 to)
        {
            EterniusVFX.SpawnDeathPuff(f.At + Vector3.up, f.Boss.DarkColor);
            Place(f, to);
            EterniusVFX.SpawnDeathPuff(f.At + Vector3.up, f.Boss.AccentColor);
            Face(f, f.HeroAt);
        }

        private static IEnumerator Travel(BossFight f, Vector3 to, float time, float high)
        {
            if (f.Agent != null) f.Agent.enabled = false;
            var from = f.At;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                float u = t / time;
                f.Boss.transform.position = Vector3.Lerp(from, to, u) + Vector3.up * (4f * high * u * (1f - u));
                yield return null;
            }
            Place(f, to);
        }

        private static IEnumerator Rise(BossFight f, float high, float time)
        {
            if (f.Agent != null) f.Agent.enabled = false;
            var from = f.At;
            for (float t = 0f; t < time; t += Time.deltaTime)
            {
                f.Boss.transform.position = from + Vector3.up * (high * Mathf.SmoothStep(0f, 1f, t / time));
                yield return null;
            }
        }

        // Something thrown high that comes down where the circle is.
        private static void Lob(BossFight f, Vector3 at, float time, Color colour, float drop = 0f)
        {
            var go = new GameObject("Lobbed");
            go.transform.localScale = Vector3.one * 0.7f;
            EterniusSpellFx.Comet(go.transform, colour, 0.4f);
            var l = go.AddComponent<Lobbed>();
            l.From = drop > 0f ? at + new Vector3(2f, drop, 1f) : f.Hand + Vector3.up * 1.5f;
            l.To = at; l.Time_ = time; l.High = drop > 0f ? 0f : 6f;
            go.transform.position = l.From;
            f.Marks.Add(go);
        }

        private class Lobbed : MonoBehaviour
        {
            public Vector3 From, To;
            public float Time_, High;
            private float _t;
            private void Update()
            {
                _t += Time.deltaTime / Time_;
                if (_t >= 1f) { Destroy(gameObject); return; }
                transform.position = Vector3.Lerp(From, To, High > 0f ? _t : _t * _t) + Vector3.up * (4f * High * _t * (1f - _t));
            }
        }

        // A see-through copy of the boss itself. Returns where it stands.
        private static Vector3 Double(BossFight f, Vector3 at, Color colour, float seconds)
        {
            var body = f.Boss.transform.childCount > 0 ? f.Boss.transform.GetChild(0) : null;
            if (body == null) return at;
            var go = UnityEngine.Object.Instantiate(body.gameObject, at + Vector3.up * (body.position.y - f.At.y), Quaternion.LookRotation((f.HeroAt - at).sqrMagnitude > 0.1f ? new Vector3(f.HeroAt.x - at.x, 0f, f.HeroAt.z - at.z) : Vector3.forward) * body.localRotation);
            go.name = "BossDouble";
            go.transform.localScale = body.lossyScale;
            foreach (var s in go.GetComponentsInChildren<MonoBehaviour>()) UnityEngine.Object.Destroy(s);
            var ghost = new Material(EterniusVFX.Glow()) { mainTexture = EterniusBossMark.Veins };
            if (ghost.HasProperty("_BaseMap")) ghost.SetTexture("_BaseMap", EterniusBossMark.Veins);
            var tint = new Color(colour.r * 0.45f, colour.g * 0.45f, colour.b * 0.45f, 0.55f);
            ghost.color = tint;
            if (ghost.HasProperty("_BaseColor")) ghost.SetColor("_BaseColor", tint);
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer) { r.enabled = false; continue; }
                var all = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < all.Length; i++) all[i] = ghost;
                r.sharedMaterials = all;
            }
            UnityEngine.Object.Destroy(ghost, seconds + 0.1f);
            UnityEngine.Object.Destroy(go, seconds);
            f.Marks.Add(go);
            EterniusVFX.SpawnDeathPuff(at + Vector3.up, colour);
            return at;
        }
    }
}
