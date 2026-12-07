# Brief voor Gemini Neon — open keuken + woonkamer van Luc

> Plak dit hele document in Neon, samen met `docs/open_plan_sketch.svg` (of een screenshot ervan) en de
> previews uit `Assets/Models/Kitchen/Props_Neon/Previews/` als stijlreferentie.
> Doel: de keuken wordt een **open leefkeuken** met zicht op de woonkamer. De speler blijft in keuken + eethoek;
> de woonkamer is decor achter een zitbank, een traphekje en de rug van de zetel. Daarachter ligt Luc's hond.

## Context in 5 zinnen
- VR-ervaring (Meta Quest, Unity 6 URP) over het bevolkingsonderzoek dikkedarmkanker voor 50–74-jarigen.
- De speler staat in het huis van **Luc (57)** op zijn verjaardag; op de koelkast hangt de uitnodiging van het bevolkingsonderzoek.
- Later springt de tijd **2–3 jaar vooruit in hetzelfde huis** (goed of slecht einde). De hond wordt mee ouder: dat is ons "levende" tijdsteken.
- Doelpubliek is 50+: alles moet meteen herkenbaar zijn, gewone Vlaamse woonkamerspullen.
- Prestatie telt: het moet vlot draaien op een Quest (mobiele GPU). De woonkamer is achtergrond: houd ze licht.

## Technische eisen (strikt — zelfde als de vorige levering, die was goed)
| Eis | Waarde |
|---|---|
| Formaat | `.fbx`, Y-up, **echte schaal in meter** |
| Pivot | onderaan in het midden (het object "staat" op y = 0) |
| Voorkant | kijkt naar **+Z in Unity** (−Y in Blender), net als de vorige props |
| Polygonen | klein ≤ 1 500 tris, middelgroot ≤ 3 000, meubel ≤ 6 000, **hond ≤ 8 000** |
| Materialen | hergebruik de gedeelde palet-atlas `Mat_Props_Neon_Atlas` (512 px) waar het kan; max. 2 materialen per object |
| Stijl | zelfde rustige, licht gestileerde low-poly look als de vorige props; matte oppervlakken, warme kleuren |
| Naamgeving | `Prop_<Naam>.fbx` (Nederlandse namen, geen spaties) |
| Geen | logo's, merknamen, leesbare tekst, echte personen |
| Lever ook | per object een preview-PNG, afmetingen (b × h × d cm), tris, en een `MANIFEST.md` zoals vorige keer |
| Map | `Assets/Models/Kitchen/Props_Woonkamer/` |

## Lessen van de vorige levering (graag vermijden)
- **Gordijnen** hingen bijna dicht en hadden dezelfde crèmekleur als de muur: ze vielen weg. → Lever stoffen in een
  duidelijk eigen kleur, en lever panelen als **aparte sub-objecten** zodat we ze kunnen schuiven.
- **Lege fotovlakken** (fotolijstjes, kaart, kalender) ogen onaf zonder echte foto. → Geen lege vlakken meer, tenzij gevraagd.
- Straatmeubilair (brievenbus) hoort niet binnen. → Alles hieronder staat echt in een woonkamer.

## Wat we nodig hebben (prioriteit van boven naar onder)

### A. De hond (belangrijkst — verhaal én interactie)
Een vriendelijke, **oudere Labrador-mix** (bruin/goudbruin, ± 60 cm schofthoogte, ± 95 cm lang), herkenbaar en lief, niet cartoonesk.
1. **`Prop_Hond.fbx` — geriggd** (eenvoudig skelet: ruggengraat, kop, 4 poten, staart, oren) met deze animaties als aparte takes:
   `Slapen` (ligt opgerold, ademhaling), `KopOp` (tilt de kop op en kijkt), `Opstaan`, `Staan_Kwispel` (staat, staart kwispelt),
   `Aai` (duwt de kop omhoog tegen een hand), `Liggen_Moe` (ligt plat, trage ademhaling, voor het slechte einde).
   Lukt riggen niet: lever dan **4 statische poses** als aparte FBX (`Prop_Hond_Slapend`, `Prop_Hond_Staand`,
   `Prop_Hond_KopOp`, `Prop_Hond_Liggend`) met **identieke pivot** (tussen de voorpoten op de grond).
2. **Twee leeftijden:** `Hond_Jong` (volle kleur) en `Hond_Oud` (**grijze snuit en wenkbrauwen**, iets magerder). Zelfde rig/pivot.
   *Waarom:* in de tijdsprong wordt de hond zichtbaar ouder; in het slechte einde ligt de oude hond bij Luc's lege stoel.
