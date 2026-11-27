<div align="center">

# ROProceduralEngine

**Parametric 3D Procedural Liquid Rocket Engine Mod for Kerbal Space Program (1.12.x)**

*Dual-Mode Architecture: Seamless Stock KSP & Full Realism Overhaul / RSS / RP-1 / RealFuels / TestLite / Waterfall Support*

[![License: GPL v3](https://img.shields.io/badge/License-GPLv3-blue.svg)](LICENSE)
[![KSP Version](https://img.shields.io/badge/KSP-1.12.5-orange.svg)]()
[![Target](https://img.shields.io/badge/.NET-4.7.2-purple.svg)]()
[![Mode](https://img.shields.io/badge/Mode-Stock%20%7C%20RSS%2FRO%2FRP--1-success.svg)]()

<img src="docs/images/hero-banner.jpg" alt="ROProceduralEngine Hero Banner" width="100%" />

</div>

---

## İçindekiler / Table of Contents

1. [Genel Bakış (Overview)](#genel-bakış-overview)
2. [Çift Modlu Mimari: Stock KSP vs. RSS / RO / RP-1](#çift-modlu-mimari-stock-ksp-vs-rss--ro--rp-1)
3. [3D Prosedürel Geometri ve Güç Çevrimleri](#3d-prosedürel-geometri-ve-güç-çevrimleri)
4. [Waterfall Dinamik Alev ve Renk Entegrasyonu](#waterfall-dinamik-alev-ve-renk-entegrasyonu)
5. [RP-1 Teknoloji Ağacı, Ekonomi ve Mühendislik Modelleri](#rp-1-teknoloji-ağacı-ekonomi-ve-mühendislik-modelleri)
6. [Genişletilmiş 17 Yakıt Matrisi (RealFuels & Stock)](#genişletilmiş-17-yakıt-matrisi-realfuels--stock)
7. [Görev Optimizasyonu (Mission Optimizer Studio)](#görev-optimizasyonu-mission-optimizer-studio)
8. [Kurulum (Installation)](#kurulum-installation)
9. [Kaynak Koddan Derleme (Building from Source)](#kaynak-koddan-derleme-building-from-source)
10. [Lisans (License)](#lisans-license)

---

## Genel Bakış (Overview)

**ROProceduralEngine**, Kerbal Space Program içerisinde tek bir parametrik parça (`RO_ProceduralLiquidEngine`) üzerinden gerçek zamanlı olarak roket motoru tasarlamanızı sağlayan kapsamlı bir mühendislik eklentisidir.

Motorun **boğaz çapı ($D_t$)**, **genişleme oranı ($\varepsilon$)**, **nozül konturu**, **güç çevrimi**, **yanma odası basıncı ($P_c$)**, **karışım oranı ($O/F$)** ve **karakteristik uzunluğu ($L^*$)** değiştikçe:
* Motorun **3D gövde geometrisi**, türbopompa/ön-yanma odası yerleşimi, besleme boruları ve gimbal aktüatörleri VAB/SPH içinde anlık olarak yeniden şekillenir.
* **1-Boyutlu İzentropik Gaz Dinamiği Çözücüsü** $I_{sp}$, itki, çıkış basıncı ($P_e$), Summerfield akış ayrılması, kuru kütle ve maliyeti gerçek zamanlı hesaplar.
* **Detailed Menu** penceresi üzerinden canlı 2D kesit önizlemesi, dönem (Tech Era) seçimi ve görev profiline göre tek tıkla optimizasyon yapılabilir.

---

## Çift Modlu Mimari: Stock KSP vs. RSS / RO / RP-1

[`RP1TechManager`](Source/Managers/RP1TechManager.cs) oyun açılışında yüklü modları (`RealFuels`, `RealismOverhaul`, `RP0`, `TestLite`) otomatik algılar ve motorun tüm kurallarını aktif ortama göre uyarlar:

| Özellik | Stock KSP Modu | RSS / RO / RP-1 Modu |
| :--- | :--- | :--- |
| **Motor Çözücü** | `ModuleEnginesFX` | `ModuleEnginesRF` + `ModuleEngineConfigs` |
| **Yakıt Seçenekleri** | `LiquidFuel + Oxidizer`, `MonoPropellant`, `LiquidFuel` | 17 RealFuels / CRP yakıt kombinasyonu (5 kategori) |
| **Ateşleme (Ignitions)** | **Sınırsız** (PAW ve UI'da gizli) | Teknoloji kilitli (`0 = Pad-Only` .. `50x`) + $\alpha^{n-1}$ maliyet |
| **Gaz Kolu (Throttle)** | **%0 – %100 tam kısma** (gizli) | Teknoloji tabanlı minimum gaz kolu tabanı (`%100` → `%10`) |
| **Yanma Süresi (Burn Time)** | **Sınırsız** (gizli) | Soğutma mimarisine göre sert tavan + TestLite overburn |
| **Ullage** | Kapalı (`False`) | Aktif (`True`) |
| **Teknoloji Ağacı** | Stock KSP R&D düğümleri | RP-1 R&D düğümleri + `ROpE_TechAndRules.cfg` |
| **Waterfall Plume** | Aktif (Waterfall yüklüyse) | Aktif (yakıt & $O/F$ duyarlı şablon + GG yan egzoz) |

---

## 3D Prosedürel Geometri ve Güç Çevrimleri

<div align="center">
  <img src="docs/images/architectures.jpg" alt="Nozül ve Güç Çevrimi Mimarileri" width="100%" />
</div>

[`EngineGeometryBuilder`](Source/Geometry/EngineGeometryBuilder.cs) ve [`EngineMaterialPalette`](Source/Geometry/EngineMaterialPalette.cs), sıfır bellek sızıntılı prosedürel mesh üretimiyle seçilen mimariye göre motorun fiziksel yapısını değiştirir:

* **Nozül Konturları (`NozzleType`):**
  * **Bell (Rao Parabolik Çan):** Genişleme oranına ($\varepsilon$) ve çan boyu çarpanına göre otomatik takviye kuşakları ve yüksek $\varepsilon$ değerlerinde koyu radyatif Niobium/Karbon-Karbon etek geçişi.
  * **Conical (15° Konik):** Erken dönem düz 15° konik kontur ve boyuna yapısal takviye kaburgaları.
  * **Annular Aerospike:** Çevresel ayrık mini yanma odaları, toroidal halka manifoldu ve irtifa kompanzasyonlu merkez kesik tıkaç (plug).
* **Güç Çevrimleri (`EngineCycleType`):**
  * **Pressure-Fed:** Türbopompa olmadan açık üçgen uzay-kafes (spaceframe truss) dikmeleri ve küresel helyum basınç regülatörü.
  * **Gas Generator:** Yan eksenli türbopompa, düşük $\varepsilon$'de ikincil egzoz alevli açık türbin bacası (*dump stack*), yüksek $\varepsilon$'de çanı saran aspiratör halkası.
  * **Staged Combustion:** Kerolox/hipergoliklerde tek dev oksitleyici-zengin ön-yanma kulesi (RD-180/191 tarzı), kriyojeniklerde ikiz simetrik ön-yanma odası (RS-25/Raptor tarzı) ve kalın *gooseneck* sıcak gaz boruları.
  * **Expander Cycle:** Açık borusal kafes, yatay yüksek devirli türbopompa ve nozül ceketinden türbine dönen ısı eşanjörü borusu.

---

## Waterfall Dinamik Alev ve Renk Entegrasyonu

<div align="center">
  <img src="docs/images/propellant-plumes.jpg" alt="Waterfall Yakıt Alevleri" width="100%" />
</div>

[`WaterfallIntegrationHelper`](Source/Integration/WaterfallIntegrationHelper.cs), seçili yakıta, $O/F$ karışım oranına, nozül çıkış çapına ($D_e$) ve Gas Generator açık türbin egzozuna göre `ModuleWaterfallFX` şablonlarını ve ölçeklerini çalışma zamanında günceller:

* **Kerolox / RG-1 / Syntin:** Parlak altın-turuncu Mach elmaslı alev (`waterfall-kerolox-*`).
* **Hydrolox ($LH_2/LOX$):** Yarı şeffaf buz mavisi / UV egzoz (`waterfall-hydrolox-*`).
* **Methalox ($CH_4/LOX$):** Mor-eflatun ve camgöbeği Mach elmasları (`waterfall-methalox-*`).
* **Hipergolikler ($UDMH/NTO$, $AZ50/NTO$, $MMH/MON3$):** Kehribar-şeftali ve vakumda hayalet beyazı (`waterfall-hypergolic-*`).
* **Pentaborane ($B_5H_9$):** Karakteristik zümrüt yeşili bor oksit alevi (`rowaterfall-hypergolic-udmh-pentaborane-lower-1`).
* **Flor Bazlılar ($F_2/H_2$, $FLOX70$, $OF_2$):** Elektrik camgöbeği-mor yüksek enerjili alev.
* **Aluminized Slurry:** Akkor beyaz-altın $Al_2O_3$ partikül egzozu.

---

## RP-1 Teknoloji Ağacı, Ekonomi ve Mühendislik Modelleri

RSS/RO/RP-1 modunda [`RP1TechManager`](Source/Managers/RP1TechManager.cs), [`EngineEconomics`](Source/Physics/EngineEconomics.cs) ve [`PAWRangeController`](Source/UI/PAWRangeController.cs) birlikte çalışarak 5 temel mühendislik kuralını uygular:

1. **Üstel Ateşleme Maliyeti ve Kartuş Ağırlığı:**
   * `TL0` döneminde yalnızca harici yer ateşlemesi (`0` relight / `literalZeroIgnitions = True`) mümkündür; ileri düğümlerle ateşleme tavanı yükselir.
   * Her ilave ateşleme kuru kütleye spin-up gaz tüpü/kartuş kütlesi ekler ve maliyeti üstel olarak artırır:
     $$\text{Cost}_{\text{ignition}} = \text{BaseCost} \times \alpha^{\,n_{\text{ignitions}} - 1}$$
2. **Kademeli Gaz Kolu Tabanı (Throttle Floor):**
   * Erken motorlar `%100` sabit itkiyle kilitlidir; teknoloji ilerledikçe ve iniş motoru düğümleri (`earlyLanding`, `lunarLanding`, `reusability`) açıldıkça minimum gaz kolu tabanı `%85` → `%70` → `%30` → `%10` seviyesine iner ve hem `Detailed Menu` hem de sağ tık `UI_FloatRange` slider'ları çalışma anında kilitlenir.
3. **Teknoloji Verimlilik Eğrileri ($\eta_{c^*}$, $\eta_F$, $P_{c,\max}$, $TWR$):**
   * `ResearchAndDevelopment.GetTechnologyState(...)` üzerinden okunan aktif düğümlere göre yanma verimi, nozül çıkış verimi, basınç tavanı ve turbopompa/gövde kütle çarpanları gerçek zamanlı ölçeklenir.
4. **Ayarlanabilir Yanma Süresi (Rated Burn Time) ve Asimptotik Bariyer:**
   * Soğutma mimarisine göre sert tavanlar uygulanır (*Solid Radiative/Ablative* max `60 s`, *Early Regenerative* max `180 s`, *Adv. Milled Regenerative* `380–1250 s+`).
   * İzin verilen maksimum yanma süresine yaklaştıkça kütle ve maliyet asimptotik olarak artar, `ModuleTestLite` üzerindeki `overBurnTime` marjı dik şekilde daralır.
5. **Genişletilebilir Konfigürasyon:**
   * Tüm katsayılar, RP-1 düğüm adları ve yakıt kilitleri derleme gerektirmeden [`ROpE_TechAndRules.cfg`](GameData/ROProceduralEngine/Config/ROpE_TechAndRules.cfg) üzerinden düzenlenebilir.

---

## Genişletilmiş 17 Yakıt Matrisi (RealFuels & Stock)

* **Stock KSP Modunda:** `LiquidFuel + Oxidizer`, `MonoPropellant`, `LiquidFuel`
* **RSS / RO Modunda (5 Kategori, 17 Yakıt):**
  * **Hydrocarbon & Alcohol:** `Ethanol75/LOX`, `Kerolox (RP-1/LOX)`, `RG-1/LOX`, `Syntin/LOX`
  * **Hypergolic Storable:** `UDMH/NTO`, `Aerozine50/NTO`, `MMH/MON3`
  * **Cryogenic:** `Hydrolox (LH2/LOX)`, `Methalox (CH4/LOX)`
  * **Exotic Fluorine & Borane:** `FLOX70/CH4`, `F2/H2`, `OF2/RP-1`, `Pentaborane (B5H9)/LOX`, `Pentaborane (B5H9)/NTO`
  * **Monoprop & Slurry:** `HTP (H2O2)`, `Anhydrous Hydrazine (N2H4)`, `Aluminized Slurry (LH2 + Al + LOX)`

---

## Görev Optimizasyonu (Mission Optimizer Studio)

[`EngineOptimizationSolver`](Source/Physics/EngineOptimizationSolver.cs) penceredeki **Optimize** bölümünden seçilen görev profiline göre $\varepsilon$, $P_c$, $O/F$ ve çan boyunu otomatik ayarlar:

* **Sea level:** 1 atm kalkışta akış ayrılması olmadan maksimum deniz seviyesi itkisi.
* **Ascent:** Rampada akış ayrılması olmadan deniz seviyesinden vakuma dengelenmiş 1. kademe yükseliş verimi.
* **Vacuum:** Üst kademe ve derin uzay için maksimum vakum $I_{sp}$.
* **Max TWR:** Nozül ağırlığı ile itki arasındaki en iyi motor itki/ağırlık dengesi.
* **Reliability:** TestLite yanma süresi ve çevrim güvenilirliği odaklı insanlı görev profili.
* **Fit SL / Fit vac (Target Thrust Sizer):** İstenen hedef itki (kN) için gerekli boğaz çapını ($D_t$) ikili arama (binary search) ile milimetrik olarak çözer.

---

## Kurulum (Installation)

1. İndirdiğiniz paketteki `GameData/ROProceduralEngine` klasörünü KSP ana dizinindeki `GameData/` içine kopyalayın.
2. **Gerekli Bağımlılıklar:**
   * **Stock KSP:** [ModuleManager](https://github.com/sarbian/ModuleManager) *(Waterfall kullanıyorsanız otomatik desteklenir).*
   * **RSS / RO / RP-1 (Opsiyonel Tam Gerçekçilik):** `RealFuels`, `RealismOverhaul`, `CommunityResourcePack`, `Waterfall`, `TestLite` / `RP-1`.
3. VAB/SPH'de **Engines** kategorisinden **`Procedural Liquid Rocket Engine`** parçasını ekleyin, sağ tıklayıp **`Detailed Menu`** butonuna basın.

---

## Kaynak Koddan Derleme (Building from Source)

Proje `.NET Framework 4.7.2` (`C# 7.3`) hedefler ve RealFuels / TestLite / RP-1 / Waterfall ile reflection tabanlı gevşek bağlı (loose-coupled) çalıştığı için yalnızca KSP 1.12.x `Managed` DLL'lerine ihtiyaç duyar:

```powershell
dotnet build ROProceduralEngine.csproj -c Release -p:KSPDir="C:\Games\KerbalSpaceProgram\English"
```

Derleme sonrası oluşan `ROProceduralEngine.dll` otomatik olarak `GameData/ROProceduralEngine/Plugins/` dizinine kopyalanır.

---

## Lisans (License)

Bu proje **GNU General Public License v3.0 (GPL-3.0)** altında lisanslanmıştır. Ayrıntılar için [`LICENSE`](LICENSE) dosyasına bakabilirsiniz.
