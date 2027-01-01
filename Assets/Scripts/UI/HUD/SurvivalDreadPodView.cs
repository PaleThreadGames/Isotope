using System.Collections;
using Isotope.Core;
using Isotope.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Isotope.UI.HUD
{
    /// <summary>
    /// Renders the Bottom-Left Survival & Dread Pod (Tungsten-Halogen Arc Lamp battery,
    /// Dry-Cell Spools, and Dual-Signature Acoustic dB / EM uT needles) plus Top-Right
    /// Contextual Instruments (Deuterium Scrubber, Polarity Inverter Plumb-Dial,
    /// Maker's Echoes Tape Deck, and optional Speedrun Chronometer).
    /// </summary>
    public class SurvivalDreadPodView : MonoBehaviour
    {
        [Header("Sprite Assets")]
        [SerializeField] IsotopeHudSpriteLibrary sprites;

        [Header("Bottom-Left: Tungsten-Halogen Arc Lamp")]
        [SerializeField] Image arcLampBatteryImage;
        [SerializeField] Text arcLampReadoutText;
        [SerializeField] Image[] dryCellSpoolPips = new Image[3];

        [Header("Bottom-Left: Dual-Signature Dread Twin Needles")]
        [SerializeField] Image dreadPodImage;
        [SerializeField] RectTransform acousticNeedle;
        [SerializeField] RectTransform emNeedle;
        [SerializeField] GameObject idleChokeBadge;

        [Header("Top-Right: Contextual Biome & Optional Instruments")]
        [SerializeField] GameObject scrubberPodRoot;
        [SerializeField] Text scrubberText;
        [SerializeField] GameObject plumbPodRoot;
        [SerializeField] Image plumbGyroImage;
        [SerializeField] RectTransform plumbIndicatorPivot;
        [SerializeField] Text plumbText;
        [SerializeField] GameObject tapeDeckRoot;
        [SerializeField] Text tapeLabelText;
        [SerializeField] GameObject chronometerRoot;
        [SerializeField] Text chronometerText;
        [SerializeField] GameObject driftPromptBanner;

        PlayerHealth _health;
        PlayerSurvivalTelemetry _telemetry;
        Coroutine _joltRoutine;
        bool _showingSiphonJolt;

        public void ConfigureReferences(
            IsotopeHudSpriteLibrary library,
            Image lampBatteryImg,
            Text lampLabel,
            Image[] spoolPips,
            Image dreadBg,
            RectTransform dbNeedle,
            RectTransform utNeedle,
            GameObject stealthBadge,
            GameObject scrubberRoot,
            Text scrubberLbl,
            GameObject plumbRoot,
            Image plumbImg,
            RectTransform plumbPivot,
            Text plumbLbl,
            GameObject tapeRoot,
            Text tapeLbl,
            GameObject chronoRoot,
            Text chronoLbl,
            GameObject driftBanner)
        {
            sprites = library;
            arcLampBatteryImage = lampBatteryImg;
            arcLampReadoutText = lampLabel;
            dryCellSpoolPips = spoolPips;
            dreadPodImage = dreadBg;
            acousticNeedle = dbNeedle;
            emNeedle = utNeedle;
            idleChokeBadge = stealthBadge;
            scrubberPodRoot = scrubberRoot;
            scrubberText = scrubberLbl;
            plumbPodRoot = plumbRoot;
            plumbGyroImage = plumbImg;
            plumbIndicatorPivot = plumbPivot;
            plumbText = plumbLbl;
            tapeDeckRoot = tapeRoot;
            tapeLabelText = tapeLbl;
            chronometerRoot = chronoRoot;
            chronometerText = chronoLbl;
            driftPromptBanner = driftBanner;
        }

        public void Bind(PlayerHealth health, PlayerSurvivalTelemetry telemetry)
        {
            _health = health;
            _telemetry = telemetry;

            if (dreadPodImage != null && sprites != null && sprites.dreadPodBackground != null)
                dreadPodImage.sprite = sprites.dreadPodBackground;
            if (plumbGyroImage != null && sprites != null && sprites.plumbGyroDial != null)
                plumbGyroImage.sprite = sprites.plumbGyroDial;

            Refresh();
        }

        public void PlayBatterySiphonJolt()
        {
            if (sprites == null || sprites.arcLampSiphonJolt == null || arcLampBatteryImage == null)
                return;

            if (_joltRoutine != null)
                StopCoroutine(_joltRoutine);
            _joltRoutine = StartCoroutine(SiphonJoltRoutine());
        }

        private IEnumerator SiphonJoltRoutine()
        {
            _showingSiphonJolt = true;
            arcLampBatteryImage.sprite = sprites.arcLampSiphonJolt;
            arcLampBatteryImage.color = Color.white;
            yield return new WaitForSecondsRealtime(0.42f);
            _showingSiphonJolt = false;
            _joltRoutine = null;
        }

        public void Refresh()
        {
            if (sprites == null)
                return;

            ArcLampMode mode = _telemetry != null ? _telemetry.LampMode : ArcLampMode.LowBeam;
            float battery = _telemetry != null ? _telemetry.BatteryPercent : 100f;
            int spools = _telemetry != null ? _telemetry.DryCellSpools : 2;
            float db = _telemetry != null ? _telemetry.AcousticDecibels : 35f;
            float em = _telemetry != null ? _telemetry.ElectricalMicroTesla : (_health != null ? _health.IonConcentration * 0.85f : 25f);
            bool stealth = _telemetry != null && _telemetry.IsIdleChokeActive;
            bool drift = _telemetry != null && _telemetry.IsResonanceDriftActive;
            HudBiomeContext biome = _telemetry != null ? _telemetry.BiomeContext : HudBiomeContext.SubterraneanCrypts;

            // 1. Arc Lamp Battery Sprite & <15% Flicker
            if (arcLampBatteryImage != null && !_showingSiphonJolt)
            {
                if (mode == ArcLampMode.Blackout || battery <= 0.1f)
                    arcLampBatteryImage.sprite = sprites.arcLampBlackout;
                else if (battery < 15f)
                    arcLampBatteryImage.sprite = sprites.arcLampCritical;
                else if (mode == ArcLampMode.HighBeamUV)
                    arcLampBatteryImage.sprite = sprites.arcLampHighUV;
                else
                    arcLampBatteryImage.sprite = sprites.arcLampLowAmber;

                float alpha = (battery < 15f && mode != ArcLampMode.Blackout)
                    ? (Mathf.Sin(Time.unscaledTime * 28f) > -0.25f ? 1f : 0.42f)
                    : 1f;
                arcLampBatteryImage.color = new Color(1f, 1f, 1f, alpha);
            }

            if (arcLampReadoutText != null)
            {
                string modeTag = mode == ArcLampMode.Blackout ? "OFF" : mode == ArcLampMode.HighBeamUV ? "UV" : "LOW";
                arcLampReadoutText.text = $"ARC:{modeTag} {Mathf.RoundToInt(battery)}%";
                arcLampReadoutText.color = mode == ArcLampMode.HighBeamUV
                    ? new Color(0.86f, 0.75f, 1f, 1f)
                    : battery < 15f
                        ? new Color(1f, 0.42f, 0.22f, 1f)
                        : new Color(1f, 0.78f, 0.44f, 1f);
            }

            if (dryCellSpoolPips != null)
            {
                for (int i = 0; i < dryCellSpoolPips.Length; i++)
                {
                    if (dryCellSpoolPips[i] == null) continue;
                    dryCellSpoolPips[i].color = i < spools
                        ? new Color(1f, 0.70f, 0.28f, 1f)
                        : new Color(0.22f, 0.24f, 0.27f, 0.8f);
                }
            }

            // 2. Dual-Signature Dread Needles (rotated around bottom pivot: +75 deg = 0, -75 deg = 100 in Unity Z rotation)
            float driftWave = drift ? (Mathf.Sin(Time.unscaledTime * 11f) * 28f + Mathf.Cos(Time.unscaledTime * 26f) * 14f) : 0f;
            float dbAngle = drift ? Mathf.Clamp(-54f - driftWave, -80f, 78f) : Mathf.Lerp(72f, -72f, db / 100f);
            float emAngle = drift ? Mathf.Clamp(48f + driftWave * 0.9f, -78f, 80f) : Mathf.Lerp(72f, -72f, em / 100f);

            if (acousticNeedle != null)
                acousticNeedle.localRotation = Quaternion.Euler(0f, 0f, dbAngle);
            if (emNeedle != null)
                emNeedle.localRotation = Quaternion.Euler(0f, 0f, emAngle);
            if (idleChokeBadge != null)
                idleChokeBadge.SetActive(stealth);

            // 3. Contextual Top-Right Instruments (appear strictly when biome/system is active)
            if (scrubberPodRoot != null)
            {
                bool showScrubber = biome == HudBiomeContext.HeavyWaterMarshes;
                scrubberPodRoot.SetActive(showScrubber);
                if (showScrubber && scrubberText != null && _telemetry != null)
                    scrubberText.text = $"D2O SCRUBBER {Mathf.RoundToInt(_telemetry.ScrubberSaturation)}% [R]";
            }

            if (plumbPodRoot != null)
            {
                bool showPlumb = biome == HudBiomeContext.SingularityCradle;
                plumbPodRoot.SetActive(showPlumb);
                if (showPlumb)
                {
                    bool inverted = _telemetry != null && _telemetry.IsGravityInverted;
                    float rot = drift ? (135f + Mathf.Sin(Time.unscaledTime * 4f) * 22f) : (inverted ? 180f : 0f);
                    if (plumbIndicatorPivot != null)
                        plumbIndicatorPivot.localRotation = Quaternion.Euler(0f, 0f, rot);
                    if (plumbText != null)
                        plumbText.text = drift ? "DRIFTING..." : (inverted ? "-1.0G CEIL" : "1.0G DOWN");
                }
            }

            if (tapeDeckRoot != null)
            {
                bool playing = _telemetry != null && _telemetry.IsTapePlaying;
                tapeDeckRoot.SetActive(playing);
                if (playing && tapeLabelText != null)
                    tapeLabelText.text = _telemetry.ActiveTapeLabel;
            }

            if (chronometerRoot != null)
            {
                bool showChrono = _telemetry != null && _telemetry.ShowSpeedrunChronometer;
                chronometerRoot.SetActive(showChrono);
                if (showChrono && chronometerText != null && _telemetry != null)
                {
                    float t = _telemetry.RunElapsedSeconds;
                    int mins = Mathf.FloorToInt(t / 60f);
                    float secs = t % 60f;
                    int ejects = _health != null ? _health.TotalProtonsEjected : 0;
                    chronometerText.text = $"{mins:00}:{secs:00.0} | {ejects} P-";
                }
            }

            if (driftPromptBanner != null)
                driftPromptBanner.SetActive(drift);
        }
    }
}
