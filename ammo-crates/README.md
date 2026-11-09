# Ammo Crates

Vanilla lets you craft a box of ammo, but once you open it you can't pack it
back up. This mod adds a crate for every ammo that has a vanilla box. You pack
1000 loose rounds into a crate from the backpack crafting menu, and opening the
crate gives the 1000 back.

Covered ammo:

- 9mm, .44 Magnum, and 7.62mm in standard, HP, and AP
- Shotgun shells, AP slugs, and breaching slugs
- Stone, iron, steel, flaming, and exploding arrows and crossbow bolts
- Robotic turret ammo. Vanilla boxes of these already hold 1000, so the recipe
  packs straight into the vanilla box instead of a new crate.

Rockets, gas cans, and darts have no vanilla box and aren't covered.

Packing takes a second, needs no workbench or perk, and gives no crafting XP.
Crates use the same icon as the vanilla box for that ammo. They sell for the
same price per round as the vanilla box, so packing doesn't change what your
ammo is worth. When you open a crate, the rounds fill normal stacks and anything
that doesn't fit drops at your feet.

Only loose rounds pack into a crate. Open vanilla boxes first if you want to
crate them.

Pure XML modlet. No build step or EAC changes required.

## Installation

1. Copy `ammo-crates` into `<game>/Mods/`. For multiplayer, install on the server.
2. Restart the game or server.

Before removing the mod, open any crates you want to keep. Vanilla doesn't know
the crate items, so they disappear without it.

## Verification

Checked the patches against the installed vanilla v3.x config. Every crate's
parent box and every ingredient exists, and the game splits a 1000-round stack
into normal stacks when it opens a bundle. In-game testing is still needed.
Crate names are only in English.
