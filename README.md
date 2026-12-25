# Resort Island

Monorepo pre hru Resort Island.

- `frontend/` – Unity klient (URP 2D)
- `backend/` – Laravel API (herné configy, hráči)

## Procedural island

`frontend/Assets/Scripts/Resort/IslandGenerator.cs` generates an isometric island on the scene `Grid`
and draws it with the terrain sprites from `frontend/Assets/ResortEmpire/Sprites/Terrain/Terrain.png`
(deep water, shallow water, sand, grass). It runs in edit mode too, so the island is visible in the
Scene view. It is attached to the `ResortManager` object in `frontend/Assets/Scenes/Island.unity`.
Change its map size, seed, coastline and noise fields in the Inspector, or use **Generate island**
from the component context menu to regenerate it.

`TileData` is the authoritative per-cell data source. Use `IslandGenerator.TryGetTile(x, y, out tile)`
for 0-based map coordinates, `IsBuildableArea` for multi-tile validation, and
`TrySetOccupiedArea` to reserve a rectangular area. Terrain-specific lists (`WaterLayer`, `SandLayer`,
`GrassLayer`) provide logical layer views. Existing centered resort `Vector3Int`
coordinates are accepted by the `TryGetTile(Vector3Int, ...)` overload. `GroundHeightAt(cell)` gives the
surface height above water (sand 0.0735, grass 0.147); `ResortManager.CellToWorld` adds it to buildings.

Buildings use `BuildingConfig.Footprint` (Reception, Restaurant, Pool, Bungalows 3×3; Beach bar 2×2) and
occupy every cell of it.

### Ostrov so zónami a staveniskami

Ostrov má 48 × 48 buniek. Budovy sa **nestavajú voľne**, stoja na **staveniskách** z
`frontend/Assets/Resources/IslandLayout.asset` (`IslandLayout`):

- **Zóna** (`IslandZone`): oblasť, ktorá sa otvára naraz. Štartová zóna nemá `Unlock Id`. Ostatné majú
  `Unlock Id` (to isté id ako v game configu `unlocks`), gate `After Wave` a cenu `Cost`. Gate a cenu berie hra
  z configu `unlocks`, ak ho má, inak z layoutu (`ZoneTerms`). Všetky čísla sú TUNING.
- **Stavenisko** (`BuildingSite`): budova, zóna, origin footprintu (centrované súradnice Gridu) a rotácia.
  Vchod má smerovať k námestiu.
- **Námestie** (`Plaza Center`, `Plaza Radius`): stred, z ktorého vedú chodníky.

| Zóna | Budova (stavenisko) | Gate | Cena |
| --- | --- | --- | --- |
| Lobby Square | Recepcia, Reštaurácia | štart | — |
| Sunny Beach | Plážový bar | štart | — |
| Pool Terrace | Bazén | po vlne 3 | 1 200 |
| Sunset Bar | druhý Plážový bar | po vlne 5 | 1 500 |
| Ocean Cove | Bungalovy | po vlne 6 | 2 500 |
| Lagoon Pool | druhý Bazén | po vlne 7 | 3 000 |

`IslandGenerator` zmení každú bunku námestia a staveniska (aj s prstencom okolo, kde je vchod) na stavateľnú
zem, takže layout platí pri ľubovoľnom seede a tvare pobrežia. Voda sa mení na piesok. Nová hra postaví budovy
štartových zón. Prázdne stavenisko ukazuje `SitePlots`: sprite `Plot2x2` / `Plot3x3` a nad ním zámok
s vlnou (zamknuté) alebo cenu so šípkou (dá sa postaviť). Bunky staveníšť sú rezervované: nevedie cez ne chodník,
nestojí na nich mólo ani hostia.

#### Odomknutie zóny (S9 New Area Available)

Unlock má dva kroky (`ZoneProgress`): **gate** (dokončená vlna `after_wave`) zónu sprístupní, **Coins** ju kúpia.
Stavy zóny: `Locked` → `Available` → `Purchased`.

- Po Claim na *Wave Complete* (návrat do `AWAITING_WAVE`) sa S9 otvorí **sama raz** pre každú zónu, ktorej gate
  práve padol. Ak ich je viac, idú po jednej. Bod spustenia je označený `S9 TRIGGER (track B)` v `AreaUnlockPresenter`.
- **Later** obrazovku zavrie a stavenisko ostane `Available` (oranžová cena so šípkou). Ťuk naň alebo na kartu
  zóny v build menu medzi vlnami otvorí S9 znova. Počas vlny sa S9 neotvára.
- **Build** zaplatí, postaví budovu na stavenisku s chodníkom a pridá `Worker`-a (deficit ostáva 1). Need budovy
  sa pridá do najbližšej vlny a forecast sa hneď prepočíta. Kým zóna nie je kúpená, jej need sa nespawnuje (WR9).
- Ak hráčovi chýbajú Coins, S9 ukáže cenu na červeno, koľko chýba, stav *Saving up* a *Got it*. Nikdy nie zašednuté tlačidlo.
- Need kúpený neskôr, než s ním počíta tabuľka vĺn, debutuje mäkko: v prvej vlne dostane `new_need_debut_ratio`
  svojho objemu (`ScriptedWavePlanner`).
