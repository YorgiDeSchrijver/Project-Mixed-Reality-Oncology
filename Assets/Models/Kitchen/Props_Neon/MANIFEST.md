# Props_Neon — Asset Manifest

Generated via Blender MCP (`127.0.0.1:9876`) following `docs/neon_kitchen_brief.md`.

## Technical Summary
- **Format:** `.fbx`, Y-up, real-world scale in meters, pivot at bottom center (`y = 0`).
- **Materials:** Shared 512x512 matte palette atlas (`Props_Neon_Palette.png` / `Mat_Props_Neon_Atlas`, embedded in each FBX + saved in this folder).
- **Custom texture slots (Material slot 1, full `[0..1]` UVs):**
  - `Prop_Fotolijstje_A.fbx`, `Prop_Fotolijstje_B.fbx`, `Prop_Fotolijstje_C.fbx` -> `Mat_Foto_Vlak`
  - `Prop_Muurkalender.fbx` -> `Mat_Kalender_Vlak`
  - `Prop_Verjaardagskaart.fbx` -> `Mat_Kaart_Vlak`
- **Stool-test kit (`Prop_Staalnameset.fbx`) sub-objects:** `Omslag`, `Deksel`, `Buisje`, `Dopje` (includes `Staafje`), `Opvangpapier`, `Gebruiksaanwijzing`, `Antwoordomslag` — named to match `TestKitActivity.cs`.
- **Time-skip pairs (exact same pot/bowl & `(0,0,0)` pivot):**
  - `Prop_Kamerplant_Gezond.fbx` <-> `Prop_Kamerplant_Verwelkt.fbx`
  - `Prop_Fruitschaal_Vers.fbx` <-> `Prop_Fruitschaal_Oud.fbx`
- **Unity placement rule:** Place all new props under `Keuken_Extra_Props` in `IRL_Kitchen.unity` (never under `IRL_Kitchen_Set`), then run *Oncologie -> Bouw keuken door de jaren* so the time-skip scene picks them up.

## Delivered Props (25 FBX files)

