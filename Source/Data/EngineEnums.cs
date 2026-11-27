namespace ROProceduralEngine.Data
{
    /// <summary>
    /// Nozül süpersonik genişleme konturu tipleri.
    /// </summary>
    public enum NozzleType
    {
        /// <summary>Rao %60-%100 Parabolik Çan Nozül (Modern RO standardı)</summary>
        Bell = 0,

        /// <summary>15 derece yarı-açılı Konik Nozül (Erken dönem RP-1 teknolojisi)</summary>
        Conical = 1,

        /// <summary>Kesik Merkez Tıkaçlı (Truncated Annular Plug) İrtifa Kompanzasyonlu Aerospike</summary>
        Aerospike = 2
    }

    /// <summary>
    /// Motor güç çevrimi mimarisi (Yanma odası basıncı limitlerini, türbin kaybını ve kütleyi belirler).
    /// </summary>
    public enum EngineCycleType
    {
        /// <summary>Basınç Beslemeli (Düşük Pc, yüksek güvenilirlik, sıfır türbopompa kütlesi)</summary>
        PressureFed = 0,

        /// <summary>Gaz Jeneratörlü Açık Çevrim (Orta Pc, türbin egzoz Isp kaybı, düşük maliyet)</summary>
        GasGenerator = 1,

        /// <summary>Kademeli Yanmalı Kapalı Çevrim (Çok yüksek Pc, sıfır egzoz kaybı, yüksek kütle/maliyet)</summary>
        StagedCombustion = 2,

        /// <summary>Genişletici Çevrim - Expander Cycle (Üst kademe kriyojenik yüksek verim, orta-düşük Pc)</summary>
        Expander = 3
    }

    /// <summary>
    /// Yakıt matrisini UI üzerinde sekmelere ayırmak için kullanılan ana kimyasal aile sınıflandırması.
    /// </summary>
    public enum PropellantCategory
    {
        /// <summary>Klasik Hidrokarbon & Alkol (Ethanol75/LOX, RP-1/LOX, RG-1/LOX, Syntin/LOX)</summary>
        ClassicHydrocarbon = 0,

        /// <summary>Depolanabilir Hipergolik (UDMH/NTO, Aerozine50/NTO, MMH/MON3)</summary>
        HypergolicStorable = 1,

        /// <summary>Kriyojenik Yüksek Verim (Hydrolox LH2/LOX, Methalox CH4/LOX)</summary>
        Cryogenic = 2,

        /// <summary>Egzotik Flor & Bor Bazlı (FLOX70/CH4, F2/H2, OF2/RP-1, B5H9/LOX, B5H9/NTO)</summary>
        ExoticFluorineAndBorane = 3,

        /// <summary>Monopropellant Ayrışma & Metalize Tripropellant Slurry (HTP, Hydrazine, Al-LH2/LOX)</summary>
        MonopropAndSlurry = 4
    }

    /// <summary>
    /// Community Resource Pack (CRP) / RealFuels uyumlu genişletilmiş klasik, kriyojenik,
    /// hipergolik, flor/bor bazlı egzotik, monopropellant ve metalize slurry yakıt matrisi.
    /// (İlk 4 değer mevcut .craft kayıtlarıyla %100 geriye dönük uyumludur.)
    /// </summary>
    public enum PropellantMixtureType
    {
        // --- Temel 4 Yakıt (.craft Uyumlu İndeksler) ---
        /// <summary>Kerosene (RP-1) + LqdOxygen</summary>
        Kerolox = 0,

        /// <summary>LqdHydrogen + LqdOxygen (LH2 / LOX)</summary>
        Hydrolox = 1,

        /// <summary>LqdMethane + LqdOxygen (CH4 / LOX)</summary>
        Methalox = 2,

        /// <summary>Aerozine50 + NTO (Klasik ABD hipergolik)</summary>
        Hypergolic = 3,

        // --- Klasik Alkol & Gelişmiş Hidrokarbonlar ---
        /// <summary>Ethanol75 + LqdOxygen (V-2 / Redstone erken dönem alkol yakıtı)</summary>
        Ethanol75LOX = 4,

        /// <summary>RG-1 (Naftil) + LqdOxygen (RD-170/180/191 yoğun Sovyet keroseni)</summary>
        RG1LOX = 5,

        /// <summary>Syntin + LqdOxygen (Soyuz-U2 / Buran yüksek enerjili sentetik hidrokarbon)</summary>
        SyntinLOX = 6,

        // --- Ek Hipergolik Kombinasyonlar ---
        /// <summary>UDMH + NTO (Proton RD-253/275 depolanabilir hipergolik)</summary>
        UDMHNTO = 7,

        /// <summary>MMH + MON3 (Shuttle OMS / yörünge manevra hipergolik)</summary>
        MMHMON3 = 8,

        // --- Egzotik Flor Bazlı Oksitleyiciler ---
        /// <summary>LqdMethane + FLOX70 (%70 Flor / %30 LOX + Metan hipergolik kriyojenik)</summary>
        FLOX70CH4 = 9,

        /// <summary>LqdHydrogen + LqdFluorine (F2 / H2 maksimum kimyasal özgül itki)</summary>
        FluorineHydrolox = 10,

        /// <summary>Kerosene + OF2 (Oksijen Diflorür + RP-1 uzayda depolanabilir yoğun egzotik)</summary>
        OF2RP1 = 11,

        // --- Egzotik Bor (Pentaborane B5H9) Bazlı Yakıtlar ---
        /// <summary>Pentaborane (B5H9) + LqdOxygen (Yeşil alevli yüksek enerjili boran)</summary>
        PentaboraneLOX = 12,

        /// <summary>Pentaborane (B5H9) + NTO (RD-270M depolanabilir hipergolik boran)</summary>
        PentaboraneNTO = 13,

        // --- Monopropellant Katalitik Ayrışma & Tripropellant Slurry ---
        /// <summary>HTP (%90-98 Yüksek Saflıkta H2O2 katalitik ayrışma)</summary>
        HTPMonoprop = 14,

        /// <summary>Hydrazine (Anhidroz N2H4 katalitik ayrışma)</summary>
        HydrazineMonoprop = 15,

        /// <summary>LqdHydrogen + Aluminium + LqdOxygen (Alüminyum katkılı metalize tripropellant slurry)</summary>
        AluminizedSlurry = 16
    }

    /// <summary>
    /// Termal yanma süresi (Rated Burn Time) sert tavanını belirleyen nozül/oda soğutma mimarisi.
    /// </summary>
    public enum CoolingArchitectureType
    {
        /// <summary>Basit Basınç Beslemeli / Katı Radyatif veya Ablatif Soğutma (Erken dönem max ~60s)</summary>
        SolidRadiativeOrAblative = 0,

        /// <summary>Erken Dönem Lehimli Borulu Rejeneratif Soğutma (Max ~90s - 180s)</summary>
        EarlyRegenerative = 1,

        /// <summary>Gelişmiş Frezelenmiş Bakır-Alaşım Kanallı Rejeneratif Soğutma (360s - 1200s+)</summary>
        MilledChannelRegenerative = 2
    }

    /// <summary>
    /// Görev profiline ve kademe ihtiyacına göre çok-değişkenli motor optimizasyon modları.
    /// </summary>
    public enum EngineOptimizationMode
    {
        /// <summary>Deniz seviyesi kalkış (1.0 atm): Akış ayrılması olmadan maksimum SL itki ve Isp.</summary>
        SeaLevelLiftoff = 0,

        /// <summary>1. Kademe Yükseliş Ortalaması (SL → Vakum yörünge ağırlıklı, rampada akış ayrılmasız).</summary>
        BoosterAscentAvg = 1,

        /// <summary>Üst Kademe / Derin Uzay: Maksimum vakum özgül itkisi (Isp_vac).</summary>
        VacuumMaxIsp = 2,

        /// <summary>Kompakt Kademe / Yüksek TWR: Nozül ağırlığı ile itki arasındaki optimum motor TWR dengesi.</summary>
        HighTwrCompact = 3,

        /// <summary>İnsanlı / Uzun Yanma (TestLite): Maksimum ateşleme/çevrim güvenilirliği ve güvenli yanma marjı.</summary>
        HighReliabilityCrewed = 4
    }
}
