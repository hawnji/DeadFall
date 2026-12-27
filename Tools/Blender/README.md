# Blender models

Build the 20 map props with Blender 5.2 using
`blender -b --factory-startup -P Tools/Blender/map_props.py -- Temp/MapProps export`.
Copy the exported FBXs into `Assets/_Project/Resources/Models` keeping their metadata.
The Blender scene uses metres. The export normalizes fitted models to match the map boxes.
Keep their pivot names and the wall mounts' rear origins intact.

Build the seven live FOB facilities and nine purchase stations with Blender 5.2 on Windows.
Both exporters use Bahnschrift and existing game models. Run them after generating the
weapons, infected, engineering equipment and objectives.

```powershell
blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/facilities.py -- Temp/Facilities
blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/purchase_stations.py -- Temp/Stations
```

Copy the generated FBXs into `Assets/_Project/Resources/Models`, preserving their metadata.
Keep pivot order in sync with `FacilityMotion` and keep the booth keyboard, display and
shutter prefixes intact. Run `HalcyonIntegrationTests` and `StationIntegrationTests`
after reimporting. For co-op, verify that multiple players can use the same desk,
only the local menu opens, and the desk retracts when the last user leaves.

Build the legacy booth shells and supply cache with Blender 5.2 using
`blender -b --factory-startup -P Tools/Blender/halcyon.py -- Temp/Halcyon`.
Copy the three FBXs to `Assets/_Project/Resources/Models`, keeping their metadata.
Use `fob_booth_wide.fbx` as the destination for the 9 m `fob_booth_fit.fbx`.
Keep the internal fit prefix for the Command Center pivots. The general builder skips these assets unless forced.

`build_models.py` exports the original models to `Assets/_Project/Resources/Models`.

Build the nine mission objective models with Blender 5.2 using
`blender -b --factory-startup -P Tools/Blender/objectives.py -- Temp/Objectives`.
Copy the nine `obj_*.fbx` files to `Assets/_Project/Resources/Models` and keep existing metadata.
ObjectiveMotion drives the named pivots in Unity. ObjectiveNest scales the normalized nest mesh to its hurtbox.

Build the five articulated engineering models with Blender 5.2 using
`blender -b --factory-startup -P Tools/Blender/engineering.py -- Temp/Engineering`.
Copy only the five `eng_*.fbx` files into `Assets/_Project/Resources/Models`, preserving their Unity metadata.
Keep the named pivots and metre scale intact. Unity drives the moving parts at runtime.
The general builder skips these models unless you pass `--force`, which restores the older versions.
The game loads them through `ModelLibrary` (`Assets/_Project/Scripts/Core/ModelLibrary.cs`) and falls back
to the primitive placeholders when a file is missing.

## Run it

```
blender -b --factory-startup --python Tools/Blender/build_models.py -- --preview /tmp/model_previews
```

- `--preview <folder>` also renders contact sheets (`models_characters.png`, `models_fob.png`, `models_map.png`, `models_weapons.png`).
  On a headless Linux box the Workbench renderer needs EGL (`apt install libegl1 libgl1-mesa-dri`), and the FBX
  exporter needs `python3-numpy`.
- `--only enemy_lean,prop_door` rebuilds just those models.
- New models get a `.meta` from `fbx_meta_template.txt` (a full ModelImporter section; a guid-only meta makes Unity refuse the import).

Blender 4.0 was used for the original builders. The fitted weapon sets below were tested with Blender 5.2.

### Ranger-9, Breacher-12 and WASP

The main builder uses `arsenal.py` for these three weapons. To also regenerate their fitted gloves,
the WASP vertical grip pose, both Ranger magazine variants and the Breacher shell caddy, run from the project root

```
blender -b --factory-startup -P Tools/Blender/arsenal.py -- Assets/_Project/Resources/Models
```

### Anvil LMG, Mule Launcher and Vesper DMR

The main builder uses `heavy.py` for the weapons. To regenerate all three guns, their standard and vertical
grip gloves and the Anvil quick-release pouch, run from the project root

```
blender -b --factory-startup -P Tools/Blender/heavy.py -- Assets/_Project/Resources/Models
```

### Bulldog .44, Hailstorm and Kestrel PDW

