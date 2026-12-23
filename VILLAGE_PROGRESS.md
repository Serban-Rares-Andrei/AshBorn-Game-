# Starter Village (`Satul de start`) — Revizie V2 Completă & Checkpoint

- **Fișier Blender principal:** `C:\Users\rares\Joculetu meu\Blender\Starter_Village.blend`
- **Scripturi modulare pe faze:** `C:\Users\rares\Joculetu meu\Blender\starter_village\`
- **Export FBX + Layout JSON sincronizat în Unity:** `C:\Users\rares\Joculetu meu\Assets\SoloLeveling\Models\StarterVillage\` (`112` modele `.fbx` unice, `638` instanțe plasate, `21` lumini punctiforme calde, `40` texturi PBR `.png`)
- **Rendere de verificare V2 & V3:** `C:\Users\rares\Joculetu meu\Blender\Renders\StarterVillage\V2_01..06_*.png` & `V3_01..04_*.png`

---

## Status Faze Revizie V2

- [x] **Faza A — Scară Extinsă (~1.8x), Perimetru Sigilat, Malul Lacului, Drumuri Organice & Apă Vizibilă**
  - Teren extins la `280m x 280m` (`X, Y in [-140..+140]`, `320x320` quads) cu spațiu generos între clădiri, piață și zonele funcționale.
  - Fântâna din piața centrală (`Prop_Central_Village_Well`) și cortul de pe malul lacului (`Lakeside_MiniCamp_TentAndFire`) au fost **eliminate complet** (atât din `.blend`, cât și din folderul Unity).
  - Malul stâng/SV al lacului a fost resculptat organic (golfuri curbate, peninsulă stâncoasă, bolovani variați, tufișuri și `85` pâlcuri de stuf/papură).
  - Perimetrul satului este **100% sigilat** (crestele abrupte `SEALED_WEST_RIDGE_POLYLINE` și `SEALED_EAST_RIDGE_POLYLINE`, masivele `StarterVillage_Perimeter_CliffRocks`, palisade continue fără breșe și barierele invizibile de apă adâncă `StarterVillage_DeepWaterBarriers` în Unity), lăsând accesibilă ca ieșire principală doar traversarea controlată pe **Podul „Schelet de Dragon”**.
  - Pătrățelele artificiale de piatră de pe drumuri au fost eliminate complet; potecile sunt din pământ bătătorit blenduit organic cu iarba și pietrișul, cu pietre naturale rotunjite îngropate ~85% pe margini.
  - Apa râului și a lacului folosește mesh-ul `StarterVillage_Water_RiverAndLake` cu vertex-color `WaterData` (`R = spumă, G = adâncime`) și shaderul custom URP `SoloLeveling/StylizedWaterURP` (`Assets/SoloLeveling/Scripts/Shaders/StylizedWaterURP.shader`) cu gradient turcoaz-safir, reflexii Fresnel/specular, valuri dual-normal animate și spumă pe maluri/stânci/pilonii pontonului.

- [x] **Faza B — Podul-Schelet de Dragon cu Aripi (ZERO Lemn), Fierăria de Cărămidă, Poligonul Mărit & Ferma**
  - **Podul „Schelet de Dragon” (`Hero_Dragon_Skeleton_Bridge`):** ZERO scânduri sau structuri de lemn; jucătorul calcă direct pe vertebrele dorsale late (`~3.5m`) și subtil aplatizate superior; craniul masiv cu coarne este orientat natural înainte (`+Y`) în prelungirea gâtului pe malul de nord; ambele capete (gâtul/craniul și bazinul/coada) sunt îngropate și ancorate solid în maluri și stânci cu rampe line; scheletul complet al **aripilor dragonului** se arcuiește spectaculos de o parte și de alta peste râu.
  - **Fierăria (`Hero_Blacksmith_Forge`):** Forjă autentică din piatră și cărămidă arsă (`KilnedForgeBrick`) cu vatră adâncită, pat 3D de cărbuni și jar incandescent, flăcări stilizate + sistem live în Unity (`AttachBlacksmithForgeVFX`: flăcări, scântei, fum pe coș și lumină pâlpâitoare), foale duble din lemn și piele (`foale`), nicovală pe butuc cu fier încins și clești, rastel de unelte/ciocane și butoi de călire cu apă lângă nicovală.
  - **Zona de Antrenament Mărită (`~30m x 24m`):** Împărțită clar în Curtea Melee la Est (`4` manechine spațiate generos + rastele de arme) și Poligonul Dedicat de Tir cu Arcul / Shuriken la Vest (stand acoperit de tragere cu tolbe de săgeți, culoar liber de `~15m–16m`, `4` ținte la distanță și panou orizontal de protecție din bârne la baza versantului sigilat).
  - **Ferma din Est:** Parcelă de grâu refăcută complet cu mănunchiuri bogate și stratificate de tulpini și spice aurii înclinate natural pe brazde curate de pământ arat, parcelă de varză stratificată, hambar detaliat, căpiță și baloți de fân, roabă și garduri orizontale.

- [x] **Faza C — Butoaie cu Doage & Nituri, Lăzi cu Rame Beveled, Case, Vegetație & Sincronizare Unity**
  - Toate butoaiele (`build_detailed_stave_barrel`) au `14` doage individuale sculptate cu șanțuri V, capac rotund din `5` scânduri scufundat sub buza teşită (`chime`), cep lateral și `4` cercuri din fier forjat cu nituri 3D în relief.
  - Toate lăzile (`build_detailed_framed_crate`) au scânduri orizontale retrase în interior, rame exterioare și diagonale în relief cu bevels și colțare din fier forjat cu nituri, folosind materialul PBR `WeatheredCrateBarrelOak`.
  - Cele `9` grupuri de curte (`Prop_BarrelCrate_Cluster_01..09`), taraba din piață și cele `2` căruțe sunt plasate curat, la distanță sigură față de pereții celor `9` case.

- [x] **Faza D — Dash Dinamic cu Vânt/Praf & Polish Animații Cavaler în Unity**
  - **Dash (`HunterController.cs` + `CombatVFX.cs` + `CharacterRigAnimator.cs` + `DynamicClothChainPhysics.cs`):**
    - `CombatVFX.SpawnDashLaunchBurst`: jet direcțional de praf la picioare la pornire, particule alungite de vânt/aer (`DashWindStreaksVFX`) și inel aerodinamic de compresie (`DashAirShockRingVFX`), plus `3` dâre fine de aer (`DashWindSlipstream_L/R/Center`) și nor discret de frânare la aterizare.
    - Curbă neliniară de viteză (`dashDuration = 0.28s`, `dashSpeed = 23.0m/s`: explozie la plecare -> blitz -> decelerare fluidă în alergare) + rafală dinamică în pelerină (`AddDashWindGust`).
    - Postură atletică de Dash: centru de greutate coborât, trunchi și piept aplecate înainte (`+18°..+22°`), vizieră ridicată spre țintă, fandare explozivă de sprint în picioare și topor tras aerodinamic pe flanc.
  - **Polish Animații Cavaler (fără tăieturi bruște sau mișcări robotice):**
    - Tranziție continuă `Idle <-> Walk <-> Run` prin `locoWeight = SmoothStep(0.01, 0.28, moveFactor)` (eliminată tăietura de prag `moveFactor < 0.045f`) + inerție naturală la pornire/oprire și defazaj biomecanic șolduri -> torace.
    - Envelope C1-continuu (`attackEnv`) la intrarea și ieșirea din toate atacurile (eliminat snap-ul de 1 frame `SetRest` și teleportarea instantă de `0.48m`, înlocuită cu pas fizic fluid sincronizat cu lovitura), plus **footwork complet în șolduri și picioare** (rotație șolduri, fandare pe Hit 1/2 și compresie adâncă în genunchi la slam-ul overhead Hit 3).

---

## Revizie V3 — Audit Gameplay, Fix-uri Vizuale & Refacere Geometrie Blender

- [x] **Faza 1 — Gameplay & Animații (Coliziuni Netede Scări/Pod-Dragon & Mers/Alergat Greu în Armură)**
  - **Scara Dealului Magicianului (`Hero_MageHill_Staircase` în `phase2_hero_landmarks.py` + `SoloLevelingSceneBuilder.cs`):**
    - Eliminat `MeshCollider`-ul brut de pe treptele individuale, nasurile de lemn și stâlpii balustradelor; adăugat în Unity sistemul dedicat `AttachMageHillStaircaseSmoothColliders` (platformă superioară la nivel cu platoul `Z = 5.60m`, rampă `BoxCollider` continuă și netedă îngropată lin sub drumul de la bază `Z = 0.30m` și `2` pereți laterali verticali complet netezi de-a lungul balustradelor).
    - Aliniate la nivel (`flush`) nasurile de stejar ale celor `26` de trepte în `Starter_Village.blend` (plus export `Hero_MageHill_Staircase.fbx` sincronizat în Unity) fără niciun prag proeminent.
  - **Podul „Schelet de Dragon” (`Hero_Dragon_Skeleton_Bridge` în `SoloLevelingSceneBuilder.cs`):**
    - Mesh-ul vizual de os al podului a fost păstrat 100% neschimbat; `MeshCollider`-ul brut a fost înlocuit cu `AttachDragonBridgeSmoothColliders` (`18` segmente continue de rampă arcuită netedă cu pantă `< 15.2°`, pereți laterali netezi de ghidaj și collidere de flanc), eliminând complet șanțul și pragul vertical de `0.55m` de la revenirea dinspre malul nordic (craniu) înapoi în sat.
  - **Mers & Alergat de Cavaler în Armură (`CharacterRigAnimator.cs` — Dash 100% intact):**
    - Păstrate integral `HunterController.cs`, `CombatVFX.cs`, `DynamicClothChainPhysics.cs` și toată logica/postura de Dash din `CharacterRigAnimator.cs`.
    - Refăcut ciclul `Walk <-> Run` cu cadență grea și deliberată (`3.75..8.75 rad/s`), interpolare cubică periodică C1-continuă pe `5` repere biomecanice (`EvaluateArmoredKnightStride`: atac ferm cu călcâiul, amortizare grea în genunchi cu talpa sabatonului plantată 100% plat pe sol, împingere controlată fără hiperextensie sau snap de gleznă), compresie verticală asimetrică de masă la fiecare pas și inerție întârziată în platoșă, umeri și purtarea toporului cu două mâini.

- [x] **Faza 2 — Fix-uri Erori Vizuale (Shader Apă / Bălți / Ponton, Stânci Pod-Dragon & Text Indicatoare)**
  - **Eliminare contur alb la ponton/stuf & pete albe pe bălți (`StylizedWaterURP.shader` + `BlenderMaterialLibrary.cs` + `phase1_terrain_and_water.py` + `phase5_foliage_rocks_mud.py`):**
    - Eliminat `depthFoam`-ul bazat pe `waterColDepth < 0.55` din `StylizedWaterURP.shader`, care genera inele albe solide în jurul pilonilor pontonului și al firelor de stuf și transforma complet în alb bălțile subțiri `Village_Reflective_Puddles` (`~2cm` peste sol) și apa din butoiul de călire.
    - Separat comportamentul de apă deschisă (`vcol.b > 0`, cu feather optic fin de `4.5cm` la contact și spumă organică spartă și translucidă strict pe maluri, plafonată sub pragul de Bloom HDR) față de bălțile calme de pe drum (`vcol.r = 0, vcol.b = 0`, fără valuri pe vertex și cu alpha radial `0.88 -> 0.0` pierdut natural în noroi).
  - **Stânci complete fără tăietură orizontală la Podul-Dragon (`DB_AnchorBoulder_*` în `phase2_hero_landmarks.py`):**
    - Eliminată tăierea plană `max(p.z, -rsz * 0.8)` care lăsa bolovanii tăiați pe jumătate deasupra râului; toți cei `8` bolovani de ancorare au acum rădăcini 3D continue coborâte adânc sub taluz și sub albia râului (`Z < -4.6m`), retrași în afara căii de rulare pe vertebre.
  - **Text 3D lizibil pe toate indicatoarele de lemn (`Prop_Signpost_01..04` în `phase6_props_and_lights.py`):**
    - Reconstruite săgețile direcționale cu ramă din stejar teșit (`WeatheredCrateBarrelOak`), placă interioară închisă la culoare (`AgedDarkOak`) și litere 3D în relief vopsite în crem deschis (`WeatheredPlaster`) pe **ambele fețe** ale fiecărei săgeți (`DRAGON BRIDGE`, `BLACKSMITH`, `TRAINING YARD`, `EAST FARM`, `NORTH WILDS`, `VILLAGE PLAZA`, `MAGE TOWER`, `LAKE & MILL`, `WATCHTOWER`), salvate în `Starter_Village.blend` și exportate în Unity.

- [x] **Faza 3 — Refacere Geometrie în Blender (Eliminare Munte Nenatural Antrenament, Lemnării Acoperite & Al Doilea Pod NE)**
  - **Eliminarea muntelui artificial de la zona de antrenament (`sv_common.py` + `WorldHeightField.cs` + `phase1_terrain_and_water.py` + `phase3_palisade_and_zones.py` + `phase5_foliage_rocks_mud.py` + `SoloLevelingSceneBuilder.cs`):**
    - Scurtat `SEALED_WEST_RIDGE_POLYLINE` strict la umărul nord-vestic din spatele Dealului Magicianului (`(-68.5, 29.0) -> (-56.5, 47.0)`), eliminând complet movila artificială de pământ din spatele Poligonului de Antrenament și regenerând `StarterVillage_Terrain` + `StarterVillageTerrainSplat` sincronizat 1:1 cu `WorldHeightField.cs`.
    - Înlocuit cu palisada continuă `Palisade_SW_West` mulată buștean-cu-buștean pe pantă (`dz_along_x`, îngropată `-1.85m` în sol, de la apa lacului SV `(-50.5, -45.8)` până în stânca Dealului Magicianului `(-64.5, 6.5)`, fără niciun gap sub perete sau la apă), aflorimente naturale de stâncă cu rădăcini adânci și o lizieră densă de pini, stejari și două șiruri continue de tufișuri.
  - **Refacerea lemnăriilor acoperite (`Prop_Village_Firewood_Stacks` în `phase6_props_and_lights.py`):**
    - Repoziționate curat în curțile caselor (`(-24.2, 8.6)`, `(28.2, 20.0)`, `(-31.2, -24.5)`, la `>= 5.6m` de centrele caselor, zero intersecții cu pereții), cu tălpi de stejar pe sol, `4` stâlpi de colț îngropați, pane, căpriori, acoperiș înclinat din șindrilă stratificată și stive fagure de bușteni rotunzi cu scoarță (`RoughTreeBark`) și lemne despicate cu capete tăiate (`WeatheredCrateBarrelOak`).
  - **Reconstrucție completă Al Doilea Pod (`Hero_NE_Arched_BridgeGate` în `phase2_hero_landmarks.py` + `phase1_terrain_and_water.py`):**
    - Eliminate complet pietrele tăiate din albia râului NE (`ne_seal_rocks` mutate pe uscat la sud de mal, cu geometrie 3D adâncită fără tăiere plană) și aliniat drumul de nord-est direct pe rampa podului.
    - Reconstruit de la zero `Hero_NE_Arched_BridgeGate` pe toată deschiderea de `25.0m` de pe un mal uscat pe celălalt (`yl in [-12.5..+12.5]`), cu pile sparge-val în V și bastioane coborâte până în albia râului (`Z = -4.95m`), boltă continuă de zidărie cu arhivoltă radială și cheie de boltă, punte arcuită continuă și netedă cu parapete din piatră, ziduri-aripă legate fără breșă în `Palisade_SE_East` și turn fortificat half-timbered cu porți duble ferecate și hersă de fier coborâtă.

---

## Coordonate Repere V2 (Blender `(X, Y, Z)` -> Unity `(-X, Z, -Y)`)

| Reper / Zonă | Coordonate Blender `(X, Y, Z)` | Coordonate Unity `(X, Y, Z)` |
| :--- | :--- | :--- |
| **Spawn Cavaler (Intersecția Centrală Deschisă)** | `(2.0, -5.5, 0.45)` | `(-2.0, 0.45, 5.5)` |
| **Podul „Schelet de Dragon” (NV — Ieșire Nord)** | `(-36.5, 43.0)` -> `(-47.5, 73.0)` | `(36.5, 1.55, -43.0)` -> `(47.5, 1.75, -73.0)` |
| **Turnul Magicianului & Platoul Vest** | `(-60.8, 22.2, 5.60)` | `(60.8, 5.60, -22.2)` |
| **Scara Dealului Magicianului** | `(-45.5, 10.2)` -> `(-31.5, 0.8)` | `(45.5, 5.60, -10.2)` -> `(31.5, 0.30, -0.8)` |
| **Poligonul Mărit de Antrenament (Melee Est / Tir Vest)** | `(-49.0, -12.2, 0.28)` | `(49.0, 0.28, 12.2)` |
| **Fierăria cu Forjă de Cărămidă (Nord)** | `(-3.0, 36.5, 0.55)` | `(3.0, 0.55, -36.5)` |
| **Ferma cu Grâu & Hambar (Est)** | `(46.5, -2.0, 0.42)` | `(-46.5, 0.42, 2.0)` |
| **Moara de Apă & Pontonul Lacului Organic (SV)** | `(-13.5, -40.5)` / `(-30.5, -42.5)` | `(13.5, -0.10, 40.5)` / `(30.5, -1.45, 42.5)` |
| **Turnul de Pază Conic (SE)** | `(27.5, -42.0, 0.52)` | `(-27.5, 0.52, 42.0)` |

---

## Materiale & Shadere Reutilizate / Noi

- `StarterVillageTerrainSplat` (`StarterVillage_Terrain_Albedo.png` + `Normal` + `Roughness` `2048x2048`)
- `VillageWaterSurface` -> în Unity mapat pe shaderul custom `SoloLeveling/StylizedWaterURP`
- `WeatheredCrateBarrelOak` (fibră de stejar uzat, variații de roughness și uzură pentru butoaie și lăzi)
- `KilnedForgeBrick` (cărămidă arsă cu rosturi de mortar pentru forja fierăriei)
- `AncientDragonBone`, `WeatheredPlaster`, `AgedDarkOak`, `LayeredRoofShingles`, `MossyCobblestone`, `ForgedDarkIron`, `HeraldicStripedCloth`, `GoldenStrawAndHay`, `DarkTilledSoil`, `WetMudPatch`, `TreeBarkOak`, `StylizedFoliage`, `MossyForestRock`, `WarmAmberGlow`, `ArcaneCrystalGlow`, `ForgeEmberGlow`

---

## Următorul Pas (La Cerere)

- În Unity Editor: apasă **`Solo Leveling → Build Starter Village`**, apoi **`Play (▶)`** pentru a testa satul extins V2, apa animată, forja cu foc/scântei/fum, noul Dash (`Left Shift`) și combo-urile fluide ale cavalerului.
- Pentru extinderea viitoare a lumii: construcția **Zonei 2 (Pădurea Întunecată & Ruinele cu Monștri / Dungeon Gates)** dincolo de capătul nordic al Podului „Schelet de Dragon” (`Blender Y > +75m` / `Unity Z < -75m`).
