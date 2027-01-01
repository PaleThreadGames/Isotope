using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace Isotope.UI.HUD
{
    /// <summary>
    /// Renders the Conductivity Meter (0-100% Ion Concentration vacuum tube) with
    /// 4-frame Adding (Anion Siphon) and Depleting (Fusion/Purge Spend) sprite animations,
    /// live smooth fill overlay, 80% Excited State indicator, Auxiliary Reserve Capacitor Vials,
    /// and Singularity Cradle Analog Resonance Drift needle reversal.
    /// </summary>
    public class ConductivityMeterView : MonoBehaviour
    {
        [Header("Sprite Assets")]
        [SerializeField] IsotopeHudSpriteLibrary sprites;

        [Header("Tube & Live Fill References")]
        [SerializeField] Image tubeFrameImage;
        [SerializeField] Image liveFillOverlay;
        [SerializeField] RectTransform needleTransform;
        [SerializeField] float needleMinX = -150f;
        [SerializeField] float needleMaxX = 150f;

        [Header("Reserve Capacitor Vials & Readouts")]
        [SerializeField] Image[] reserveVialImages = new Image[2];
        [SerializeField] Text ionPercentText;
        [SerializeField] GameObject excitedBannerRoot;

        [Header("Animation Cadence")]
        [SerializeField] float addFrameRate = 12f;
        [SerializeField] float depleteFrameRate = 10f;

        PlayerHealth _health;
        Coroutine _tubeAnimRoutine;
        bool _isAnimatingTube;
        float _driftOffset;

        public void ConfigureReferences(
            IsotopeHudSpriteLibrary library,
            Image tubeImage,
            Image fillOverlay,
            RectTransform needle,
            Image[] reserveVials,
            Text pctLabel,
            GameObject excitedBanner)
        {
            sprites = library;
            tubeFrameImage = tubeImage;
            liveFillOverlay = fillOverlay;
            needleTransform = needle;
            reserveVialImages = reserveVials;
            ionPercentText = pctLabel;
            excitedBannerRoot = excitedBanner;
        }

        public void Bind(PlayerHealth health)
        {
            _health = health;
            Refresh(driftActive: false);
        }

        public void TriggerIonDeltaAnimation(float delta)
        {
            if (sprites == null || tubeFrameImage == null)
                return;

            // Ignore tiny per-frame passive Excited leak ticks; trigger 4-frame sequence on discrete gains/spends
            if (delta >= 2.0f && sprites.ionAddFrames != null && sprites.ionAddFrames.Length > 0)
            {
                PlayTubeSequence(sprites.ionAddFrames, addFrameRate);
            }
            else if (delta <= -3.0f && sprites.ionDepleteFrames != null && sprites.ionDepleteFrames.Length > 0)
            {
                PlayTubeSequence(sprites.ionDepleteFrames, depleteFrameRate);
            }
        }

        public void Refresh(bool driftActive)
        {
            if (_health == null || sprites == null)
                return;

            float realPct = _health.IonConcentration;
            if (driftActive)
                _driftOffset = Mathf.Sin(Time.unscaledTime * 5.2f) * 14f;

            float displayPct = driftActive
                ? Mathf.Clamp(100f - realPct + _driftOffset, 3f, 99f)
                : realPct;
            float norm = displayPct / 100f;

            // Update resting vacuum-tube sprite to closest charge tier when not playing an active 4-frame burst
            if (!_isAnimatingTube && tubeFrameImage != null)
            {
                tubeFrameImage.sprite = PickRestingTubeSprite(norm, _health.IsExcited);
            }

            if (liveFillOverlay != null)
            {
                // Anchor-driven horizontal fill works 100% reliably regardless of sprite assignment (never hits null-sprite Image.Type.Filled trap)
                RectTransform fillRt = liveFillOverlay.rectTransform;
                fillRt.anchorMin = Vector2.zero;
                fillRt.anchorMax = new Vector2(norm, 1f);
                fillRt.offsetMin = Vector2.zero;
                fillRt.offsetMax = Vector2.zero;

                if (driftActive)
                    liveFillOverlay.color = new Color(0.64f, 0.42f, 1f, 0.35f);
                else if (_health.IsExcited)
                    liveFillOverlay.color = new Color(0.75f, 0.99f, 1f, 0.34f);
                else
                    liveFillOverlay.color = new Color(0f, 0.85f, 1f, 0.24f);
            }

            if (needleTransform != null)
            {
                Vector2 pos = needleTransform.anchoredPosition;
                pos.x = Mathf.Lerp(needleMinX, needleMaxX, norm);
                needleTransform.anchoredPosition = pos;
            }

            if (ionPercentText != null)
                ionPercentText.text = $"{Mathf.RoundToInt(displayPct)}%";

            if (excitedBannerRoot != null)
                excitedBannerRoot.SetActive(_health.IsExcited);

            // Auxiliary Reserve Capacitor Vials (0-2 unlocked via Conductivity Capacitors #2 & #4)
            if (reserveVialImages != null)
            {
                int maxCells = _health.MaxReserveCells;
                int charged = _health.CurrentReserveCells;
                for (int i = 0; i < reserveVialImages.Length; i++)
                {
                    Image vial = reserveVialImages[i];
                    if (vial == null)
                        continue;

                    bool visible = i < maxCells;
                    vial.gameObject.SetActive(visible);
                    if (visible)
                        vial.sprite = i < charged ? sprites.reserveVialCharged : sprites.reserveVialEmpty;
                }
            }
        }

        private Sprite PickRestingTubeSprite(float normalizedIon, bool excited)
        {
            if (excited && sprites.ionAddFrames != null && sprites.ionAddFrames.Length >= 4)
                return normalizedIon >= 0.92f ? sprites.ionAddFrames[3] : sprites.ionAddFrames[2];

            if (normalizedIon >= 0.55f && sprites.ionAddFrames != null && sprites.ionAddFrames.Length >= 2)
                return sprites.ionAddFrames[1];

            if (normalizedIon >= 0.35f && sprites.ionAddFrames != null && sprites.ionAddFrames.Length >= 1)
                return sprites.ionAddFrames[0];

            if (sprites.ionDepleteFrames != null && sprites.ionDepleteFrames.Length >= 4)
                return sprites.ionDepleteFrames[3];

            return tubeFrameImage.sprite;
        }

        private void PlayTubeSequence(Sprite[] frames, float fps)
        {
            if (_tubeAnimRoutine != null)
                StopCoroutine(_tubeAnimRoutine);
            _tubeAnimRoutine = StartCoroutine(PlayTubeRoutine(frames, fps));
        }

        private IEnumerator PlayTubeRoutine(Sprite[] frames, float fps)
        {
            _isAnimatingTube = true;
            float delay = 1f / Mathf.Max(1f, fps);

            for (int i = 0; i < frames.Length; i++)
            {
                if (frames[i] != null)
                    tubeFrameImage.sprite = frames[i];
                yield return new WaitForSecondsRealtime(delay);
            }

            _isAnimatingTube = false;
            _tubeAnimRoutine = null;
        }
    }
}