3. **`Prop_Hondenmand.fbx`** — ovale mand met kussen (± 90 × 25 × 65 cm). De slapende hond moet erin passen.
4. **`Prop_Hondenkommen.fbx`** — water- en voerkom op een klein matje (± 45 × 10 × 25 cm). *Interactie:* de speler kan ze vullen.
5. **`Prop_Hondenspeeltje.fbx`** — touw met knopen of een tennisbal (± 25 cm). *Interactie:* over het hekje gooien, de hond brengt hem terug.

### B. De grens tussen keuken en woonkamer (de speler mag er niet door, maar moet er natuurlijk uitzien)
6. **`Prop_Traphekje.fbx`** — wit houten/metalen hondenhekje tussen twee muren, **100 cm breed, 75 cm hoog**, verticale spijlen,
   met een (gesloten) deurtje in het midden. Deurtje als apart sub-object `Deurtje` met scharnier-pivot.
7. **`Prop_Zitbank.fbx`** — eiken zitbank met rugleuning en 2 kussens (± 180 × 85 × 45 cm). Staat met de rug naar de eethoek.
8. **`Prop_Zetel.fbx`** — driezitszetel, stof in warm groen of oker (± 210 × 85 × 90 cm), met 2 sierkussens en een plaid over de leuning.
   **De rugkant is wat de speler het meest ziet**: maak die net zo verzorgd als de voorkant.

### C. De woonkamer (achtergrond — mag eenvoudiger)
9. **`Prop_Trap.fbx`** — rechte houten trap naar boven, 90 cm breed, 14 treden, met leuning aan één kant; mag bovenaan "in het plafond" verdwijnen (hoogte 2,6 m).
10. **`Prop_TVMeubel.fbx`** — laag tv-meubel (± 160 × 50 × 40 cm) met een platte tv (zwart scherm, geen logo) en een plantje of fotolijst erop.
11. **`Prop_Salontafel.fbx`** — eiken salontafel (± 110 × 45 × 60 cm) met een stapeltje tijdschriften en een kopje.
12. **`Prop_Boekenkast.fbx`** — open kast (± 90 × 190 × 35 cm) met boeken, een paar spulletjes en de **voetbalsjaal** van Luc's ploeg (rood-wit, geen logo).
13. **`Prop_Staanlamp.fbx`** — staande leeslamp met stoffen kap (± 40 × 160 cm), naast de zetel.
14. **`Prop_Vloerkleed.fbx`** — rechthoekig kleed (± 200 × 140 cm), warme tinten, zeer laag-poly (plat vlak met zoompje).
15. **`Prop_Fauteuil.fbx`** — **Luc's eigen leunstoel** (bruin leer/stof, wat versleten, ± 85 × 100 × 85 cm).
    *Waarom:* in het slechte einde staat die leeg, met de oude hond ervoor.

### D. De keuken (aanvulling op de vorige set)
16. **`Prop_Barkruk.fbx`** — houten barkruk met voetsteun (± 40 × 75 × 40 cm), ×3 aan het kookeiland.
17. **`Prop_Fruitmand_Eiland.fbx`** — optioneel: een broodplank met brood en mes voor op het eiland.

## Waar het komt (ter info)
Zie `docs/open_plan_sketch.svg`. Ruw: een ruimte van ± 8,5 × 5 m. Links de keuken (aanrecht onder het raam, kookplaat +
koelkast langs de linkermuur, kookeiland), midden de eettafel met Luc, rechts achter zitbank + hekje + zetel de woonkamer
(trap tegen de achtermuur, tv rechts, tuinraam vooraan). De hondenmand ligt in de woonkamer vlak achter het hekje.

**Voor het team in Unity:** props komen onder `Keuken_Extra_Props` (via *Oncologie → Richt keuken in (extra props)*),
nooit onder `IRL_Kitchen_Set`. Daarna *Oncologie → Bouw keuken door de jaren*.

## Prompt per object (om rechtstreeks te plakken)
> *"Create a low-poly 3D model of a {OBJECT}, real-world scale in meters, Y-up, front facing −Y in Blender, pivot at bottom
> center, under {TRIS} triangles, using the shared matte palette atlas, slightly rounded edges, no logos or readable text,
> matching the calm stylized look of the attached prop previews. Export as FBX named Prop_{NAAM}.fbx and include a
> preview image, its dimensions in cm and its triangle count."*

Voor de hond extra: *"Rig it with a simple quadruped skeleton (spine, neck, head, 4 legs, tail, ears) and add the animation
takes Slapen, KopOp, Opstaan, Staan_Kwispel, Aai and Liggen_Moe. Provide a young and an old variant (grey muzzle) on the same rig."*