- Druhá budova toho istého needu (Sunset Bar, Lagoon Pool) pridá vo wave modeli ďalšiu obsluhu (`WaveBuildings`).
  Jednotka ide tam, kde je kratší rad, takže miesta sa sčítajú.

Gate a ceny všetkých zón sú v game configu `unlocks` (v2 pridal `sunset_bar` a `lagoon_pool`). Save si pamätá
najvyššiu dokončenú vlnu (`wavesCompleted`), zóny, ktorým sa S9 už ukázala (`offeredZones`), a needy, ktoré už
boli vo vlne (`playedNeeds`).

Uloženie si pamätá `siteId` každej budovy (`ResortSave.siteLayoutVersion` = 1). Staršie uloženie z obdobia
voľného stavania sa pri načítaní presunie na staveniská: každá budova ide na prvé voľné stavenisko svojho typu
v štartovej alebo odomknutej zóne, unlocky ostanú a chodníky sa vygenerujú znova. Verzia celého savu
(`SaveData.CurrentVersion`) sa nemenila, pribudli len polia.

### Natočenie a vchod budov

Budova má rotáciu 0–3 (stĺpce R0–R3 v sheetoch, sprity v `BuildingConfig.Rotation Sprites`) a **vchod**:
`BuildingConfig.Entrance` je bunka pred dverami v R0 relatívne k originu footprintu, napr. (-1, 1) = stred
ľavej prednej strany. Pri otáčaní sa prepočíta (`BuildingRotation`): R0 ľavá predná, R1 ľavá zadná, R2 pravá
zadná, R3 pravá predná strana. Rotáciu určuje stavenisko, hráč budovy neotáča ani nepresúva. Ťuk na budovu
ju vyberie (a pošle tam vybraného pracovníka), ťuk na prázdne stavenisko vyvolá `BuildingPlacer.SiteTapped`.

Postavičky (`CharacterWander`) chodia po chodníkoch od vchodu k vchodu, vojdú dverami dnu, chvíľu ostanú a vyjdú.
Mimo chodníka idú len tam, kam chodník nevedie.

### Chodníky

`PathNetwork` (`frontend/Assets/Scripts/Resort/PathNetwork.cs`) drží bunky chodníkov troch druhov:
**Main** (námestie, bunka pristátia mola a chodník od mola k námestiu; nedá sa zmazať ani zastavať),
**Auto** (vygenerovaný pre konkrétnu budovu) a **Manual** (postavený hráčom).

Chodníky k budovám sú **preddefinované** (`SiteRoutes`): pri štarte sa pre každé stavenisko v poradí layoutu
naplánuje trasa od jeho vchodu k námestiu alebo k trase naplánovanej skôr, takže trasy zdieľajú kmeň. Trasa
staveniska je preto vždy rovnaká bez ohľadu na poradie stavania. Postavenie budovy položí celú jej trasu až
k námestiu. Ak trasa chýba alebo je prerušená, budova sa napojí ako predtým na najbližší chodník. Trasu hľadá `PathFinder`
(Dijkstra po mriežke so 4 smermi, zatáčka je drahšia, po existujúcom chodníku je krok lacnejší), takže
chodníky vychádzajú rovné alebo v tvare L.

- Postavenie budovy na stavenisku položí jej preddefinovaný chodník.
- V menu **Path** / **Erase path** sa ťahaním myšou kladie alebo maže chodník. Zmazaný chodník sa sám
  nevráti. Na stavenisko sa chodník položiť nedá.
- Chodník pod novou budovou zmizne. Chodníky sa ukladajú do `save.json`. Staré uloženia bez
  chodníkov ich dostanú vygenerované pri načítaní.

Štýly chodníkov (White Paving – predvolený, Sand Trail, Boardwalk, Gravel, Stepping Stones, Cobblestone,
Promenade) majú vzhľad v `frontend/Assets/Resources/PathStyles.asset` (názov, tier a levely) a čísla v configu `paths`
(vlna odomknutia, pre každý level cena a hodnota rezortu za dlaždicu, rýchlosť hostí) — viď *Laditeľné parametre*. Každý level
je jeden sheet `ResortEmpire/Sprites/Paths/Path_*.png` (8 × 2 bunky). Sprity sa z neho vyrežú za behu,
v asete stačí nastaviť `Face Center` (stred plochy v prvej bunke). Každá bunka chodníka si pamätá štýl a level.

**Herný HUD** (`BuildModeHud.GameHud.cs`) podľa predlohy `predloha.html` (návrh v 844×390, v Unity v 2× mierke):
- spodný bar: doska `Toolbar_Plank` s tlačidlami *Build* (odznak = počet dostupných zón, na ktoré má hráč
  Coins), *Workers* (vysúvací panel potrieb), okrúhle *Start Wave*, *Forecast* (ukáže/skryje kartu vlny)
  a *Settings*,
- karta *Next wave* vpravo hore: počet hostí a potreby. Potreba, ktorú predošlá vlna nemala, má štítok *NEW*,
- vľavo hore mince (+), energia a hodnota resortu. Nahrádzajú dosku `HomeScreenController`.

