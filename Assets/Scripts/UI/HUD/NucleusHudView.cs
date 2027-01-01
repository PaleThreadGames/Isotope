using System.Collections;
using Isotope.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Isotope.UI.HUD
{
    /// <summary>
    /// Renders The Nucleus (5-10 discrete orbiting Proton sockets),
    /// plays 4-frame Fusion (Adding) and Ionization/Decay (Depleting) animations per slot,
    /// seats the pale-gold Calibrated Lattice on the outermost intact Proton,
    /// and displays the Fusion status pill / rusted Gamma Iron Lock-Bar.
    /// </summary>
    public class NucleusHudView : MonoBehaviour
    {
        [Header("Sprite Assets")]
        [SerializeField] IsotopeHudSpriteLibrary sprites;

        [Header("Proton Slot Widgets (10 Pre-Allocated Slots)")]
        [SerializeField] Image[] protonSlotImages = new Image[PlayerHealth.AbsoluteMaxProtons];
        [SerializeField] Image calibratedLatticeOverlay;
        [SerializeField] Image driftGhostProton;

        [Header("Fusion Status / Gamma Lock-Bar")]
        [SerializeField] Image gammaLockBarImage;
        [SerializeField] GameObject fusionStatusPillRoot;
        [SerializeField] Image fusionLedImage;
        [SerializeField] Text fusionStatusText;

        [Header("Animation Cadence")]
        [SerializeField] float addFrameRate = 10f;
        [SerializeField] float depleteFrameRate = 12f;

        readonly Coroutine[] _slotCoroutines = new Coroutine[PlayerHealth.AbsoluteMaxProtons];
        readonly bool[] _slotAnimating = new bool[PlayerHealth.AbsoluteMaxProtons];

        PlayerHealth _health;
        bool _driftActive;

        public void ConfigureReferences(
            IsotopeHudSpriteLibrary library,
            Image[] slots,
            Image latticeOverlay,
            Image ghostProton,
            Image lockBar,
            GameObject fusionPill,
            Image fusionLed,
            Text fusionLabel)
        {
            sprites = library;
            protonSlotImages = slots;
            calibratedLatticeOverlay = latticeOverlay;
            driftGhostProton = ghostProton;
            gammaLockBarImage = lockBar;
            fusionStatusPillRoot = fusionPill;
            fusionLedImage = fusionLed;
            fusionStatusText = fusionLabel;
        }

        public void Bind(PlayerHealth health)
        {
            _health = health;
            RefreshAll(driftActive: false);
        }

        public void RefreshAll(bool driftActive)
        {
            _driftActive = driftActive;
            if (_health == null || sprites == null || protonSlotImages == null)
                return;

            int maxP = _health.MaxProtons;
            int activeP = _health.CurrentProtons;

            for (int i = 0; i < protonSlotImages.Length; i++)
            {
                Image img = protonSlotImages[i];
                if (img == null)
                    continue;

                bool visible = i < maxP;
                img.gameObject.SetActive(visible);
                if (!visible)
                    continue;

                if (!_slotAnimating[i])
                {
                    ProtonSlotState slotState = _health.GetSlotState(i);
                    img.sprite = sprites.GetProtonStateSprite(slotState);
                    img.color = Color.white;
                }
            }

            // Seat pale-gold Calibrated Lattice directly as a centered child of the outermost intact Proton
            // (avoids stale HorizontalLayoutGroup world positions on same-frame layout rebuilds!)
            if (calibratedLatticeOverlay != null)
            {
                bool showLattice = _health.HasCalibratedLattice && activeP > 0 && activeP <= protonSlotImages.Length;
                calibratedLatticeOverlay.gameObject.SetActive(showLattice);
                if (showLattice)
                {
                    calibratedLatticeOverlay.sprite = sprites.protonCalibratedLattice;
                    RectTransform targetSlot = protonSlotImages[activeP - 1].rectTransform;
                    RectTransform latticeRt = calibratedLatticeOverlay.rectTransform;
                    if (latticeRt.parent != targetSlot)
                        latticeRt.SetParent(targetSlot, worldPositionStays: false);
                    latticeRt.anchorMin = new Vector2(0.5f, 0.5f);
                    latticeRt.anchorMax = new Vector2(0.5f, 0.5f);
                    latticeRt.pivot = new Vector2(0.5f, 0.5f);
                    latticeRt.anchoredPosition = Vector2.zero;
                    latticeRt.sizeDelta = new Vector2(70f, 70f);
                }
            }

            // Phosphor Burn-In Ghost Proton during Singularity Cradle Analog Resonance Drift
            if (driftGhostProton != null)
            {
                driftGhostProton.gameObject.SetActive(_driftActive);
                if (_driftActive)
                {
                    driftGhostProton.sprite = sprites.protonActive;
                    driftGhostProton.color = new Color(0.29f, 1f, 0.54f, 0.45f);
                }
            }

            RefreshFusionIndicator();
        }

        void Update()
        {
            if (_health == null)
                return;

            // Subtle Critical Cohesion pulse on slot 0 when down to 1 Proton
            if (_health.IsCriticalCohesion && protonSlotImages != null && protonSlotImages.Length > 0 && protonSlotImages[0] != null)
            {
                float pulse = 1f + Mathf.Sin(Time.unscaledTime * 8f) * 0.06f;
                protonSlotImages[0].rectTransform.localScale = new Vector3(pulse, pulse, 1f);
            }
            else if (protonSlotImages != null && protonSlotImages.Length > 0 && protonSlotImages[0] != null)
            {
                protonSlotImages[0].rectTransform.localScale = Vector3.one;
            }
        }

        public void PlayProtonAddedAnimation(int slotIndex)
        {
            if (!IsValidSlot(slotIndex) || sprites == null || sprites.protonAddFrames == null)
                return;

            StartSlotSequence(slotIndex, sprites.protonAddFrames, addFrameRate, scalePop: true);
        }

        public void PlayProtonDepletedAnimation(int slotIndex, bool isRadioactiveDecay)
        {
            if (!IsValidSlot(slotIndex) || sprites == null)
                return;

            if (isRadioactiveDecay && sprites.protonDecayBurst != null)
            {
                Sprite[] decaySeq = { sprites.protonDecayBurst, sprites.protonDecayed };
                StartSlotSequence(slotIndex, decaySeq, 8f, scalePop: true);
            }
            else if (sprites.protonDepleteFrames != null)
            {
                StartSlotSequence(slotIndex, sprites.protonDepleteFrames, depleteFrameRate, scalePop: true);
            }
        }

        private void StartSlotSequence(int slotIndex, Sprite[] frames, float fps, bool scalePop)
        {
            if (_slotCoroutines[slotIndex] != null)
                StopCoroutine(_slotCoroutines[slotIndex]);

            _slotCoroutines[slotIndex] = StartCoroutine(PlaySlotFramesRoutine(slotIndex, frames, fps, scalePop));
        }

        private IEnumerator PlaySlotFramesRoutine(int slotIndex, Sprite[] frames, float fps, bool scalePop)
        {
            _slotAnimating[slotIndex] = true;
            Image img = protonSlotImages[slotIndex];
            float frameDuration = 1f / Mathf.Max(1f, fps);

            for (int f = 0; f < frames.Length; f++)
            {
                if (frames[f] != null)
                    img.sprite = frames[f];

                if (scalePop)
                {
                    float s = (f == 1 || f == 2) ? 1.16f : 1.0f;
                    img.rectTransform.localScale = new Vector3(s, s, 1f);
                }

                yield return new WaitForSecondsRealtime(frameDuration);
            }

            img.rectTransform.localScale = Vector3.one;
            _slotAnimating[slotIndex] = false;
            _slotCoroutines[slotIndex] = null;

            if (_health != null)
            {
                ProtonSlotState settled = _health.GetSlotState(slotIndex);
                img.sprite = sprites.GetProtonStateSprite(settled);
            }
        }

        private void RefreshFusionIndicator()
        {
            bool locked = _health.IsFusionLocked;

            if (gammaLockBarImage != null)
            {
                gammaLockBarImage.gameObject.SetActive(locked);
                if (locked && sprites.gammaLockBar != null)
                    gammaLockBarImage.sprite = sprites.gammaLockBar;
            }

            if (fusionStatusPillRoot != null)
                fusionStatusPillRoot.SetActive(!locked);

            if (locked || fusionStatusText == null)
                return;

            if (_health.CurrentProtons >= _health.UsableProtonSlots)
            {
                fusionStatusText.text = "COHESION FULL";
                fusionStatusText.color = new Color(0.65f, 0.97f, 0.77f, 1f);
                if (fusionLedImage != null) fusionLedImage.color = new Color(0.29f, 1f, 0.54f, 1f);
            }
            else if (_health.CanAffordFusion)
            {
                fusionStatusText.text = "FUSION [Q] 33%";
                fusionStatusText.color = new Color(0.80f, 0.97f, 1f, 1f);
                if (fusionLedImage != null) fusionLedImage.color = new Color(0f, 0.90f, 1f, 1f);
            }
            else
            {
                fusionStatusText.text = "LOW ION (<33%)";
                fusionStatusText.color = new Color(0.56f, 0.60f, 0.64f, 1f);
                if (fusionLedImage != null) fusionLedImage.color = new Color(0.35f, 0.39f, 0.42f, 1f);
            }
        }

        private bool IsValidSlot(int idx)
        {
            return protonSlotImages != null && idx >= 0 && idx < protonSlotImages.Length && protonSlotImages[idx] != null;
        }
    }
}
