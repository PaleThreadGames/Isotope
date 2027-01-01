using System;
using Isotope.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Isotope.Player
{
    /// <summary>
    /// Tracks ISO-08's diegetic survival-horror telemetry for the HUD:
    /// Tungsten-Halogen Arc Lamp battery & Dry-Cell Spools, Dual-Signature Dread (Acoustic dB & EM uT),
    /// Isotope-Chamber Plasma Bubbles, Deuterium Scrubber, Polarity Inverter, Analog Tape Deck,
    /// and Singularity Cradle Analog Resonance Drift ("Tap the Glass").
    /// </summary>
    public class PlayerSurvivalTelemetry : MonoBehaviour
    {
        public const float LowBeamDrainPerSec = 1.2f;
        public const float HighBeamDrainPerSec = 6.0f;
        public const float BlackoutTricklePerSec = 1.5f;
        public const float EmergencySiphonIonCost = 15.0f;
        public const float EmergencySiphonBatteryGain = 40.0f;
        public const float TapGlassRecalibrationSeconds = 3.5f;

        public event Action OnTelemetryChanged;
        public event Action OnBatterySiphonJolt;
        public event Action OnTapTheGlassTriggered;

        [Header("Core Links")]
        [SerializeField] PlayerHealth playerHealth;

        [Header("Active Biome Context")]
        [SerializeField] HudBiomeContext biomeContext = HudBiomeContext.SubterraneanCrypts;

        [Header("Tungsten-Halogen Arc Lamp")]
        [SerializeField] ArcLampMode lampMode = ArcLampMode.LowBeam;
        [SerializeField, Range(0f, 100f)] float batteryPercent = 100f;
        [SerializeField, Range(0, 3)] int dryCellSpools = 2;

        [Header("Dual-Signature Dread & Stealth")]
        [SerializeField] bool isIdleChokeActive = false;
        [SerializeField, Range(0f, 100f)] float acousticDecibels = 35f;
        [SerializeField, Range(0f, 100f)] float electricalMicroTesla = 35f;

        [Header("Isotope-Chamber Plasma Bubbles")]
        [SerializeField] bool hasDelayedBreederOverclock = false;
        [SerializeField, Range(0, 3)] int activePlasmaBubbles = 0;

        [Header("Contextual Biome Instruments")]
        [SerializeField, Range(0f, 100f)] float scrubberSaturation = 0f;
        [SerializeField] bool isGravityInverted = false;
        [SerializeField] bool isResonanceDriftActive = false;

        [Header("Analog Tape Deck & Chronometer")]
        [SerializeField] bool isTapePlaying = false;
        [SerializeField] string activeTapeLabel = "LOG 8-00 // DR. ARIS THORNE";
        [SerializeField] bool showSpeedrunChronometer = false;

        [Header("Optional Play-Mode HUD Test Hotkeys (Sandbox Verification)")]
        [SerializeField] bool enableDebugHotkeys = true;

        float _acousticHoldUntil;
        float _recalibratedUntil;
        float _runElapsedSeconds;

        public HudBiomeContext BiomeContext => biomeContext;
        public ArcLampMode LampMode => lampMode;
        public float BatteryPercent => batteryPercent;
        public bool IsLowBattery => batteryPercent < 15f;
        public int DryCellSpools => Mathf.Clamp(dryCellSpools, 0, 3);
        public bool IsIdleChokeActive => isIdleChokeActive;
        public float AcousticDecibels => acousticDecibels;
        public float ElectricalMicroTesla => electricalMicroTesla;
        public int MaxPlasmaBubbles => hasDelayedBreederOverclock ? 3 : 2;
        public int ActivePlasmaBubbles => Mathf.Clamp(activePlasmaBubbles, 0, MaxPlasmaBubbles);
        public float ScrubberSaturation => Mathf.Clamp(scrubberSaturation, 0f, 100f);
        public bool IsGravityInverted => isGravityInverted;
        public bool IsResonanceDriftActive => isResonanceDriftActive && Time.time >= _recalibratedUntil;
        public bool IsTapePlaying => isTapePlaying;
        public string ActiveTapeLabel => activeTapeLabel;
        public bool ShowSpeedrunChronometer => showSpeedrunChronometer;
        public float RunElapsedSeconds => _runElapsedSeconds;

        void Awake()
        {
            if (playerHealth == null)
                playerHealth = GetComponent<PlayerHealth>();
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _runElapsedSeconds += dt;

            // 1. Arc Lamp Battery Economy
            if (lampMode == ArcLampMode.LowBeam)
                batteryPercent = Mathf.Max(0f, batteryPercent - LowBeamDrainPerSec * dt);
            else if (lampMode == ArcLampMode.HighBeamUV)
                batteryPercent = Mathf.Max(0f, batteryPercent - HighBeamDrainPerSec * dt);
            else if (!isIdleChokeActive)
                batteryPercent = Mathf.Min(100f, batteryPercent + BlackoutTricklePerSec * dt);

            // 2. Smooth Acoustic dB & Electrical uT telemetry
            float targetDb = isIdleChokeActive ? 5f : 35f;
            if (lampMode == ArcLampMode.HighBeamUV) targetDb = Mathf.Min(100f, targetDb + 30f);
            if (playerHealth != null && playerHealth.IsFieldPurging) targetDb = 100f;

            if (Time.time >= _acousticHoldUntil)
                acousticDecibels = Mathf.Lerp(acousticDecibels, targetDb, 1f - Mathf.Exp(-6f * dt));

            float ionPct = playerHealth != null ? playerHealth.IonConcentration : 0f;
            float targetEm = ionPct * 0.85f;
            if (playerHealth != null)
            {
                if (playerHealth.IsExcited) targetEm = 96f;
                if (playerHealth.ActiveCore == SubatomicCoreType.CathodeRay) targetEm = Mathf.Min(100f, targetEm + 22f);
            }
            if (lampMode == ArcLampMode.HighBeamUV) targetEm = Mathf.Min(100f, targetEm + 14f);
            electricalMicroTesla = Mathf.Lerp(electricalMicroTesla, targetEm, 1f - Mathf.Exp(-6f * dt));

            // 3. Optional Sandbox Play-Mode test hotkeys
            if (enableDebugHotkeys)
                HandleDebugHotkeys();
        }

        public void CycleLampMode()
        {
            lampMode = (ArcLampMode)(((int)lampMode + 1) % 3);
            OnTelemetryChanged?.Invoke();
        }

        public bool TryEmergencyBatterySiphon()
        {
            if (playerHealth == null || !playerHealth.TrySpendIons(EmergencySiphonIonCost))
                return false;

            batteryPercent = Mathf.Min(100f, batteryPercent + EmergencySiphonBatteryGain);
            SpikeAcoustic(65f, 0.5f);
            OnBatterySiphonJolt?.Invoke();
            OnTelemetryChanged?.Invoke();
            return true;
        }

        public bool TryUseDryCellSpool()
        {
            if (dryCellSpools <= 0)
                return false;

            dryCellSpools--;
            batteryPercent = 100f;
            OnTelemetryChanged?.Invoke();
            return true;
        }

        public void ToggleIdleChoke()
        {
            isIdleChokeActive = !isIdleChokeActive;
            if (playerHealth != null)
                playerHealth.SetIdleChokeSuppressed(isIdleChokeActive);
            OnTelemetryChanged?.Invoke();
        }

        public void SpikeAcoustic(float decibels, float holdSeconds = 0.6f)
        {
            acousticDecibels = Mathf.Clamp(decibels, 0f, 100f);
            _acousticHoldUntil = Time.time + Mathf.Max(0f, holdSeconds);
            OnTelemetryChanged?.Invoke();
        }

        public void SetBiomeContext(HudBiomeContext context)
        {
            biomeContext = context;
            if (context != HudBiomeContext.SingularityCradle)
                isResonanceDriftActive = false;
            OnTelemetryChanged?.Invoke();
        }

        public void SetScrubberSaturation(float percent)
        {
            scrubberSaturation = Mathf.Clamp(percent, 0f, 100f);
            OnTelemetryChanged?.Invoke();
        }

        public void VentScrubber()
        {
            scrubberSaturation = 0f;
            SpikeAcoustic(66f, 0.45f);
            OnTelemetryChanged?.Invoke();
        }

        public void ToggleGravityPolarity()
        {
            isGravityInverted = !isGravityInverted;
            OnTelemetryChanged?.Invoke();
        }

        public void SetResonanceDrift(bool active)
        {
            isResonanceDriftActive = active;
            OnTelemetryChanged?.Invoke();
        }

        /// <summary>
        /// "Tap the Glass" physical recalibration: jolts the analog HUD housing and restores
        /// 100% accurate needle/phosphor readings for 3.5 seconds (Doc 07 §1.3).
        /// </summary>
        public void TapTheGlass()
        {
            isResonanceDriftActive = false;
            _recalibratedUntil = Time.time + TapGlassRecalibrationSeconds;
            OnTapTheGlassTriggered?.Invoke();
            OnTelemetryChanged?.Invoke();
        }

        public void SetActivePlasmaBubbles(int count)
        {
            activePlasmaBubbles = Mathf.Clamp(count, 0, MaxPlasmaBubbles);
            OnTelemetryChanged?.Invoke();
        }

        public void RefillAtWorkbench()
        {
            batteryPercent = 100f;
            dryCellSpools = 3;
            scrubberSaturation = 0f;
            isResonanceDriftActive = false;
            OnTelemetryChanged?.Invoke();
        }

        private void HandleDebugHotkeys()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null || playerHealth == null)
                return;

            if (kb.qKey.wasPressedThisFrame) playerHealth.StabilizeNucleus();
            if (kb.fKey.wasPressedThisFrame) CycleLampMode();
            if (kb.rKey.wasPressedThisFrame) VentScrubber();
            if (kb.vKey.wasPressedThisFrame) TapTheGlass();
            if (kb.gKey.wasPressedThisFrame) playerHealth.AddIons(18f);
            if (kb.hKey.wasPressedThisFrame) playerHealth.TakeDamage(1);
            if (kb.yKey.wasPressedThisFrame) playerHealth.TriggerRadioactiveDecay();
            if (kb.bKey.wasPressedThisFrame) TryEmergencyBatterySiphon();
            if (kb.digit1Key.wasPressedThisFrame) { playerHealth.WorkbenchRealign(SubatomicCoreType.Neutral); RefillAtWorkbench(); }
            if (kb.digit2Key.wasPressedThisFrame) { playerHealth.WorkbenchRealign(SubatomicCoreType.AlphaEmitter); RefillAtWorkbench(); }
            if (kb.digit3Key.wasPressedThisFrame) { playerHealth.WorkbenchRealign(SubatomicCoreType.CathodeRay); RefillAtWorkbench(); }
            if (kb.digit4Key.wasPressedThisFrame) { playerHealth.WorkbenchRealign(SubatomicCoreType.GammaScythe); RefillAtWorkbench(); }
            if (kb.digit5Key.wasPressedThisFrame) { playerHealth.WorkbenchRealign(SubatomicCoreType.IsotopeChamber); RefillAtWorkbench(); }
        }
    }
}
