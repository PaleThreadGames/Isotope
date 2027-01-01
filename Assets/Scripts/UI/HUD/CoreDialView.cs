using Isotope.Core;
using Isotope.Player;
using UnityEngine;
using UnityEngine.UI;

namespace Isotope.UI.HUD
{
    /// <summary>
    /// Renders the circular Subatomic Core Dial, stamped brass Core nameplate,
    /// passive debuff/buff badges (-2P+ Cathode, -15% Alpha),
    /// 5.0-second radial Field Purge countdown overlay, and Isotope-Chamber Plasma Bubble pips.
    /// </summary>
    public class CoreDialView : MonoBehaviour
    {
        [Header("Sprite Assets")]
        [SerializeField] IsotopeHudSpriteLibrary sprites;

        [Header("Dial References")]
        [SerializeField] Image coreDialImage;
        [SerializeField] Text coreNameplateText;
        [SerializeField] GameObject cathodeBadgeRoot;
        [SerializeField] GameObject alphaBadgeRoot;

        [Header("Field Purge 5.0s Radial Overlay")]
        [SerializeField] Image fieldPurgeRadialOverlay;
        [SerializeField] Text fieldPurgeTimerText;

        [Header("Isotope-Chamber Plasma Bubble Pips (2 Baseline / 3 Overclock)")]
        [SerializeField] GameObject bubblePipsRoot;
        [SerializeField] Image[] bubblePipImages = new Image[3];

        PlayerHealth _health;
        PlayerSurvivalTelemetry _telemetry;

        public void ConfigureReferences(
            IsotopeHudSpriteLibrary library,
            Image dialImg,
            Text nameplate,
            GameObject cathodeBadge,
            GameObject alphaBadge,
            Image purgeRadial,
            Text purgeTimer,
            GameObject bubblesRoot,
            Image[] bubblePips)
        {
            sprites = library;
            coreDialImage = dialImg;
            coreNameplateText = nameplate;
            cathodeBadgeRoot = cathodeBadge;
            alphaBadgeRoot = alphaBadge;
            fieldPurgeRadialOverlay = purgeRadial;
            fieldPurgeTimerText = purgeTimer;
            bubblePipsRoot = bubblesRoot;
            bubblePipImages = bubblePips;
        }

        public void Bind(PlayerHealth health, PlayerSurvivalTelemetry telemetry)
        {
            _health = health;
            _telemetry = telemetry;
            Refresh();
        }

        public void Refresh()
        {
            if (_health == null || sprites == null)
                return;

            SubatomicCoreType core = _health.ActiveCore;

            if (coreDialImage != null)
                coreDialImage.sprite = sprites.GetCoreSprite(core);

            if (coreNameplateText != null)
            {
                coreNameplateText.text = GetCoreDisplayName(core);
                coreNameplateText.color = GetCoreAccentColor(core);
            }

            if (cathodeBadgeRoot != null)
                cathodeBadgeRoot.SetActive(core == SubatomicCoreType.CathodeRay);

            if (alphaBadgeRoot != null)
                alphaBadgeRoot.SetActive(core == SubatomicCoreType.AlphaEmitter);

            // Field Purge 5.0s Radial Shutter
            bool purging = _health.IsFieldPurging;
            if (fieldPurgeRadialOverlay != null)
            {
                fieldPurgeRadialOverlay.gameObject.SetActive(purging);
                if (purging)
                    fieldPurgeRadialOverlay.fillAmount = 1f - _health.FieldPurgeProgress;
            }
            if (fieldPurgeTimerText != null)
            {
                fieldPurgeTimerText.gameObject.SetActive(purging);
                if (purging)
                    fieldPurgeTimerText.text = $"{_health.FieldPurgeRemaining:0.0}s";
            }

            // Isotope-Chamber Plasma Bubble Pips (strictly hidden on all other Cores!)
            bool showBubbles = core == SubatomicCoreType.IsotopeChamber;
            if (bubblePipsRoot != null)
                bubblePipsRoot.SetActive(showBubbles);

            if (showBubbles && bubblePipImages != null)
            {
                int maxBubbles = _telemetry != null ? _telemetry.MaxPlasmaBubbles : 2;
                int activeBubbles = _telemetry != null ? _telemetry.ActivePlasmaBubbles : 0;

                for (int i = 0; i < bubblePipImages.Length; i++)
                {
                    Image pip = bubblePipImages[i];
                    if (pip == null)
                        continue;

                    bool visible = i < maxBubbles;
                    pip.gameObject.SetActive(visible);
                    if (visible)
                        pip.sprite = i < activeBubbles ? sprites.bubblePipActive : sprites.bubblePipEmpty;
                }
            }
        }

        private static string GetCoreDisplayName(SubatomicCoreType core)
        {
            switch (core)
            {
                case SubatomicCoreType.AlphaEmitter:   return "ALPHA-EMITTER";
                case SubatomicCoreType.CathodeRay:     return "CATHODE-RAY";
                case SubatomicCoreType.GammaScythe:    return "GAMMA-SCYTHE";
                case SubatomicCoreType.IsotopeChamber: return "ISOTOPE-CHAMBER";
                default:                               return "NEUTRAL";
            }
        }

        private static Color GetCoreAccentColor(SubatomicCoreType core)
        {
            switch (core)
            {
                case SubatomicCoreType.AlphaEmitter:   return new Color(1.00f, 0.56f, 0.22f, 1f);
                case SubatomicCoreType.CathodeRay:     return new Color(0.00f, 0.90f, 1.00f, 1f);
                case SubatomicCoreType.GammaScythe:    return new Color(0.29f, 1.00f, 0.54f, 1f);
                case SubatomicCoreType.IsotopeChamber: return new Color(0.82f, 0.48f, 1.00f, 1f);
                default:                               return new Color(1.00f, 0.88f, 0.64f, 1f);
            }
        }
    }
}
