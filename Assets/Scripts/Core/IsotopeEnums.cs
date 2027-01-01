namespace Isotope.Core
{
    /// <summary>
    /// Canonical Subatomic Core loadouts for ISO-08's Blaster & Paradox Core (V7 + Unified Lore Bible).
    /// </summary>
    public enum SubatomicCoreType
    {
        Neutral = 0,
        AlphaEmitter = 1,
        CathodeRay = 2,
        GammaScythe = 3,
        IsotopeChamber = 4
    }

    /// <summary>
    /// Discrete visual/mechanical states for each Proton slot inside The Nucleus HUD.
    /// </summary>
    public enum ProtonSlotState
    {
        Active = 0,
        Stressed = 1,
        Empty = 2,
        Decayed = 3,
        Critical = 4
    }

    /// <summary>
    /// Illumination profiles for ISO-08's shoulder-mounted Tungsten-Halogen Arc Lamp (Doc 04 & 07).
    /// </summary>
    public enum ArcLampMode
    {
        Blackout = 0,
        LowBeam = 1,
        HighBeamUV = 2
    }

    /// <summary>
    /// Active biome context controlling contextual HUD instrumentation (Scrubber in Marshes, Plumb-Dial in Cradle).
    /// </summary>
    public enum HudBiomeContext
    {
        SubterraneanCrypts = 0,
        HeavyWaterMarshes = 1,
        SingularityCradle = 2
    }
}
