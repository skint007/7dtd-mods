# Lean

Lean left and right to peek around corners. Your view slides sideways and tilts, and you can shoot from the lean. Other players see your upper body lean too, and your head and chest move out from cover with it, so they can be hit there.

The camera stops at walls, so you can't lean through them. Sprinting, reloading, climbing a ladder, swimming, getting in a vehicle, or opening a menu stands you back up. If you're still holding the lean key when a reload ends, you lean again. In third person your character leans but the camera doesn't move, which is a handy way to see what other players see.

## Controls

Hold **Q** to lean left and **Z** to lean right. Release to stand up. If both keys are held, the one pressed last wins.

In toggle mode, press a lean key to lean and press it again to stand up. Pressing the other key leans the other way.

Neither default key does anything in normal survival play. In debug mode Q also toggles god mode, and in creative mode Z also selects blocks.

## Settings

You can change both lean keys and turn on toggle mode. Each player's settings only affect that player.

**With [Gears](https://github.com/s7092910/Gears) 8.x**, open Lean in Gears' mod settings menu. Click a lean key and press the new key, the same way you rebind vanilla controls. Like vanilla's controls menu, it won't take F1 to F12. Changes apply as soon as you press Apply. A lean key can share a key with a vanilla control, so check that the key you pick doesn't also do something you need.

**Without Gears 8**, edit `settings.xml` in the mod folder. `LeanLeftKey` and `LeanRightKey` take a Unity `KeyCode` name such as `Q`, `Mouse3`, or `Alpha5`. A few rare keys, such as `Pause` and `ScrollLock`, aren't supported. `ToggleMode` is `true` or `false`. With Gears 8 installed, the file is ignored. Gears 7 isn't supported: with it installed, the mod fails to load.

## Status

Built for game v3.4 and Gears 8. Tested in-game in single player, including the first-person lean and the third-person body tilt. Multiplayer sync and whether other players can hit a leaning player's head and chest are untested.

## Installation

Install on the **server and every client**. EAC must be disabled.

1. Build the DLL or download a packaged release.
2. Copy the entire `lean` folder into `<game>/Mods/` on the server and on each player's game.

Gears is optional. The mod folder carries its own copy of `GearsAPI.dll` so it loads without Gears.

The mod adds a network message, so the game refuses to connect a client that doesn't have it installed ("unknown net package"). If you join a server that doesn't have it, you can still lean on your own screen, but nobody else sees it. It uses Harmony and changes no items, recipes, loot, or progression.

## Building

Requires the .NET SDK and a 7 Days to Die v3.4 installation with its bundled `0_TFP_Harmony` mod:

```sh
./build.sh /path/to/7-days-to-die
```

The build writes `Lean.dll` into this mod folder.