Start Wave a predpoveď ovládajú tie isté presentery ako predtým, `WaveController.UseViews` ich len presmeruje
na HUD. Pôvodné objekty v *Wave UI* a tlačidlo *BtnNeeds* sa za behu skryjú. Ikony a tlačidlá berie HUD
z `Resources/BuildMenuSkin.asset`. *Settings* a mincové *+* zatiaľ len oznámia, že prídu neskôr.

**Kamera** (`CameraController`, pridá sa na hlavnú kameru za behu): ťahanie ľavým tlačidlom alebo prstom po
ostrove (aj cez budovu; ťuk bez ťahania budovu vyberie), stredné tlačidlo kdekoľvek, koliesko / pinch / Q, E na zoom
(k kurzoru), šípky / WASD na posun. Kamera neodíde z ostrova.

**Build menu** (tlačidlá *Build* / *Paths* v spodnom paneli) má dve záložky:
- *Zones*: karty zón ostrova (postavená, cena dostupnej zóny, zámok s vlnou). Ťuk na dostupnú zónu otvorí S9.
- *Paths*: editor chodníkov s nástrojmi Draw / Upgrade / Restyle / Erase, kartami štýlov, panelom
  levelov a tlačidlami X (vráti všetky zmeny) a Done (zaplatí nové a zmenené dlaždice). Kým editor nie je
  potvrdený, zmeny sa neukladajú.

`PathRenderer` (na objekte `ResortManager`) kreslí sprity podľa štýlu, levelu a masky susedov.
Zmeny sa animujú: nový chodník rastie dlaždica po dlaždici od existujúcej siete (dopad s odrazom a
prachom), zmazaný sa stiahne od konca. Poradie počíta `PathStagger`, časovanie sa nastavuje v Inspectore
v sekcii *Animation* na `PathRenderer`.
Bity masky zodpovedajú smerom v `PathFinder.Directions`: 1 = +y, 2 = −y, 4 = +x, 8 = −x. Osi kresby
nie sú totožné s osami Gridu.
Iný štýl nastavíš výmenou 16 spritov v Inspectore.

Sprite sheets (buildings, decor, paths, transport) are in `frontend/Assets/ResortEmpire/`, see its `README.md`.

### Upgrade budov (Lv1–Lv3)

Ťuk na budovu, kým rezort čaká na vlnu (`AWAITING_WAVE`), otvorí sprava panel upgradu (`BuildingUpgradePanel`):
level, miesta, odhad priepustnosti za vlnu s `Worker`-om aj bez neho a cenu. Počas vlny sa panel neotvorí (WR6).
Upgrade mení len počet miest (3 → 5 → 7) a sprite (`BuildingConfig.Level Sprites`, riadky Lv1–Lv3 sheetu),
rýchlosť obsluhy nie. Miesta a ceny sú v backend configu `buildings.levels` (`capacity`, `upgrade_cost`).
`BuildingUpgradeService` zaplatí `Coins`, zvýši `PlacedBuilding.Level`, dá nové miesta wave simulácii
(`WaveBuildings.SetSeats`) aj hosťom (`BuildingOccupancy`) a uloží mapu; level je v save ako `BuildingSave.level`
(staršie savy = Lv1). Oba komponenty sa pridajú do scény samy.

**S5 Suggested upgrade.** Po *Claim* na Wave Complete ide hra do kroku `UPGRADE`, ktorý drží `UpgradeStep`
(`WaveController.UpgradeStep`). Ten otvára zaregistrované obrazovky (`IUpgradeStepScreen`) po jednej podľa `Order`
a až po poslednej prejde do `AWAITING_WAVE`. S5 (`SuggestedUpgradeScreen`, `Order` 100) navrhne budovu, ktorej need bol
vo vlne najdlhšie v `BOTTLENECK` (AC6). Budovu na max leveli preskočí a vlna bez bottlenecku S5 neukáže. Stavy
`OK / BOTTLENECK / RECOVERING` a čas v nich počíta `BottleneckTracker` (`bottleneck_threshold`,
`bottleneck_hysteresis_s`). Ďalšia obrazovka, napr. S9 Area Unlock, sa pripojí cez `waveController.UpgradeStep.Add(screen)`
s `Order` > 100.

## Branching (GitFlow)

| Vetva | Účel | Čo spustí CI/CD |
| --- | --- | --- |
| `feature/*`, `SCRUM-*` | práca na tasku, PR do `develop` | testy BE na PR |
| `develop` | integrácia | testy → Docker image `:development` → server ho stiahne (**dev**), CI počká, kým beží |
| `release/*`, `hotfix/*` | príprava vydania, PR do `main` | testy BE na PR |
| `main` | **prod** | testy → image `:production` → server ho stiahne (**prod**) + Android build (`.aab` + `.apk`) ako artefakt, ak je nastavená Unity licencia |

Manuálne spustenie workflowu (Actions → CI/CD → Run workflow) zbehne testy a Android build vybranej vetvy.

## Release

Postup podľa GitFlow (verzia `X.Y.0`, napr. `0.1.0`):

