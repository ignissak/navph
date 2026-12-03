# Sprity: čo hra potrebuje a čo je hotové

Stav k 3. 12. 2026. Zdroje: všetky GitHub issues (otvorené aj zatvorené), GDD v1.2 (`docs/GDD_Vampire_Disco.tex`) a kód/assety na **`origin/main` (commit `ed02ee9`)**, doplnené o PR #122 (dočasné textové ikony, commit `2c7f27b`).

Ako som to overil: pre každý prefab, `WeaponDataSO`/`PassiveItemSO` a animáciu som zistil, na ktorý obrázok odkazuje (cez GUID v `.meta` súboroch). Prázdne pole `icon: {fileID: 0}` = žiadna ikona. Odkaz na `guid: 0000000000000000f000000000000000, fileID: 10913` = vstavaný Unity sprite **Knob** (biely kruh), teda placeholder. Efekty kreslené kódom (LineRenderer, ParticleSystem) sú „bez spritu“ a pri nich rozhoduje, či ich kód/issue označuje ako placeholder.

Legenda: `[x]` hotové (vlastný sprite je v hre) · `[~]` je tam náhradná grafika (placeholder) · `[ ]` chýba úplne

---

## Checklist

### Hráč
- [x] Upír – idle + beh (`Assets/Sprites/main_character.png`, animácie `Player_Idle`, `Player_Run`)
- [x] Zásah (biely záblesk) – rieši shader/kód (`PlayerHitFlash`, PR #73), sprite netreba
- [ ] Animácia smrti (GDD §4.1: smrť 4 snímky) – nie je pre hráča ani pre žiadneho nepriateľa, žiadne issue ju nerieši

### Bežní nepriatelia
- [x] Tancujúci zombie – `dancing_zombie.png`, animácia Walk
- [x] Netopier – `bat.png`, animácia Fly
- [x] Opitý kamarát (prekreslený na „fairy“) – `fairy.png` + aura `drunk_aura.png`
- [x] Disco kostlivec – `disco_skeleton.png`, animácia Walk
- [x] Kosť kostlivca – `skeleton_bone.png` (rotácia) + tieň `skeleton_bone_shadow.png`
- [~] Pavúk – `spider.png` je podľa #117 placeholder
- [~] Pavučina (projektil pavúka) – `spider_web.png` je podľa #117 placeholder
- [ ] Breakdancer – v GDD (§3.5, od vlny 9), v hre nie je, issue nemá

### Bossovia a ich útoky
- [x] DJ – `dj_satan.png`, animácie Walk / Charge / Attack
- [x] DJ – mieriaca čiara `dj_aim.png`
- [x] DJ – beat (projektil) `dj_beat.png`
- [ ] DJ – reproduktory, ktoré privoláva (GDD §3.5 „prizýva reproduktory“) – v kóde nie sú, issue #26 ich nespomína
- [x] SBSkár – `SBS_boss.png`, animácie Walk / Charge / Dash / Rest (issue #100 je ešte otvorené, ale sprite je už na `main`)
- [~] Upratovačka – Knob (fialový kruh), bez Animatora (#100)
- [~] Savo (jej hádzaná fľaša) – Knob (#100)
- [~] Jedová mláka – Knob (#100)

### Zbrane: ikony (HUD, karty, Zbierka)
- [x] Boom Box – `Art/Weapons/Items/boombox.png`
- [x] Broom – `broom.png`
- [x] Guitar – `guitar.png`
- [x] Disco Ball – `disco_ball.png`
- [x] CD – `cd.png`
- [x] Glass Bottle – používa sprite letiacej fľaše `Art/Weapons/Effects/bottle.png` (nie samostatnú ikonu ako ostatné)
- [~] Parketový kolík – len dočasná textová ikona z PR #122 (#99)
- [~] Trblietky – len dočasná textová ikona z PR #122 (#99)

### Zbrane: efekty útokov
- [x] Boom Box – pulz `circle_wave.png`
- [x] Broom – sweep `broom_sweep.png` + metla `broom.png`
- [x] CD – letiace CD `cd.png`
- [x] Disco Ball – lúče `disco_beam.png`
- [x] Glass Bottle – let, rozbitie a sklo na zemi (`bottle.png`, animácie Bottle Fly / Bottle Break)
- [x] Guitar – blesk kreslený kódom (LineRenderer, `GuitarBolt`); kód ani issue ho neoznačujú ako placeholder
- [~] Parketový kolík – bodnutie je hnedá čiara (LineRenderer), kód aj #101 to označujú ako placeholder
- [~] Trblietky – oblak sú štvorcové častice + kruh, kód to označuje ako placeholder; hod je čiara + častice

### Evolúcie zbraní (#61, art v #112) – nič z toho ešte nie je v hre
- [ ] Parketový kolík → oneskorená detonácia: ikona, zaseknutý kolík, výbuch
- [ ] Boom Box → stacionárny reproduktor: ikona, reproduktor, jeho pulz
- [ ] Glass Bottle → Molotov: ikona, ohnivá zóna
- [ ] Broom → Vysávač: ikona, efekt priťahovania
- [ ] Guitar → Pyro show: ikona, výbuch pri každom skoku
- [ ] Disco Ball → Zrkadlová guľa: ikona, odrážané lúče
- [ ] CD → odrážajúce sa CD: ikona (efekt = samotné CD)
- [ ] Trblietky → Supernova: ikona, výbuch, menšie oblaky

### Pasívne predmety: ikony
- [~] Zvýšenie zisku XP (`XpBoost.asset`) – len textová ikona z PR #122 (#99)
- [~] Zvýšenie range zbraní (`RangeBoost.asset`) – len textová ikona z PR #122 (#99)
- [~] Parochňa (`Armor.asset`) – len textová ikona z PR #122 (#99)
- [~] Tanečné topánky (`DanceShoes.asset`) – len textová ikona z PR #122 (#99)
- [~] Magnet (`Magnet.asset`) – len textová ikona z PR #122 (#99)
- [~] Energy drink (`EnergyDrink.asset`) – len textová ikona z PR #122 (#99)
- [~] Mocktail (`Mocktail.asset`) – len textová ikona z PR #122 (#99)
- [~] Glow stick náramok (`GlowStick.asset`) – len textová ikona z PR #122 (#99)
- [~] Kostlivčí poklad (`SkeletonTreasure.asset`) – zatiaľ používa sprite Disco kostlivca (#99)
- [~] Topánky s platformou (`PlatformShoes.asset`) – len textová ikona z PR #122; v GDD v1.2 len v „good-to-have“ (§11), v hre je (#99)
- [ ] Prsteň Dana nekonečného – v GDD (§8), v hre nie je, issue nemá

### Pasívne predmety: postavy a efekty
- [~] Spojenecký kostlivec (Kostlivčí poklad) – nepriateľský kostlivec zafarbený nazeleno (#101)
- [~] Kosť spojeneckého kostlivca – nepriateľská kosť zafarbená nazeleno (#101)
- [ ] Prsteň Dana nekonečného – ikony troch bonusov v HUD (poškodenie, rýchlosť, max. HP) s odpočtom (GDD §8)

### Pickupy
- [x] XP gem – `Sprites/Pickups/orb.png` (prefab `XP Orb (new)`, ten používa SemiFinal)
- [x] Silný XP gem (červený, 20 XP) – `orb_red.png`
- [x] Blood drop (liečenie) – `blood_drop.png`
- Poznámka: starý prefab `Enemies/XpGem.prefab` má ešte Knob, ale používajú ho už len testovacie scény.

### Prostredie (klub)
- [x] Podlahy, disco parket (2 varianty), steny, pult, koberec – `Sprites/World/*` cez `ClubTileSet.asset`
- [x] Rekvizity: reproduktor, jukebox, sud, umývadlo, kvetina, DJ pult, stoly, stoličky, záchody, fľaše, disco guľa
- Poznámka: sú skopírované „zo starej hry“ (commit Patrika) a majú 32×32 px, GDD chce 16×16 (otvorená otázka Q2 v #45). Licenciu/pôvod som **neoveril** (#45 chce, aby v hre neboli obrázky z internetu).

### UI
- [x] Názov hry v menu – `Art/UI/title.png`
- [x] Šípky comba – generuje kód (`PixelArrowSprites`), sprite netreba
- Evolúcie v Zbierke (#103) budú potrebovať ikony evolúcií (pozri vyššie).

---

## Nenavrhnuté sprity

Všetko, čo nemá vlastnú grafiku: chýba úplne alebo je tam len placeholder.

### Bossovia
- **Boss, Upratovačka** (vlna 30, 3000 HP) – „Kto si nevie po sebe umyť záchod?!“ Hádže savom, ktorý na podlahe zanechá jedové mláky. Treba sprite 64×64 (kreslený doprava, kód ho zrkadlí) a animácie **Walk**, **Charge** (napriahnutie pred hodom), **Attack** (po hode). Teraz: fialový kruh. (#100)
- **Útok bossa, Savo** – fľaša, ktorú Upratovačka hádže po oblúku; sprite ide na dieťa `Visual`, tieň zostáva. Voliteľne animácia rotácie. Teraz: modrý krúžok. (#100)
- **Útok bossa, Jedová mláka** – zóna na zemi (~2,4 jednotky), ktorá každú sekundu zraňuje hráča a na konci zmizne cez priehľadnosť; najlepšie sprite s mäkkým okrajom. Teraz: zelený priehľadný kruh. (#100)
- **Boss, DJ – privolané reproduktory** – GDD hovorí, že DJ „prizýva reproduktory“; v hre nie sú a issue #26 ich nemá. Či ich tím ešte chce, **neoverené**.

### Nepriatelia
- **Nepriateľ, Breakdancer** (vlna 9, 20 HP) – pravidelne sa točí na hlave; počas točenia je odolný a odráža projektily, potom je chvíľu zraniteľný. Treba sprite 32×32, chôdzu a animáciu točenia. V hre ani v issues zatiaľ nie je.
- **Nepriateľ, Pavúk** – rýchly cik-cak beh, strieľa sieť, ktorá spomalí hráča. Sprite pavúka aj siete sú placeholdery na prerobenie. (#117)

### Zbrane
- **Weapon, Parketový kolík** – štartovná zbraň: krátke bodnutie k najbližšiemu nepriateľovi, prerazí 2 nepriateľov (dmg 6, interval 1 s, dosah 48 px). Chýba skutočná **ikona** (teraz textová z PR #122, #99) a **sprite kolíka pri bodnutí** (normálny + combo vzhľad), teraz je to hnedá čiara (#101). Evolúcia s Parochňou: kolík sa zasekne v nepriateľovi a po 1 s vybuchne.
- **Weapon, Trblietky** – hodí oblak trblietok na vzdialeného nepriateľa; oblak 2 s stojí a každých 0,5 s zraňuje všetkých vo vnútri (dosah hodu 140 px, polomer 40 px). Chýba skutočná **ikona** (teraz textová z PR #122, #99) a vlastný vzhľad **oblaku** (teraz štvorcové častice + kruh, placeholder). Evolúcia s Glow stick náramkom: Supernova.

### Evolúcie zbraní (#112, ku každej ikona + efekty)
- **Evolution, oneskorená detonácia** (Parketový kolík + Parochňa) – kolík sa zasekne v nepriateľovi a po 1 s exploduje. Sprity: ikona, zaseknutý kolík, výbuch.
- **Evolution, stacionárny reproduktor** (Boom Box + Zvýšenie range zbraní) – pri aktivácii zostane na zemi reproduktor, ktorý pulzuje sám. Sprity: ikona, reproduktor, jeho pulz.
- **Evolution, Molotov** (Glass Bottle + Mocktail) – zóna poškodenia sa šíri na susedné zóny ako oheň. Sprity: ikona, ohnivá zóna.
- **Evolution, Vysávač** (Broom + Magnet) – sweep priťahuje nepriateľov k hráčovi. Sprity: ikona, efekt nasávania.
- **Evolution, Pyro show** (Guitar + Energy drink) – blesk pri každom skoku vybuchne. Sprity: ikona, výbuch.
- **Evolution, Zrkadlová guľa** (Disco Ball + Tanečné topánky) – lúče sa odrážajú od okrajov obrazovky. Sprity: ikona, odrazené lúče.
- **Evolution, odrážajúce sa CD** (CD + Zvýšenie zisku XP) – CD skáče medzi nepriateľmi. Sprity: ikona (efekt je samotné CD).
- **Evolution, Supernova** (Trblietky + Glow stick náramok) – oblak na konci vybuchne a rozpadne sa na tri menšie. Sprity: ikona, výbuch, menšie oblaky.

### Pasívne predmety (ikony do HUD, kariet a Zbierky, #99)
Okrem Kostlivčieho pokladu a Prsteňa majú od PR #122 všetky dočasnú textovú ikonu (názov v pixelových písmenách v azúrovom rámčeku). Skutočná ikona stále chýba.
Ikony majú zodpovedať existujúcim ikonám zbraní (32×32 animovaný pás, Point filter); vzor sú pracovné ikony v `docs/img/ikony/`.
- **Passive, Zvýšenie zisku XP** – +5 % XP za level (max 5). Evolvuje CD. Vzor `xp.png`.
- **Passive, Zvýšenie range zbraní** – +10 % dosah všetkých zbraní za level (max 2). Evolvuje Boom Box. Vzor `range.png`.
- **Passive, Parochňa** – −1 poškodenie z každého zásahu za level (max 3). Evolvuje Parketový kolík. Vzor `wig.png`.
- **Passive, Tanečné topánky** – pri pohybe zbiera „groove“, až +20 % poškodenia. Evolvuje Disco Ball. Vzor `shoes.png`.
- **Passive, Magnet** – +25 % polomer zbierania XP za level (max 3). Evolvuje Broom. Vzor `magnet.png`.
- **Passive, Energy drink** – −5 % interval útokov za level (max 4). Evolvuje Guitar. Vzor `energy.png`.
- **Passive, Mocktail** – pri level-upe vylieči 10/20/30 % HP a na 5 s zrýchli. Evolvuje Glass Bottle. Vzor `mocktail.png`.
- **Passive, Glow stick náramok** – plynulá regenerácia 0,25/0,5/0,75 HP/s. Evolvuje Trblietky. Vzor `glowstick.png`.
- **Passive, Kostlivčí poklad** – privoláva spojeneckých kostlivcov, ktorí hádžu kosti. Bez evolúcie. Teraz ikona = sprite nepriateľského kostlivca. Vzor `skull.png`.
- **Passive, Topánky s platformou** – +10 % rýchlosť pohybu. Bez evolúcie. V GDD len ako good-to-have, vzor ikony neexistuje; či zostane v hre, má rozhodnúť tím (#99).
- **Passive, Prsteň Dana nekonečného** – každý cyklus dá na 5 s náhodný bonus (poškodenie / rýchlosť / max. HP), potom cooldown. Bez evolúcie. Predmet v hre ešte nie je; treba ikonu (vzor `ring.png`) a 3 malé ikony bonusov do HUD.

### Postavy z pasívnych predmetov
- **Ally, spojenecký kostlivec + jeho kosť** (Kostlivčí poklad) – drží sa pri hráčovi a hádže kosti na nepriateľov. Teraz nepriateľský kostlivec a kosť zafarbené nazeleno; má sa dať odlíšiť od nepriateľa aj inak ako farbou. (#101)

### Ostatné
- **Animácia smrti** (GDD §4.1: 4 snímky) – nie je pre hráča ani nepriateľov a žiadne issue ju nemá.

---

## Mimo rozsahu (len pre úplnosť)
GDD §11 „Možno / good-to-have“: nepriatelia Barman, Disco diva, Duch sobotňajšej noci. Nie sú záväzné, preto nie sú v zozname vyššie.

## Neoverené
- Licencia a pôvod dlaždíc a rekvizít klubu („zo starej hry“).
- Či tím ešte plánuje DJ-ove reproduktory.
- Či sú existujúce sprity (zombie, netopier, DJ, …) finálne. Obrázky som neotváral; za hotové ich beriem preto, že ich žiadne issue neoznačuje ako placeholder.
