namespace ROProceduralEngine.Data
{
    /// <summary>
    /// Termodinamik, geometrik, teknoloji eğrisi, ekonomi ve güvenilirlik çözücülerinin tekil çıktı paketi.
    /// </summary>
    public struct EnginePerformanceResult
    {
        // --- Geometrik Çıktılar (Metre / m^2) ---
        public float ThroatDiameterM;
        public float ExitDiameterM;
        public float ChamberDiameterM;
        public float PowerheadHeightM;
        public float GimbalSectionHeightM;
        public float ChamberLengthM;
        public float NozzleLengthM;
        public float TotalEngineHeightM;
        public float MaxOuterDiameterM;
        public float ThroatAreaM2;
        public float ExitAreaM2;

        // --- Termodinamik & Gaz Dinamiği Çıktıları ---
        public float ExitMach;
        public float ExitPressurePa;
        public float CharacteristicVelocityCStar; // m/s
        public float EffectiveEtaCStar;
        public float EffectiveEtaNozzle;
        public float ThrustCoeffVac;
        public float ThrustCoeffSL;
        public float IspVacSec;
        public float IspSLSec;
        public float MassFlowRateKgPerSec;
        public float ThrustVacKN;
        public float ThrustSLKN;
        public float MinThrottleFraction;
        public float TechMinThrottleFloorPct;
        public bool IsFlowSeparatedAtSL;

        // --- RP-1 Kütle & Ekonomi Çıktıları ---
        public float DryMassTons;
        public float BaseHardwareCostFunds;
        public float HardwareCostFunds;
        public float IgnitionCostMultiplier;
        public float IgnitionExtraMassKg;
        public float BurnTimeMassMultiplier;
        public float BurnTimeCostMultiplier;
        public float ToolingCostMultiplier;

        // --- RealFuels, Ateşleme, Soğutma & TestLite Çıktıları ---
        public int MaxIgnitions;
        public int MaxAllowedIgnitions;
        public bool IsGroundOnlyIgnition;
        public bool RequiresUllage;
        public bool IsPressureFed;
        public CoolingArchitectureType CoolingType;
        public float RatedBurnTimeSec;
        public float MaxAllowedBurnTimeSec;
        public float BurnTimeThermalLoadRatio;
        public float OverburnMarginSec;
        public float IgnitionReliabilityStart;
        public float IgnitionReliabilityEnd;
        public float CycleReliabilityStart;
        public float CycleReliabilityEnd;
    }
}
