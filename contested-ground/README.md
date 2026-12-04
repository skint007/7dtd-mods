# Contested Ground

Factions replace traders and fight over the map. You gain or lose standing with
them, join one, and help it take and hold territory. Blood moons are smaller and
come at random, and they hit faction bases as hard as they hit you.

This is an early version. It has the blood moon and damage changes so far. The
factions are planned in [DESIGN.md](DESIGN.md).

## What it does now

### Blood moons

New games default to the **Contested Ground** sandbox preset. It's vanilla
Adventurer difficulty with these changes:

| Option | Vanilla | Contested Ground |
| --- | --- | --- |
| Blood Moon Frequency | 7 days | 3 days |
| Blood Moon Range | 0 days | 7 days, so each blood moon lands 3 to 10 days after the last |
| Blood Moon Count | 8 per player | 6 per player |

You can still pick another preset or change any option on the new game screen.

### Headshots and body shots

When a player hits a living target:

- Headshots do 3x damage, up from vanilla's 2x.
- Chest, arm, and leg hits do 75% damage.

This covers guns, bows, melee, and PvP. Perks add on top, and the world's
Headshot Multiplier option still multiplies headshots.

## Settings

With [Gears](https://github.com/s7092910/Gears) 8 installed, these are world
settings. On the New Game or Continue Game screen, open the **Mods** tab, click
**Mods World Settings**, and pick **Contested Ground**. They aren't in Gears'
main menu list, which only has per-player settings. They're saved with the
world, and the server sends them to everyone who joins.

| Setting | Default | Range |
| --- | --- | --- |
| Headshot damage | 3x | 1x to 5x (vanilla 2x) |
| Body damage | 75% | 25% to 100% (vanilla 100%) |

On a dedicated server, Gears keeps them in `WorldModSettings.xml` in the save
folder. Without Gears, the defaults apply.

Blood moons stay in the game's own sandbox options, on the same New Game screen.

## Installation

1. Copy `contested-ground` into `<game>/Mods/`. For multiplayer, install it on
   the server and every client.
2. Restart the game or server.

Gears is optional. If you use it, install it everywhere too. A client without
it deals damage with the defaults instead of the server's settings.

Dedicated servers don't use presets. To get the same blood moons, set this in
`serverconfig.xml`:

```xml
<property name="SandboxCode" value="AAAJABJACJADJARFBNCBWDBXFBZB"/>
```

That's vanilla's default Adventurer code with `BWD` (frequency 3), `BXF` (range
7), and `BZB` (count 6) added. If your server already uses a custom code, add
those three to the end of it instead.

Uses a Harmony DLL, so EAC must be off.

## Building

```sh
./build.sh /path/to/7-days-to-die
```

This builds `Harmony/ContestedGround.csproj` and copies `ContestedGround.dll`
into the mod folder.

## Verification

Checked against the installed v3.x game files and decompiled code:

- `ItemActionAttack.Hit` tags each hit on a living target with `head`,
  `upperbody`, or `lowerbody` and passes the tag to the attacker's
  `DamageModifier` and `HeadshotDamageModifier`. The patch adds to the first
  effect group of `playerMale`, which is where vanilla sets both modifiers.
- Both effects read their values from `.`-prefixed cvars, which the game never
  syncs or saves. A Harmony prefix on `ItemActionAttack.Hit` writes them on the
  attacking player before each hit, on whichever machine runs the attack.
- Gears loads world settings on the server when it starts and sends them to
  each joining client, then calls `OnWorldSettingsLoaded` on both.
- The preset code uses the game's format: the version letter `A`, then three
  letters per option (a two-letter enum index and a one-letter value index). The
  enum indices and value lists match `SandboxOptionManager` in this build.

Not yet tested in-game.
