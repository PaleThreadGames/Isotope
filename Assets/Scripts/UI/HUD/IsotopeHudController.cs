using System.Collections;
using Isotope.Core;
using Isotope.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Isotope.UI.HUD
{
    /// <summary>
    /// Root coordinator for ISOTOPE's analog diegetic uGUI HUD.
    /// Automatically resolves ISO-08 via PlayerReferenceSO (with FindFirstObjectByType fallback),
    /// routes resource add/deplete animations to modular sub-views, and executes strictly analog
    /// Nuclear Jitter (0.28s / 0.56s Cathode) and "Tap the Glass" physical bezel jolts.
    /// </summary>
    public class IsotopeHudController : MonoBehaviour
    {
        [Header("Player Binding")]
        [SerializeField] PlayerReferenceSO playerReference;
        [SerializeField] PlayerHealth fallbackPlayerHealth;

        [Header("HUD Modular Sub-Views")]
        [SerializeField] NucleusHudView nucleusView;
        [SerializeField] ConductivityMeterView conductivityView;
        [SerializeField] CoreDialView coreDialView;
        [SerializeField] SurvivalDreadPodView survivalDreadView;

        [Header("Analog Feedback Overlays (Zero Digital Glitches)")]
        [SerializeField] RectTransform hudShakeRoot;
        [SerializeField] Image nuclearJitterAmberFlash;
        [SerializeField] Image criticalCohesionVignette;

        PlayerHealth _health;
        PlayerSurvivalTelemetry _telemetry;
        Vector2 _restAnchoredPos;
        Coroutine _jitterRoutine;
        Coroutine _tapGlassRoutine;
        bool _wasDriftActive;

        public void ConfigureReferences(
            PlayerReferenceSO playerRef,
            NucleusHudView nucleus,
            ConductivityMeterView conductivity,
            CoreDialView coreDial,
            SurvivalDreadPodView survivalDread,
            RectTransform shakeRoot,
            Image jitterFlash,
            Image critVignette)
        {
            playerReference = playerRef;
            nucleusView = nucleus;
            conductivityView = conductivity;
            coreDialView = coreDial;
            survivalDreadView = survivalDread;
            hudShakeRoot = shakeRoot;
            nuclearJitterAmberFlash = jitterFlash;
            criticalCohesionVignette = critVignette;
        }

        void Start()
        {
            if (hudShakeRoot != null)
                _restAnchoredPos = hudShakeRoot.anchoredPosition;

            TryBindPlayer();
        }

        void OnDestroy()
        {
            UnbindPlayer();
        }

        void Update()
        {
            if (_health == null)
            {
                TryBindPlayer();
                if (_health == null)
                    return;
            }

            bool drift = _telemetry != null && _telemetry.IsResonanceDriftActive;

            if (conductivityView != null)
                conductivityView.Refresh(drift);

            if (survivalDreadView != null)
                survivalDreadView.Refresh();

            if (coreDialView != null && _health.IsFieldPurging)
                coreDialView.Refresh();

            if (nucleusView != null && drift != _wasDriftActive)
            {
                _wasDriftActive = drift;
                nucleusView.RefreshAll(driftActive: drift);
            }

            if (criticalCohesionVignette != null)
            {
                float targetAlpha = _health.IsCriticalCohesion
                    ? (0.20f + Mathf.Sin(Time.unscaledTime * 6.5f) * 0.12f)
                    : 0f;
                Color c = criticalCohesionVignette.color;
                c.a = Mathf.MoveTowards(c.a, targetAlpha, Time.unscaledDeltaTime * 2.5f);
                criticalCohesionVignette.color = c;
            }
        }

        public void TryBindPlayer()
        {
            PlayerHealth resolved = null;

            if (playerReference != null && playerReference.Target != null)
                resolved = playerReference.Target.GetComponent<PlayerHealth>();

            if (resolved == null)
                resolved = fallbackPlayerHealth;

            if (resolved == null)
                resolved = FindFirstObjectByType<PlayerHealth>();

            if (resolved == null || resolved == _health)
                return;

            UnbindPlayer();
            _health = resolved;
            _telemetry = _health.GetComponent<PlayerSurvivalTelemetry>();

            _health.OnStateChanged += HandleHealthStateChanged;
            _health.OnProtonAdded += HandleProtonAdded;
            _health.OnProtonDepleted += HandleProtonDepleted;
            _health.OnIonChanged += HandleIonChanged;
            _health.OnNuclearJitterTriggered += HandleNuclearJitter;
            _health.OnCoreChanged += HandleCoreChanged;
            _health.OnFieldPurgeChanged += HandleFieldPurgeChanged;

            if (_telemetry != null)
            {
                _telemetry.OnTelemetryChanged += HandleTelemetryChanged;
                _telemetry.OnBatterySiphonJolt += HandleBatterySiphonJolt;
                _telemetry.OnTapTheGlassTriggered += HandleTapTheGlass;
            }

            if (nucleusView != null) nucleusView.Bind(_health);
            if (conductivityView != null) conductivityView.Bind(_health);
            if (coreDialView != null) coreDialView.Bind(_health, _telemetry);
            if (survivalDreadView != null) survivalDreadView.Bind(_health, _telemetry);
        }

        private void UnbindPlayer()
        {
            if (_health != null)
            {
                _health.OnStateChanged -= HandleHealthStateChanged;
                _health.OnProtonAdded -= HandleProtonAdded;
                _health.OnProtonDepleted -= HandleProtonDepleted;
                _health.OnIonChanged -= HandleIonChanged;
                _health.OnNuclearJitterTriggered -= HandleNuclearJitter;
                _health.OnCoreChanged -= HandleCoreChanged;
                _health.OnFieldPurgeChanged -= HandleFieldPurgeChanged;
                _health = null;
            }

            if (_telemetry != null)
            {
                _telemetry.OnTelemetryChanged -= HandleTelemetryChanged;
                _telemetry.OnBatterySiphonJolt -= HandleBatterySiphonJolt;
                _telemetry.OnTapTheGlassTriggered -= HandleTapTheGlass;
                _telemetry = null;
            }
        }

        private void HandleHealthStateChanged()
        {
            bool drift = _telemetry != null && _telemetry.IsResonanceDriftActive;
            if (nucleusView != null) nucleusView.RefreshAll(drift);
            if (conductivityView != null) conductivityView.Refresh(drift);
            if (coreDialView != null) coreDialView.Refresh();
        }

        private void HandleProtonAdded(int slotIndex)
        {
            if (nucleusView != null)
                nucleusView.PlayProtonAddedAnimation(slotIndex);
        }

        private void HandleProtonDepleted(int slotIndex, bool isDecay)
        {
            if (nucleusView != null)
                nucleusView.PlayProtonDepletedAnimation(slotIndex, isDecay);
        }

        private void HandleIonChanged(float currentIon, float delta)
        {
            if (conductivityView != null)
                conductivityView.TriggerIonDeltaAnimation(delta);
        }

        private void HandleCoreChanged(SubatomicCoreType core)
        {
            if (coreDialView != null) coreDialView.Refresh();
            if (nucleusView != null) nucleusView.RefreshAll(_telemetry != null && _telemetry.IsResonanceDriftActive);
        }

        private void HandleFieldPurgeChanged(bool active, float remaining, SubatomicCoreType pending)
        {
            if (coreDialView != null) coreDialView.Refresh();
        }

        private void HandleTelemetryChanged()
        {
            bool drift = _telemetry != null && _telemetry.IsResonanceDriftActive;
            if (nucleusView != null) nucleusView.RefreshAll(drift);
            if (coreDialView != null) coreDialView.Refresh();
            if (survivalDreadView != null) survivalDreadView.Refresh();
        }

        private void HandleBatterySiphonJolt()
        {
            if (survivalDreadView != null)
                survivalDreadView.PlayBatterySiphonJolt();
        }

        private void HandleNuclearJitter(float duration)
        {
            if (_jitterRoutine != null)
                StopCoroutine(_jitterRoutine);
            _jitterRoutine = StartCoroutine(NuclearJitterRoutine(duration));
        }

        private void HandleTapTheGlass()
        {
            if (_tapGlassRoutine != null)
                StopCoroutine(_tapGlassRoutine);
            _tapGlassRoutine = StartCoroutine(TapGlassJoltRoutine());
        }

        /// <summary>
        /// Strictly analog CRT magnetic-sync frame rattle + sepia-amber exposure flash (ZERO pixel glitches).
        /// </summary>
        private IEnumerator NuclearJitterRoutine(float duration)
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float t = elapsed / Mathf.Max(0.01f, duration);
                float amp = Mathf.Lerp(9f, 1.5f, t);

                if (hudShakeRoot != null)
                {
                    float ox = Mathf.Sin(elapsed * 95f) * amp;
                    float oy = Mathf.Cos(elapsed * 72f) * (amp * 0.45f);
                    hudShakeRoot.anchoredPosition = _restAnchoredPos + new Vector2(ox, oy);
                }

                if (nuclearJitterAmberFlash != null)
                {
                    float flashAlpha = (1f - t) * 0.24f;
                    nuclearJitterAmberFlash.color = new Color(1f, 0.70f, 0.28f, flashAlpha);
                }

                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            if (hudShakeRoot != null)
                hudShakeRoot.anchoredPosition = _restAnchoredPos;
            if (nuclearJitterAmberFlash != null)
                nuclearJitterAmberFlash.color = new Color(1f, 0.70f, 0.28f, 0f);

            _jitterRoutine = null;
        }

        private IEnumerator TapGlassJoltRoutine()
        {
            if (hudShakeRoot == null)
                yield break;

            Vector2[] offsets =
            {
                new Vector2(6f, -4f),
                new Vector2(-4f, 3f),
                new Vector2(2f, -1f),
                Vector2.zero
            };

            foreach (Vector2 off in offsets)
            {
                hudShakeRoot.anchoredPosition = _restAnchoredPos + off;
                yield return new WaitForSecondsRealtime(0.045f);
            }

            _tapGlassRoutine = null;
        }
    }
}