The main builder calls `trio.py` for the three guns. To also regenerate their glove poses, the Bulldog
cylinder latch, the Hailstorm pull-loop drum and the Kestrel extended magazine, run

```
blender -b --factory-startup -P Tools/Blender/trio.py -- Assets/_Project/Resources/Models
```

### Saber-7, Tether Cleaver and Railspike Maul

The main builder uses `melee.py` for the three weapons. To regenerate the weapons and matching glove meshes together, run

```
blender -b --factory-startup -P Tools/Blender/melee.py -- Assets/_Project/Resources/Models
```

Keep the Cleaver's `Tether` pivot at the cable anchor. The sleeve pivots and swing poses live in
`WeaponViewmodel`. After changing handle or edge geometry, run `MeleeTimingTests` in Play Mode to
check where the edge or centre spike crosses the aim line on the damage frame.

### Attachment fit

To rebuild the 15 reference-sheet attachments separately, run

```
blender -b --factory-startup -P Tools/Blender/attachments.py -- Assets/_Project/Resources/Models
```

The Kestrel uses `att_ext_mag_top` for its extended magazine. The Bulldog uses `att_bulldog_latch`
for fast reload. The separate `att_speedloader` is available as a prop. Run `WeaponIntegrationTests`
in Play Mode to check fitting, reticle alignment, scope transitions and iron sight restoration.

Keep the removable `Irons`, `Stock` and `Mag` groups aligned with `WeaponDresser`. Sight lines and rail mounts
live in `WeaponSights`. Muzzle tips and wrist positions live in `WeaponViewmodel`.

## Conventions

- Coordinates in the script are Unity space: +X right, +Y up, +Z forward, metres. Characters face +Z.
  The FBX export uses forward -Z, up Y and baked space transforms, so models import upright, facing +Z, at scale 1.
- Material names are the colour: `C_RRGGBB` (fixed) or `G_RRGGBB` (fixed and emissive: weak points, lamps, screens, LEDs).
  `Skin`, `SkinDark`, `Accent` and `AccentDim` are tinted by the game (enemy colour, class/player colour,
  facility colour, door lock colour). `ModelLibrary` builds the materials at runtime from these names, so the
  importer's material settings don't matter and URP builds don't turn pink.
- Weapons are built from extruded side outlines (`Model.prof` / `Model.sym`) with one-segment chamfers for a faceted
  look, and use fixed wood / steel / polymer colours instead of tint slots. `--preview` also writes a close 3/4 shot
  of each weapon to `<folder>/weapons/`.
- Rebuild the Halberd with `build_models.py -- --only weapon_halberd_ar`. The old GLB example in
  `import_weapon.py` predates the removable sights and will overwrite them. Keep both sights in the
  `Irons` child so `WeaponDresser` can hide them together. The aperture centre and post tip sit at
  Y = 0.107 m, and the optic rail remains at Y = 0.066 m. Keep these aligned with `WeaponSights.For`.
- Enemy models are built at the prototype definition's height and radius for their body type and scaled by the
  game for other definitions. Glowing weak points sit where the hurtboxes are (`Enemy.BuildVisual`); the
  primitives stay as invisible hurtboxes. Specimen phase parts stay as primitives.
- "Fit" models (props, doors, the transport) are normalised to a 1x1x1 box around the origin and placed under the
  placeholder cube, so they take its size. Models long along X are turned by the game when the cube runs along Z.

## Rigged zombies (zm_*)

`zm_standard`, `zm_lean`, `zm_plated`, `zm_bloated`, `zm_spitter`, `zm_alpha` and `zm_specimen` are skinned
characters with real animation clips, built by the "rigged zombies" section of `build_models.py`:

- Body: a Skin-modifier hull over the bone graph with one subdivision, materials picked per face by region (trousers,
  torn shirt, skin, bruises). Head, hands, shoes and each type's growths are primitives bound rigidly to one bone.
  Weights: nearest bone, blended with its parent or child near the joints.
- Armature: Hips > Spine > Chest > Neck > Head, UpperArm/LowerArm/Hand .L/.R off the Chest, UpperLeg/LowerLeg/Foot
  .L/.R off the Hips.
