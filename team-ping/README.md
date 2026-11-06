# Team Ping

Ping whatever you're looking at so your party can see it. The marker shows in the world with a distance readout, on the compass, and on the map, then disappears after 10 seconds.

- **Location ping** (cyan): blocks, terrain, loot, doors, and anything else that isn't an enemy.
- **Enemy ping** (red): zombies and hostile animals. The marker sits above the enemy's head and follows it while it is loaded for the viewer.

Each player has one active ping. A new ping replaces your previous one. Pings reach up to 300 m, which is limited by what the game has loaded around you. A short sound plays when a ping appears.

Only members of your party see your pings. If you aren't in a party, only you see them.

## Controls

Press the **middle mouse button** while looking at something.

Vanilla also uses middle mouse to swap shoulders in third person and to cycle 4x/8x scope zoom while aiming. The ping is skipped in those cases, so pinging works in first person when you aren't zooming a variable scope.

## Settings

You can change the ping key and how long pings stay on screen. Each player's settings only affect that player.

**With [Gears](https://github.com/s7092910/Gears) 7.x**, open Team Ping in Gears' mod settings menu. Click the ping key and press the new key, the same way you rebind vanilla controls. Like vanilla's controls menu, it won't take F1 to F12. Changes apply as soon as you press Apply. The ping key can share a key with a vanilla control, as middle mouse does by default, so check that the key you pick doesn't also do something you need. Gears 8 isn't supported yet. With Gears 8 the mod still reads `settings.xml`, and Gears logs errors about Team Ping's outdated settings at startup, which you can ignore.

**Without Gears 7**, edit `settings.xml` in the mod folder. `PingKey` takes a Unity `KeyCode` name such as `Mouse3`, `Mouse4`, `Alpha5`, or `G`. A few rare keys, such as `Pause` and `ScrollLock`, aren't supported. With Gears 7 installed, the file is ignored.

## Status

Initial v3.x implementation, tested in-game. The Gears settings page is untested in-game.

## Installation

Install on the **server and every client**. EAC must be disabled.

1. Build the DLL or download a packaged release.
2. Copy the entire `team-ping` folder into `<game>/Mods/` on the server and on each player's game.

Gears is optional. The mod folder carries its own copy of `GearsAPI.dll` so it loads without Gears.

The mod adds a network message, so the game refuses to connect a client that doesn't have it installed ("unknown net package"). It doesn't need Harmony and changes no items, recipes, loot, or progression.

## Building

Requires the .NET SDK and a 7 Days to Die v3.x installation:

```sh
./build.sh /path/to/7-days-to-die
```

The build writes `TeamPing.dll` into this mod folder.
