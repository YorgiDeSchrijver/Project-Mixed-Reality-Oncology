# Props_Hospital — Asset Manifest

Generated via Blender MCP (`127.0.0.1:9876`) based on `Assets/Scripts/Editor/HospitalSceneBuilder.cs` (from `feature/hospital-scene`) plus extra hospital room props to pick from.

## Technical Summary
- **Format:** `.fbx`, Y-up, real-world scale in meters, pivot at bottom center (`y = 0`), front facing `+Z` in Unity (`-Y` in Blender).
- **Materials:** Reuses the shared 512x512 matte palette atlas (`Props_Neon_Palette.png` / `Mat_Props_Neon_Atlas`, embedded in each FBX + copied right into `Props_Hospital/` so Unity resolves colors immediately on import).
- **Special / Emissive Material Slots (Material slot 1):**
  - `Prop_Hartmonitor.fbx` -> `Mat_Monitor_Scherm` (36x24 cm flat screen quad matching `HeartMonitor.screenSize`)
  - `Prop_Wandpaneel.fbx` -> `Mat_Bedlamp_Gloed` (over-bed reading lamp diffuser bar)
  - `Prop_Ziekenhuisdeur.fbx` -> `Mat_Ganglicht` (hallway vision window glow)
  - `Prop_Plafondlamp.fbx` -> `Mat_Plafondlamp_Vlak` (ceiling panel diffuser)
  - `Prop_Gebouw_Hoog.fbx`, `Prop_Gebouw_Middel.fbx`, `Prop_Gebouw_Ziekenhuisvleugel.fbx` -> `Mat_Raam_Gloed` (lit night windows)
- **Bed Sub-Objects (`Prop_Ziekenhuisbed.fbx`):** `Bed_Frame`, `Bed_Matras` (32-deg raised backrest + pillow), `Deken_Benen`, `Deken_Adem` (separate chest blanket + white cuff for `HospitalScene.blanket` breathing animation).

## Delivered Props (24 FBX files)