- Clips (one FBX take each, named `<model>|<Clip>`): Idle, Walk (a shamble with a dragging leg), Run, Attack (the
  strike frame is at 42%), Hit, Spit (release at 60%), Convulse (loop) and Death (ends lying face down). Clips are
  written as code (`clip_walk` ...), in body terms: `flex`, `lean`, `tilt`, `turn`.
- They export without baked space transforms and use `fbx_meta_template_animated.txt` (Generic rig, avatar from
  the model, hierarchy preserved). `ZombieAnimator.cs` samples the clips with a PlayableGraph; the `enemy_*` models
  stay as the fallback, and the crawler and Broodmother keep their limb-swing rigs.
- `--preview` also writes `zombies_poses.png` and `zombies_side.png` (each zombie in walk, run, attack, hit, spit
  and death poses), and `<model>_turnaround.png` (rest pose front / side / back, to compare with a reference sheet).
- Reference-sheet zombies (the 2026-12 model redo, starting with `zm_standard`) use the detailed parts
  (`detailed_head`, `detailed_hands`, `boot`, `bare_foot`, `rolled_sleeves`, `veins`, `cargo_pockets`, `ring`) and a
  per-model `Zombie.paint` hook that colours the hull by region (shirt, trousers, wound, open collar).

## Models

| Model | Used by |
|---|---|
| `enemy_standard`, `enemy_lean`, `enemy_plated`, `enemy_crawler`, `enemy_bloated`, `enemy_spitter`, `enemy_alpha`, `enemy_specimen` | `Enemy` (one per `EnemyBodyType`) |
| `player_body`, `player_head` | `RemotePlayerProxy` (co-op teammates; the head and arms pitch with aim, and the game adds the model of the weapon they hold) |
| `fob_armory`, `fob_research`, `fob_engineering`, `fob_intel`, `fob_training`, `fob_trophy`, `fob_command` | `FobBuilder` facilities and `FacilityMotion` pivots |
| `station_*` | Nine purchase stations with `StationMotion` pivots |
| `fob_transport`, `fob_crates` | `FobBuilder` hangar props |
| `prop_crate`, `prop_locker`, `prop_column`, `prop_partition` | `MapBuilder` room props |
| `prop_lab_bench`, `prop_tank`, `prop_server_rack`, `prop_shelf`, `prop_table`, `prop_planter`, `prop_desk`, `prop_generator` | `MapBuilder.Dressing` themed furniture (fit models on collider boxes) |
| `prop_barrel` | `MapBuilder.Dressing` barrel clusters (real size, origin on the floor) |
| `prop_light_fixture` | `MapBuilder.Dressing` ceiling fixture under each room light (fit, long along X) |
| `prop_fusebox`, `prop_wall_vent`, `prop_extinguisher` | `MapBuilder.Dressing` wall clutter (real size, origin at the wall, front +Z) |
| `prop_rubble` | `MapBuilder.Dressing` corner debris (real size, no collider) |
| `prop_door` | `SectorDoor` slab |
| `prop_relay`, `prop_switch` | `DoorSwitch` bodies (the lamp and lever stay game-built) |
| `supply_cache` | `SupplyCache` |
| `weapon_halberd_ar`, `weapon_breacher_12`, `weapon_ranger_9`, `weapon_saber_7`, `weapon_wasp_smg`, `weapon_anvil_lmg`, `weapon_tether_cleaver`, `weapon_mule_launcher` | `WeaponViewmodel` (first person) and `WeaponDrop` (pickups). Named after the weapon's content id; origin at the rear of the receiver, barrel along +Z, muzzle tip where the placeholder muzzle was |

## Generated models (ComfyUI image-to-3D)

`import_generated.py` turns a textured GLB made from a reference sheet (Hunyuan3D, TRELLIS...) into a rigged zombie:

```
blender -b --factory-startup --python Tools/Blender/import_generated.py -- --glb zm_standard.glb --name zm_standard --brighten 1.6 --preview /tmp/gen
```

- Scales it to `--height` (1.8 m), welds loose triangles, decimates to `--tris` (12000), unwraps again and bakes the
  colour and normal detail to `--tex` (2048) maps. Generated materials are often metallic: they're baked as non-metals.
  `--brighten` lifts a dark texture (1.0 = unchanged).
