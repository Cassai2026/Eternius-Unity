using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>
    /// How a monster dies: it goes down a piece at a time (see EterniusFall), lies still for a moment, then chars black
    /// and crumbles into the ground in a shower of embers.
    /// </summary>
    public class EterniusDeath : MonoBehaviour
    {
        private const float Burn = 1.25f;
        /// <summary>How long it takes from the last blow until nothing is left.</summary>
        public float Length { get; private set; } = 2.3f;
        private EterniusFall _falling;
        private float _lands, _rests;
        private float _born;
        private Color _ember;
        private Vector3 _pos, _scale;
        private float _high;
        private Renderer[] _rs;
        private MaterialPropertyBlock _block;
        private ParticleSystem _sparks;
        private bool _slammed, _settled;
        private float _floor, _speed; // killed in mid-air: it drops to here first
        private bool _drops;

        /// <param name="ownFall">How long the model's own falling clip lasts; 0 when it has none and needs one made.</param>
        public void Begin(Color ember, float ownFall = 0f)
        {
            _ember = ember;
            _born = Time.time;
            _pos = transform.position;
            _scale = transform.localScale;
            _rs = GetComponentsInChildren<Renderer>();
            _block = new MaterialPropertyBlock();
            var b = new Bounds(_pos + Vector3.up, Vector3.one);
            foreach (var r in _rs) if (!(r is ParticleSystemRenderer)) b.Encapsulate(r.bounds);
            _high = Mathf.Clamp(b.max.y - _pos.y, 0.8f, 7f);

            _rests = Mathf.Clamp(ownFall, 1f, 4f);
            _lands = _rests * 0.64f;
            _floor = EterniusLanding.Floor(_pos, transform);
            _drops = _pos.y - _floor > 0.25f;
            float wait = _drops ? Mathf.Sqrt(2f * (_pos.y - _floor) / 20f) : 0f;
            if (ownFall <= 0f)
            {
                foreach (var a in GetComponentsInChildren<Animation>()) a.Stop(); // or its own clip picks it up again
                _falling = new EterniusFall(transform, _high, _floor);
                _lands = _falling.Lands;
                _rests = _falling.Rests;
            }
            Length = _rests + Burn + wait;

            var go = new GameObject("Embers");
            go.transform.position = _pos + Vector3.up * _high * 0.3f;
            _sparks = go.AddComponent<ParticleSystem>();
            var pr = go.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = EterniusVFX.Glow();
            var main = _sparks.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.3f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.24f);
            main.startColor = new ParticleSystem.MinMaxGradient(ember, Color.Lerp(ember, Color.white, 0.5f));
            main.gravityModifier = -0.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = _sparks.emission;
            em.rateOverTime = 0f;
            var sh = _sparks.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(_high * 0.55f, _high * 0.5f, _high * 0.55f);
            Destroy(go, Length + 1.6f);
        }

        private void LateUpdate()
        {
            if (_drops)
            {
                _speed += 20f * Time.deltaTime;
                _pos.y = Mathf.Max(_floor, _pos.y - _speed * Time.deltaTime);
                transform.position = _pos;
                _born = Time.time;
                if (_pos.y > _floor) return;
                _drops = false;
                if (_falling != null) _falling = new EterniusFall(transform, _high, _floor); // from where it came down
            }
            float t = Time.time - _born;
            float burn = Mathf.Clamp01((t - _rests) / Burn);
            if (burn <= 0f) _falling?.Pose(t);
            else if (!_settled) { _settled = true; _falling?.Pose(_rests); }
            transform.localScale = Vector3.Scale(_scale, new Vector3(1f, 1f - burn * 0.6f, 1f));
            transform.position = _pos + Vector3.down * (burn * burn * _high * 0.3f);

            if (!_slammed && t >= _lands)
            {
                _slammed = true;
                EterniusHeroController.SpawnExpandingRing(_pos + Vector3.up * 0.15f, _high * 1.1f, _ember, 0.4f);
                _sparks.Emit(18);
            }
            if (_sparks != null && t > _rests - 0.2f && burn < 0.9f) _sparks.Emit(Mathf.CeilToInt(Time.deltaTime * 150f));

            // char: the colour drains to black with a last glow of heat in it
            var tone = Color.Lerp(Color.white, Color.Lerp(new Color(0.06f, 0.04f, 0.04f), _ember * 0.35f, 1f - burn), Mathf.Clamp01((t - _lands) / (_rests - _lands + 0.35f)));
            tone.a = 1f;
            _block.SetColor("baseColorFactor", tone);
            _block.SetColor("_BaseColor", tone);
            foreach (var r in _rs) if (r != null && !(r is ParticleSystemRenderer)) r.SetPropertyBlock(_block);
        }
    }
}
