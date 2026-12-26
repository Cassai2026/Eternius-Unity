using UnityEngine;

namespace Eternius.Gameplay
{
    /// <summary>Shooting a bow: side on, bow arm out, the arrow drawn to the cheek and let go. The bodies only have
    /// sword moves, so the arms are posed here on top of whatever the legs are doing.</summary>
    [DefaultExecutionOrder(200)] // after the animation code
    public class EterniusBowArm : MonoBehaviour
    {
        private const float Hold = 0.9f; // stays ready this long after the last arrow

        private Transform _spine, _head, _leftArm, _leftForearm, _leftHand, _rightArm, _rightForearm, _rightHand, _arrow;
        private float _shotAt = -99f, _gap = 0.3f, _ready;
        private Vector3 _way = Vector3.forward;
        private Quaternion _leftPalm, _rightPalm;

        public void Init(Transform body)
        {
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
                switch (t.name.Substring(t.name.IndexOf(':') + 1))
                {
                    case "Spine1": _spine = t; break;
                    case "Head": _head = t; break;
                    case "LeftArm": _leftArm = t; break;
                    case "LeftForeArm": _leftForearm = t; break;
                    case "LeftHand": _leftHand = t; break;
                    case "RightArm": _rightArm = t; break;
                    case "RightForeArm": _rightForearm = t; break;
                    case "RightHand": _rightHand = t; break;
                }
            if (_leftHand != null) _leftPalm = Quaternion.Inverse(EterniusClasses.Palm(body.gameObject, _leftHand));
            if (_rightHand != null) _rightPalm = Quaternion.Inverse(EterniusClasses.Palm(body.gameObject, _rightHand));
            _arrow = new GameObject("NockedArrow").transform;
            _arrow.SetParent(transform, false);
            EterniusClasses.ArrowBody(_arrow);
            _arrow.gameObject.SetActive(false);
        }

        /// <summary>An arrow has just left the bow; the next can follow after this many seconds.</summary>
        public void Loose(Vector3 way, float gap)
        {
            _shotAt = Time.time;
            _gap = Mathf.Max(0.12f, gap);
            _way = way;
        }

        private void LateUpdate()
        {
            var hero = EterniusHeroController.Instance;
            if (hero == null || _spine == null || _leftHand == null || _rightHand == null || _rightForearm == null || _leftForearm == null) return;
            Transform body = hero.transform;
            float since = Time.time - _shotAt;
            _ready = Mathf.MoveTowards(_ready, since < Hold ? 1f : 0f, Time.deltaTime / (since < Hold ? 0.07f : 0.3f));
            float w = Mathf.SmoothStep(0f, 1f, _ready);

            // at rest the bow is simply kept upright in the hand
            Quaternion rest = Quaternion.LookRotation(Quaternion.AngleAxis(8f, body.forward) * Vector3.up, body.forward);
            if (w <= 0f)
            {
                transform.rotation = rest;
                if (_arrow.gameObject.activeSelf) _arrow.gameObject.SetActive(false);
                return;
            }

            // the aim follows the body as it turns, and keeps the slope of the shot
            Vector3 way = body.forward;
            way.y = Mathf.Clamp(_way.y, -0.6f, 0.6f);
            way.Normalize();
            Vector3 up = Vector3.ProjectOnPlane(Vector3.up, way).normalized;

            // left shoulder to the target, eyes still on it
            Quaternion look = _head != null ? _head.rotation : Quaternion.identity;
            _spine.rotation = Quaternion.AngleAxis(58f * w, Vector3.up) * _spine.rotation;
            if (_head != null) _head.rotation = Quaternion.Slerp(_head.rotation, look, 0.85f);

            // the bow arm, straight out
            Point(_leftArm, _leftForearm, way, w);
            Point(_leftForearm, _leftHand, way, w);
            Turn(_leftForearm, _leftHand, _leftPalm, way, up, w); // thumb up round the grip
            transform.rotation = Quaternion.Slerp(rest, Quaternion.LookRotation(up, way), w);

            // the string hand: a flick back as it lets go, forward for the next arrow, then drawn to the cheek
            Vector3 grip = transform.position;
            Vector3 eye = _head != null ? _head.position : _rightArm.position + Vector3.up * 0.25f;
            Vector3 cheek = eye + way * 0.06f - up * 0.06f + body.right * 0.10f;
            Vector3 nock = grip - way * 0.24f;
            float t = since / _gap;
            Vector3 at;
            if (t < 0.18f) at = cheek - way * (0.10f * t / 0.18f);
            else if (t < 0.5f) at = Vector3.Lerp(cheek - way * 0.10f, nock, Mathf.SmoothStep(0f, 1f, (t - 0.18f) / 0.32f));
            else at = Vector3.Lerp(nock, cheek, Mathf.SmoothStep(0f, 1f, (t - 0.5f) / 0.45f));
            Reach(at, -way * 0.6f + body.right + up * 0.25f, w);
            Turn(_rightForearm, _rightHand, _rightPalm, (grip - _rightHand.position).normalized, up, w); // fingers on the string, thumb up

            bool nocked = t >= 0.5f && since < Hold;
            if (_arrow.gameObject.activeSelf != nocked) _arrow.gameObject.SetActive(nocked);
            if (nocked)
            {
                Vector3 along = (grip + up * 0.03f - _rightHand.position).normalized;
                _arrow.rotation = Quaternion.LookRotation(along);
                _arrow.position = _rightHand.position + along * 0.52f; // the feathers sit in the fingers
            }
        }

        // Sets a hand by where its fingers and thumb point. The forearm takes half of the twist, as a real one does.
        private static void Turn(Transform forearm, Transform hand, Quaternion palm, Vector3 fingers, Vector3 thumb, float w)
        {
            Quaternion to = Quaternion.LookRotation(Vector3.ProjectOnPlane(thumb, fingers), fingers) * palm;
            Vector3 line = (hand.position - forearm.position).normalized;
            Quaternion change = to * Quaternion.Inverse(hand.rotation);
            float along = Vector3.Dot(new Vector3(change.x, change.y, change.z), line);
            float twist = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(along, change.w) * Mathf.Rad2Deg);
            Quaternion from = hand.rotation;
            forearm.rotation = Quaternion.AngleAxis(twist * 0.5f * w, line) * forearm.rotation;
            hand.rotation = Quaternion.Slerp(from, to, w);
        }

        private static void Point(Transform bone, Transform end, Vector3 way, float w)
        {
            Quaternion to = Quaternion.FromToRotation(end.position - bone.position, way) * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, to, w);
        }

        // Bends the right arm so that the hand lands on the point, with the elbow out to the given side.
        private void Reach(Vector3 at, Vector3 elbowSide, float w)
        {
            Vector3 from = _rightArm.position;
            float a = Vector3.Distance(from, _rightForearm.position), b = Vector3.Distance(_rightForearm.position, _rightHand.position);
            Vector3 to = at - from;
            float c = Mathf.Clamp(to.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.01f);
            to.Normalize();
            float x = (a * a - b * b + c * c) / (2f * c);
            Vector3 side = Vector3.ProjectOnPlane(elbowSide, to).normalized;
            Vector3 elbow = from + to * x + side * Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            Vector3 hand = from + to * c;
            Point(_rightArm, _rightForearm, elbow - from, w);
            Point(_rightForearm, _rightHand, hand - _rightForearm.position, w);
        }
    }
}