1. Z `develop` vytvor `release/X.Y.0` a nastav verziu hry (`bundleVersion` v `frontend/ProjectSettings/ProjectSettings.asset`). Na release vetve sa už robia len opravy.
2. PR `release/X.Y.0` → `main`. Po merge CI nasadí BE na prod.
3. Otaguj merge commit: `git tag -a vX.Y.0 -m "Resort Island X.Y.0"` a `git push origin vX.Y.0`.
4. Android build:
   - **v CI** (s Unity licenciou): Actions → CI/CD → Run workflow na `main`. Build spustený samotným pushom beží ešte pred tagom a dostal by verziu `0.0.<počet commitov>`. Po tagu vyjde `X.Y.0`.
   - **lokálne** (bez licencie v CI): v Unity *Resort Island → Build Android APK (release)*, alebo
     `Unity.exe -batchmode -quit -projectPath frontend -buildTarget Android -executeMethod ResortIsland.Editor.AndroidReleaseBuild.BuildFromCommandLine -buildVersion X.Y.0 -out build/ResortIsland-X.Y.0.apk`.
5. GitHub Release `vX.Y.0` s priloženým `.apk`: `gh release create vX.Y.0 build/ResortIsland-X.Y.0.apk`.
6. Back-merge `main` → `develop` (PR), aby `develop` mal opravy z release vetvy.

versionCode = `major·1000000 + minor·1000 + patch` (rovnako v CI aj v lokálnom builde), takže každá vyššia verzia má vyšší kód.

`main` obsahuje revert PR #20 (8344122), ktorý v `develop` nie je. Pred PR do `main` preto do release vetvy zmerguj `main` stratégiou `ours`: `git merge -s ours origin/main`. Inak by merge do `main` ten revert prehral znova a zmazal veľkú časť projektu. Po prvom release (0.1.0) to už netreba, lebo história `main` je odvtedy súčasťou `develop`.

## Prostredia

| | Lokálne | dev | prod |
| --- | --- | --- | --- |
| BE `APP_ENV` | `local` | `development` | `production` |
| Databáza | SQLite | PostgreSQL (Neon, `resort_island`) | PostgreSQL (Neon, `resort_island_prod`) |
| URL | `http://localhost:8000` | `https://resort-island.majercik.dev` | `https://resort-island-prod.majercik.dev` |
| Konfigurácia BE | `backend/.env` z `.env.example` | `.env` na serveri | `.env` na serveri |
| Hra | Editor | Development Build | release build |

V repozitári nie sú žiadne secrets — všetko sa nastavuje env premennými (`.env` lokálne a na serveri).

Hra si prostredie vyberá podľa typu buildu (`frontend/Assets/Scripts/Backend/BackendEnvironment.cs`): Editor a Development Build → dev, release build → prod. URL sú v `frontend/Assets/Resources/BackendConfig.asset`; v Editore sa dá cez `editorOverrideUrl` pripojiť na lokálny BE.

`GET /version` vráti commit, z ktorého beží image (`{"commit": "…", "environment": "production"}`).

### Server (dev / prod)

Dev aj prod bežia na jednom domácom serveri (ARM64, Docker), verejne cez Cloudflare tunel (`/etc/cloudflared/config.yml`: `resort-island.majercik.dev` → `localhost:8096`, `resort-island-prod.majercik.dev` → `localhost:8097`). Databázy sú na Neone. Server nie je dostupný zvonku, preto CI nič nenasadzuje cez SSH. Server si nový image stiahne sám (**pull deploy**):

- CI pushne image do GHCR s tagom prostredia (`ghcr.io/samom225/resort_island-backend:development` / `:production`, pre `amd64` aj `arm64`, verejný, bez tokenu).
- systemd timer `resort-island-deploy@<env>.timer` každé 2 minúty spustí `backend/deploy/pull-deploy.sh /srv/resort-island-<env>`. Ak sa image zmenil, skript spustí migrácie a seed, vymení kontajner a overí `/up`. Pri chybe beží ďalej pôvodný kontajner.
- CI job *Backend · deploy* počká, kým `BACKEND_URL/version` vráti commit behu.

Adresár prostredia (`/srv/resort-island-dev`, `/srv/resort-island-prod`) obsahuje:

- `.env` — konfigurácia aplikácie (vzor `backend/deploy/server.env.example`, `DB_*` na Neon, `APP_URL`, vlastný `APP_KEY`); ostáva len na serveri,
- `deploy.env` — `IMAGE`, `CONTAINER` a `PORT`,
- `pull-deploy.sh` z `backend/deploy/`.

Nové prostredie: skopíruj `pull-deploy.sh` do adresára a `resort-island-deploy@.service` + `.timer` do `/etc/systemd/system/`, potom `systemctl daemon-reload && systemctl enable --now resort-island-deploy@<env>.timer`. Log: `journalctl -u resort-island-deploy@<env>`.

Pre server s verejným SSH a vlastnou databázou sú v `backend/deploy/` aj `docker-compose.yml` a `deploy.sh` (`sh deploy.sh <image>`, spúšťa sa ručne).

Image sa dá zostaviť aj ručne: `docker build -t resort-island-backend backend`.

