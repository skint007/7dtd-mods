# CarGen

Builds the salvage cars (Harmony/CarSalvage.cs, EntityCgCar.cs, CarLook.cs): one model per car
type, the wheels (five styles) and steering wheel they share, the livery atlas, and the asset
bundle the mod ships, `../../Resources/CgCars.unity3d`. It reuses ArcadeGen's builder, worn
materials and bake (`../ArcadeGen/cgarcade`).

## What the mod loads

Each car is two prefabs in the bundle:

- `<name>Block`: the car standing by the road, a block model like the game's own roadside cars
  (one block, the model centred on the block's corner, `OversizedBounds`). Its wheels are
  `Wheel0`..`Wheel3`, with a flat-tyre copy of each (`Wheel0Flat`...), which the mod switches to
  show which tyres are flat. From a distance it swaps to a lighter body (`bodyFar`: no cabin,
  about a fifth of the triangles).
- `<name>`: the car you drive, laid out like the game's 4x4 (`VTruck4x4P`), which is what
  `EntityVehicle` reads: `Physics` (a Rigidbody, a WheelCollider per wheel, box colliders) and
  `GameObject` (the entity's model) with `M` (the body, `SteeringWheel`, `HeadLights/Lights`)
  and the visible `Wheel0`..`Wheel3` the game spins and steers.

Every wheel position holds one child per wheel style the car can wear (`s0`, `s1`...), and a
`CgLook` object whose children's names say what the mod may vary on that model (how many panels
and windows, which panels bolt on, which liveries).

## One bake, many cars

A body is baked once, and the shaders (`unity/Assets/Shaders/CgCar.shader`, `CgCarGlass.shader`)
wear it differently on every car from a few numbers the mod sets per car (`CarLook.cs`, from a
16-bit seed: where a roadside car stands, then carried by the car you drive):

- the paint, out of a palette of 32, and a second paint for one bolt-on panel (a door from
  another car, a hood in primer): the panel number is in the mesh's vertex colours;
- how much paint is gone, how much grime and dust lie on it, how glossy and how sun-faded it
  is: the bake has a map of *where* each goes first, the shader decides how far it has got;
- a company's livery on the sides (`art/liveries.png`, drawn by `artgen/liveries.py`), laid on
  with a second, side-on set of uvs;
- which windows are broken (each window has a number; the glass shader leaves those out);
- which of its wheel styles it wears.

The maps: colour (what shows where there is no paint, and under the paint), normal, roughness /
metallic / occlusion / paint mask, and wear / grime / dust / lamp glow.

## Building

```sh
python3 artgen/liveries.py                # draw the livery atlas (only when it changes)
./build_all.sh <work_dir> [model ...]     # Blender: bake into <work_dir>, render icons
./bundle.sh <work_dir>                    # Unity: pack the cars blocks.xml names
python3 blocks.py                         # rewrite the car blocks in Config/blocks.xml
python3 vehicles.py <work_dir>            # rewrite the vehicles, entities and items from the bakes
```

While shaping a car:

```sh
dev/look.sh sedan                                  # plain renders of the geometry, a few seconds
dev/beauty.sh sedan f,s,r --paint 0.05,0.09,0.2    # sky-lit renders with stand-in paint and glass
blender -b --factory-startup -P dev/shot.py -- <work_dir> out.png "cgCarSedan:rust=0.6,wheel=1" ...
                                                   # baked cars as the game draws them, each in a look
```

A full bake takes a few minutes per car on the CPU.

`make.py` writes `<name>.car.json` beside each body bake: where the wheels, seats, steering
wheel and lights are, in Unity space (x right, y up, z forward, metres from the middle of the
car on the ground), and what the look may vary. `bundle.sh` reads it to place the wheels and
colliders, and the seats and steering wheel in `Config/vehicles.xml` come from it.

## Models

A car is a spec (`cars/<type>.py`; `cgcars/car.py` documents every key) built in three layers:

- `cgcars/shell.py`: the body as one smooth surface. Cross-sections are lofted along the car
  through a handful of curves (sill, waist, shoulder, belt, rail, centre line), and the nose and
  tail close by rounding every section in toward a line across the car. Grid lines are then
  pulled onto outlines drawn in a side, front, rear, top or wrapped view (wheel arches, lamps,
  grilles, a fuel door), so each shape has a clean edge.
- `cgcars/car.py`: what the grid's faces are. Painted panels pull back from each other to leave
  shut lines; windows become glass set into reveals; lamps are lenses over sunk housings;
  grilles and intakes are sunk in behind slats. Inside is the cabin (the shell's inner skin, a
  floor, a firewall), wheel wells, and the belly.
- `cgcars/parts.py`: mirrors, door handles, window seals, wipers, seats, dash, tail pipes.

Every body is original: proportions come from real cars of the type (`REFERENCE.md`), the
styling is made up.

Blender space is the props' convention: metres, origin on the ground in the middle of the car,
the front toward -Y, +Z up, so the driver (on the car's left) is at +X.

`artgen/plate.py` draws the made-up licence plate, `artgen/liveries.py` the made-up companies.
