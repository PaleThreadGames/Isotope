using System;
using Isotope.Core;
using UnityEngine;

/// <summary>
/// Manages ISO-08's Atomic Stability (The Nucleus: 5-10 discrete Protons),
/// Ion Concentration (Conductivity Meter 0-100%, >80% Excited State),
/// Fusion / Radioactive Decay, and Subatomic Core Swap Protocol (Workbench vs 5s Field Purge).
/// Fully backwards-compatible with existing Sandbox / Zone 1 scripts.
/// </summary>
public class PlayerHealth : MonoBehaviour, IDamageable
{
    public const int AbsoluteMaxProtons = 10;
    public const float ExcitedEnterThreshold = 80.1f;
    public const float ExcitedExitThreshold = 78.0f;
    public const float BaselineExcitedLeakPerSec = 3.5f;
    public const float GammaExcitedLeakPerSec = 7.0f;
    public const float FieldPurgeDurationSeconds = 5.0f;
    public const float FieldPurgeIonFraction = 0.33f;
    public const float CalibratedLatticeDurationSeconds = 90.0f;
    public const float CalibratedLatticeCohesionShield = 50.0f;
    public const float BaselineNuclearJitterDuration = 0.28f;
    public const float CathodeNuclearJitterDuration = 0.56f;

    // Legacy events (preserved for full backwards compatibility)
    public event Action<int> OnDamaged;
    public event Action OnCollapsed;

    // Rich HUD events
    public event Action OnStateChanged;
    public event Action<int> OnProtonAdded;
    public event Action<int, bool> OnProtonDepleted; // (slotIndex, isRadioactiveDecay)
    public event Action<float, float> OnIonChanged;  // (newIon, delta)
    public event Action<bool> OnExcitedStateChanged;
    public event Action<float> OnNuclearJitterTriggered;
    public event Action<SubatomicCoreType> OnCoreChanged;
    public event Action<bool, float, SubatomicCoreType> OnFieldPurgeChanged;

    [Header("Atomic Integrity (The Nucleus)")]
    public int currentProtons = 5;
    [Range(5, AbsoluteMaxProtons)]
    public int maxProtons = 5;

    [Tooltip("Cohesion remaining (1-100) on the outermost active Proton. <100 displays Stressed fracture state.")]
    [SerializeField, Range(1f, 100f)]
    float outermostProtonCohesion = 100f;

    [Tooltip("Proton shells permanently locked by Radioactive Decay until encounter end or Workbench rest.")]
    [SerializeField, Range(0, AbsoluteMaxProtons - 1)]
    int decayedShells = 0;

    [Header("Ionic Stabilization (Conductivity Meter)")]
    [Range(0f, 100f)]
    public float ionConcentration = 0f;
    public float maxConcentration = 100f;
    public float healCost = 33f;

    [Header("Auxiliary Reserve Capacitors (Conductivity Upgrades #2 & #4)")]
    [SerializeField, Range(0, 2)]
    int maxReserveCells = 0;
    [SerializeField, Range(0, 2)]
    int currentReserveCells = 0;

    [Header("Subatomic Core & Buff State")]
    [SerializeField]
    SubatomicCoreType activeCore = SubatomicCoreType.Neutral;

    [SerializeField]
    bool hasCalibratedLattice = false;

    float _calibratedLatticeTimer;
    bool _isExcited;
    bool _isIdleChokeSuppressingExcited;
    bool _isFieldPurging;
    float _fieldPurgeRemaining;
    SubatomicCoreType _pendingPurgeCore;
    int _totalProtonsEjected;

    public int CurrentProtons => currentProtons;
    public int MaxProtons => Mathf.Clamp(maxProtons, 5, AbsoluteMaxProtons);
    public int DecayedShells => Mathf.Clamp(decayedShells, 0, Mathf.Max(0, MaxProtons - 1));
    public int UsableProtonSlots => Mathf.Max(1, MaxProtons - DecayedShells);
    public float OutermostProtonCohesion => outermostProtonCohesion;
    public bool IsOutermostProtonStressed => currentProtons > 0 && outermostProtonCohesion < 99.5f;
    public bool IsCriticalCohesion => currentProtons == 1;
    public bool HasCalibratedLattice => hasCalibratedLattice && currentProtons > 0;
    public float CalibratedLatticeRemaining => _calibratedLatticeTimer;
    public float IonConcentration => ionConcentration;
    public float IonNormalized => maxConcentration > 0f ? Mathf.Clamp01(ionConcentration / maxConcentration) : 0f;
    public bool IsExcited => _isExcited;
    public int MaxReserveCells => Mathf.Clamp(maxReserveCells, 0, 2);
    public int CurrentReserveCells => Mathf.Clamp(currentReserveCells, 0, MaxReserveCells);
    public SubatomicCoreType ActiveCore => activeCore;
    public bool IsFusionLocked => activeCore == SubatomicCoreType.GammaScythe;
    public bool IsFieldPurging => _isFieldPurging;
    public float FieldPurgeRemaining => _fieldPurgeRemaining;
    public float FieldPurgeProgress => _isFieldPurging ? Mathf.Clamp01(1f - (_fieldPurgeRemaining / FieldPurgeDurationSeconds)) : 0f;
    public SubatomicCoreType PendingPurgeCore => _pendingPurgeCore;
    public int TotalProtonsEjected => _totalProtonsEjected;

