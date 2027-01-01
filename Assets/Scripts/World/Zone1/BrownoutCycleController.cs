using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Isotope.World.Zone1
{
    /// <summary>
    /// Controls the 45-second backup generator brownout cycle in Zone 1's outer perimeter wing.
    /// Toggles outer-wing 2D lights between warm tungsten-amber (#E89A3C) and emergency red (#FF2A2A),
    /// firing OnBrownoutStarted and OnPowerRestored events for dormant scavengers and hazards.
    /// </summary>
    public class BrownoutCycleController : MonoBehaviour
    {
        public static readonly Color TungstenAmber = new Color(0.910f, 0.604f, 0.235f, 1f); // #E89A3C
        public static readonly Color EmergencyRed = new Color(1.000f, 0.165f, 0.165f, 1f);  // #FF2A2A

        [Header("Cycle Timing (Seconds)")]
        [SerializeField] private float cycleDuration = 45f;
        [SerializeField] private float brownoutDuration = 15f;
        [SerializeField] private bool startInBrownout = false;

        [Header("Controlled Outer-Wing Lights")]
        [SerializeField] private List<Light2D> outerWingLights = new List<Light2D>();

        [Header("Light Settings")]
        [SerializeField] private Color normalColor = new Color(0.910f, 0.604f, 0.235f, 1f);
        [SerializeField] private Color brownoutColor = new Color(1.000f, 0.165f, 0.165f, 1f);
        [SerializeField] private float normalIntensity = 1.2f;
        [SerializeField] private float brownoutIntensity = 0.75f;
        [SerializeField] private float transitionSpeed = 6f;

        private float _cycleTimer;
        private bool _isBrownoutActive;
        private Color _targetColor;
        private float _targetIntensity;

        public bool IsBrownoutActive => _isBrownoutActive;
        public float CycleDuration => cycleDuration;
        public float BrownoutDuration => brownoutDuration;
        public float CycleElapsed => _cycleTimer;

        public event Action OnBrownoutStarted;
        public event Action OnPowerRestored;

        private void Awake()
        {
            normalColor = TungstenAmber;
            brownoutColor = EmergencyRed;
            float normalDuration = Mathf.Max(1f, cycleDuration - brownoutDuration);
            _cycleTimer = startInBrownout ? normalDuration : 0f;
            SetBrownoutState(startInBrownout, invokeEvents: false, immediate: true);
        }

        private void Update()
        {
            if (cycleDuration <= 0f) return;

            _cycleTimer += Time.deltaTime;
            if (_cycleTimer >= cycleDuration)
            {
                _cycleTimer -= cycleDuration;
            }

            float normalDuration = Mathf.Max(0f, cycleDuration - brownoutDuration);
            bool shouldBeBrownout = _cycleTimer >= normalDuration;

            if (shouldBeBrownout != _isBrownoutActive)
            {
                SetBrownoutState(shouldBeBrownout, invokeEvents: true, immediate: false);
            }

            UpdateLightsSmooth();
        }

        /// <summary>
        /// Assigns the Light2D instances controlled by this generator cycle.
        /// </summary>
        public void SetControlledLights(IEnumerable<Light2D> lights)
        {
            outerWingLights.Clear();
            if (lights != null)
            {
                outerWingLights.AddRange(lights);
            }
            ApplyLightsImmediate();
        }

        private void SetBrownoutState(bool active, bool invokeEvents, bool immediate)
        {
            _isBrownoutActive = active;
            _targetColor = active ? brownoutColor : normalColor;
            _targetIntensity = active ? brownoutIntensity : normalIntensity;

            if (immediate)
            {
                ApplyLightsImmediate();
            }

            if (!invokeEvents) return;

            if (active)
            {
                OnBrownoutStarted?.Invoke();
            }
            else
            {
                OnPowerRestored?.Invoke();
            }
        }

        private void ApplyLightsImmediate()
        {
            for (int i = 0; i < outerWingLights.Count; i++)
            {
                Light2D light2D = outerWingLights[i];
                if (light2D == null) continue;
                light2D.color = _targetColor;
                light2D.intensity = _targetIntensity;
            }
        }

        private void UpdateLightsSmooth()
        {
            float step = Time.deltaTime * transitionSpeed;
            for (int i = 0; i < outerWingLights.Count; i++)
            {
                Light2D light2D = outerWingLights[i];
                if (light2D == null) continue;
                light2D.color = Color.Lerp(light2D.color, _targetColor, step);
                light2D.intensity = Mathf.Lerp(light2D.intensity, _targetIntensity, step);
            }
        }
    }
}