## Backend lokálne

```bash
cd backend
composer install
cp .env.example .env && php artisan key:generate
touch database/database.sqlite
php artisan migrate --seed   # prázdna DB → schéma + počiatočné dáta, jedným príkazom
php artisan serve
```

Testy: `php artisan test --compact`, formátovanie: `vendor/bin/pint`.

### Databáza

- Schéma sa mení **len migráciami** (`php artisan make:migration ...`). Nasadenú migráciu už neupravujeme, pridáme novú.
- `php artisan migrate --seed` je bezpečné spúšťať opakovane — deploy ho spúšťa vždy. Testovací používateľ `test@example.com` a admin `admin@example.com` (heslo `password`) sa seedujú len lokálne.
- Tabuľky: `users` (hráči), `admins` (účty do admin panelu), `personal_access_tokens` (API tokeny hráčov), `player_saves` (záloha savu hráča), `wave_results` (vlny prepočítané BE), `game_configs` (verzované herné configy).

### Hráči a API tokeny

Hra sa pri prvom spustení zaregistruje anonymne a dostane token (Laravel Sanctum). Token posiela v hlavičke `Authorization: Bearer <token>`.

| Endpoint | Auth | Popis |
| --- | --- | --- |
| `POST /api/v1/auth/anonymous` | — | nový anonymný hráč, vráti `{ data: player, token }` (max 10/min z IP) |
| `POST /api/v1/me/email` | token | prepojí email + heslo (`password_confirmation`, voliteľne `name`) s anonymným účtom |
| `POST /api/v1/auth/login` | — | email + heslo → nový token toho istého účtu, napr. na inom zariadení (max 5/min) |
| `POST /api/v1/auth/logout` | token | zruší aktuálny token |
| `GET /api/v1/me` | token | aktuálny hráč |

Zabanovaný hráč dostane na každý endpoint s tokenom aj na login `403 { "message": "This account is banned.", "reason": "..." }`. Ban a unban robí admin v paneli (*Players*); tokeny ostávajú platné, takže po unbane hra funguje ďalej.

### Ukladanie hry (save)

Hra je offline-first: všetko (ekonomika aj mapa — budovy a unlocky) je v jednom lokálnom `save.json` (Unity `SaveStore` → `SaveSystem`: atomický zápis, `.bak`, verzia a migrácie). `PlayerEconomy` a `ResortManager` zapisujú do toho istého objektu; starý `resort_save.json` sa pri prvom spustení raz importuje a premenuje na `.imported`.

Save v2 (v1 sa pri načítaní zmigruje, `SaveV1ToV2`):

- **`wave`** — číslo vlny a stav herného cyklu, zapíše sa pri každej zmene stavu (`WaveProgress`). Po zabití appky
  počas vlny (príchod, vlna, dobeh) hra pokračuje tou istou vlnou od začiatku a čaká na *Start Wave*. Zabitie na
  Wave Complete pred *Claim* ukáže Wave Complete znova s rovnakým výsledkom: v save sú čakania vlny
  (`unclaimedWaits`), z ktorých sa hodnotenie a odmena prepočítajú. Obnova neposiela vlnu na BE ani do analytiky druhýkrát.
  Počas vlny (príchod, vlna, dobeh) sa celý save navyše ukladá každých `wave_system.autosave_interval_s` sekúnd času vlny
  (`WaveAutosave`; pauza hry sa nepočíta). Uloženie pomalšie ako 16 ms zapíše do logu varovanie.
- **`buildingLayout`** — rozloženie budov z *SAVE LAYOUT* / *LOAD LAYOUT* (predtým vlastný `building_layout.json`,
  ten sa pri prvom spustení raz prenesie a premenuje na `.imported`). Existuje jediný save.
- **`wave.boosts`** — Speed Up rozohranej vlny: ktoré budovy ho už použili a koľko sekúnd im ostáva. Pri prechode appky
  na pozadie sa uloží hneď. Vlna zabitá uprostred začne znova od začiatku, ale boosty si nechá (zaplatená energia sa
  nestratí, zvyšný čas sa rozbehne so štartom vlny).
- Každý zápis savu si vypýta aktuálne hodnoty ekonomiky (`SaveStore.Saving`), takže uloženie postupu vlny po *Claim*
  nikdy nezapíše coins spred *Claim*.

Po uložení sa save zálohuje na BE (najviac raz za 30 s, pri prechode appky na pozadie hneď):

| Endpoint | Auth | Popis |
| --- | --- | --- |
| `PUT /api/v1/me/save` | token | `{ save_version, saved_at, save: {…} }`; prvá záloha `201`, ďalšie `200`. Save starší než uložený (iné zariadenie medzitým hralo) → `409` + uložený save, nič sa neprepíše. Max 256 KB, 20/min |
| `GET /api/v1/me/save` | token | `{ data: { save_version, saved_at, uploaded_at, save } }`, `404` keď hráč zálohu nemá |

