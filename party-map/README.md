# Party Map

Party members who are online share the map they uncover in 7 Days to Die v3.x.

When one party member reveals part of the map, the same chunks appear on the map of every other party member who is online at that moment. Sharing only happens live, as you move. Map you uncovered before joining the party isn't sent over, and if you're offline while your party explores, you don't get that area when you come back. It's shared only if someone walks through it again while you're online.

Shared chunks are saved into each member's own map, so they stay after the party splits up.

## Status

Tested in-game on v3.x.

## Installation

1. Build the DLL or download a packaged release.
2. Copy the entire `party-map` folder into `<game>/Mods/`.
3. Launch with EAC disabled. The mod uses the game's bundled `0_TFP_Harmony` loader.

The server does the sharing, so the mod must be installed on the server, or on the host's game for a hosted game. The server sends shared chunks with the game's own map packet. Clients should not need the mod, though this is not tested yet.

## How it works

Each time a player enters a new chunk, vanilla reveals the 9×9 chunks around them. On the server, the mod reads the same 9×9 area, and for each online party member it:

1. Picks the chunks that member's map doesn't have yet.
2. Adds them to the server's copy of that member's map, which is saved with their player data.
3. Sends them to that member's game, where the map window redraws.

A chunk a member already has is not sent again, so walking together costs nothing extra. A member exploring alone sends about 9 chunks per chunk crossed, roughly 4.5 KB before compression.

## Building

Requires the .NET SDK and a 7 Days to Die v3.x installation:

```sh
./build.sh /path/to/7-days-to-die
```

The build reads game and Harmony assemblies from the supplied installation. It writes `PartyMap.dll` into this mod folder.