    public bool CanAffordFusion =>
        !IsFusionLocked &&
        currentProtons < UsableProtonSlots &&
        (ionConcentration >= healCost || currentReserveCells > 0);

    void Awake()
    {
        maxProtons = Mathf.Clamp(maxProtons, 5, AbsoluteMaxProtons);
        currentProtons = Mathf.Clamp(currentProtons, 0, UsableProtonSlots);
        ionConcentration = Mathf.Clamp(ionConcentration, 0f, maxConcentration);
        currentReserveCells = Mathf.Clamp(currentReserveCells, 0, MaxReserveCells);
        EvaluateExcitedState(notify: false);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool dirty = false;

        // 1. Calibrated Lattice countdown (90s Workbench buff)
        if (hasCalibratedLattice)
        {
            _calibratedLatticeTimer -= dt;
            if (_calibratedLatticeTimer <= 0f)
            {
                hasCalibratedLattice = false;
                _calibratedLatticeTimer = 0f;
                dirty = true;
            }
        }

        // 2. Excited State passive radioactive Ion leak (-3.5%/s baseline, -7.0%/s Gamma-Scythe)
        if (_isExcited && !_isIdleChokeSuppressingExcited)
        {
            float leakRate = activeCore == SubatomicCoreType.GammaScythe
                ? GammaExcitedLeakPerSec
                : BaselineExcitedLeakPerSec;

            float prev = ionConcentration;
            ionConcentration = Mathf.Max(0f, ionConcentration - leakRate * dt);
            float delta = ionConcentration - prev;
            if (!Mathf.Approximately(delta, 0f))
            {
                EvaluateExcitedState(notify: true);
                OnIonChanged?.Invoke(ionConcentration, delta);
                dirty = true;
            }
        }

        // 3. Field Purge 5.0s mechanical shutdown timer (seats core ONLY upon completing 5.0s)
        if (_isFieldPurging)
        {
            _fieldPurgeRemaining -= dt;
            if (_fieldPurgeRemaining <= 0f)
            {
                _isFieldPurging = false;
                _fieldPurgeRemaining = 0f;
                SetCoreImmediate(_pendingPurgeCore);
                OnFieldPurgeChanged?.Invoke(false, 0f, activeCore);
                dirty = true;
            }
            else
            {
                OnFieldPurgeChanged?.Invoke(true, _fieldPurgeRemaining, _pendingPurgeCore);
            }
        }

        if (dirty)
            OnStateChanged?.Invoke();
    }

    public ProtonSlotState GetSlotState(int slotIndex)
    {
        if (slotIndex >= MaxProtons - DecayedShells)
            return ProtonSlotState.Decayed;

        if (slotIndex < currentProtons)
        {
            if (currentProtons == 1)
                return ProtonSlotState.Critical;
            if (slotIndex == currentProtons - 1 && IsOutermostProtonStressed)
                return ProtonSlotState.Stressed;
            return ProtonSlotState.Active;
        }

        return ProtonSlotState.Empty;
    }

    public void SetIdleChokeSuppressed(bool suppressed)
    {
        if (_isIdleChokeSuppressingExcited == suppressed)
            return;

        _isIdleChokeSuppressingExcited = suppressed;
        EvaluateExcitedState(notify: true);
        OnStateChanged?.Invoke();
    }

    public void AddIons(float amount)
    {
        if (amount <= 0f)
            return;

        float prev = ionConcentration;
        ionConcentration = Mathf.Clamp(ionConcentration + amount, 0f, maxConcentration);
        float delta = ionConcentration - prev;

        EvaluateExcitedState(notify: true);
        OnIonChanged?.Invoke(ionConcentration, delta);
        OnStateChanged?.Invoke();
    }

    /// <summary>
    /// Drains Ion Concentration directly (e.g., Cherenkov Midge-Swarm 15% disruption)
    /// and optionally triggers a Nuclear Jitter telemetry pulse without dealing Proton damage.
    /// </summary>
    public void DrainIons(float amount, bool triggerJitter = false)
    {
        float drain = Mathf.Max(0f, amount);
        float prev = ionConcentration;
        ionConcentration = Mathf.Max(0f, ionConcentration - drain);
        float delta = ionConcentration - prev;

        if (!Mathf.Approximately(delta, 0f))
        {
            EvaluateExcitedState(notify: true);
            OnIonChanged?.Invoke(ionConcentration, delta);
        }

        if (triggerJitter)
        {
            TriggerNuclearJitter();
        }

        if (!Mathf.Approximately(delta, 0f) || triggerJitter)
        {
            OnStateChanged?.Invoke();
        }
    }