Hra, ktorá začína od nuly (nová inštalácia, nečitateľný save), sa najprv opýta BE na zálohu; ak existuje, nahradí ňou novú hru a scéna sa načíta znova. Kým BE neodpovie (aj offline, aj po reštarte), nová hra sa na BE **nenahráva**, aby neprepísala progres, ktorý sa dá obnoviť. Admin vidí zálohu v detaile hráča (*Players* → *Save backup*). Unity menu *Tools → Resort Island → Save → Delete Save* zmaže aj token, takže ďalší Play je nový hráč bez obnovy.

### Hodnotenie vlny

Jeden model na troch miestach, ktoré musia dávať rovnaké čísla: `tools/wave_sim/wave_sim.py` (simulácia), Unity `WaveRating` + `WaveScore` (hra) a BE `App\Services\WaveRating`.

- **Spokojnosť:** každá jednotka potreby prispieva podľa čakania (príchod → usadenie, obsluha sa nepočíta): do `patience_grace_s` 100 %, potom lineárne na `unit_floor` pri `patience_floor_after_s`. Vážený priemer podľa `satisfaction_weight` potreby, najmenej `wave_floor`. Vlna bez hostí = 100 %.
- **Hodnotenie:** najvyšší dosiahnutý prah z `rating_thresholds` → 1–5 ★, 6 = Perfect.
- **Coins:** jednotky vlny × `coins_per_unit` × `coins_rating_mult[hodnotenie]`, zaokrúhlené (pri pasívnej hre vlny 1–3 = 1 930, 4–6 = 3 901 — sedí s build dokumentom).
- **Energia:** po *Claim* na Wave Complete sa pripíše `energy.drop_by_rating[hviezdičky]` (1–5 ★), Perfect dostane hodnotu pre 5 ★. Energia nepresiahne `economy.max_energy` (`WaveEnergyReward` → `PlayerEconomy.RestoreEnergy`).

**Test proti `wave_sim.py`:** `python3 tools/wave_sim/wave_sim.py --export-rating-cases` zapíše `tools/wave_sim/fixtures/wave_rating_cases.json` — čakania každej jednotky pre všetky vlny (bez zásahu aj plne vylepšený rezort) a okrajové prípady, s očakávanou spokojnosťou, hodnotením, coins a energiou. Unity test `WaveRatingTests` aj BE test `WaveRatingTest` prepočítajú všetky prípady. Python test zlyhá, ak fixture nesedí s configmi v `backend/database/game-configs` → po zmene configov alebo modelu fixture pregeneruj a commitni.

**BE overenie:** po vlne hra pošle čakania na `POST /api/v1/me/waves` (`{ wave, waits: { need: [s, …] }, client: { satisfaction, rating, coins, energy } }`, token, 30/min). BE vlnu prepočíta s aktuálnymi configmi, uloží výsledok vrátane energie (`wave_results`) a vráti ho s `matches_client` (coins aj energia sa musia zhodovať). Pri savoch admin vidí *Coins check* a *Energy check*: uložené coins nesmú presiahnuť štartovné + coins z prepočítaných vĺn, energia štartovnú + energiu z prepočítaných vĺn (najviac `max_energy`).

**Napojenie v hre** (keď bude rad pri budovách): pri usadení jednotky `score.RecordWait(need, čakanie)`, na konci vlny `economy.AddCoins(score.Coins)` a `reporter.Report(score)` (`WaveResultReporter`). `WaveScore` je `IWaveResult`, takže ho vie zalogovať aj analytika (`WaveRatingMetric`).

### Speed Up (energy boost)

Počas vlny (príchod aj dobeh) má každá budova nad štítkom miest tlačidlo **Speed Up ⚡3**. Ťuk minie `energy.boost_cost`
energie a budova obsluhuje `1 ÷ (1 − speed_reduction_pct)`-krát rýchlejšie (0.5 → 2×) počas `speed_duration_s` sekúnd
času vlny — okamžite aj hostí, ktorí už sedia; počet miest sa nemení. Počas boostu tlačidlo ukazuje `×2 · 12s`, potom
zmizne (`max_boosts_per_building_per_wave`, ďalšia vlna ho vráti). Pri nedostatku energie ostane sivé: ťuk len ukáže
toast, vlna beží ďalej (energia nikdy neblokuje). Pauza hry (pozadie, tutoriál) zastaví aj boost, zvyšný čas je v save.

Kód: `BuildingBoosts` (pravidlá, save) a `BuildingService.Boost` (rýchlosť obsluhy), UI `BuildingSpeedUpButtons`.
Iné časti hry (napr. rush) boostujú cez `WaveController.Boosts.TryBoost(needId, index)` alebo `TryBoost(BuildingService)`;
výsledok (`BoostResult`) hovorí, či sa podaril, a `BuildingBoosts.MessageFor` dá text pre hráča.

### Analytika

`POST /api/v1/analytics/events` (token, max 30 dávok/min) uloží dávku udalostí hráča do `analytics_events` (hodnoty udalosti v JSONB stĺpci `payload`). Odpoveď `202 { "accepted": n }`; ak je čo i len jedna udalosť neplatná, neuloží sa nič (`422`).

