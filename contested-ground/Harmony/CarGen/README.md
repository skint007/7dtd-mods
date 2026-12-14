# CarGen

Builds the salvage cars (Harmony/CarSalvage.cs, EntityCgCar.cs): one model per car type, plus a
wheel and a steering wheel every car shares, and the asset bundle the mod ships,
`../../Resources/CgCars.unity3d`. It reuses ArcadeGen's builder, worn materials and bake
(`../ArcadeGen/cgarcade`), with one addition there: a material with `paint=True` also bakes a
paint mask, so one bake can come out in any colour.

## What the mod loads

Each car is two prefabs in the bundle:

- `<name>Block`: the car standing by the road, a block model like the game's own roadside cars
  (one block, the model centred on the block's corner, `OversizedBounds`). Its wheels are
  `Wheel0`..`Wheel3`, with a flat-tyre copy of each (`Wheel0Flat`...), which the mod switches to
  show which tyres are flat.
- `<name>`: the car you drive, laid out like the game's 4x4 (`VTruck4x4P`), which is what
  `EntityVehicle` reads: `Physics` (a Rigidbody, a WheelCollider per wheel, box colliders) and
  `GameObject` (the entity's model) with `M` (the body, `SteeringWheel`, `HeadLights/Lights`)
  and the visible `Wheel0`..`Wheel3` the game spins and steers.

The shader (`unity/Assets/Shaders/CgCar.shader`) is the prop shader plus paint: the fourth
channel of the roughness/metallic/occlusion map is the paint mask, and there the baked light grey
is multiplied by `_Color`. The game sets `_Color` on a block model from its `TintColor`; the
driven car keeps the colour in its item value (EntityCgCar).

## Building

```sh
./build_all.sh <work_dir> [model ...]   # Blender: bake into <work_dir>, render icons
./bundle.sh <work_dir>                    # Unity: pack the cars blocks.xml names
python3 blocks.py                         # rewrite the car blocks in Config/blocks.xml
blender -b --factory-startup -P make.py -- sedan --look /some/dir/sedan.png   # quick shape check
```

`--look` renders the bare geometry in a few seconds, with back faces culled, so a face that
points the wrong way shows as a hole. A full bake takes a few minutes per car on the CPU.

`make.py` writes `<name>.car.json` beside each body bake: where the wheels, seats, steering
wheel and lights are, in Unity space (x right, y up, z forward, metres from the middle of the
car on the ground). `bundle.sh` reads it to place the wheels and colliders, and the seats and
steering wheel in `Config/vehicles.xml` come from it.

## Models

`cgcars/car.py` builds a body from a spec (`cars/<type>.py`): a side outline, the axle
positions, the cabin, the greenhouse (pillars and roof; the glass is gone, so a driver in first
person can see out), seats, lights, bumpers. `cgcars/body.py` has the pieces. Every body is
original: proportions come from real cars of the type (`REFERENCE.md`), the styling is made up.

Blender space is the props' convention: metres, origin on the ground in the middle of the car,
the front toward -Y, +Z up, so the driver (on the car's left) is at +X.

`artgen/plate.py` draws the made-up licence plate.
