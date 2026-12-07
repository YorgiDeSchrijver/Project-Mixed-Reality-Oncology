# Demo: de hele ervaring van begin tot einde

## Starten
1. Open `Assets/Scenes/Start_Menu.unity` (de eerste scène in Build Settings).
2. Druk op **Play**. Met een headset (Quest Link) start je automatisch in VR, anders als desktop-testspeler.
3. Kies **Start de ervaring** (richten + trekker, of klikken). Alle volgende scènes laden vanzelf.
4. Of kies een **hoofdstuk** om meteen naar een deel te springen (handig tijdens de demo).

**Terug naar het menu, waar je ook bent:** `M` (desktop) of **beide grips 2 seconden ingedrukt** (VR).

## Het verloop
| # | Waar | Wat gebeurt er |
|---|---|---|
| 1 | Keuken (`IRL_Kitchen`) | Luc's verjaardag: kaarsjes aansteken, de envelop op de koelkast. Wat je ook kiest: **de eerste keer doet Luc de test niet** (vuilbak, of "Ja ja… later"). |
| 2 | Keuken | Overgang: Luc wordt een röntgenscan, de dikke darm en de poliep worden getoond. |
| 3 | Darm (`Colon_Immersive_Walk`, Lowie) | De wandeling door de darm, met vragen. Aan het einde wordt de slotzin uitgesproken en fade het naar zwart. |
| 4 | Keuken door de jaren (`Keuken_Tijdsprong`) | Drie jaar vliegen voorbij in dezelfde keuken: kalender, klok, dag/nacht. Luc krijgt klachten, zijn plek blijft leeg. |
| 5 | Keuken (outro slecht) | "Drie jaar later." Infokaart. Grijp/klik de **klok aan de muur**. |
| 6 | Zwarte kamer (`Timeline_DeDraad`, deel *Terugspoelen*) | De opgebrande draad. Trek aan de draad: het leven stroomt terug, de breuk heelt. |
| 7 | Keuken (tweede kans) | Terug op de verjaardag, meteen bij de envelop. Geef hem aan Luc. Daarna **doe je samen de test** aan tafel (omslag open, dopje met staafje, prikken, buisje dicht, antwoordomslag). |
| 8 | Keuken door de jaren | Twee jaar: Luc doet de test, wordt opa, de keuken wordt kleurrijk. |
| 9 | Keuken (outro goed) | Luc vertelt over de poliep die weggehaald werd. **Slotkaart** met de echte feiten (gratis, 50–74, om de twee jaar, 0800 60 160). De klok start alles opnieuw. |

Totale duur: ± 15–20 minuten (afhankelijk van de darm).

## Bediening
- **VR:** grip = pakken, trekker = gebruiken / aan de draad trekken.
- **Desktop:** WASD lopen, muis kijken, klik = pakken / aan de draad trekken, E = brief lezen, Esc = cursor vrij.

## Als iets vastloopt tijdens de demo (desktop: Tab = testmenu)
In de keuken (Tab):
- `1` / `2` = keuze vuilbak / aan Luc · `3` / `4` = meteen outro slecht / goed · `5` = alles herstarten · `6` = kaarsjes overslaan
- `7` / `8` = keuken door de jaren slecht / goed · `9` = zwarte kamer (terugspoelen) · `0` = tweede kans
In de zwarte kamer en de tijdsprong: Tab voor hun eigen menu, `F` = 4× sneller.

## Voor de groep
- **Stemmen:** `Assets/Resources/Voices` (Vlaamse stemmen, gemaakt met `Tools/generate_voices.py`). Zin aangepast?
  Script opnieuw draaien; het overzicht staat in `voices.csv`.
- **Ondertitels:** stijl in `Assets/Settings/SubtitleStyle.asset` (kleuren per spreker, leestempo).
- **Scènes opnieuw bouwen** na wijzigingen aan de keuken: *Oncologie → Bouw keuken door de jaren* en *Oncologie → Bouw zwarte kamer*.
- **Keukengeluid:** `KitchenAmbience` op `Keuken_Geluid` in de keuken (koelkast, klok, vogels, straat). Echte opnames kan je in de velden slepen.
- **Startmenu opnieuw bouwen:** *Oncologie → Bouw startmenu* (zet het ook eerst in Build Settings).
- **Darm-scènes** zijn van Lowie en worden door geen enkel script hierboven aangepast.
