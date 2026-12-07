# Handoff: open leefkeuken + woonkamer (voor een nieuwe Claude-sessie)

Open de sessie in `Project/Oncologie` (dan zijn de Unity MCP-tools er rechtstreeks).
Lees eerst: dit bestand, `docs/open_plan_sketch.svg`, `docs/neon_woonkamer_brief.md`.

## Wat de gebruiker wil
- De keuken herontwerpen als **open leefkeuken** met zicht op een woonkamer (referentie: een Amerikaans plan van een
  keuken van 13' x 16'8" met eiland, spoelbak + vaatwas onder het raam, fornuis en koelkast langs de zijmuur, open naar de woonkamer).
- De speler mag de keuken/eethoek **niet verlaten**, maar het huis moet groter en echt bewoond aanvoelen:
  **zitbank + hondenhekje + rug van de zetel** als natuurlijke grens, en **een hond** in de woonkamer.
- Meer interactiviteit. Een volledig beloopbaar gelijkvloers is **afgeraden** (Quest-prestaties, en spelers van 50–74
  dwalen af tijdens het verhaal). Interactie zit beter **binnen de speelzone**: zie lijst onderaan.
- Het gebruikerswerk: "kill your darlings" mag, maar **eerst schetsen, dan bouwen** (bevestigd werkpatroon).
- Ontwerpregel van de gebruiker: geen gimmicks; elke keuze moet het verhaal dienen en herkenbaar zijn (zie memory).

## Update (7 december 2026, later): verbouwing gebouwd
Branch `feature/open-plan-kitchen` (bovenop `feature/kitchen-polish`, PR #12). Gebouwd en nagekeken met renders:
- `IRLKitchenBuilder`: kamer x −4.5..4.0, z −2.5..2.5. Keukenblokken in een lokaal "frame" (achtermuur, linkermuur,
  koelkast, eiland), zodat de oude maten herbruikbaar bleven. Onzichtbare muur `Grens_Woonkamer` op x 1.6 (1 m hoog,
  zodat een klik-straal naar de hond erover kan). Skybox gedraaid (`SkyRotation` = 90) zodat je door beide ramen groen ziet.
- `KitchenPropsDresser`: alle 17 Woonkamer-props + Props_Neon op de nieuwe plekken. De Woonkamer-FBX's vonden hun palet
  niet (wit): ze krijgen het materiaal van Props_Neon. Trap geschaald (0.75 in x, steile trap) en gespiegeld (leuning aan de kamerkant).
- Hond: `Hond.controller` (6 states, lus op Slapen/Staan_Kwispel/Aai/Liggen_Moe) + `IRL/DogBehaviour.cs`
  (slapen → kop op → opstaan → kwispelen als je dichtbij komt; aaien met de hand of een klik; moe liggen voor de
  lege fauteuil zolang Set_Grey aan staat). `PropSetFollower` wisselt jonge ↔ oude hond met Set_Grey/Set_Future.
- `KitchenTimelapse`: kalender + wijzers volgen de richting van de klok (nu achtermuur); geesten verplaatst.
- Nog niet getest: in play mode / op de Quest (aaien in VR, haptiek), en of de speler de koelkast vindt vanaf de start.

## Status (7 december 2026)
- **Niets gecommit.** Branch `feature/luc-model-xray`. Ongecommit werk uit deze sessie (allemaal getest op compileren, en de keuken met renders):
  - Ondertitels/hints groter + VR lazy-follow (`IRL/HintDisplay.cs`).
  - "Uit de darm"-overgang (`IRL/ColonExitTransition.cs`, haakjes in `Core/SceneFlow.cs` + `IRL/KitchenTimelapse.cs`, testmenu Tab → 3 in de tijdsprong).
  - Levensdraad: vasthouden om te trekken i.p.v. één klik (`Timeline/TimelineDirector.cs`, `PullThreadHome`).
  - Gemini-props geplaatst: `Editor/KitchenPropsDresser.cs` (menu *Oncologie → Richt keuken in (extra props)*),
    `IRL/PropSetFollower.cs` (props schakelen mee met Set_Birthday/Set_Grey), stoelen ingeschoven in `Editor/IRLKitchenBuilder.cs`,
    open gordijnen + kleur in `Assets/Models/Kitchen/Generated/`. Scènes `IRL_Kitchen` en `Keuken_Tijdsprong` herbouwd.
  - Niet van ons maar wel gewijzigd in de werkmap: `M_Sky_Garden.mat`, twee XR Interaction Toolkit-prefabs, `Oncologie.slnx`.
- Vraag de gebruiker of dit eerst gecommit moet worden (aparte branch) vóór de grote verbouwing.
- **Wachten op Gemini:** modellen uit `docs/neon_woonkamer_brief.md` → `Assets/Models/Kitchen/Props_Woonkamer/`.
  De verbouwing van de kamer zelf (muren, keukenblok, eiland) kan al vóór de modellen klaar zijn.

## Bouw-volgorde (zo werkt het project)
1. `Oncologie → Bouw IRL-keuken` (`Editor/IRLKitchenBuilder.cs`) — bouwt `IRL_Kitchen_Set` volledig opnieuw (handwerk daarin gaat verloren).
2. `Oncologie → Richt keuken in (extra props)` (`Editor/KitchenPropsDresser.cs`) — zet FBX-props onder `Keuken_Extra_Props`.
3. `Oncologie → Bouw keuken door de jaren` (`Editor/KitchenTimelapseBuilder.cs`) — kopieert de keuken naar `Keuken_Tijdsprong`.
   (Dit verwijdert en kopieert de scène: de GUID van `Keuken_Tijdsprong.unity` verandert telkens, dat is bekend gedrag.)
Renders maken zonder play mode: tijdelijke camera + `RenderTexture` via `execute_code` (werkte goed voor voor/na-vergelijkingen).

## Voorgestelde maten (uit de schets; 1 px in de SVG-viewBox = 1/64 m)
Huidige kamer: x −2.5..2.5, z −2.0..2.2, hoogte 2.6. Voorstel: **x −4.5..4.0, z −2.5..2.5**, hoogte 2.6. Achtermuur = +Z.

| Wat | Voorstel (m) | Opmerking |
|---|---|---|
| Spoelbak + vaatwas | achtermuur, x −4.5..−1.2; raam x −3.6..−2.2 | spoelbak onder het raam |
| Kookplaat + oven | linkermuur, z −0.6..1.9 | dampkap erboven |
| **Koelkast (envelop)** | linkermuur, x −4.5..−3.9, z −1.4..−0.6, voorkant naar +X | verhaal-anker; check dat hij zichtbaar is vanaf de start (startkijkrichting eventueel ±20° naar links) |
| Kookeiland + 3 barkrukken | x −3.0..−1.9, z −0.4..1.0; krukken aan de +X-kant | |
| Vuilbak (keuze A) | (−3.7, 0, −1.9) | even ver als Luc's hand |
| Achterdeur | voormuur, x −2.8..−2.0 | dicht |
| Eettafel | x −0.9..0.7, z −0.45..0.45 | taart, test-kit (`KitSpot` zoekt `Table_Top`) |
| **Luc** | (1.0, 0, 0), kijkt naar −X | `Zone_GiveToLuc` wordt t.o.v. Luc gebouwd |
| Dressoir + Marc's kaartje + **klok** | achtermuur, x −0.6..0.6 | klok verhuist naar een muur die naar −Z kijkt: zie "breekt" |
| Speler start | (0, 0, −1.6) | |
| Grens | x ≈ 1.6: zitbank z 0.6..2.5, hekje z −0.4..0.6, zetel z −2.5..−0.4 | colliders, zodat VR-locomotie stopt |
| Hond + mand | ≈ (2.3, 0, 0.1), net achter het hekje | |
| Trap | achtermuur, x 2.4..3.8 | verdwijnt in het plafond |
| Tv | rechtermuur, z −0.3..0.95 | |
| Tuinraam | voormuur, x 2.3..3.6 | |

## Wat breekt als de kamer verandert (allemaal hardgecodeerde coördinaten)
- `Editor/IRLKitchenBuilder.cs`: kamerconstanten `X0/X1/Z0/Z1`, `BuildRoom` (raam linkermuur, deur rechtermuur), `BuildKitchenRun`,
  `BuildDining`, `BuildDecor` (dressoir, klok `refs.clock`, schilderij, deurmat, lamp), `BuildBirthday` (ballonnen, slinger op de achtermuur),
  `BuildGrey` (Luc's lege stoel op (1.3, 0, −0.15)), `BuildFuture`, `BuildLights` (zon door het raam: `Euler(32, 78, 0)`),
  `BuildInteractables` (envelop op de koelkast, vuilbak, Luc's positie, `Player_Start`).
- `Editor/KitchenPropsDresser.cs`: de hele `Layout`-tabel.
- `IRL/KitchenTimelapse.cs`: geest-posities (test aan tafel (−0.75, 0, −0.55), opa bij het raam (−1.95, 0, 0.15), pijn bij het aanrecht (−0.9, 0, 0.95)),
  `BuildCalendar` (plaatst de kalender t.o.v. de klok met `Euler(0, 270, 0)`: gaat uit van de linkermuur) en
  `BuildClockHands`/`SetHand` (gaan ervan uit dat de wijzerplaat naar **+X** kijkt). Als de klok naar de achtermuur gaat: beide aanpassen.
- `Core/ExperienceFlowManager.cs`: `KitSpot` fallback-coördinaten (klein).
- Niet geraakt (volgt Luc/objecten dynamisch): `ColonTransition`, `ColonExitTransition`, `AnatomyHologram`, `TestKitActivity`, `LookHint`.
- Niet aanraken: de darmscènes van Lowie (zie memory).

## De hond in het verhaal (voorstel, eerst aan de gebruiker voorleggen)
- **Verjaardag:** slaapt in zijn mand, tilt de kop op als je dichtbij het hekje komt, komt kwispelend naar het hekje; aaien kan (hand/klik over het hekje).
- **Tijdsprong:** de hond wordt zichtbaar ouder (grijze snuit) — een tweede klok naast kalender en muurklok.
- **Slecht einde:** de oude hond ligt voor Luc's lege fauteuil. Geen woorden nodig.
- **Goed einde:** de oude hond ligt naast Luc, die hem aait.

## Interactie binnen de speelzone (ideeën, prioriteit van boven naar onder)
1. Hond aaien over het hekje (haptiek in VR).
2. Speeltje over het hekje gooien → hond brengt het terug.
3. Hondenkom vullen aan de kraan.
4. Radio aan/uit (Vlaamse muziek/nieuws), koelkastdeur open.
5. Luc een tas koffie inschenken ("eerst nog een tas koffie").
Elke interactie: VR (XR Grab/Simple Interactable) én desktop (`ClickableObject` / `InteractableItem`), zoals de bestaande.
