# Contested Ground design

The plan for the whole mod and how it's built. README.md describes what players see.

## Decisions

- **Our own NPCs.** No 0-SCore or NPC Core dependency. NPCs are `EntityCgNpc`, a
  subclass of the game's `EntitySurvivor`, with the task-based AI zombies use and our
  own tasks: faction-aware targeting (`EAICgFactionTarget`), shooting at any height
  (`EAICgShoot`), and walking a post (`EAICgPatrol`). Vanilla bandits
  (`EntityBandit`) are unfinished zombie code that kills itself on a timer, and the
  commented-out vanilla survivor template doesn't load in v3.4.
- **NPC bodies are the player character system.** The trader models only have idle
  animations, so NPCs built on them slid around. `EModelCgNpc` builds an SDCS body,
  the system remote players use, with their third-person animation controller. Each
  NPC gets a vanilla character preset for a face and wears its faction's armor sets,
  so sides are told apart by outfit. The look is picked from the entity id, so every
  machine builds the same NPC without syncing anything.
- **Multiplayer from day one.** The server owns bases, standing, membership, and
  contracts. Standing and contracts live in player cvars, which the server sets and
  the game saves with the player and sends to clients.
- **Trader compounds become faction bases.** The trader becomes the faction's
  quartermaster. Bases get concrete walls the first time a player comes near.
  Hand-built fortified prefabs can replace the walls later.
- **Distant wars are numbers.** Bases far from players fight as strength values on a
  timer. Bases near players are live: guards, raids, and specials are real entities.
- **Blood moons stay in this mod.** Timing is a sandbox preset, the base pressure is
  code.
- **Settings live in Gears world settings.** They're per world and synced from the
  server, so everyone plays by the same numbers. Without Gears, defaults apply.
  Options the game already has, like blood moon timing, stay in its sandbox options.
- **Contracts instead of custom vanilla quests.** Vanilla quests run on the client,
  which would let a client grant itself anything. Contracts run on the server, store
  their state in player cvars, and spawn their officer or prisoner only when the
  player gets close. Vanilla trader quests still earn standing; the client reports
  completion and the server trusts it, as vanilla does for quest rewards.
- **Base damage is strength, not blocks.** Vanilla makes trader compounds
  indestructible, and players are teleported out after closing. We keep the
  protection (no griefing the quartermaster), let players stay during blood moons,
  and track damage as base strength. The walls we add sit outside the protection, so
  they can be breached.

## Factions

| Faction | NPC faction (npc.xml) | Armor sets | Allies | Rivals |
| --- | --- | --- | --- | --- |
| Whiteriver | whiteriver | Commando, Ranger, Assassin | Free Traders | Duke, Bandits |
| The Duke | duke | Enforcer, Biker | | Whiteriver, Free Traders, Bandits |
| Free Traders | trader | Farmer, Lumberjack, Nerd | Whiteriver | Duke, Bandits |
| Bandits | bandits | Raider, Scavenger, Nomad, Rogue | | everyone |
| (neutral wanderers) | none | Preacher, Miner, Athletic | | |

Prisoners wear Primitive rags. Officers always wear the helmet; others half the time.

Defined in `Harmony/Factions.cs`. NPC entity classes are `cgNpc_[faction]_[role]`
with roles melee, ranged, officer, and captive; the code reads the faction and role
from the class name.

Bases are assigned by growing each faction's region from a spread-out seed base, one
base per faction per turn, so regions are contiguous and counts differ by at most
one.

## How it's built

| Part | Files | Runs on |
| --- | --- | --- |
| Territory model, war tick, blood moon losses | Territory.cs, TerritoryStore.cs, FactionServer.cs | Server |
| Standing, membership | Standing.cs, Factions.cs | Server (cvars read everywhere) |
| NPCs and their AI | NpcEntity.cs, Npcs.cs | Server |
| NPC bodies and outfits | NpcModel.cs, NpcLooks.cs | Everywhere, same result |
| Guards, patrols, raids, hunts | NpcSpawner.cs | Server |
| Kills to standing and strength | KillRewards.cs | Server |
| Claiming fallen bases | Claims.cs | Server |
| Contracts | Contracts.cs | Server, markers on clients |
| Quartermaster gating | Traders.cs | Server |
| Prices, quest completion, dialog | Traders.cs, Requests.cs | Client, asks server |
| Base list and markers | ClientTerritory.cs, BaseMarkers.cs | Server sends, clients draw |
| Faction screen, HUD | FactionUi.cs, Config/XUi_* | Client |
| Blood moon tracking | BloodMoon.cs | Server |
| Special zombies | SpecialZombies.cs, Config/entityclasses.xml | Server |
| Snatcher drag | SnatchDrag.cs | The snatched player's client |
| Walls | Fortifications.cs | Server |
| Headshot damage | CombatDamage.cs | Wherever the attack runs |
| Settings | ContestedGroundGears.cs, ModSettings.xml | Everywhere |
| Commands, self test | Commands.cs, SelfTest.cs | Server |

## Known limits

- **Untested AI.** A dedicated server with nobody connected never builds terrain
  collision, so NPCs there can't move and their AI doesn't run. NPC combat, patrols,
  animations, and the zombie/NPC fights were checked against the game code but not
  in-game. `cg npcs` shows what each NPC is doing, for testing in a real game.
- **NPC armor protects them.** NPCs wear real armor, so it reduces the damage they
  take. Headshots still hit hard.
- **Trust in clients.** Quest completions and sample turn-ins are reported by the
  client, like vanilla quest rewards.
- **Spitters and walls.** Spitter acid damages player-built walls but not faction
  compounds (protected). At bases, specials drain strength instead.
- **Arms vs chest.** The game tags arm hits as upper body with the chest, so body
  damage can't treat arms separately without more code.

## Later

- **Voice lines** generated with ElevenLabs, like Common Sense: NPCs yell "Tank!",
  "Screamer!", "Spitter!" when they spot a special. Needs an ElevenLabs key and the
  recorded lines; the trigger point is `EAICgFactionTarget` picking a special as its
  target.
- **Hiring NPCs** and managing their loadouts (weapons and armor). Vanilla has no
  follower system for human NPCs; the drone's owner/follow/stay pattern
  (`EntityDrone`) is the model to copy. NPC armor already comes from their equipment,
  so a hired NPC's loadout would show on its body; it would need syncing, since
  today every machine works the outfit out from the entity id.
- **Fortified base prefabs** built in the prefab editor, to replace the generated
  walls.

## Open questions

- Blood moon frequency: 3 to 10 days is the starting point. Tune after playtests.
- War pace, raid size, guard counts, and standing amounts all need playtesting.
