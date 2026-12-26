using UnityEngine;
using UnityEngine.Rendering;

namespace Eternius.Gameplay
{
    /// <summary>A void shield: a writhing bubble in the hero's colour with motes orbiting it.</summary>
    public class EterniusShieldFx : MonoBehaviour
    {
        private Transform _bubble, _motes;
        private Material _mat;
        private float _born;

        private static readonly Vector3 Size = new Vector3(2f, 2.5f, 2f); // metres across

        public static GameObject Create(Transform parent, Color colour)
        {
            var go = new GameObject("ShieldFx");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            var fx = go.AddComponent<EterniusShieldFx>();

            var bubble = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            bubble.name = "Bubble";
            Destroy(bubble.GetComponent<Collider>());
            bubble.transform.SetParent(go.transform, false);
            bubble.transform.localScale = Size;
            fx._bubble = bubble.transform;
            fx._mat = new Material(Resources.Load<Shader>("VoidShield"));
            fx._mat.SetColor("_Colour", colour);
            var renderer = bubble.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = fx._mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;

            fx._motes = fx.Motes(colour);
            return go;
        }

        // sparks that ride round the outside of the bubble, drawing tails behind them
        private Transform Motes(Color colour)
        {
            var go = new GameObject("Motes");
            go.transform.SetParent(transform, false);
            go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.13f);
            main.startColor = colour * 2f;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = 30f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 1.08f;
            shape.radiusThickness = 0f;

            var orbit = ps.velocityOverLifetime;
            orbit.enabled = true;
            orbit.orbitalX = 0f; orbit.orbitalY = 0f; orbit.orbitalZ = 2.6f;

            var trails = ps.trails;
            trails.enabled = true;
            trails.lifetime = 0.25f;
            trails.widthOverTrail = 0.6f;
            trails.minVertexDistance = 0.04f;

            var fade = ps.colorOverLifetime;
            fade.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
            fade.color = g;

            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = r.trailMaterial = EterniusVFX.GlowMaterial();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go.transform;
        }

        private void OnEnable()
        {
            _born = Time.time;
            if (_motes != null) _motes.GetComponent<ParticleSystem>().Play();
        }

        private void Update()
        {
            if (_bubble == null) return;
            // snaps out as it is cast, then breathes
            float grow = Mathf.Clamp01((Time.time - _born) * 5f);
            float breath = 1f + Mathf.Sin(Time.time * 3f) * 0.025f;
            _bubble.localScale = Size * ((0.3f + 0.7f * grow) * breath);
        }

        private void OnDestroy()
        {
            if (_mat != null) Destroy(_mat);
        }
    }
}
