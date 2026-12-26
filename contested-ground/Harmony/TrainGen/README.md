# TrainGen

Builds the train cars POIs can use as props (`cgTrain*` blocks, Harmony/TrainCars.cs): one model
per car, the trucks (bogies) they ride on, the railroad livery atlas, and the asset bundle the
mod ships, `../../Resources/CgTrains.unity3d`. It reuses ArcadeGen's builder and worn materials
(`../ArcadeGen/cgarcade`) and CarGen's bake, mesh format and shaders (`../CarGen/cgcars/carbake.py`,
`../CarGen/unity/Assets/Shaders`).

## The cars

| Block | Car | Wrecked version | Holds loot |
| --- | --- | --- | --- |
| `cgTrainBoxcar` | 50 ft high-cube boxcar | `...Tipped` | yes |
| `cgTrainHopper` | three-bay covered hopper | `...Tipped` | no |
| `cgTrainTank` | general service tank car | `...Tipped` | no |
| `cgTrainFlatcar` | 60 ft bulkhead flatcar | `...Derailed` | no |
| `cgTrainGondola` | 52 ft mill gondola | `...Derailed` | no |
| `cgTrainCaboose` | steel cupola caboose | `...Derailed` | yes |
| `cgTrainSwitcher` | end-cab yard switcher | `...Derailed` | no |

Real proportions, made-up railroads. Each car is one block (Shape ModelEntity, OversizedBounds),
its model centred on the corner of the block's cell like the game's roadside cars. Tracks are
built from blocks: four cells across, a 0.2 m rail (`steelShapes:iBeamSmall` lying on the bottom
of its cell) on the outer edges of the middle two cells, so the rails are 1.8 m apart; the cars'
trucks are built to that gauge. A car on a track goes in the cell over the rails at the line
between the two rail cells (its wheels sit on the rail blocks under it); a wreck goes on the
ground. Which cell for a car whose middle is on the corner (cx, cz), by where its A end points:
north rotation 0 at (cx, cz), east 1 at (cx, cz - 1), south 2 at (cx - 1, cz - 1), west 3 at
(cx - 1, cz) (FortGen/railyard.py: `model_car`).

Other blocks may stand inside a car's bounds (the game never checks): the rail yard hides a walk's
supports inside its boxcars.

## One bake, many cars

Every car wears the car shader (`ContestedGround/Car`), so each placed car looks different:
TEFeatureCgTrainLook rolls a seed from where it stands and CarLook.cs turns it into a railroad's
livery (art/liveries.png, made by `artgen/liveries.py`) with that road's paint, or a plain paint
off the model's palette (`palette=` in CarLook.cs: TrainHex), plus how far gone the paint is,
grime, dust, sun fade, a door off another car (the boxcar's door is panel 2) and broken windows.

## Building

```sh
uv run --with pillow python -I artgen/liveries.py   # draw the livery atlas (only when it changes)
./build_all.sh <work_dir> [model ...]               # Blender: bake into <work_dir>, render icons;
                                                    # with no model named, also bundle and write the blocks
./bundle.sh <work_dir>                              # Unity: pack every car baked in <work_dir>
python3 blocks.py                                   # rewrite the train blocks in Config/blocks.xml
```

`bundle.sh` writes `train_bounds.json` (each prefab's bounds, copied here), which `blocks.py`
turns into OversizedBounds; run it after any change to a car's size. The bundle needs Unity
2022.3.62f2 with Windows Build Support (see ../ArcadeGen/README.md).

While shaping a car:

```sh
blender -b --factory-startup -P make.py -- <car> --look /tmp/look/<car>.png --trucks
blender -b --factory-startup -P make.py -- <car> --look /tmp/look/<car>.png --trucks --views "-60,10,2.5,0,-7,1"
uv run --with pillow python -I dev/liveries_sheet.py /tmp/liveries.png   # the liveries at their real shape
```

`--look` renders flat colours with back faces culled as the game culls them (a hole is a face
wound the wrong way); `--views` takes `az,el[,zoom[,cx,cy,cz]]` per view.

## Models

A car is a module in `trains/` with a `build()` (see `trains/kit.py` for the conventions, the
shared materials and parts, and `describe()`, which tells make.py and the bundle the car's size,
truck centres, livery rectangle, palette, wrecks and loot; `trains/boxcar.py` is the example).
Blender space: metres, the origin on top of the rails in the middle of the car, the A end toward
-y, +z up. `make.py` writes `<name>.train.json` beside the bake, in Unity space.

The bundle (`unity/Assets/Editor/TrainBundle.cs`) puts each car on its trucks, and makes the
wrecked versions by moving the same body and trucks: Tipped rolls the body onto its side beside
the track, Derailed leans it off the rails with its A end truck dragged off them.

To add a car: write `trains/<car>.py`, add it to `all` in build_all.sh, to CARS in blocks.py, its
kind to KINDS (and some liveries) in artgen/liveries.py, a palette in CarLook.cs and a paint in
icon.py.
