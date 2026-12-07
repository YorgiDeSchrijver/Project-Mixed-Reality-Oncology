# Brief voor Gemini Neon — extra props voor de keuken

> Plak dit hele document in Neon, samen met de afbeeldingen uit `docs/neon_refs/`.
> Doel: de keuken voelt nu wat leeg en "te proper". Maak eenvoudige, low-poly 3D-objecten die het huis van Luc
> (57, Vlaams, zijn verjaardag) geloofwaardig en persoonlijk maken. Geen fotorealisme: hetzelfde rustige,
> licht gestileerde niveau als de bestaande keuken (zie screenshots).

## Context in 5 zinnen
- VR-ervaring (Meta Quest, Unity 6 URP) over het bevolkingsonderzoek dikkedarmkanker voor 50–74-jarigen.
- De speler staat in de keuken van **Luc (57)** op zijn verjaardag; op de koelkast hangt de uitnodiging van het bevolkingsonderzoek.
- Later in het verhaal springt de tijd **2–3 jaar vooruit in dezelfde keuken** (goed of slecht einde), dus objecten die "tijd" en "leven" tonen zijn extra waardevol.
- Doelpubliek is 50+: alles moet meteen herkenbaar zijn, gewone Vlaamse huiskamerspullen.
- Prestatie telt: het moet vlot draaien op een Quest (mobiele GPU).

## Technische eisen (strikt)
| Eis | Waarde |
|---|---|
| Formaat | `.fbx` (of `.glb`), Y-up, **echte schaal in meter** |
| Pivot | onderaan in het midden (het object "staat" op y = 0) |
| Polygonen | klein object ≤ 1 500 tris, middelgroot ≤ 3 000, groot (meubel) ≤ 6 000 |
| Materialen | 1 materiaal per object (max. 2); **textures ≤ 1024 px**, bij voorkeur één gedeelde atlas |
| Stijl | lichte, warme kleuren, zachte afgeronde randen, geen ruis-textures; matte oppervlakken |
| Naamgeving | `Prop_<Naam>.fbx`, bv. `Prop_Koffiekan.fbx` (Nederlandse namen, geen spaties) |
| Geen | logo's of merknamen, echte personen, tekst die op een echt document lijkt |
| Lever ook | per object een kleine preview-PNG en de afmetingen (b × h × d in cm) |

## Wat we nodig hebben (prioriteit van boven naar onder)

### A. Verhaal-objecten (belangrijkst)
1. **De staalnameset (stoelgangtest-kit)** — een plat kartonnen doosje/omslag (± 22 × 11 × 1 cm) met daarin:
   een klein **staalbuisje** met blauwe dop (± 1,5 × 9 cm), een **opvangpapiertje** (gevouwen vel), een
   **gebruiksaanwijzing** (gevouwen A5-folder) en een **antwoordomslag**. Geen echte logo's; neutraal wit/groen.
   *Waarom:* later willen we de speler de test echt laten "doen" (openen, staafje, buisje dicht, omslag).
2. **Rode Belgische brievenbus** (vrijstaande paal-brievenbus, ± 40 × 120 × 35 cm). Voor het goede einde: Luc post de test.
3. **Fotolijstjes ×3** (staand, ± 13 × 18 cm), voorkant leeg/vlak zodat we er zelf een foto op kunnen zetten.
4. **Muurkalender** (scheurkalender of maandkalender, ± 30 × 40 cm), voorkant vlak (wij zetten er de tekst op).

### B. Verjaardag
5. **Taartschep/taartmes** en **gebaksbordjes met vorkjes** (set van 4).
6. **Koffiekan** (glazen filterkan met zwart handvat) en **melkkannetje + suikerpot**.
7. **Kaartjes "Gelukkige verjaardag"** (staand gevouwen kaartje, ± 10 × 15 cm), voorkant vlak.
8. **Slinger/vlaggetjes** aan een touw (los segment van ± 1 m dat we kunnen herhalen).

### C. Leven in huis
9. **Radio** (jaren-'90 keukenradio met handvat, ± 25 × 15 × 9 cm).
10. **Fruitschaal** met appels, peren en bananen (één object).
11. **Krant** (opgevouwen) en **leesbril** (los, plat neergelegd).
12. **Kapstok met jas en pet** (aan de muur bij de deur) + **paar schoenen** op de grond.
13. **Afwasrek met borden** en **theedoek** over de ovendeur.
14. **Gordijnen** voor het raam (2 panelen, ± 70 × 150 cm elk, licht geplooid).
15. **Voetbaltrofee of sjaal** (Luc speelde 40 jaar voetbal met zijn vriend): kleine trofee (± 20 cm hoog).

### D. Voor de tijdsprong (zelfde object, 2 versies)
16. **Kamerplant** — versie *gezond* (vol, groen) én versie *verwelkt* (hangend, bruine bladeren). Zelfde pot en pivot.
17. **Fruitschaal** — versie *vers* én versie *leeg/oud* (één verschrompelde appel).

## Waar het komt (ter info voor wie het in Unity zet)
Keuken-coördinaten (meter, Unity): speler start op (0.1, 0, −1.55) en kijkt naar +Z.
Tafel midden ≈ (0.1, 0.76, −0.15) · koelkast ≈ (1.7, 0.93, 1.88), deur naar −Z op z ≈ 1.55 ·
dressoir linkermuur ≈ (−2.3, 0.85, −1.0) · raam linkermuur x ≈ −2.52, z ≈ 0.25 · klok (−2.5, 1.85, −1.2).

**Belangrijk voor het team:** zet nieuwe props **niet** onder `IRL_Kitchen_Set` (dat wordt opnieuw gebouwd door
*Oncologie → Bouw IRL-keuken*), maar onder een eigen object `Keuken_Extra_Props` in `IRL_Kitchen.unity`.
Bouw daarna *Oncologie → Bouw keuken door de jaren* opnieuw, zodat de tijdsprong-kopie ze ook heeft.
Bestanden in `Assets/Models/Kitchen/Props_Neon/`.

## Referentiebeelden
- `docs/neon_refs/keuken_*.png` — screenshots van de huidige keuken (stijl, kleuren, schaal).
- Officiële info over de kit (wat erin zit, geen logo's overnemen):
  [Vlaanderen.be — Bevolkingsonderzoek Dikkedarmkanker](https://www.vlaanderen.be/bevolkingsonderzoek-dikkedarmkanker),
  [infosheet Domus Medica](https://domusmedica.be/sites/default/files/infosheet_bevolkingsonderzoek_DDK.pdf).
- Stijlreferentie low-poly keukenprops (alleen voor het niveau van detail, niet kopiëren):
  [Painless Props Kitchen](https://marketplace.unity.com/packages/3d/props/interior/painless-props-kitchen-42203),
  [Low Poly Kitchen Props](https://assetstore-fallback.unity.com/packages/3d/environments/kitchen-furniture-low-poly-248632).

## Prompt per object (om rechtstreeks te plakken)
> *"Create a low-poly 3D model of a {OBJECT}, real-world scale in meters, Y-up, pivot at bottom center,
> under {TRIS} triangles, one matte material with a soft warm palette, slightly rounded edges, no logos or text,
> matching the calm stylized look of the attached kitchen screenshots. Export as FBX named Prop_{NAAM}.fbx and
> include a preview image and its dimensions in cm."*
