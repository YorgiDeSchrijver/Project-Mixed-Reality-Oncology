# Props_Woonkamer — Asset Manifest

Generated via Blender MCP (`127.0.0.1:9876`) following `docs/neon_woonkamer_brief.md` and `docs/open_plan_sketch.svg`.

## Technical Summary
- **Format:** `.fbx`, Y-up, real-world scale in meters, pivot at bottom center (`y = 0`), front facing `+Z` in Unity (`-Y` in Blender).
- **Shared Material:** Every prop reuses `Mat_Props_Neon_Atlas` (`Assets/Models/Kitchen/Props_Neon/Props_Neon_Palette.png`, 512x512 matte palette, embedded in each FBX) — 1 material per prop across the entire set.
- **Rigged & Animated Dog (`Prop_Hond_Jong.fbx` & `Prop_Hond_Oud.fbx`):**
  - Same quadruped rig (`Armature_Hond`: `Root`, `Pelvis`, `Spine1`, `Spine2`, `Chest`, `Neck`, `Head`, `Ear_L/R`, `Tail1/2/3`, `UpperLeg/LowerLeg/Paw` x4) and identical `(0,0,0)` floor pivot.
  - **6 NLA animation takes included in both FBXs:** `Slapen` (1-90 loop), `KopOp` (1-60), `Opstaan` (1-50), `Staan_Kwispel` (1-40 loop), `Aai` (1-60 loop), `Liggen_Moe` (1-120 loop).
  - `Prop_Hond_Oud.fbx` features a grey muzzle, grey eyebrows, grey paws, and a slightly leaner torso.
- **Interactive Sub-Objects:**
  - `Prop_Traphekje.fbx`: separate `Deurtje` sub-object with its local pivot on the left hinge edge (`x = -0.26`) so Unity can rotate it open/closed.
  - `Prop_Hondenkommen.fbx`: separate `Water` and `Voer` sub-objects inside the bowls so Unity can toggle/fill them.
- **Unity Placement Rule:** Place all new props under `Keuken_Extra_Props` (never under `IRL_Kitchen_Set`), then run *Oncologie -> Bouw keuken door de jaren*.

## Delivered Props (17 FBX files)

| File | Dimensions (W x H x D cm) | Tris / Limit | Mats | Notes |
|---|---:|---:|---:|---|
| `Prop_Hond_Jong.fbx` | 30.8 x 72.9 x 112.9 | 2228 / 8000 | 1 | Rigged young/middle-aged golden-brown Labrador-mix with 6 NLA animation takes (Slapen, KopOp, Opstaan, Staan_Kwispel, Aai, Liggen_Moe). Same rig & pivot as Prop_Hond_Oud. |
| `Prop_Hond_Oud.fbx` | 30.8 x 72.9 x 113.0 | 2228 / 8000 | 1 | Rigged older Labrador-mix (grey muzzle, grey eyebrows, slightly leaner) with 6 NLA animation takes (Slapen, KopOp, Opstaan, Staan_Kwispel, Aai, Liggen_Moe). Same rig & pivot as Prop_Hond_Jong. |
| `Prop_Hondenmand.fbx` | 96.2 x 21.9 x 69.9 | 1068 / 3000 | 1 | Cozy oval olive-fabric dog bed with dipped front entry (-Y) and plush terracotta cushion (~90x23x65 cm), sized for the sleeping Labrador. |
| `Prop_Hondenkommen.fbx` | 45.0 x 8.9 x 25.0 | 992 / 1500 | 1 | Dog water and food bowls on a dark grey mat. Includes separate 'Water' and 'Voer' sub-objects so Unity can toggle/fill them. |
| `Prop_Hondenspeeltje.fbx` | 26.8 x 4.9 x 6.6 | 764 / 1500 | 1 | Braided cotton tug-of-war dog rope toy with two chunky knots and tassel ends (~26 cm), easy to grab/throw in VR. |
| `Prop_Traphekje.fbx` | 101.8 x 75.0 x 3.6 | 1024 / 1500 | 1 | White dog gate (100x75 cm) with vertical spindles. 'Deurtje' is a separate sub-object with its pivot on the left hinge edge (-0.26, 0, 0) for opening/closing. |
| `Prop_Zitbank.fbx` | 180.0 x 85.0 x 46.0 | 1076 / 3000 | 1 | Oak bench (180x85x46 cm) with tidy slatted backrest, sage seat pad, and 2 throw cushions (mustard & terracotta). Clean from both sides. |
| `Prop_Zetel.fbx` | 210.0 x 86.0 x 90.1 | 1228 / 6000 | 1 | 3-seater sage-green sofa (~210x86x90 cm) with walnut feet, tidy paneled rear backrest (+Y), 2 throw pillows (mustard/terracotta), and draped plaid blanket. |
| `Prop_Trap.fbx` | 309.4 x 366.5 x 90.0 | 1088 / 6000 | 1 | Straight wooden staircase (90 cm wide, 14 steps, 2.60 m rise) climbing toward +X with handrail on open -Y side. |
| `Prop_TVMeubel.fbx` | 160.0 x 122.0 x 42.2 | 1040 / 3000 | 1 | Low oak TV console (160x50x40 cm) with matte-black flat-screen TV (no logo), small potted plant, and stylized framed landscape art. |
| `Prop_Salontafel.fbx` | 110.0 x 54.6 x 60.0 | 676 / 1500 | 1 | Oak coffee table (110x45x60 cm) with lower shelf, stack of 3 colorful magazines, and ceramic coffee mug on a cork coaster. |
| `Prop_Boekenkast.fbx` | 90.0 x 190.0 x 35.7 | 3308 / 6000 | 1 | Tall open oak bookcase (90x190x35 cm) filled with colorful books, storage basket, vase, plant, and Luc's red-and-white football scarf draped over shelf 3. |
| `Prop_Staanlamp.fbx` | 40.0 x 160.0 x 40.0 | 468 / 1500 | 1 | Standing reading floor lamp (40x160 cm) with dark base/stem, brass accent, and warm mustard fabric drum shade. |
| `Prop_Vloerkleed.fbx` | 200.0 x 1.4 x 140.0 | 92 / 1500 | 1 | Ultra low-poly rectangular area rug (200x140 cm) with warm terracotta, sage, mustard, and cream woven borders. |
| `Prop_Fauteuil.fbx` | 86.0 x 100.7 x 86.1 | 912 / 6000 | 1 | Luc's own worn brown leather armchair (~86x100x86 cm) with rolled armrests, winged high backrest, warm worn-leather seat patina, and small sage cushion. |
| `Prop_Barkruk.fbx` | 37.4 x 75.1 x 38.0 | 448 / 1500 | 1 | Wooden bar stool (40x75x40 cm) with round oak seat, 4 splayed legs, and matte charcoal footrest bars (instance x3 at kitchen island). |
| `Prop_Fruitmand_Eiland.fbx` | 41.5 x 11.8 x 24.0 | 632 / 1500 | 1 | Oak cutting board with rustic artisan bread loaf, 2 freshly cut slices, and wooden-handled bread knife for the kitchen island. |