| File | Dimensions (W x H x D cm) | Tris / Limit | Mats | Notes |
|---|---:|---:|---:|---|
| `Prop_Ziekenhuisbed.fbx` | 104.0 x 121.8 x 222.3 | 2544 / 6000 | 1 | Hospital bed (~102x114x224 cm) with locking casters, molded cream/oak headboard & footboard, 32-deg raised backrest mattress, pillow, raised right rail, lowered left rail. Separate sub-objects: Bed_Frame, Bed_Matras, Deken_Benen, Deken_Adem (for breathing animation). Footboard faces -Y in Blender (+Z in Unity). |
| `Prop_Infuuspaal.fbx` | 47.6 x 193.5 x 49.4 | 1244 / 3000 | 1 | Rolling 5-star hospital IV drip stand (~48x193x48 cm) with telescoping chrome pole, twin hooks, saline IV bag + drip chamber, clamped digital infusion pump, and curved IV tubing. |
| `Prop_Hartmonitor.fbx` | 47.4 x 38.4 x 30.3 | 702 / 1500 | 2 | Wall-mounted vital signs monitor on articulated arm. Material slot 1 (Mat_Monitor_Scherm) is a flat 36x24 cm screen quad matching HeartMonitor.cs. |
| `Prop_Wandpaneel.fbx` | 180.2 x 36.8 x 15.1 | 748 / 1500 | 2 | Medical headwall trunking unit (180x37x14 cm) with oxygen flowmeter/humidifier, color-coded gas outlets, power sockets, nurse-call handset, and over-bed light bar (Material slot 1: Mat_Bedlamp_Gloed). |
| `Prop_Ziekenhuisdeur.fbx` | 113.5 x 218.1 x 14.6 | 584 / 1500 | 2 | Hospital room door (114x218 cm) with white frame, stainless kickplate, stretcher bumper, lever handle, closer, and glowing hallway window (Material slot 1: Mat_Ganglicht). |
| `Prop_Ziekenhuisraam.fbx` | 200.0 x 144.0 x 25.0 | 596 / 3000 | 1 | Hospital window frame (184x144 cm) with center mullion, interior windowsill, and half-lowered angled venetian blinds (no glass quad so Unity can keep transparent rain glass). |
| `Prop_Plafondlamp.fbx` | 120.0 x 4.8 x 60.0 | 92 / 1500 | 2 | Recessed clinical ceiling light panel (120x60x5 cm). Material slot 1 (Mat_Plafondlamp_Vlak) is the diffuser surface. |
| `Prop_Klembord.fbx` | 23.0 x 32.5 x 2.8 | 340 / 1500 | 1 | Doctor's wooden medical clipboard (23x32 cm) with metal clip, stacked chart pages (abstract lines, no text), and clipped blue pen. |
| `Prop_Gebouw_Hoog.fbx` | 420.0 x 1272.5 x 300.0 | 560 / 1500 | 2 | Outside nighttime tall tower building (~4.2x12.7x3.0 m) with rooftop penthouse, ledges, and warm lit windows on Material slot 1 (Mat_Raam_Gloed). |
| `Prop_Gebouw_Middel.fbx` | 520.0 x 972.5 x 322.0 | 700 / 1500 | 2 | Outside nighttime European mid-rise city block (~5.2x9.7x3.2 m) with cornice, chimneys, window sills, and glowing windows on Material slot 1 (Mat_Raam_Gloed). |
| `Prop_Gebouw_Ziekenhuisvleugel.fbx` | 652.0 x 1020.0 x 349.0 | 340 / 1500 | 2 | Outside nighttime adjacent hospital wing (~6.5x10.2x3.5 m) with horizontal ribbon windows, rooftop HVAC, and cool-lit ward windows on Material slot 1 (Mat_Raam_Gloed). |
| `Prop_Nachtkastje.fbx` | 51.8 x 99.8 x 49.9 | 1060 / 3000 | 1 | Rolling hospital bedside locker (~53x100x50 cm) with oak drawer & door, folded side tray, water carafe, drinking glass, and tissue box. |
| `Prop_Bezoekersstoel.fbx` | 55.4 x 91.5 x 54.9 | 608 / 3000 | 1 | Hospital visitor armchair (~56x92x56 cm) with brushed tubular steel frame, oak armrests, and muted slate-blue upholstered seat and backrest. |
| `Prop_Scheidingsgordijn.fbx` | 280.0 x 240.0 x 16.0 | 540 / 3000 | 1 | Hospital privacy curtain pushed aside on a 2.8m aluminum ceiling track, with pale blue-grey pleats and classic cream upper mesh header. |
| `Prop_Overbedtafel.fbx` | 79.0 x 100.0 x 56.0 | 568 / 1500 | 1 | Rolling C-base hospital overbed tray table (~81x100x56 cm) with raised-edge tabletop, mug, and magazine. |
| `Prop_MedischeKar.fbx` | 86.8 x 99.0 x 51.6 | 960 / 3000 | 1 | Hospital rolling medicine/nursing cart (~85x99x51 cm) with 3 color-coded drawers, push handle, yellow sharps container, glove box, and stainless tray. |
| `Prop_Zuurstoffles.fbx` | 34.0 x 106.2 x 31.8 | 832 / 1500 | 1 | Portable white medical oxygen cylinder on rolling steel caddy cart (~34x107x34 cm) with green band, brass regulator gauge, and valve wheel. |
| `Prop_HandgelDispenser.fbx` | 33.0 x 31.8 x 17.3 | 424 / 1500 | 1 | Wall-mounted hospital alcohol-gel elbow dispenser with drip tray + disposable blue glove box holder (~35x33x15 cm). |
| `Prop_Pedalemmer.fbx` | 30.4 x 47.2 x 37.4 | 540 / 1500 | 1 | Clinical stainless-steel hospital pedal waste bin (~30x47x36 cm) with rubber foot pedal and clinical liner rim. |
| `Prop_BloemenVaas.fbx` | 20.2 x 40.9 x 20.1 | 1220 / 1500 | 1 | Get-well bouquet of warm stylized tulips in a glass vase with a tucked card (~25x40x25 cm) for bedside or windowsill. |
| `Prop_Ziekenhuisklok.fbx` | 32.0 x 32.0 x 5.8 | 496 / 1500 | 1 | Minimalist round hospital wall clock (32x32x5 cm) with brushed silver rim, crisp hour ticks, and red second hand. |
| `Prop_WasbakZiekenhuis.fbx` | 62.0 x 109.0 x 45.6 | 508 / 3000 | 1 | Wall-mounted clinical handwashing sink (~62x107x45 cm) with chrome P-trap, surgical elbow-lever faucet, soap dispenser, and paper towel dispenser. |
| `Prop_KledingkastZiekenhuis.fbx` | 60.0 x 194.5 x 55.6 | 296 / 1500 | 1 | Tall narrow hospital patient wardrobe locker (60x195x55 cm) with hygienic sloped top, oak door, vents, and stainless handle. |
| `Prop_InfobordKamer.fbx` | 68.0 x 48.0 x 6.2 | 332 / 1500 | 1 | Wall-mounted hospital patient care whiteboard (68x48x6 cm) with aluminum frame, abstract grid (no text), magnets, marker tray, markers, and eraser. |
