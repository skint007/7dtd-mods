# Contested Ground design

The plan for the whole mod. README.md describes what ships today.

## Decisions

- **Our own NPCs.** No 0-SCore or NPC Core dependency. NPCs build on the game's
  `EntitySurvivor` and `EntityBandit` classes, which exist in the v3.x code but
  aren't used by any vanilla entity.
- **Multiplayer from day one.** Standing, territory, and faction state live on
  the server and sync to clients. Nothing important is decided on a client.
- **Traders become faction bases.** Each trader compound becomes a base with a
  quartermaster who trades with you based on your standing. Later, custom
  prefabs replace the fenced lots with fortified bases.
- **Distant wars are numbers.** Each base has a strength value, and neighbouring
  bases attack each other on a timer. Live NPC fights only happen near a player.
  Areas no player is near aren't loaded, and simulating them wastes CPU on things
  no one sees.
- **Blood moons stay in this mod.**
- **Settings live in Gears world settings.** They're per world, chosen on the New
  Game or Continue Game screen, and synced from the server to every client, so
  everyone plays by the same numbers. Without Gears, defaults apply. Options the
  game already has, like blood moon frequency, stay in its sandbox options.

## Factions

- No vanilla traders. Factions own areas of the map and run bases in them.
- Each area has roaming NPCs from the controlling faction, plus neutrals.
- Factions are allies or rivals. Changing standing with one also moves your
  standing with its allies and rivals.

### Standing

You gain or lose standing by:

- Completing quests for a faction.
- Attacking a faction's enemies.
- Quests: kill high-value NPCs, rescue NPCs held by an enemy faction.
- Holding out at a faction base during a blood moon.
- Trading rare special-zombie drops to a faction.

### Joining and territory

- You can join a faction and help it take more of the map.
- Bases change hands from player actions and from the numbers-based war.
- Ways to take a base:
  - Direct assault.
  - Quest route: gather intel and run assassinations to weaken it first.

## Blood moons

- Zombies are unchanged outside blood moons.
- Blood moons come every 3 to 10 days with smaller hordes (shipped as a preset).
- Every base has to defend itself. A badly defended base can fall to zombies and
  be open for anyone to take.
- Special zombies come out during blood moons and are drawn to faction bases.
- Rival factions might call a truce for the night or use the chaos to attack.

### Special zombies

| Zombie | What it does | Likely approach |
| --- | --- | --- |
| Tank | Huge and tough. Smashes walls and throws players. | Tuned demolisher-style entity, plus code for the throw |
| Jogger | Fast runner that chases you down. | Tuned existing zombie |
| Screamer | Calls in more zombies. | Vanilla |
| Spitter | Acid that damages base walls. | Start from the zombie cop's vomit attack |
| Snatcher | Grabs a player and drags them away. | New code, careful with multiplayer sync |

## Combat

- Headshots do more damage and body and limb hits do less (shipped, player
  attackers only, tunable in Gears). Faction NPCs will get the same effects.
- Arms count as `upperbody` with the chest in the game's hit tags, so weakening
  arm hits separately from the chest would need code.

## Build order

1. Blood moon preset, headshot damage, and Gears settings. **Done (0.1.0).**
2. Factions and standing on trader compounds: ally and rival chain, standing
   stored on the server, trading gated by standing, faction quests.
3. NPCs: faction and neutral NPCs on `EntitySurvivor`, roaming and fighting near
   players.
4. Territory: base strength, the numbers-based war, and taking bases by assault
   or through the quest route.
5. Special zombies and blood moon pressure on bases.
6. Custom fortified base prefabs.

## Later

- Voice lines generated with ElevenLabs, like Common Sense. For example, NPCs
  yell "Screamer!" or "Tank!" when they spot a special zombie.
- Hire NPCs and manage their loadouts (weapons and armor).

## Open questions

- Blood moon frequency: 3 to 10 days is the starting point. Tune after playtests.
- Should blood moon zombies still head for players, or mostly for bases? Vanilla
  hordes target players, so pulling them to bases needs code.
