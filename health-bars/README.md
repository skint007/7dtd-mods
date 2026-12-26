# Health Bars

A small health bar floats over the head of any zombie, NPC, animal or other player that's hurt, within 15 m and in sight. It's green at full health, yellow at half and red near death. Nothing shows over things at full health, behind walls, or farther away. The bars hide while a window with the mouse cursor is open, such as your inventory or the map.

Vanilla's own health bar (the "Show Health Bars" world option) only shows the one enemy under your crosshair, at the top of the screen. This mod works alongside it.

Contested Ground's faction NPCs get bars like any other NPC. Traders can't be hurt, so they never show one. Drones, turrets and vehicles don't get bars.

## Installing

Copy the `health-bars` folder into `<game>/Mods/`. It only runs on your own game, so it doesn't need to be on the server, and other players don't need it. Like every code mod, it needs Easy Anti-Cheat off, so it can't join a server that requires EAC.

## Building

```sh
./build.sh /path/to/7-days-to-die
```

The source is in `Source/`. `HealthBarOverlay.cs` works out who gets a bar five times a second and draws the bars every frame.
