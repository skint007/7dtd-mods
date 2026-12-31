# POI GPS

Stuck in a building? Press a key and a glowing path shows the way to the loot room. It runs along the floor from your feet, with arrows floating over it, and fades after 12 seconds. Until you press the key, nothing shows.

- Press the **period key** (`.`) in a building or right next to one. Press it again for a fresh path from where you stand.
- You see the next 28 blocks or so of the way. The path moves along with you while it shows, and finds a new way if you leave it.
- It goes round corners, up stairs and ladders, through doors and down drops. Arrows point up or down where you have to climb or jump down. Walls hide the path. Only the next arrow shows faintly through them.
- **Orange** means break it: a block or locked door with an orange frame is in the way.
- A **frame in the path's color** is a key rack, switch or button. Use it, because it opens a locked door further on.
- In the loot room it tells you you've arrived. If it doesn't know where the loot room is, or finds no clear way, it says that instead of guessing.

The mod only runs on your own game. It changes nothing in the world and sends nothing, so it works on servers that don't have it.

## How it finds the way

A building can come with a route from its maker (see below). Then the path follows that route, and if you fall or wander off, it leads you back to it.

For every other building the mod finds the loot room itself: the big loot chest in tier 1 to 3 buildings, and the spot for the infested cache in tier 4 and 5 ones. Then it looks for the easiest way there through the blocks as they are now. It takes stairs, open doors, keys and drops, and breaks only what is flimsy or already cracked, even if that way is much longer. Only when there is no such way does it go through a locked door or a wall. If it's a locked door, it tells you.

On the 475 vanilla buildings of tier 1 to 5 with a clear quest, tested from the quest marker, it finds a way in 94% of tier 1, 88% of tier 2, 83% of tier 3, 82% of tier 4 and 68% of tier 5. The rest mostly have a way in that the mod can't tell from smashing through walls. About one in seven of the ways it finds go through a locked door. The way it finds isn't always the one the builder had in mind. Buildings without a loot room, such as most tier 0 houses, get a short message.

## Settings

You can change the key, the color, how long the path shows, how much of it shows, and turn the line or the arrows off.

**With [Gears](https://github.com/s7092910/Gears) 8.x**, open POI GPS in Gears' mod settings menu. Changes apply as soon as you press Apply.

**Without Gears 8**, edit `settings.xml` in the mod folder. `ShowKey` takes a Unity `KeyCode` name such as `Period`, `Mouse3`, `Alpha5`, or `G`. With Gears 8 installed, the file is ignored. Gears 7 isn't supported: with it installed, the mod fails to load.

## For makers of buildings

Your mod can bring a route for each of its prefabs. Players with POI GPS then get your way, not one the mod worked out. Nothing else is needed, and your mod doesn't depend on this one.

Put a text file in your mod folder: `PoiRoutes/<prefab name>.txt`, for example `PoiRoutes/my_house_01.txt`.

```
# lines that start with # are comments
3,3,21
9,5,23
11,5,25
14,8,26
```

- One point per line: `x,y,z`, counted in blocks from the prefab's corner, before it is rotated. Stand there in debug mode and the F3 panel shows them as "X/Y/Z in prefab". On a building that isn't square, only trust that when it stands at rotation 0 or 2: the game gets the other two wrong.
- Each point is the block a player's **feet** are in. Every point has to lie inside the prefab.
- Go in order from the entrance to the loot room. The last point is where players have arrived.
- Put a point at every turn, stair, ladder and drop, and one every 4 blocks or so. The mod walks from point to point by itself.
- If a door on the route is locked and a key rack or switch opens it, take the route past that first, within two blocks. If you don't, the mod adds the detour itself.
- Don't leave out the end. If the last point can't be used, nobody is told they've arrived.
- If a file has a mistake in it, the game log says which line, and the mod finds its own way.

## Status

Tested in single player on game v3.5 (b16), and on a dedicated server without the mod. The settings page in Gears loads, but its menu hasn't been tried by hand.

## Installation

Copy the `poi-gps` folder into `<game>/Mods/` on your own game. The server and other players don't need it. EAC must be off, as for every code mod, so you can't join a server that requires EAC.

Gears is optional. The mod folder carries its own copy of `GearsAPI.dll` so it loads without Gears.

## Building

Requires the .NET SDK and a 7 Days to Die v3.5 installation:

```sh
./build.sh /path/to/7-days-to-die
```

The build writes `PoiGps.dll` into this mod folder. The planner in `Source/Core` uses no game code. Its checks run without the game:

```sh
dotnet run --project Source/Tests
```