```json
{
  "app_version": "0.3.0",
  "platform": "android",
  "events": [
    { "name": "wave_complete", "occurred_at": "2026-11-07T10:15:00+01:00", "session_id": "<uuid>",
      "payload": { "wave": 3, "rating": 4, "drain_duration_s": 21.5, "worker_moves_pre_wave": 2, "worker_moves_in_wave": 1 } }
  ]
}
```

Pravidlá: max 100 udalostí v dávke, `name` v snake_case (max 64 znakov), `payload` je objekt do 4 KB, `session_id` je UUID. V admin paneli sú udalosti v *Analytics events* (filter podľa názvu a dňa, detail s payloadom).

Návrh udalostí pre metriky z nefunkčných požiadaviek:

| Udalosť | Payload | Metrika |
| --- | --- | --- |
| `wave_start` | `wave` | wave_complete_rate (spolu s `wave_complete`) |
| `wave_complete` | `wave`, `rating`, `satisfaction`, `drain_duration_s`, `worker_moves_pre_wave`, `worker_moves_in_wave` | rozdelenie hodnotení, dĺžka dobehu, presuny pred vlnou / počas vlny |
| `upgrade_offered`, `upgrade_taken` | `building`, `level` | upgrade_take_rate |
| `session_start`, `session_end` | `duration_s` (pri `session_end`) | dĺžka session |

### Herné configy

Zdroj pravdy je databáza; configy sa menia v admin paneli (*Game configs*). Súbory `backend/database/game-configs/{key}.json` (`economy`, `wave_system`, `energy`, `needs`, `buildings`, `unlocks`, `paths`, `waves`) sú počiatočné dáta: seed zo súboru pridá config, ktorý v DB ešte nie je, alebo verziu vyššiu než má DB. Úpravy z admin panelu nikdy neprepíše (len vypíše, že ponechal verziu z DB).

| | dev (aj lokálne) | prod |
| --- | --- | --- |
| Úprava / upload | prepíše aktuálnu verziu, zmeniť sa dá čokoľvek | vytvorí novú verziu |
| Čo sa smie zmeniť | všetko, aj nové configy | len čísla: celé ostane celým, nezáporné nezáporným; kľúče, dĺžky zoznamov a texty (napr. `id` budov) ostávajú |

Režim určuje `APP_ENV` (`local`/`development` = dev), dá sa prepísať premennou `GAME_CONFIGS_FREE_EDITING=true|false`.

V admin paneli: zoznam najnovších verzií, detail s rozbaľovacím stromom a históriou verzií, úprava v JSON editore (chyby s cestou, napr. `buildings.0.id`), **Download** jedného configu (formát súborov v repe), **Download all** (formát `GET /api/v1/configs`) a **Upload** jedného/viacerých súborov alebo celého „Download all“ — publikuje sa všetko alebo nič.

**Laditeľné parametre.** Všetky čísla hry sú v configoch, nie v kóde ani v Unity assetoch (tie držia len vzhľad):

| Čo | Kde |
| --- | --- |
| kapacita a cena upgradu budovy, hodnota rezortu za upgrade | `buildings.levels[].capacity`, `upgrade_cost`, `resort_value` |
| zóna: vlna odomknutia, cena, hodnota rezortu, pracovníci navyše | `unlocks.unlocks[].after_wave`, `cost`, `resort_value`, `workers_added` |
| chodníky: vlna odomknutia, cena a hodnota rezortu za dlaždicu, rýchlosť hostí | `paths.styles[].unlock_wave`, `levels[].cost_per_tile`, `value_per_tile`, `guest_speed_pct` |
| počet pracovníkov na štarte | `economy.starting_workers` (+ `workers_added` každej kúpenej zóny) |
| autosave počas vlny (sekundy času vlny) | `wave_system.autosave_interval_s` |
| hodnota rezortu za hodnotenie vlny (1★…5★, Perfect) | `economy.resort_value_by_rating` |
| prah varovania na paneli potrieb (dĺžka radu) | `wave_system.bottleneck_threshold` |
| Speed Up: cena v energii, skrátenie obsluhy, trvanie, max. počet na budovu za vlnu | `energy.boost_cost`, `speed_reduction_pct`, `speed_duration_s`, `max_boosts_per_building_per_wave` |

Hodnota rezortu len rastie: pripíše sa pri kúpe zóny, pri upgrade budovy, pri položení/vylepšení chodníka (každá nová alebo
zmenená dlaždica, rovnako ako cena) a pri *Claim* na Wave Complete. Štýl chodníka, ktorý config nepozná, sa nedá postaviť; hra si
nedomýšľa vlastné hodnoty. Unity má kópiu configov v `frontend/Assets/Resources/GameConfigs.json` (použije sa pred prvým stiahnutím
a bez siete) — po zmene súborov v `backend/database/game-configs` ju aktualizuj (*Download all* z lokálneho admin panelu);
`tools/wave_sim` test zlyhá, ak sa líši. Cache stiahnutých configov bez nových polí sa zahodí a hra použije túto kópiu.

