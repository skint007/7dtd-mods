# Lever Action .44

Makes the vanilla lever action rifle use .44 Magnum ammo instead of 7.62mm.
Supports standard, HP, and AP rounds. The lever action quest reward bundle also
supplies .44 ammo.

The rifle keeps its Dead Eye progression, crafting recipe, attachments, magazine
size, reload speed, and rifle damage modifiers. It uses the vanilla .44 ammo's
damage values, so damage differs from the original 7.62mm rifle. AP rounds retain
their armor reduction and penetration. The mod does not add handgun perk tags.

Pure XML modlet. No build step or EAC changes required.

## Installation

1. Unload any existing lever action rifles before installing or removing the mod.
2. Copy `lever-action-44` into `<game>/Mods/`. For multiplayer, install on the server.
3. Disable other mods that change the lever action rifle, including `LeverActionRifle.44`.
4. Restart the game or server.

## Verification

Validated the XML patch against the installed vanilla v3.x configuration.
In-game testing is still needed. Check that the rifle loads and fires each .44
variant, rejects 7.62mm, and that its quest reward bundle supplies .44 ammo.