- Finds the joints on the A-pose mesh (arms are traced slice by slice beside the body, so a hand by the thigh doesn't
  grab the leg), weights it to the zombie skeleton, swings the arms forward to the zombie rest pose and adds all 8 clips.
- Writes `Resources/Models/<name>.fbx` with one material `T_<name>`, plus `Resources/Textures/Models/<name>_albedo.png`
  and `_normal.png`. `ModelLibrary` loads `T_` materials from those textures; `Editor/ModelTextureImporter` imports
  `*_normal` as normal maps. Textured models ignore the Skin tint, so variant colours don't show on them.
- `build_models.py` skips a zombie that has a generated albedo, so a full rebuild doesn't overwrite it (`--force` does).

### Co-op soldier

Run this from the project root after building the Halberd AR.

```sh
blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/soldier.py -- output
```

Copy `player_body.fbx` to `Assets/_Project/Resources/Models` and the two player_body PNGs
to `Assets/_Project/Resources/Textures/Models`. Keep existing Unity metadata. The packed
`Field-07.blend` includes the rifle for pose review. Unity attaches it separately at runtime.
Running `build_models.py --force` restores the placeholder, so repeat the soldier export afterwards.

### First-person arms

Run `blender -b --factory-startup -P Tools/Blender/first_person.py -- output`.
Copy the three `fp_*.fbx` files into `Assets/_Project/Resources/Models`, preserving metadata.
These meshes share the soldier's texture maps. The Halberd uses fixed gloves and pivoting sleeves.
Keep the two wrist positions in sync with `WeaponViewmodel.AddArms`.

### Animated infected

Run from the repository root with Blender 5.2 and a separate output directory.

```sh
blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/infected.py -- output
```

Copy the four FBXs to `Assets/_Project/Resources/Models` and the eight matching albedo
and normal maps to `Assets/_Project/Resources/Textures/Models`. Preserve existing metadata.
Each model uses a 20-bone rig including the jaw and both clavicles. Keep `HeadMarker` under
`Head` for the animated hurtbox. Run `ZombieIntegrationTests` in Play Mode after import.

Husk uses Standard, Bolter uses Lean, and Stalker has its own mesh. Bulwark uses Plated. Goliath has a separate rig. The older `refine_characters.py` targets the original
v0.1.7 meshes and produces incompatible UVs for these textures.

### Eight additional infected

Export the 61 reviewed actions and the eight rigs from the saved Blender project with Blender 5.2.

```sh
blender -b --factory-startup --python-exit-code 1 -P Tools/Blender/export_mutations.py -- Tools/Blender/Mutations.blend
```

The exporter writes directly into Resources, preserves FBX metadata, and bakes the palette into albedo and normal maps.
Keep HeadMarker on each skull and MouthMarker on ranged rigs. Update the attack and release fractions in ZombieAnimator.Build
if editing action lengths or markers. Run ZombieIntegrationTests in Play Mode to compare the imported skeleton with
the expected frame during the damage or projectile callback. The Creeper uses four leg chains and the Broodmother uses six.

### Character motion

The infected generator calls `character_motion.py` before export. The soldier's bind pose fits the Halberd
at 22 degrees left and 25 degrees down. Keep these angles and the 0.292 m stock offset aligned with
`RemotePlayerProxy`, which binds the wrists in weapon space and solves the elbows as the player aims.
The soldier uses the replicated pose in Unity and has no baked actions.

The original four infected retain the eight clip names at 30 fps. In Blender, inspect Attack frames 0–27,
with contact on frame 11. The Standard rakes with its right hand, the Lean lunges with both hands,
the Stalker sweeps across the body, and the Plated slams both fists down. The Unity animator maps
the windup and recovery on either side of contact. The brain controls damage timing.

The foot solver uses each rig's hip, knee and ankle positions. Keep `STRIDES` synchronized with
`ZombieAnimator.Build`. These distances are measured per full cycle before applying spawn scale.
When checking a new export, sample the complete walk, run, hit and death clips, including the
last frame. Check that boots plant and the fallen body settles on the floor. In Unity, also check
the larger Stalker and Goliath spawns and both hands during the soldier's crouch and aim transitions.