`wave_sim.py` berie počet pracovníkov z configu (`starting_workers` + `workers_added` každej zóny kúpenej hneď, ako sa
otvorí): budovy, na ktoré pracovníci nestačia, nechá prázdne tak, aby výsledok bol čo najlepší. Zóna, ktorá pridáva druhú
budovu rovnakého typu (`sunset_bar` = druhý plážový bar, `lagoon_pool` = druhý bazén), pridá do simulácie aj túto budovu
(s id zóny) a jej pracovníka; budovy jednej potreby majú spoločný dopyt a jednotka ide tam, kde je kratší rad, potom
viac voľných miest, potom prvá budova — rovnako ako `WaveBuildings.Arrive` v hre. WR7 a WR8 tak platia aj pre ne.

Wave sim v CI kontroluje len súbory v repe. Zmenu z admin panelu over pred playtestom: *Download all* → `python3 tools/wave_sim/wave_sim.py --configs <stiahnutý súbor>` → *Upload*.

`GET /api/v1/configs` vráti najnovšiu verziu každého configu:

```json
{ "data": [ { "key": "economy", "version": 1, "data": { "starting_coins": 1000, "...": "..." } } ] }
```

Cachovanie: odpoveď sa drží v Laravel cache (zmaže sa pri každom zápise configu) a má `Cache-Control: public, max-age=60` + `ETag`. Klient pošle `If-None-Match` s posledným ETagom a ak sa nič nezmenilo, dostane `304 Not Modified` bez tela.

**Frame rate:** config `graphics` → `target_frame_rate` (30). Hra ho nastaví pri štarte (`Application.targetFrameRate`,
`vSyncCount = 0`, inak ho desktop a Editor ignorujú) a znova po stiahnutí configov, takže zmena v admin paneli platí
bez novej verzie hry. Overenie na zariadení: Development Build → Unity Profiler (*Attach to Player*) alebo
`adb shell dumpsys gfxinfo com.DefaultCompany.urp_2d` (aktuálny Android identifier) — frame time má byť okolo 33 ms (30 fps).

**Meranie FPS a odozvy na zariadení (SCRUM-153).** Development Build (a Editor) má vľavo hore riadok `PerfOverlay`:
`30 fps · max 41 ms · 0 hitches · tap 52 ms (max 80)` — snímky za poslednú sekundu, najpomalší snímok, snímky nad 50 ms
a čas od ťuku po koniec snímku, ktorý ukazuje jeho efekt (posledný a najhorší). Ťuk na riadok ho zmenší na `fps`.
Každých 10 s ide do logu súhrn s vlnou a verdiktom (`ok`, alebo `BELOW 30 fps or a tap over 400 ms`):
`adb logcat -s Unity | grep "\[Perf\]"`. Release build overlay nemá. Postup: Development Build na bežný telefón →
dohrať po vlnu 8 (počas vlny presúvať pracovníkov, ťukať na budovy, otvárať panel) → do komentára v Jire model telefónu,
riadky `[Perf]` z vlny 8 a najhorší `tap`. Ťuk sa meria od snímku, v ktorom ho hra prečítala (bez oneskorenia
dotykovej vrstvy systému, typicky 20–50 ms).

## Admin panel (Web UI)

Filament panel na `/admin` (lokálne `http://localhost:8000/admin`, prihlásenie `admin@example.com` / `password`).
Admini sú oddelení od hráčov (tabuľka `admins`, guard `admin`) — hráčsky účet sa do panelu neprihlási.

Admina na dev/prod serveri vytvorí:

```bash
docker compose exec app php artisan make:filament-user
```

## CI/CD — nastavenie (raz, robí admin repa)

Workflow: `.github/workflows/ci-cd.yml`. Chýbajúce nastavenie nechá job spadnúť so správou, čo chýba.

### Deploy BE

Settings → Environments `development` a `production`, v každom jedna premenná (nie secret):

| Názov | Hodnota |
| --- | --- |
| `BACKEND_URL` | `https://resort-island.majercik.dev` (development), `https://resort-island-prod.majercik.dev` (production) |

Deploy nepotrebuje žiadne secrets, server si image sťahuje sám (viď *Server (dev / prod)*).

### Android build

Bez Unity licencie sa Android build v CI preskočí s varovaním a build sa robí lokálne (viď *Release*). S licenciou nastav repository secrets:

| Názov | Povinné | Popis |
| --- | --- | --- |
| `UNITY_EMAIL`, `UNITY_PASSWORD` | áno | Unity účet |
| `UNITY_LICENSE` | áno pri Personal licencii | obsah `Unity_lic.ulf` z počítača s aktivovanou Unity (macOS: `/Library/Application Support/Unity/Unity_lic.ulf`) |
| `UNITY_SERIAL` | namiesto `UNITY_LICENSE` pri Pro | sériové číslo |
| `ANDROID_KEYSTORE_BASE64`, `ANDROID_KEYSTORE_PASS`, `ANDROID_KEYALIAS_NAME`, `ANDROID_KEYALIAS_PASS` | pre Google Play | upload keystore (`base64 -i user.keystore`); bez nich sa build podpíše debug kľúčom |

Verzia buildu sa odvodzuje z git tagov (`v0.1.0` na `main`), versionCode = `major·1000000 + minor·1000 + patch`. Výsledné `.aab` a `.apk` sú v behu workflowu v sekcii *Artifacts* (30 dní). Release build sa pripája na prod BE.