    public bool TrySpendIons(float amount, bool allowReserveCell = false)
    {
        if (amount <= 0f)
            return true;

        if (allowReserveCell && currentReserveCells > 0 && (_isExcited || ionConcentration < amount))
        {
            currentReserveCells--;
            OnStateChanged?.Invoke();
            return true;
        }

        if (ionConcentration < amount)
            return false;

        float prev = ionConcentration;
        ionConcentration = Mathf.Max(0f, ionConcentration - amount);
        EvaluateExcitedState(notify: true);
        OnIonChanged?.Invoke(ionConcentration, ionConcentration - prev);
        OnStateChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Executes Ionic Fusion (-33% Ion or Reserve Cell) to restore 1 Empty Shell into an active Proton (P+).
    /// Disabled while Gamma-Scythe Core is equipped.
    /// </summary>
    public void StabilizeNucleus()
    {
        if (IsFusionLocked)
        {
            Debug.Log("[PlayerHealth] Fusion disabled while Gamma-Scythe Core is equipped.");
            return;
        }

        if (currentProtons >= UsableProtonSlots)
            return;

        if (!TrySpendIons(healCost, allowReserveCell: true))
            return;

        int fusedSlot = currentProtons;
        currentProtons++;
        outermostProtonCohesion = 100f;
        OnProtonAdded?.Invoke(fusedSlot);
        OnStateChanged?.Invoke();
    }

    /// <summary>
    /// Triggered when ISO-08 is struck mid-Fusion channel: consumes 33% Ion and permanently locks
    /// 1 Proton shell into a charred Decayed Shell for the remainder of the combat encounter.
    /// </summary>
    public bool TriggerRadioactiveDecay()
    {
        if (IsFusionLocked || currentProtons >= UsableProtonSlots)
            return false;

        if (DecayedShells >= MaxProtons - 1)
            return false;

        if (!TrySpendIons(healCost, allowReserveCell: true))
            return false;

        decayedShells++;
        int lockedSlot = MaxProtons - decayedShells;
        if (currentProtons > UsableProtonSlots)
        {
            currentProtons = UsableProtonSlots;
            outermostProtonCohesion = 100f;
        }

        _totalProtonsEjected++;
        TriggerNuclearJitter();
        OnProtonDepleted?.Invoke(lockedSlot, true);
        OnStateChanged?.Invoke();
        return true;
    }

    /// <summary>
    /// Applies Proton/Cohesion damage respecting Alpha-Emitter (-15% physical),
    /// Cathode-Ray Overload (200 stress / 2x Jitter), Calibrated Lattice (50 Cohesion shield),
    /// and Field Purge interruption (aborts purge, keeps previous core).
    /// </summary>
    public void TakeDamage(int amount)
    {
        TakeDamage(amount, isPhysicalImpact: true);
    }

    public void TakeDamage(int amount, bool isPhysicalImpact)
    {
        if (amount <= 0 || currentProtons <= 0)
            return;

        // Taking any damage during 5.0s Field Purge aborts the swap (previous core retained, 33% Ion stays spent)
        if (_isFieldPurging)
        {
            _isFieldPurging = false;
            _fieldPurgeRemaining = 0f;
            OnFieldPurgeChanged?.Invoke(false, 0f, activeCore);
        }

        float stress = amount * 100f;

        if (activeCore == SubatomicCoreType.CathodeRay)
        {
            // Canonical V7: Cathode-Ray Overload inflicts 200 Cohesion Stress (2 Protons)
            stress = Mathf.Max(200f, stress);
        }
        else if (activeCore == SubatomicCoreType.AlphaEmitter && isPhysicalImpact)
        {
            // Canonical V7: -15% physical impact damage -> 85 Cohesion Stress leaves Stressed Proton (15/100)
            stress *= 0.85f;
        }

        // Workbench Calibrated Lattice absorbs first 50 Cohesion Stress
        if (hasCalibratedLattice)
        {
            hasCalibratedLattice = false;
            _calibratedLatticeTimer = 0f;
            stress = Mathf.Max(0f, stress - CalibratedLatticeCohesionShield);
        }

        int ejected = ApplyCohesionStress(stress);

        TriggerNuclearJitter();
        OnDamaged?.Invoke(Mathf.Max(1, ejected));
        OnStateChanged?.Invoke();

        if (currentProtons <= 0)
            Collapse();
    }

    private int ApplyCohesionStress(float stress)
    {
        int ejected = 0;
        float remaining = stress;

        while (remaining > 0f && currentProtons > 0)
        {
            if (remaining >= outermostProtonCohesion - 0.01f)
            {
                remaining -= outermostProtonCohesion;
                currentProtons--;
                _totalProtonsEjected++;
                ejected++;
                outermostProtonCohesion = 100f;
                OnProtonDepleted?.Invoke(currentProtons, false);
            }
            else
            {
                outermostProtonCohesion = Mathf.Max(1f, outermostProtonCohesion - remaining);
                remaining = 0f;
            }
        }

        return ejected;
    }

    /// <summary>
    /// Safe instant core realignment at a Maintenance Workbench: clears Decayed Shells,
    /// restores full Protons + Reserve Cells, and wraps outermost Proton in 90s Calibrated Lattice.
    /// </summary>
    public void WorkbenchRealign(SubatomicCoreType newCore)
    {
        _isFieldPurging = false;
        _fieldPurgeRemaining = 0f;
        decayedShells = 0;
        currentProtons = MaxProtons;
        outermostProtonCohesion = 100f;
        currentReserveCells = MaxReserveCells;
        hasCalibratedLattice = true;
        _calibratedLatticeTimer = CalibratedLatticeDurationSeconds;

        SetCoreImmediate(newCore);
        OnFieldPurgeChanged?.Invoke(false, 0f, activeCore);
        OnStateChanged?.Invoke();
    }

    /// <summary>
    /// Initiates the canonical 5.0-second vulnerable Field Purge Sequence costing 33% of current Ion.
    /// </summary>
    public bool BeginFieldPurge(SubatomicCoreType targetCore)
    {
        if (_isFieldPurging || targetCore == activeCore)
            return false;

        if (currentReserveCells > 0 && _isExcited)
        {
            currentReserveCells--;
        }
        else if (ionConcentration > 0f)
        {
            float cost = ionConcentration * FieldPurgeIonFraction;
            float prev = ionConcentration;
            ionConcentration = Mathf.Max(0f, ionConcentration - cost);
            EvaluateExcitedState(notify: true);
            OnIonChanged?.Invoke(ionConcentration, ionConcentration - prev);
        }

        _isFieldPurging = true;
        _fieldPurgeRemaining = FieldPurgeDurationSeconds;
        _pendingPurgeCore = targetCore;

        OnFieldPurgeChanged?.Invoke(true, _fieldPurgeRemaining, _pendingPurgeCore);
        OnStateChanged?.Invoke();
        return true;
    }

    public void SetMaxProtons(int newMax)
    {
        maxProtons = Mathf.Clamp(newMax, 5, AbsoluteMaxProtons);
        currentProtons = Mathf.Clamp(currentProtons, 0, UsableProtonSlots);
        OnStateChanged?.Invoke();
    }

    public void SetReserveCapacity(int capacity, bool refill = true)
    {
        maxReserveCells = Mathf.Clamp(capacity, 0, 2);
        currentReserveCells = refill ? maxReserveCells : Mathf.Clamp(currentReserveCells, 0, maxReserveCells);
        OnStateChanged?.Invoke();
    }

    public void ClearDecayedShells()
    {
        if (decayedShells <= 0)
            return;
        decayedShells = 0;
        OnStateChanged?.Invoke();
    }

    private void SetCoreImmediate(SubatomicCoreType newCore)
    {
        if (activeCore == newCore)
            return;

        activeCore = newCore;
        OnCoreChanged?.Invoke(activeCore);
    }

    private void TriggerNuclearJitter()
    {
        float duration = activeCore == SubatomicCoreType.CathodeRay
            ? CathodeNuclearJitterDuration
            : BaselineNuclearJitterDuration;
        OnNuclearJitterTriggered?.Invoke(duration);
    }

    private void EvaluateExcitedState(bool notify)
    {
        bool next = _isExcited;
        if (_isIdleChokeSuppressingExcited)
            next = false;
        else if (!_isExcited && ionConcentration >= ExcitedEnterThreshold)
            next = true;
        else if (_isExcited && ionConcentration <= ExcitedExitThreshold)
            next = false;

        if (next != _isExcited)
        {
            _isExcited = next;
            if (notify)
                OnExcitedStateChanged?.Invoke(_isExcited);
        }
    }

    void IDamageable.TakeDamage(float amount)
    {
        int dmg = Mathf.Max(1, Mathf.RoundToInt(amount));
        TakeDamage(dmg, isPhysicalImpact: true);
    }

    void IDamageable.TakeDamage(DamageInfo info)
    {
        ((IDamageable)this).TakeDamage(info.Amount);
    }

    void Collapse()
    {
        Debug.Log("Atomic Structure Collapsed: Game Over");
        OnCollapsed?.Invoke();
    }
}
