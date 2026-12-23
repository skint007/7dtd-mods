# First Person Body

Look down in first person and see your own body: chest, legs, feet and whatever armor you're wearing, with a full shadow. Vanilla's first-person arms, aiming and reloads stay as they are.

## Status

Prototype, built for game v3.5. Checked in single player: standing, walking, running, crouching, punching, aiming a pistol over iron sights, switching to third person and back, and the primitive, raider, miner and nerd armor sets. Not checked yet: ladders, deep water, scopes, vehicles, a female character, multiplayer, and playing alongside a lean from the Lean mod.

## Tuning

The `fpbody` console command shows the body's state. `fpbody <setting> <value>` changes a setting until you restart the game. On someone else's server it only works if the server has the mod too and lets you use the command, because the game looks commands up there first.

- `Back` (0.3): how far the neck sits behind the camera, in meters. Lower and chest armor hides your legs.
- `LookBend` (0): how much the spine bends when you look up or down, from 0 to 1.
- `Follow` (10): how fast the body catches up when a pose moves the neck.
- `CutWeight` (0.5): how much of the shoulder and neck is cut away. Higher keeps more.

## Installation

Copy the `first-person-body` folder into `<game>/Mods/`. It only runs on your own game, so it doesn't need to be on the server, and other players don't need it. Like every code mod, it needs Easy Anti-Cheat off, so it can't join a server that requires EAC.

## Building

```sh
./build.sh /path/to/7-days-to-die
```
