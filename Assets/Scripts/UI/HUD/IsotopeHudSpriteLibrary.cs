using Isotope.Core;
using UnityEngine;

namespace Isotope.UI.HUD
{
    /// <summary>
    /// Strongly-typed catalog of sliced ISOTOPE HUD sprites populated automatically
    /// from HUD_Proton_Sheet.png, HUD_Conductivity_Ion_Anim_Sheet.png, and HUD_Cores_And_Dread_Sheet.png.
    /// </summary>
    [CreateAssetMenu(fileName = "IsotopeHudSpriteLibrary", menuName = "Isotope/UI/HUD Sprite Library")]
    public class IsotopeHudSpriteLibrary : ScriptableObject
    {
        [Header("Proton Static States (HUD_Proton_Sheet Row 0)")]
        public Sprite protonActive;
        public Sprite protonStressed;
        public Sprite protonEmpty;
        public Sprite protonDecayed;
        public Sprite protonCritical;

        [Header("Proton Overlays & 4-Frame Add / Deplete Animations")]
        public Sprite protonCalibratedLattice;
        public Sprite protonDecayBurst;
        public Sprite[] protonAddFrames = new Sprite[4];
        public Sprite[] protonDepleteFrames = new Sprite[4];

        [Header("Conductivity Meter (Ion) 4-Frame Add / Deplete Animations")]
        public Sprite[] ionAddFrames = new Sprite[4];
        public Sprite[] ionDepleteFrames = new Sprite[4];

        [Header("Subatomic Core Dials (HUD_Cores_And_Dread_Sheet Row 0)")]
        public Sprite coreNeutral;
        public Sprite coreAlpha;
        public Sprite coreCathode;
        public Sprite coreGamma;
        public Sprite coreIsotope;

        [Header("Overlays, Reserve Vials, Plasma Bubbles & Contextual Dials")]
        public Sprite gammaLockBar;
        public Sprite reserveVialEmpty;
        public Sprite reserveVialCharged;
        public Sprite bubblePipEmpty;
        public Sprite bubblePipActive;
        public Sprite plumbGyroDial;
        public Sprite dreadPodBackground;

        [Header("Tungsten-Halogen Arc Lamp Battery States (Row 2)")]
        public Sprite arcLampBlackout;
        public Sprite arcLampLowAmber;
        public Sprite arcLampHighUV;
        public Sprite arcLampCritical;
        public Sprite arcLampSiphonJolt;

        public Sprite GetCoreSprite(SubatomicCoreType core)
        {
            switch (core)
            {
                case SubatomicCoreType.AlphaEmitter:   return coreAlpha;
                case SubatomicCoreType.CathodeRay:     return coreCathode;
                case SubatomicCoreType.GammaScythe:    return coreGamma;
                case SubatomicCoreType.IsotopeChamber: return coreIsotope;
                default:                               return coreNeutral;
            }
        }

        public Sprite GetProtonStateSprite(ProtonSlotState state)
        {
            switch (state)
            {
                case ProtonSlotState.Stressed: return protonStressed;
                case ProtonSlotState.Empty:    return protonEmpty;
                case ProtonSlotState.Decayed:  return protonDecayed;
                case ProtonSlotState.Critical: return protonCritical;
                default:                       return protonActive;
            }
        }
    }
}
