# Repair Power Generator

Adds a **Generator Repair Kit** that turns the dead generators sitting in Restore Power
POIs into real, wireable power sources.

Pure XML modlet - no Harmony, no DLL, so it works on dedicated servers with no client
install and survives EAC.

## How it works

121 vanilla POIs have a `questGeneratorSmall` or `questGeneratorLarge` baked into them for
the Restore Power quest. Outside of an active quest those blocks are completely inert
(`BlockQuestActivate` gates every interaction on `meta2 == 1`), so they just sit there
looking like scenery.

This mod hangs an `UpgradeBlock` off them pointing at a new `Class="Generator"` block that
reuses the same model. Walk up with a **claw hammer or nailgun** and a repair kit in your
inventory and hit it, exactly like upgrading a wood frame, and it converts into a working
generator you can open, fuel and run wires from.

| | Small | Large |
| --- | --- | --- |
| Kits consumed | 1 | 2 |
| Hits to convert | 8 | 16 |
| Max fuel | 1000 | 2000 |
| Output per engine | 100 W | 200 W |

Both take six engines and gas, and scale output with engine quality, same as a craftable
generator bank.

The stone axe is deliberately left out of the allowlist - you need at least a hammer.

## Getting the kit

Craft at a workbench from 15 forged iron, 15 mechanical parts, 20 electrical parts and 5
duct tape, once you've read the **Generator Repair Kit Schematic**. The schematic appears
in the earliest general schematic loot pool with three times the default item weight,
and has high weight in electrical-device loot. Search Mo Power crates and service trucks.
Traders can also stock it. Salvaging objects with a wrench does not drop the schematic.

Version 1.0.1 increases schematic availability. Replace the installed mod folder and restart
the game or server to apply it. Loot weights are relative, not guaranteed drop percentages;
containers must first select a loot group containing the schematic.

## Deliberate design choices

- **Not portable.** `BlockPowerSource` only offers pickup when
  `TileEntityPowerSource.IsPlayerPlaced` is true, and a block created by an upgrade isn't
  player-placed. The generator stays where the POI put it.
- **Damaged generators must be repaired first.** `ItemActionRepair` always takes the repair
  branch while `Block.CanRepair` (damage > 0) is true, so you can't shortcut a wrecked one.
- **Taking a Restore Power quest at that POI will reset it back to a dead generator.** That's
  the normal POI reset, not something this mod can avoid.

## Install

Copy this folder into `<game>/Mods/`.

## Status

Built for V2.x (b828) and checked against v3.4 (b10). Every patch target and referenced item,
block, loot group, and trader group exists in v3.4, and the upgrade, repair, and pickup code
the mod relies on works the same way. Tested in-game on v3.x.
