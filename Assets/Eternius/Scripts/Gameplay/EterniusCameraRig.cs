using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Eternius.Gameplay
{
    public class EterniusCameraRig : MonoBehaviour
    {
        public CinemachineCamera cmCamera;
        public CinemachineOrbitalFollow orbitalFollow;
        public float minRadius = 6f;
        public float maxRadius = 14f;
        public float exploreRadius = 7.2f;
        public float startPitch = 17f;
        /// <summary>How far back the camera sits.</summary>
        public float Radius { get => _targetRadius; set => _targetRadius = value; }
        public float bossRadius = 11.2f;
        public float orbitSensitivity = 0.22f;
        public float zoomSensitivity = 0.008f;

        private float _targetRadius = 7.2f;
        private float _yaw;
        private float _pitch = 17f;

        private void Awake()
        {
            if (cmCamera == null) cmCamera = GetComponent<CinemachineCamera>();
            if (orbitalFollow == null) orbitalFollow = GetComponent<CinemachineOrbitalFollow>();
            _targetRadius = exploreRadius;
            if (orbitalFollow != null)
            {
                _yaw = orbitalFollow.HorizontalAxis.Value;
                _pitch = Mathf.Clamp(orbitalFollow.VerticalAxis.Value, 12f, 62f);
            }
        }

        public void SetView(float radius, float pitch)
        {
            _targetRadius = radius;
            _pitch = pitch;
        }

        public void AttachTarget(Transform pivot, float initialYawDeg)
        {
            if (cmCamera != null)
            {
                cmCamera.Follow = pivot;
                cmCamera.LookAt = pivot;
            }
            _yaw = initialYawDeg;
            _pitch = startPitch;
            _targetRadius = exploreRadius;
            ApplyAxes();
        }

        private void Update()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                if (mouse.rightButton.isPressed)
                {
                    Vector2 delta = mouse.delta.ReadValue();
                    _yaw += delta.x * orbitSensitivity;
                    _pitch = Mathf.Clamp(_pitch - delta.y * orbitSensitivity * 0.85f, 12f, 62f);
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    // one wheel click reads as 1 or as 120 depending on the input settings
                    float clicks = Mathf.Abs(scroll) >= 20f ? scroll / 120f : scroll;
                    _targetRadius = Mathf.Clamp(_targetRadius - clicks * 1.2f, minRadius, maxRadius);
                }
            }

            if (EterniusGameLoop.Instance != null && EterniusGameLoop.Instance.ActiveBoss != null && EterniusGameLoop.Instance.ActiveBoss.IsAlive)
                _targetRadius = Mathf.Max(_targetRadius, bossRadius);

            ApplyAxes();
        }

        private void ApplyAxes()
        {
            if (orbitalFollow == null) return;
            orbitalFollow.HorizontalAxis.Value = _yaw;
            orbitalFollow.VerticalAxis.Value = _pitch;
            orbitalFollow.Radius = Mathf.Lerp(orbitalFollow.Radius, _targetRadius, Time.deltaTime * 5f);
        }
    }
}