| File | Dimensions (W x H x D cm) | Tris / Limit | Mats | Notes |
|---|---:|---:|---:|---|
| `Prop_Staalnameset.fbx` | 42.0 x 9.1 x 26.5 | 844 / 1500 | 1 | Stool-test kit with separate named sub-objects (Omslag, Deksel, Buisje, Dopje, Opvangpapier, Gebruiksaanwijzing, Antwoordomslag) matching TestKitActivity.cs. |
| `Prop_Brievenbus.fbx` | 40.0 x 120.7 x 37.0 | 500 / 3000 | 1 | Freestanding red Belgian post mailbox (no logos/text). Front faces -Y in Blender (+Z in Unity). |
| `Prop_Fotolijstje_A.fbx` | 13.0 x 17.9 x 8.0 | 282 / 1500 | 2 | Standing photo frame variant A. Material slot 1 (Mat_Foto_Vlak) is the flat front photo quad with full [0..1] UVs. |
| `Prop_Fotolijstje_B.fbx` | 13.0 x 17.9 x 8.0 | 282 / 1500 | 2 | Standing photo frame variant B. Material slot 1 (Mat_Foto_Vlak) is the flat front photo quad with full [0..1] UVs. |
| `Prop_Fotolijstje_C.fbx` | 14.0 x 17.9 x 8.0 | 282 / 1500 | 2 | Standing photo frame variant C. Material slot 1 (Mat_Foto_Vlak) is the flat front photo quad with full [0..1] UVs. |
| `Prop_Muurkalender.fbx` | 30.0 x 43.0 x 1.9 | 986 / 1500 | 2 | Wall calendar with spiral binding. Material slot 1 (Mat_Kalender_Vlak) is the flat front face with full [0..1] UVs. |
| `Prop_Taartschep.fbx` | 12.1 x 1.7 x 25.9 | 252 / 1500 | 1 | Cake server and cake knife resting side by side, matte silver blades with warm oak handles. |
| `Prop_Gebaksbordjes.fbx` | 41.3 x 4.1 x 15.4 | 1432 / 3000 | 1 | Set of 4 ceramic pastry plates (3 stacked + 1 beside) with 4 silver pastry forks. |
| `Prop_Koffiekan.fbx` | 19.6 x 16.9 x 15.0 | 724 / 1500 | 1 | Stylized filter coffee carafe with dark coffee level, matte black handle, spout, and hinged lid. |
| `Prop_MelkEnSuiker.fbx` | 24.0 x 11.4 x 12.5 | 786 / 1500 | 1 | Ceramic milk jug and lidded sugar bowl with sage accents on a small oak tray. |
| `Prop_Verjaardagskaart.fbx` | 10.0 x 14.5 x 8.0 | 90 / 1500 | 2 | Standing folded birthday card (10x15 cm). Material slot 1 (Mat_Kaart_Vlak) is the flat front face with full [0..1] UVs. |
| `Prop_Slinger.fbx` | 100.2 x 24.7 x 0.6 | 232 / 1500 | 1 | Repeatable 1m festive bunting/pennant garland segment in warm muted birthday colors. |
| `Prop_Radio.fbx` | 25.6 x 26.1 x 10.2 | 800 / 1500 | 1 | 1990s retro kitchen radio with speaker grille, tuning dial, knobs, carry handle, and antenna. |
| `Prop_Krant.fbx` | 29.9 x 1.8 x 22.5 | 184 / 1500 | 1 | Folded newspaper with abstract masthead/column blocks (no readable text). |
| `Prop_Leesbril.fbx` | 12.4 x 3.7 x 14.6 | 520 / 1500 | 1 | Reading glasses resting open and flat on the table, tortoiseshell frames with subtle tinted lenses. |
| `Prop_Schoenen.fbx` | 28.6 x 10.0 x 31.2 | 776 / 1500 | 1 | Pair of casual brown leather shoes with cream soles, slightly angled naturally. |
| `Prop_Afwasrek.fbx` | 44.0 x 23.3 x 32.0 | 1204 / 3000 | 1 | Dish drying rack with drip tray, 5 standing ceramic plates, and 2 inverted mugs. |
| `Prop_Theedoek.fbx` | 30.1 x 40.8 x 6.8 | 180 / 1500 | 1 | Folded linen dish towel with terracotta stripes, shaped in an inverted-U to drape over the oven handle. |
| `Prop_Gordijnen.fbx` | 172.2 x 154.7 x 8.8 | 1004 / 3000 | 1 | Pair of softly pleated linen curtain panels (~68x150 cm each) on a dark curtain rod, framing the window. |
| `Prop_Kapstok.fbx` | 57.7 x 74.1 x 18.4 | 972 / 3000 | 1 | Wall-mounted oak coat rack with 4 hooks, hanging navy jacket, and burgundy cap. Back rests against +Y wall. |
| `Prop_Voetbaltrofee.fbx` | 12.4 x 20.4 x 8.6 | 1084 / 1500 | 1 | Small football trophy (~20 cm tall) on dark wooden plinth with brass nameplate, matte gold cup, and soccer ball topper. |
| `Prop_Kamerplant_Gezond.fbx` | 38.2 x 39.5 x 37.4 | 688 / 1500 | 1 | Healthy potted houseplant (terracotta pot + lush upright green leaves). Exact same pot & pivot (0,0,0) as Prop_Kamerplant_Verwelkt. |
| `Prop_Kamerplant_Verwelkt.fbx` | 27.0 x 21.0 x 26.5 | 656 / 1500 | 1 | Wilted potted houseplant (drooping brown/olive leaves). Exact same pot & pivot (0,0,0) as Prop_Kamerplant_Gezond. |
| `Prop_Fruitschaal_Vers.fbx` | 28.4 x 15.1 x 28.4 | 1456 / 3000 | 1 | Fresh wooden fruit bowl with apples, pears, and bananas (single object). Exact same bowl & pivot (0,0,0) as Prop_Fruitschaal_Oud. |
| `Prop_Fruitschaal_Oud.fbx` | 28.4 x 9.4 x 28.4 | 496 / 3000 | 1 | Nearly empty wooden fruit bowl with one shriveled old apple. Exact same bowl & pivot (0,0,0) as Prop_Fruitschaal_Vers. |
