# ArcadeGen

Builds the arcade machine, casino, lab, rail, seat and air station props: geometry, worn textures, the asset bundles the mod
ships, and block icons. Everything is scripted, so a machine can be changed and rebuilt without opening
Blender or Unity by hand.

## What the mod loads

Six Unity asset bundles with one prefab per machine: `../../Resources/CgArcade.unity3d` (the
arcade machines), `../../Resources/CgCasino.unity3d` (the casino games),
`../../Resources/CgLab.unity3d` (the lab props), `../../Resources/CgRail.unity3d`
(the rail yard's signals, water column, lever frame and wheelsets) and
`../../Resources/CgSeat.unity3d` (the mill market's waterwheel and millstones, the salvage yard's
car crusher and crane) and `../../Resources/CgAir.unity3d` (the air monitoring station's
instruments). A block uses one with
`Model="#@modfolder:Resources/<bundle>.unity3d?<name>"`. Keeping them apart means a change to one
set doesn't rebuild, and re-commit, the other.

Each prefab is laid out like the game's own props: on the `TerrainCollision` layer with the
`T_Block` tag, box colliders, one level of detail, and the game's `UpdateLightOnAllMaterials`
component. Its material uses the mod's own shader, `ContestedGround/Prop`, which is in the
bundle:

| Texture | Contents |
| --- | --- |
| `_MainTex` | Colour, DXT1 |
| `_Normal` | Normal map, BC5 |
| `_RMOM` | Roughness (R), metallic (G), occlusion (B), BC7 |

A model whose bake has a glow map (`<name>_glow.png`) uses `ContestedGround/PropGlow` instead: the same
shader, with the glow in the alpha of the third map as light of its own. A machine asks for it with
`glow=1.0` on the material of the lit part and `b.channels = (*CHANNELS, "glow")`. Only Freezer 4 does.

A machine that runs can hum: `b.block["loop"]` names a looping sound from the game's `sounds.xml`, and the
prefab gets the game's `AudioPlayer`, which plays it while the block's model is loaded.

The game tells each block model how much sunlight reaches its block (`_MacroAO`), and the
shader scales ambient and reflected light by it, so a machine indoors is not lit by the sky.

The bundle is built for Windows, with Direct3D 11, Vulkan and OpenGL shader variants, so it
also draws on a native Linux client. There are no Metal variants for macOS.

## Building

```sh
./build_all.sh <work_dir> [machine ...]   # Blender: bake the machines into <work_dir>
./bundle.sh <work_dir> [CgArcade|CgCasino|CgLab|CgRail|CgSeat|CgAir] # Unity: pack the bakes that bundle needs
```

`build_all.sh` needs Blender 4.2 or newer. A machine takes three to five minutes on eight
cores. Baking runs on the CPU: Cycles' HIP backend crashed on the bevel and occlusion nodes.
`<work_dir>/<name>/` ends up with the baked PNGs (five, or six with a glow map), the mesh (`<name>.cgm`, already in Unity
space, see `cgarcade/bake.py: export_mesh`), and two preview renders that use only the baked
maps. With no machine named it runs `bundle.sh` for both bundles at the end.

`bundle.sh` packs exactly the models `Config/blocks.xml` asks that bundle for, and fails if one
of them has no bake in `<work_dir>`. It needs Unity 2022.3.62f2, the version the game is built with, with Windows Build
Support (Mono), and a signed-in Unity account with a licence (Personal is enough). It copies
`unity/` to `<work_dir>/unity`, so Unity's cache stays out of the mod folder, and runs
`ArcadeBundle.Build` there in batch mode, which takes about twenty seconds. When Unity Hub is
installed as a Flatpak the editor is started inside the Hub's sandbox, where its sign-in and
licence are. `UNITY=<command>` starts it another way.

The 2022.3 editor links against `libxml2.so.2`, which Arch dropped when libxml2 moved to
`.so.16`. Install `libxml2-legacy`, or put its `usr/lib` somewhere of your own and start the editor
with it: `UNITY="env LD_LIBRARY_PATH=<dir>/usr/lib $HOME/Unity/Hub/Editor/2022.3.62f2/Editor/Unity"`.
`bundle.sh` also needs `rsync`.

`unity/` holds only what is written by hand:

- `Assets/Editor/ArcadeBundle.cs` imports the bakes, makes a mesh, material and prefab per
  machine, and builds the bundle.
- `Assets/Shaders/CgProp.shader` is the prop shader, `CgPropGlow.shader` the one for lit parts.
- `Assets/Game/` has empty stand-ins for the game's `UpdateLight` and `AudioPlayer` classes. A component in a
  bundle is found by class name, so in the game the prefab gets the real one.
- `ProjectSettings/TagManager.asset` lists the game's tags and layers in the game's order.
  A prefab stores its tag as a number, so the order has to match
  (`T_Block` is the fifth tag).

## Artwork

`art/` holds the flat panel artwork (marquees, side art, playfields) as JPEGs. The panels
came from Codex's image generation; `artgen/jobs.tsv` has the prompt for each and
`artgen/gen.sh jobs.tsv <dir>` makes them again, though no two runs draw the same picture, so
keep the ones in `art/`. Every game and character is made up: if you regenerate a panel, look
at it before using it, because one early fighter came back looking like an existing game's.

The two PNGs (ring numbers, score display) have to line up with geometry, so
`artgen/extras.py` draws them with Pillow.

The casino artwork works the same way: `artgen/casino_jobs.tsv` has the prompts, and
`artgen/casino_extras.py` draws what has to be exact (the roulette layout and wheel, the money
wheel, the playing cards, the jackpot counter). A reel slot's glass art has a black band where
the reels show through; `machines/slots.py` keeps that band's position, measured from the image,
in the machine's `window`, so measure it again if you regenerate a glass.

The lab props have no generated art. Every label on them (the freezer heads and door labels,
the autoclave's panel, the filter plate and bank 3's tag, the decon sign, Chamber B's stencil, a
gauge face) is cut from one sheet, `art/lab_labels.png`, drawn by `artgen/lab_extras.py`
(`uv run --with pillow python -I artgen/lab_extras.py`). `machines/lab_art.py` says where each label is
on the sheet; the art script and the models both read it.

The rail, seat and air station props have no art at all: they're paint, wood, metal and plastic.

## Layout

- `machines/` has one module per machine, or per family: `slots.py` (reel slots, video slots,
  video poker), `tables.py` (roulette, poker, blackjack, craps) and `props.py` (money wheel,
  stool, jackpot sign) and `lab.py` (freezers, autoclave, biosafety cabinet, filter housings, decon
  shower, Chamber B's port and hatch) and `rail.py` (semaphore, water column, signal head, lever
  frame, wheelset) and `seat.py` (waterwheel, millstones, car crusher, yard crane) and `air.py` (met instruments, sampler inlet,
  high-volume sampler). `build()` returns a `Builder` with the geometry,
  the material for each part, the collider boxes and the block's size.
- `cgarcade/build.py` is the geometry builder (boxes, extruded outlines, lathes, tubes).
- `cgarcade/mats.py` makes every material from the same stack: base, scratches, chips down to
  what is underneath, peeling prints, rust, grime, drip streaks, dust, floor dirt. The masks
  come from the shape and from noise in object space, so wear lines up across parts. A
  machine's `wear` scales all of it.
- `cgarcade/bake.py` unwraps to one atlas, bakes, writes the `.cgm` and renders the previews.
- `icon.py` renders a block icon from a bake.
- `unity/` and `bundle.sh` pack the bakes into the asset bundle.

## Adding a machine

1. Write `machines/<name>.py` with a `build()`. Front faces -Y, +Z is up, the origin is the
   centre of the block footprint on the floor, sizes are metres (one block is one metre).
2. Try it small: `blender -b --factory-startup --python-exit-code 1 -P make.py -- <name> --out <work_dir> --size 1024 --samples 8`.
3. Add it to `build_all.sh`, add a block in `Config/blocks.xml` that names the bundle it goes in,
   and a name in `Config/Localization.csv`, then run `bundle.sh` for that bundle.
