# Combine Upgrades

Lets the combine station level up items that have levels but no gear stats. Put two of the same
item at the same level in the station and you get one item a level higher.

| Inputs | Result |
| --- | --- |
| Fuel Saver mod level 1 + Fuel Saver mod level 1 | Fuel Saver mod level 2 |
| Cooking Pot level 3 + Cooking Pot level 3 | Cooking Pot level 4 |
| Car Battery level 5 + Car Battery level 5 | Car Battery level 6 |

## What it applies to

- Every mod with levels, such as Fuel Saver, Magazine Extender, Tempered Blade, Insulated
  Liners, and Fuel Tanks.
- Cooking Pot, Cooking Grill, Bellows, and Anvil.
- Car Batteries and Solar Cells.

Weapons, tools, armor, and clothing keep the vanilla combine, which merges the best stats of two
items. The rule is general. Any item that shows a level, isn't armor, has no use action, and
has no mod slots is included, so modded items of that kind are covered too. Mods that show no
level, such as the Drone Medic Mod, are left alone.

## Rules

- Both items must be the same level. Mismatched levels show a tooltip and give no result.
- Level 6 is the cap. A pair that includes a level 6 item gets the vanilla combine, which can
  still restore lost durability but never raises the level.
- The upgraded item keeps the remaining durability of both inputs added together, capped at
  the new level's maximum. Two worn batteries make a worn upgraded battery. If the server's
  Repair Method option is Repair Only or None, it keeps the larger of the two instead, the
  same as the vanilla combine.

## Installation

1. Build the DLL or download a packaged release.
2. Copy the entire `combine-upgrades` folder into `<game>/Mods/`.
3. Launch the game with EAC disabled. The mod uses the game's bundled `0_TFP_Harmony` loader.

Install it on the server and on every player's game. Combining happens on the player's client,
so a player without the DLL gets the vanilla combine. The mod doesn't change items, recipes,
loot, or progression.

## Building

Requires the .NET SDK and a 7 Days to Die v3.x installation:

```sh
./build.sh /path/to/7-days-to-die
```

The build writes `CombineUpgrades.dll` into this mod folder.
