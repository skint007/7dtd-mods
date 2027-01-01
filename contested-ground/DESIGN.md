# Contested Ground design

The plan for the whole mod and how it's built. README.md describes what players see.

## Decisions

- **Our own NPCs.** No 0-SCore or NPC Core dependency. NPCs are `EntityCgNpc`, a
  subclass of the game's `EntitySurvivor`, with the task-based AI zombies use and our
  own tasks: faction-aware targeting (`EAICgFactionTarget`), shooting at any height
  (`EAICgShoot`), and walking a post (`EAICgPatrol`). Vanilla bandits
  (`EntityBandit`) are unfinished zombie code that kills itself on a timer, and the
  commented-out vanilla survivor template doesn't load in v3.4.
- **NPCs see the way zombies do.** How far an NPC sees is its class's `SightRange`
  (60 m, as far as `EAICgFactionTarget` looks; sentries 65 m), and players also have to
  pass vanilla's light check (`CanSeeStealth`), so shadow and night hide them until
  closer. `EntityCgNpc.GetSeeDistance` does what `EntityAlive`'s does: the inherited
  `EntityNPC` one returns a fixed 80 m and never sets `sightRange`, the number the light
  check divides by. Left at 0 (as it was until #130), every player failed the check,
  so NPCs never spotted a player and only fought back once hit. Turned bodies inherit it.
- **NPCs bandage themselves, a few times.** An NPC below 70% health that has had no
  target and taken no damage for 20 seconds kneels, takes a bandage in hand, plays the
  player body's use animation and the bandage sound twice, and gets 30% of its health back
  (`EAICgBandage`, `NpcHands`). Each carries 3 and never gets more, so hit and run still wears a
  base's guards down, but one skirmish doesn't leave a guard hurt for good. A hit or a
  target stops it, and the bandage isn't used up. Prisoners and quartermasters don't
  bandage. The numbers are Gears world settings. It runs on the server, and clients
  see it through vanilla's own sync of the held item, animator, sound and health.
  The task sits ahead of `EAICgPatrol` and `EAICgWatch` in each task list, since a
  task only cuts in on ones listed after it. Bandaging other NPCs waits for picking
  up downed allies (#100), the same kind of ally care.
- **NPC bodies are the player character system.** The trader models only have idle
  animations, so NPCs built on them slid around. `EModelCgNpc` builds an SDCS body,
  the system remote players use, with their third-person animation controller. Each
  NPC gets a vanilla character preset for a face and wears its faction's uniform,
  so sides are told apart by outfit. The look is picked from the entity id, so every
  machine builds the same NPC without syncing anything.
- **Multiplayer from day one.** The server owns bases, standing, membership, and
  contracts. It keeps standing, membership, and contracts per player, keyed by their
  persistent id, in `ContestedGround.xml` (`PlayerStore.cs`), and copies them to player
  cvars only so clients can show them, sending them again on every spawn. Vanilla lets
  clients change their cvars and saves remote players from what the client sends, so
  server code never reads those cvars, and cvar changes from clients to them are
  dropped. Saves from before this import each player's cvars once, the first time
  they're seen.
- **Bases are hand-built forts.** Six POIs ship in `Prefabs/POIs/cg_base_*`, and
  world generation places them (`Config/rwgmixer.xml` sets the counts). On a new
  save every placed copy becomes a base (`BasePrefabs.cs` lists them with their
  sentry posts). Worlds without them, such as Navezgane, have no bases. Traders
  are neutral and vanilla again, except they stay open all day. Each base has its own quartermaster NPC who talks
  faction business; the first version turned trader compounds into bases with
  generated concrete walls.
- **Distant wars are numbers.** Bases far from players fight as strength values on a
  timer. Bases near players are live: guards, raids, and specials are real entities.
- **Blood moons stay in this mod.** Timing is a sandbox preset, the base pressure is
  code.
- **Settings live in Gears world settings.** They're per world and synced from the
  server, so everyone plays by the same numbers. Without Gears, defaults apply.
  Options the game already has, like blood moon timing, enemy health bars, and damage
  numbers, stay in its sandbox options.
- **Contracts instead of custom vanilla quests.** Vanilla quests run on the client,
  which would let a client grant itself anything. Contracts run on the server, keep
  their state there, and spawn their officer or prisoner only when the
  player gets close.
- **Contracts show as display-only vanilla quests.** The server builds what the
  holder should see, a `ContractView` (description, reward, objectives, waypoint,
  and the person to mark), from the contract's live state every update, and sends
  it when it changes (`ContractSync`). The client puts it in the journal as a
  quest of class `cg_contract_<type>` (`Config/quests.xml`) whose objectives
  (`ObjectiveCgStep`) only display the server's steps: they have no hooks, the
  client never completes them, the quest has no rewards of its own, can't be
  shared, and isn't saved with the character. The server's end message closes it
  with vanilla's completed or failed popup, or removes it with an abandoned or
  called-off one, and the journal's remove button asks the server to abandon.
  This beat our own tracker and journal tab: vanilla's journal, HUD tracker,
  Track button, waypoint styling and popups come for free and look right, and
  nothing in them can pay out. A new contract type is one class in
  ContractKinds.cs (StoryContracts.cs for story work) with its pay, wording,
  progress, journal steps and payout, plus its quest class.
- **Kills win nobody over by themselves.** A kill costs the usual standing with the
  victim's faction, but its rivals give 1 a kill, up to 10 a game day each
  (`PlayerRecord.KillGain`, saved). At half the loss, as other changes spread, one
  raid on a full-strength base took a player from 0 to 100 with every rival.
- **A raid contract's squad waits for the player.** It's a raid group of
  `NpcSpawner` (`GatherSquad`, `SetOff`), not the contract's own NPCs, so it shares
  the war raids' AI, clean-up and capture rules. It gathers 75 to 95 m out from the
  gate, past the 65 m sentries see, and has no post until it attacks, so it stands
  still and then goes at once. The game only moves NPCs within about 80 m of a
  player, so if the fight starts with the squad further than 65 m from the holder,
  it's swapped for one on unseen ground near them. One squad serves everyone with the same contract
  (giver and base), and lasts while any of them holds it, with no time limit. The
  holder's kills count for the giver (`Contracts.RaidGiver`), as contract damage
  does. Unlike an assassination or rescue, guards keep refilling: dead guards are
  what brings the base to 0, and a garrison that stopped refilling couldn't.
- **A regular contract and a story contract at once.** Each player has two contract
  slots (`ContractSlot`): the regular one and the story one, kept side by side in
  their `PlayerRecord` and saved. Everything that tracks a contract (its NPCs,
  placed blocks, journal entry, markers and sync) is keyed by player and slot, so
  the two run independently, each with its own journal quest and popups. Story
  contracts (`StoryContracts.cs`) are offered to members and Friendly players, can
  be dropped or failed at no cost, and taken again. A player faction gets its first
  one, the scientist rescue, from its own quartermaster: it needs a base for that,
  and has nowhere to keep a scientist without one anyway. That rescue targets the
  nearest rival base at any distance; since a player faction's only rivals are the
  Bandits, with no Bandit base left it targets a fallen base, else any base the
  faction and its allies don't hold. Anyone not on the giver's side guards a
  prisoner. The quartermaster's
  window lists held contracts first, then story offers, then regular ones, ten rows
  a page.
- **Freed people walk away.** A freed prisoner isn't despawned when the rescue
  pays (#123). `Escorts.cs` walks them out with their rescuer until they're clear
  of the base, then toward the nearest base of their own side, and they go once
  `NpcSpawner.Withdraws` says nobody can see them and they're out of any fight, as
  old quartermasters do. Captives walk with the `CgFollow` AI task, which does
  nothing until `Escorts` gives them someone to follow or somewhere to go. A story
  contract's researcher follows the holder the same way, takes a free passenger
  seat in the car the holder drives (`StartAttachToEntity`, synced by vanilla), and
  gets out when the holder does. Where they were last seen is saved, so a holder
  who left them behind, or left the game, finds them there again.
- **Contracts that end while you're away still say so.** A contract ended while its
  holder was offline or loading in (a disbanded giver, a save that no longer has
  the giver) is remembered in their record (`EndedAway`, saved) and told once
  they're in the world: the journal's popup from the quest class, and the reason in
  chat (#128). Contract updates wait for a player to finish spawning, so nothing
  ends where they can't see it.
- **Contract targets are marked only while you can see them.** The officer,
  prisoner, or anyone a contract is about gets a compass marker once spawned,
  and an icon over their head (kill, rescue, or escort) only while the holder has
  a clear line of sight: the test vanilla AI uses to see someone, from the
  player's eyes to the person's head or chest, which glass doesn't block. Through
  walls would make an assassination too easy. There's no map marker for the
  person, and the contract's on-screen waypoint drops to the map once they've
  spawned, so nothing on screen points through walls. Only the holder sees them;
  the party doesn't.
- **Bandit jobs are the way back from Hostile with the Bandits.** Players start at -60
  with them, and every other standing source is closed at Hostile. Bandit dead drops
  at traders and job notes hand out Bandit jobs at any rank (`BanditJobs.cs`): rob a
  rival base's supply chest, wreck a generator the server places near its
  quartermaster, or spring a Bandit prisoner (the Rescue contract with the Bandits as
  giver). Targets are the two rival bases nearest the player, leaving out the
  player's own faction's. They're ordinary contracts in every other way: one at a
  time, the same window, markers, abandon and fail costs, and `Standing.Change`
  spreading the gain to everyone they fight as a loss. The Bandit quartermaster
  offers them as well, from Neutral like any contract. A robbery puts a worthless
  strongbox in the target chest whenever it's empty, since nobody may have stocked
  it, and lets the robber open that one chest while standing at it; it counts what
  they take out against what the chest held when the job and their open both began. A sabotage job only counts the generator going while its holder is near
  the base; one wrecked meanwhile is put back. Dead drops and notes need no base, so
  they keep working while the Bandits are broken, and as with any broken giver,
  dropping or failing the job then costs nothing.
- **Dead drops are placed by the server, not built into the trader prefabs.**
  Editing the vanilla trader POIs would mean shipping copies of them, which clash
  with other mods and miss every compound generated before the mod (pregenerated
  maps and Navezgane included), and `rwgmixer.xml` places POIs, not a block beside
  another POI. Every world has `TraderAreas` (the trader prefabs' bounds), so when a
  player comes within 150 m of a loaded compound, `DeadDrops` looks for a dead drop in
  it and places one if there's none: on open ground (terrain or a full block, nothing
  above it) at the yard's level, with a clear cell all round and no door or stairs
  within 3 blocks, as close to the middle of the compound as that allows, which is
  next to the trader's building. The world save keeps it, and the trader's
  protection keeps players from breaking it; a compound is looked at again every 10
  minutes in case one was lost. Checked on all five vanilla traders.
- **Ground zero is placed by the server, on every world.** rwgmixer `min_count`
  only makes world generation prefer a prefab, and pregenerated maps and Navezgane
  never run it. So `cg_groundzero` has no `Tags` (world generation skips it), and
  when the faction server starts on a world without one, `StoryPois` picks a spot
  from the world's height and road/water maps, which exist before any chunk does:
  the lot and a 4-block border within the prefab's terrain layers of flat (8 for
  ground zero, which has 8 under its floor), no road or water, 60 blocks from any
  other POI, 300 from a trader and 800 from a spawn point (25, 150 and 400 if
  nothing fits), every chunk of the lot never generated or saved. It adds the
  prefab to the world's decorator the way world generation's `prefabs.xml` does,
  and the game stamps it as players bring those chunks in. Spots are seeded by the
  world and save names, so a test is repeatable; a last pass allows twice the rise
  and closer neighbours, and a world explored so far that no lot is left untouched
  gets none (each start tries again). What it placed is saved in
  `ContestedGroundStoryPois.xml` (written to a temporary file and moved into place)
  and added back to the decorator as soon as the world's chunk provider has started
  (after any terrain cache rebuild, which reads the map's own prefabs and is shared by
  every save), before any chunk is made, so chunks made later still get it. Notes,
  logs and objective items are added on a container's first opening if Loot
  Abundance rounded them away. The three smaller kinds come from world
  generation (two to four each on a 6k map), and the server places one of any kind a
  world has none of, the same way. Checked on Navezgane and a new generated world.
- **Story POIs have no quest tags.** Quartermasters send players there through
  story contracts; vanilla traders never do. A contract checks the objective block
  (`StoryPois.Nearest(kind, pos)`, `.Objective`) and the item in it
  (`StoryPois.DataItem(kind)`; the strain is `StoryPois.StrainItem`).
  `StoryPois.Restock(poi)` puts the item back when players took it and loot doesn't
  respawn, so the last strain can't be lost.
- **A faction with no bases is broken, not deleted.** It stays in `Factions.All` with
  its members and standing, sends no new NPCs, and its raids and hunts end
  (`NpcSpawner`). Its NPCs in a fight (a living attack or revenge target within 80 m;
  a called-off hunter that had closed in on its quarry counts too) keep their side until 20 s after it ends, then despawn out of
  sight like the rest, so nobody switches sides in front of a player. Broken is
  worked out from the bases (`Territory.IsBroken`), so saves store nothing new;
  `FactionServer` announces the change both ways. It comes back by a member's claim
  or a war tick retaking a fallen, unwatched base (chance `RaidChance * RegroupShare`).
  It never takes a base through `Territory.AddStrength` (stragglers' or members'
  kills, contracts), and only factions broken before a war tick regroup in it, so
  losing the last base is always announced first. Leaving it is free, and its
  contracts still pay.
- **Player factions are spare slots.** The faction table has three player faction
  slots (`player1` to `player3`) beside the four NPC factions, each shipped with its
  NPC classes, quartermaster info, map marker, uniform (Biker, Ranger, Nomad) and
  color. A slot is inactive until a player founds it at a trader (`PlayerFactions.cs`),
  and inactive slots are left out of everything: lists, the war, and relations
  (`IsRivalOf` and `IsAllyOf` need both sides active). The table never changes size,
  so faction indexes stay good in cvars and packets. The server saves founded slots
  (id and name) in `ContestedGround.xml` and sends them to clients before the bases.
  A new faction starts broken, gets its first base by a member's claim and never by
  a war tick regroup, and fights the Bandits. It disbands when no player record,
  online or not, names it as their faction: its bases fall, its contracts end, and
  standing, credit, and donation lots for it are forgotten so a later faction in the
  slot inherits nothing. The dukes come out of the player's inventory on their own
  game; a founding the server refuses keeps the payment as credit for the next try
  (`cgFoundCredit`), since handing dukes back would let a modified client make them.
- **Base damage is strength, not blocks.** Fights at a base change its strength.
  Anyone can damage its blocks, so walls can be breached, but nobody can build,
  upgrade, pick up, or claim land there. Its faction and their friends can repair
  it (`BaseRules.cs`). The server checks the block changes clients send, since
  vanilla trusts them. In a compound a block may only become air, its own
  downgrade, or itself with a new state, because that's all a game client sends
  there. A refused change is put back on the sender's screen with a reset that
  names the change it answers, and the client drops a reset that's older than its
  latest change to that cell, so lag can't leave a stale cell behind.
- **Supply chests put forts back as built.** Each owned base gets a server-placed
  chest beside its quartermaster (`SupplyChest.cs`). Repairs read the base's
  prefab on the server, turned like the placement, and restore only cells holding
  air, the prefab's block, or one it breaks down into, at hammer cost
  (`BaseRepair.cs`). Single-cell blocks that would hang off others, or stand on the
  ground beside one that hangs, go in as a set in a pass of their own, only once
  the game's pending fall checks near the base are done. The repair runs the game's
  own stability code over the set without touching the world: the stabilities
  placing leaves (`ChannelCalculator.BlockPlacedAt`, block by block) and the fall
  check the game then runs from each new block
  (`StabilityCalculator.CalcPhysicsStabilityToFall`, 20 rings). The set goes in only
  if none of them falls or is left at stability 0. So two blocks that only hold
  together go in together. One over a block held at full stability that isn't
  grounded (a flotation block) is never put in. The chest's position is saved
  with the base. Only the player holding a chest open may change its contents,
  since vanilla accepts any client's tile entity update.
- **Base cooks feed their faction's members (#115, decided 2026-12-22).** Every owned base has a cook
  (`NpcRole.Cook`, `Kitchen.cs`), posted by `NpcSpawner` like the quartermaster: replaced once a fight is over,
  walking out with the quartermaster when the base changes hands. Every owned base gets one, NPC factions' and
  player factions' alike, members or not: that's simplest, and the cook only matters to members, the only ones
  who can open the pantry. A fort names its cook's spot in its kitchen and the pantry's cell beside it
  (`BasePrefab.Cook`, `.Pantry`, prefab-local and turned like the desk; the watch post has no kitchen, so its cook
  stands behind the shop counter's far end); a fort that names none gets a spot near the desk on the same floor,
  three or more cells out, along a wall or a counter. The pantry is a server-placed chest (`cgPantry`) that works
  like the supply chest: both are `BlockCgBaseChest`s, placed, found again and saved by `BaseChests`, which also
  holds the rule that the server owns them and only the player holding one open may change it. A chest goes on
  free floor that isn't beside a door, the quartermaster's or the cook's cell, or (for the pantry, when the fort's
  own cell is taken by something else) a cell that would cut a way through. Only members of the base's faction may
  open the pantry (`Kitchen.Refusal`), and the food in it is nobody's: no donations, no standing.
  - **What they cook:** every recipe in the game's own recipe data whose output is tagged food or drinks, with
    ingredients (`Kitchen.Dishes`, read from `CraftingManager` at load, so other mods' recipes count), using the
    recipe's ingredient counts with no perks. No workstation, fuel or tool.
  - **Speed:** one dish a real minute of the world clock (400 ticks at the default 60-minute day: 24000 ticks over
    the day length in minutes). The clock is saved with the base, so time away counts: the next time the base is
    live and its cook is there, they catch up, at most 60 dishes at once. Time with nothing to make, or the pantry
    full, isn't banked. While someone has the pantry open (or just closed it) the cook waits, as repairs do.
  - **Which dish:** of those the pantry has the makings and room for, not on the never list and held fewer than the
    keep number of, a liked one first; then the one the pantry holds fewest of, then the one made longest ago. So
    without preferences the cook rotates rather than turning every ingredient into one dish.
  - **Preferences fit the talk system:** a cook's talk (`NpcTalk`) has a "kitchen" topic, "What's cooking?", which
    the server writes (`Kitchen.Report`). Members get options under it (`DialogRequirementCgCook`): keep 5, 10, 20
    or 40 of each, make first or never make the dish in their hand, or forget all that, sent as `RequestType.Cook`
    and answered in the same statement. They're saved on the base with the clock (`KitchenState`) and belong to the
    faction holding it: a new owner starts with a new cook who knows none of it.
  - **Staff keep to their floor:** quartermasters, scientists and cooks never jump (`EntityCgNpc.Jumping`), their
    strolls never pick a cell a counter, stove or crate stands in (`Npcs.Clear`: the game's face test lets those
    by), and a walk back to their spot only counts once they're on its floor. A cook sent into the counter beside his
    stove climbed onto it, and the game's stuck check jumped others onto cabinets, where every walk back counted
    as there.
- **Donations earn standing when used, per material.** Credit on deposit could be
  farmed by taking items back out or breaking the chest and giving them again, so
  donors are paid only when repairs consume their items (`Donations.cs`). What a
  player puts in or takes out is measured as the change in the chest's item
  counts across their open, each update the server accepts from them, and their
  close. Each deposit is a lot on the player's record (chest, faction, item,
  count, order). A repair that uses N of an item takes them from that item's lots,
  oldest first, and credits trader value (`EconomicValue / EconomicBundleSize`)
  with the base's owner; lots given to another faction than the one holding the
  base when they're used are used without credit. Taking out comes off the player's own newest lots first, then
  everyone's newest, so the lots never add up to more than the chest holds; a
  repair trims them the same way before paying. What a player takes past their
  own lots they owe back (`Taken`, keeping each lot's donor, faction and order):
  their next deposits of that item, in any chest, repay it first, giving the lots
  back to their donors in the chest the items went into, so moving someone else's
  donation out and back in, here or at another base, neither makes it theirs nor
  costs the donor. A broken chest drops its lots; what was taken from it earlier
  is still owed. The cap is
  on the direct award; allies and rivals move by their usual share.
  Credit is kept in dukes, to the fraction, and paid as 1 standing per 250 up to
  10 a game day per faction, through the usual standing change. The rest, and
  what offline donors earn, waits on the record in `ContestedGround.xml` and is
  paid on a later repair pass once allowed.
- **Downed instead of killed.** A killing blow that isn't a headshot leaves a player
  or faction NPC down at 1 health (`Downed.cs`). The rule is one patch on
  `EntityAlive.ProcessDamageResponseLocal`, which every machine that applies a hit
  runs: the server for NPCs, a player's own game for its player, and each client's
  copy of what it sees hit. So every copy turns the same blow into a downing one and
  none shows a death the server didn't have. Someone down is ignored by AI
  (a patch on `IsIgnoredByAI`, and whatever targeted them drops them), dies to any
  hit from a player or NPC after the first 1.5 seconds (a blow already on its way
  doesn't count; zombies' and animals' hits do nothing), and shrugs off bleeding,
  falls and hunger. Whether a downed player is
  finished off is the server's call: their own game waits to be told, since a blow
  the server sent before it knew they were down would otherwise kill them on their
  game and not on the server. The server keeps who is down,
  the bleed-out timers, and pick-ups, and sends clients the list every 2 seconds and
  on each change, with who is picking someone up. The downed player's
  own game keeps them crouched and stops their weapons. Everyone else sees a downed
  body, NPC or player, in `DownedPose`: the player animator's clip of getting up off
  your back, held near its start, with the free hand put on the belly and the body
  tilted to the ground afterwards. It was a ragdoll before, which looked dead.
  Getting up lets the clip run on, and the server gives an NPC no AI until it's on
  its feet. Picking someone up shows as bandaging: an NPC through `NpcHands`, as when it
  bandages itself; a player through `PlayerHands`, which holds a bandage in the
  hand's transient mode (vanilla's for items used from the backpack), so the toolbelt
  is never touched. Their game only does so once the server's list has them helping. A player's health belongs
  to their game, so the server tells it when they're picked up or bled out, and it
  says when it took a downing blow the server didn't see (falls, bleeding, or lower
  health than the server's copy had). NPCs pick people up with their own AI task
  (`EAICgRevive`), added in code so every NPC class has it. The kill counts when
  they die and is paid to whoever downed them (`Downed.CreditFor` in
  `KillRewards`), so picking someone up and downing them again earns nothing. Zombies
  leave the downed alone so that playing alone, a first aid kit can still save you.
- **The dead rise as the turned.** A faction NPC that dies of anything but a
  headshot, and a player who bleeds out or is finished off while down, gets up 5 to
  10 seconds later as a turned body (`Turning.cs`, `EntityCgTurned`). It's an NPC
  body like the living ones, not a vanilla zombie, so it keeps the dead one's look:
  an NPC's face and uniform, or a player's own profile and the armor they died in.
  The server picks the look and sends it to every client before the body spawns
  (with a reserved entity id), since the body is built when it arrives; a client
  joining later gets every live body's look. It moves like a zombie, with one of
  their six walks picked by entity id (`TurnedBody`): zombie clips are humanoid and
  the player's skeleton is generic, so a human avatar is built for it once from the
  game's own rig prefab, and the body gets the zombies' animator and their controller
  (`AvatarCgTurnedController`). It still moves by code and not by root motion, as a
  dedicated server animates nothing, so the walk is matched to the measured speed. It
  is slower than the living, and claws with bare hands. It targets every living player and NPC, NPCs
  of every faction fight it, and zombies ignore it (`EAITarget.check` postfix, and
  the zombie entity flag stops their stray hits); turrets and motion sensors treat
  it as a zombie. Its armor is only its look (no damage reduction or other
  bonuses), it's never saved with the chunk, it can't finish off the downed, and it
  isn't covered by faction spawn grace. Scientists don't rise. A player's pack: vanilla's death
  backpack reaches the server as an entity to spawn; the server takes its items for
  the body and removes it, and drops them as the player's backpack when the body
  dies. Those bodies are saved in `ContestedGround.xml` with their look and pack,
  and come back when a player is near. `Turning.Enabled` is the switch the cure
  flips (`Turning.SetEnabled`): saved as `turning="false"` on the save's root, sent
  to clients with the downed list, and with it off nobody goes down or rises.
- **NPC personalities ride on their voices.** Every voice line is an ElevenLabs clip
  per voice, so recording each personality in all six voices would multiply the cost.
  Each voice carries two of the six personalities and each personality one male and
  one female voice; an NPC gets its voice from its entity id, then one of that voice's
  two personalities. Personality lines are recorded only in those two voices; lines
  everyone can say (roles, factions, news, the story, talking to each other) are in
  all six. The news comes from `NpcNews`, which compares the territory with how it was
  a few seconds earlier, so the war code doesn't report to it and nothing is saved. From
  the distant war only changes of owner count, since its raids cost the attacker
  strength as well as the target.
- **Talk is written by the server.** Talking to an NPC asks the server, which checks
  they'll talk and fills the cgTalk dialog's statements from templates and what it
  knows: the territory, `NpcNews`, the blood moon day, and the NPC's personality and
  entity id. The client only shows it. The game's dialog window finds its dialog
  through the NPC's `npcID`, which only quartermasters have from their entity class,
  so the talk lends the NPC the `cgTalk` npc.xml entry for the moment the window
  opens. Story lore and hints don't depend on the story code; they say what the
  Story section decides and point at the kind of places to look, not at given POIs.
- **No zombie spawns in bases.** Biome and wandering horde spawns treat a base like
  a bedroll's dead zone. Blood moon hordes stay vanilla.
- **A salvage car's report is a window.** "Look it over" opens it on the car
  (`CarReportUi.cs`). It reads the car's tile entity as the client has it, which
  is what the server last sent: the server ignores car state a client sends. Its
  buttons don't have their own code path. Each one runs the car's radial command
  through `Block.OnBlockActivated`, and only when the menu would offer it, so
  the checks, the timer and the request to the server are the same as from the
  menu. The game's timer is a modal window and closes the report, so the
  server's answer to a button opens it again: every car request carries a
  ticket that the answer echoes, and the report waits for its own job's. The car shows as its icon, a paint
  swatch and a line of words; a live 3D view would need a render camera for one
  window.

## Factions

| Faction | NPC faction (npc.xml) | Uniform (armor set) | Allies | Rivals |
| --- | --- | --- | --- | --- |
| Whiteriver | whiteriver | Commando | Free Traders | Duke, Bandits |
| The Duke | duke | Enforcer | | Whiteriver, Free Traders, Bandits |
| Free Traders | trader | Lumberjack | Whiteriver | Duke, Bandits |
| Bandits | bandits | Raider | | everyone |
| Player factions (3 slots) | none | Biker, Ranger, Nomad | | Bandits |
| (neutral wanderers) | none | Preacher, Miner, Athletic (mixed) | | |

Prisoners wear Primitive rags. Officers always wear the helmet; others half the time.

Defined in `Harmony/Factions.cs`. NPC entity classes are `cgNpc_[faction]_[role]`
with roles melee, ranged, officer, captive, sentry, and quartermaster; the code reads the faction and role
from the class name.

Each fort has a tier (`BasePrefab.Tier`): the roadside watch post 1, farmstead 2, truck stop 3,
radio relay station 4, rail yard 5, the Duke's casino 5, Whiteriver's relief station 5, the Free Traders' mill
market 5, the Bandits' salvage yard 5. Bases are assigned by growing each faction's region from
a seed base, one base per faction per turn (in a shuffled order), so regions are contiguous and counts
differ by at most one. A fort built for one faction (`BasePrefab.Seat`: the casino is the Duke's, the relief
station Whiteriver's, the mill market the Free Traders', the salvage yard the Bandits') is that faction's seed when the world has one. The other seeds are each faction's tier 5 base when the world has
enough, else the highest tier left, spread out. A base's guards are its tier plus 1
per 25 strength. The tier comes from the prefab, so saves don't store it.

Sentries walk a round per fort (`BasePrefab` routes: prefab-local points through
the stairs and corners, turned like the posts), stopping at each tower to look
around (`EAICgWatch`). Rounds were worked out from the .tts files and checked on a
server with `cg posts`, which prints what's under, at and above every point.

A fort can name its quartermaster's desk (`BasePrefab.Desk`, prefab-local feet, turned like the posts): the
watch post's is behind the shop counter. Without one the quartermaster stands on the ground-floor spot nearest
the middle. The supply chest goes on the nearest free floor to the desk and the scientist at least 3 cells away.
A fort also names its cook's spot and the pantry's cell in its kitchen (`BasePrefab.Cook`, `.Pantry`); see Base cooks above.

### Our own forts

The five community forts the mod started with (the pillbox, the Marrakesh school, the Whiskey Outpost,
Crack-a-Book and the prison, edited POIs from Nexus Mods that would have needed their authors' permission to ship)
have all been replaced, one tier at a time, by forts built for the mod with scripts in `Harmony/FortGen` (decided
2026-12-20). None of the shipped forts is a community POI any more:

- **Five shared forts, one per tier,** that any faction can hold. They read as places survivors took over and
  fortified, with nothing on them marking one faction, since bases change hands. All of them are out in the
  wilderness (no town forts).
- **A seat for each NPC faction** (tier 5, one a map, `BasePrefab.Seat`), built for who they are: the Duke's
  casino (done), Whiteriver's relief station (a National Guard field hospital, done), the Free Traders' mill market (an old
  timber and grain mill turned market town, done), the Bandits' scrapyard (an auto salvage yard walled in with its
  own crushed cars, done): all four are built. The shared tier 5 stays too, so a player faction has a top fort to
  take that is nobody's seat.
- **Like a trader compound, not a quest POI:** no loot room, sleepers, traps, locked doors or quest tags.
  Function rooms instead (the quartermaster's counter, bunks, mess, radio), a little loose loot as a trader
  has, and working workstations the garrison's side can use. A running forge or campfire makes heat and can
  draw screamers, as it would at a player's own base.
- **What every fort needs for the code:** a wall walk joining its towers for the sentry round, a gate NPCs
  walk through with no door, stairs rather than ladders wherever guards go, the desk, and the cook's spot and
  pantry cell in its kitchen (`BasePrefab.WithKitchen`; check the pantry cell is empty floor, beside no door and
  cuts no way through). The gate is on the south wall, its cells given to `BasePrefab.WithGate`: raids come at it.

| Tier | Fort | Prefab | Replaces | State |
| --- | --- | --- | --- | --- |
| 1 | Roadside watch post: a back-road gas station walled in with scrap sheets, a catwalk rampart, four corner towers | `cg_base_watchpost` (35 x 35) | Pillbox | Done |
| 2 | Fortified farmstead: a working farm in a spiked log palisade, a plank fighting step round it and over the gate, four log blockhouses, the farmhouse and the barn | `cg_base_farmstead` (52 x 52) | School | Done |
| 3 | Truck stop: a highway truck stop walled in with shipping containers, a tread-plate walk on their tops, four lookouts on stacked containers, a truck gate between two trailers, the diner, motel and repair garage | `cg_base_truckstop` (60 x 60) | Whiskey Outpost | Done |
| 4 | Radio relay station: a hilltop relay station ringed with concrete T-wall panels, a wall-top walk behind them all the way round, a guard tower in the middle of each side (the south one the gatehouse over the gate), the lattice mast in its fenced compound, the brick station, the generator shed | `cg_base_relay` (64 x 68) | Crack-a-Book (a downtown tile) | Done |
| 5 | Rail yard: a freight yard walled in with a crib of stacked ties and the yard's freight cars on the east siding, the walk on the crib and the car roofs and over the gate on a signal gantry, a signal box, a water tower, a floodlight tower and a crib tower, the depot, the engine shed, the turntable, the goods shed and the bunkhouse | `cg_base_railyard` (96 x 96) | Prison | Done |
| Seat | Whiteriver's relief station: a National Guard field hospital and relief camp in a ring of HESCO baskets under razor wire, a chain-link fence outside, the walk on the baskets' top, plywood guard towers flanking an open vehicle checkpoint and in the back corners, the decontamination and intake tents, the command post with the issue counter and the research lab, the field hospital's tents, the isolation ward, barracks tents, the motor pool, the supply yard and the helipad | `cg_base_relief` (96 x 96) | (new) | Done |
| Seat | The Free Traders' mill market: an old timber and grain mill turned market town, walled in with lumber packs behind galvanised sheet on timber framing, the walk on the packs' top and through the sawmill shed's loft gallery, a log-crib lookout and the scale house flanking the open gate and its weighbridge, the grain elevator and the grain bin in the back corners, the market square with its stalls round the well, the exchange with the trade counter and the assay room, the grist mill with its silos and the old wheel, the sawmill and the log yard, the warehouse, the caravan yard, the tavern and the bunkhouse | `cg_base_mill` (96 x 96) | (new) | Done |
| Seat | The Bandits' salvage yard: an auto salvage yard the Bandits fortified from its own junk, walled in with crushed cars stacked four high between rusted steel posts, the walk on scrap-steel bales behind a parapet of odd sheet with rebar along its top and over the open gate on a steel bridge, four corner lookouts (a stack of crushed cars with a sheet hut, a short school bus on a stilted deck, the baler's cab over the crusher's bed, the yard crane's cab with its jib and magnet), the parts office with the barred counter and Doc's lab behind it, the garage and chop shop, the wreck rows, the bale stacks, the scrap mountain, the trailer camp with the cookhouse, the fire-barrel mess and the bunk bus, the holding pen, the latrine and the fuel point | `cg_base_scrapyard` (96 x 96) | (new) | Done |

Taking a fort's prefab out breaks saves on worlds that have it: when a saved base names a prefab the mod no
longer lists, `FactionServer.Started` builds all bases again from the POIs it knows, so ownership and strength
start over, and the removed forts are no bases at all (their POIs stay, empty). New forts only appear in
newly generated worlds.

## How it's built

The rules that can do without the game are kept apart from it and tested outside it: `SEVEN_DAYS_TO_DIE="/path/to/game"
dotnet test Harmony/Tests`. Set `CG_SAVES` to a folder of ContestedGround.xml files to read and write real saves too.
Anything with something to do as a world starts, runs, saves or ends is a row in WorldParts.cs.

| Part | Files | Runs on |
| --- | --- | --- |
| Every system's start, update, save and end, in order | WorldParts.cs, WorldSession.cs | Everywhere |
| When the save is written, and the file itself | WorldSave.cs, TerritoryStore.cs | Server |
| Territory model, war tick, blood moon losses | Territory.cs, FactionServer.cs, BaseSave.cs | Server |
| Standing, membership, saved player state | Standing.cs, Factions.cs, PlayerStore.cs | Server (a cvar copy for clients) |
| What clients are told of a player's record: which cvars, how it's written in them, and who may change them | PlayerFacts.cs | Server writes, clients read |
| NPCs and their AI | NpcEntity.cs, Npcs.cs | Server |
| What each NPC role is and does, in one table | NpcRoles.cs | Everywhere |
| What an NPC can see and hit, and how long it goes by an answer (0.2 s) | NpcSight.cs | Server |
| NPC bodies and outfits | NpcModel.cs, NpcLooks.cs | Everywhere, same result |
| Guards, patrols, raids, hunts | NpcSpawner.cs | Server |
| NPCs bandaging themselves | NpcBandage.cs, HealingHands.cs, Config/entityclasses.xml | Server; clients see the hand, animation, sound and health through vanilla sync |
| NPC voices, personalities, news they talk about | NpcVoices.cs, NpcNews.cs, Config/sounds.xml and Voices/ (both from Harmony/VoiceGen) | Server picks the line, clients play it |
| Kills to standing and strength | KillRewards.cs | Server |
| Claiming fallen bases | Claims.cs | Server |
| Founding and disbanding player factions | PlayerFactions.cs, Factions.cs, Config/dialogs.xml, Config/XUi_* | Server; the founding window on the client |
| Base build rules, no spawns in bases | BaseRules.cs | Acting player's game, checked again on the server |
| Supply chests and base repairs | SupplyChest.cs, BaseRepair.cs, Config/blocks.xml, Config/loot.xml | Server; the chest refuses outsiders on their own game too |
| Standing for supply chest donations: the books, with no game in them | DonationLedger.cs, Tests/DonationLedgerTests.cs | Server |
| Counting chests for the books and paying donors | Donations.cs, SupplyChest.cs | Server |
| Base chests: placing, finding, who may open, only the holder changes them | BaseChests.cs | Server; the chest refuses outsiders on their own game too |
| Base cooks, the pantry, what they cook and what members tell them | Kitchen.cs, NpcSpawner.cs, BasePrefabs.cs, NpcTalk.cs, TalkLines.cs, Requests.cs, Config/blocks.xml, Config/loot.xml, Config/entityclasses.xml, Config/dialogs.xml | Server; the kitchen options in the talk dialog on the client |
| Contracts: slots, offers, starting and ending them, the people they're about | Contracts.cs | Server |
| What each contract type pays, says and counts as done, a class each | ContractKinds.cs, StoryContracts.cs | Server; the offer texts on the client too |
| Story contracts: rescues, researchers, theft, lab sabotage, story POI finds and the strain | StoryContracts.cs, BanditJobs.cs, Research.cs, StoryPois.cs, Samples.cs, Config/blocks.xml, Config/quests.xml | Server; the research data's Take, and handing over what a story POI job brought, on the player's game |
| Freed prisoners and escorts walking, riding and leaving | Escorts.cs, Config/entityclasses.xml | Server |
| Contract objectives and sync | ContractSteps.cs, ContractView.cs | Server builds and sends, clients draw |
| Contract journal, tracker, waypoint and target markers | ContractQuest.cs, ContractMarkers.cs, Config/quests.xml, Config/nav_objects.xml | The holder's client, from what the server sent |
| Bandit jobs: dead drops, job notes, robbery and sabotage targets | BanditJobs.cs, Config/blocks.xml, Config/items.xml, Config/loot.xml, Config/traders.xml | Server; the dead drop and the note's Read option on the player's game |
| Contract window | ContractUi.cs, Config/XUi_* | Server sends offers, client picks, server re-checks the pick |
| Salvage car report window | CarReportUi.cs, CarSalvage.cs, CarLook.cs, Config/XUi_* | Client shows the car as the server sent it; buttons go through the car's own commands to the server |
| Base POIs, tiers, sentry posts, rounds and desks | BasePrefabs.cs, Prefabs/POIs, Config/rwgmixer.xml | Server |
| Quartermaster dialog | Quartermaster.cs, Requests.cs, Config/dialogs.xml, Config/npc.xml | Client, asks server |
| Talking to any NPC | NpcTalk.cs, TalkLines.cs, NpcNews.cs, Config/dialogs.xml, Config/npc.xml | Server writes the lines, the client shows them |
| Base list and markers | ClientTerritory.cs, BaseMarkers.cs | Server sends, clients draw |
| Faction screen, HUD | FactionUi.cs, Config/XUi_* | Client (research from the server's copy) |
| Blood moon tracking | BloodMoon.cs | Server |
| Special zombies | SpecialZombies.cs, Config/entityclasses.xml | Server |
| The race for the cure: meters, scientists, the strain, the cure's night, winning, the vote and the ending. All the rules, with no game in them | CureRace.cs, Tests/CureRaceTests.cs | Server |
| The race's world in the game: clock, sky, members, and who's told what | GameRaceWorld.cs | Server |
| Research meters on clients, keeping the race going | Research.cs, BloodMoon.cs | Server (a copy for clients) |
| Making the cure: the triggered blood moon, raids on the base, winning or losing the strain | Cure.cs, Research.cs, BloodMoon.cs, NpcSpawner.cs, SpecialZombies.cs, Story.cs, Config/dialogs.xml | Server; the scientist's "Make the cure" option on the client, from the server's copy |
| The world after the cure: endings, the cloud thinning, road patrols, checkpoints and tolls, markets, a player faction's vote | Ending.cs, Cure.cs (blood moon scaling), Research.cs, NpcSpawner.cs, Npcs.cs, StoryPois.cs, Story.cs, TalkLines.cs, FactionUi.cs, Config/dialogs.xml, Config/items.xml, Config/traders.xml | Server; vote and toll options on the client from the server's copy and a cvar, the toll taken on the player's game |
| Mutant sample turn-ins | Samples.cs, Quartermaster.cs, Requests.cs | Server checks its copy of the player's inventory; their game takes the samples out |
| Story progress, the broadcast, scientists | Story.cs, PlayerStore.cs, NpcSpawner.cs, Config/npc.xml, Config/dialogs.xml, Config/items.xml | Server; the scientist's dialog and marker on the client |
| Snatcher drag | SnatchDrag.cs | The snatched player's client |
| Headshot damage | CombatDamage.cs | Wherever the attack runs |
| Downed and bleeding out, picking people up, how both look | Downed.cs, DownedPose.cs, HealingHands.cs, KillRewards.cs, Config/buffs.xml, Config/items.xml | Server decides; every machine applies the downing rule; the player's game crawls and stops weapons |
| The dead rising, turned bodies and their zombie walks, the cure's switch | Turning.cs, TurnedBody.cs, Config/entityclasses.xml, Config/items.xml, TerritoryStore.cs | Server; every machine builds the body from the look the server sends |
| Traders open all day | Config/traders.xml, TraderHours.cs, map label in Config/XUi_InGame | Everywhere |
| Settings | ContestedGroundGears.cs, ModSettings.xml | Everywhere |
| Commands, self test, what the systems cost (`cg perf`), NPC diagnostics (`cg debug`) | Commands.cs, SelfTest.cs, Perf.cs, NpcDebug.cs, DebugText.cs | Server |
| Story POIs: placing ground zero and missing kinds, lookups for contracts, ground zero's specials | StoryPois.cs, Prefabs/POIs/cg_story_*, cg_groundzero, Config/rwgmixer.xml, Config/blocks.xml, Config/loot.xml, Config/buffs.xml | Server |
| Story notes and audio logs | AudioLogs.cs, Config/items.xml, AudioLogs/ (from Harmony/StoryGen) | The player's client |
| Story POI prefabs, notes and logs | Harmony/StoryGen (build scripts, lore.py, generate_logs.py) | Dev tools |
| Fort prefabs (our own bases) | Harmony/FortGen (fort.py, one script a fort, build.sh, render.sh) | Dev tools |
| New character's starter kit | StarterKit.cs | The joining player's client |

## Known limits

- **Untested AI.** A dedicated server with nobody connected never builds terrain
  collision, so NPCs there can't move and their AI doesn't run. NPC combat, patrols,
  sentries walking their rounds, animations, and the zombie/NPC fights were checked
  against the game code but not in-game. `cg npcs` shows what each NPC is doing, for testing in a real game.
- **NPC armor protects them.** NPCs wear real armor, so it reduces the damage they
  take. Headshots still hit hard.
- **Trust in clients.** Standing, membership, and contracts are kept on the server,
  and clients can't change them. Sample turn-ins are counted on the server, from the
  copy of the player's inventory their game sends (the one vanilla saves them from),
  and paid for what the player's game reports taking out, at most what the server
  asked for, once the next copy (from after the removal) arrives. Inventory itself is still
  the client's in vanilla, so a modified client could make samples, as it could any
  item. Reading a Bandit job note is still reported by the client, and only starts a
  job any dead drop hands out. On the first load of an older save, each player's
  state comes from their cvars, which vanilla saves from what the client sends, so
  anything a modified client set before the upgrade carries over once. If
  `ContestedGround.xml` can't be read, it's moved aside and everyone imports from
  their cvars again, which beats resetting everyone's standing.
- **Founding a faction trusts the client** for the dukes it took out of the
  player's inventory and for the player's level, which vanilla takes from the
  client too. A modified client could found one for free or below level 10. It
  can't make dukes out of it: a refused founding keeps the payment as credit.
- **Downed players are trusted.** A player's game says when it took a downing blow
  the server didn't see, and that it used a first aid kit, which the server takes
  on trust like vanilla takes a player's health and inventory. A modified client
  could claim a kit it doesn't have, or never go down at all, but the timers and
  who may pick whom up are the server's.
- **Arms vs chest.** The game tags arm hits as upper body with the chest, so body
  damage can't treat arms separately without more code.

## Story

Vanilla has no ending, but this mod gets a beginning, a middle, and an end: help a
faction's scientists make a cure. The cure is what the factions are really fighting
over, as well as the land. The user accepted the whole story on 2026-12-15. It's
built in pieces, tracked in issue #117: the research meters, samples, the
scientists and Act 1 (#102, #105, #103), story contracts (#104), story POIs
(#106), ground zero (#107), making the cure (#108) and the world after it (#109)
are all in: the story is built. Downed and turning (#100, #101) were built on their
own (see Decisions).

### Decided

- **Any faction.** The story works whichever faction you side with, including one
  you found. Each faction wants the cure for its own reasons (below).
- **The origin is an airborne lab leak.** A research lab in the region was
  working on an aerosol agent. Survivors argue about whether it was a weapon or a
  treatment. A containment failure released it, the wind carried it everywhere
  within days, and everyone breathed it in. Everyone alive is carrying it.
- **Dying turns you unless your brain is destroyed.** The agent lies dormant in a
  living body and takes over a dead one. A headshot kill stops that. This rule
  covers NPCs and players alike, and it works with the downed mechanic:
  - A headshot kills outright, with no downed state and no turning.
  - Any other killing blow downs you instead. A friendly, player or NPC, can pick
    you up before you bleed out.
  - If you bleed out, you turn. An NPC killed with a body shot gets back up as a
    zombie, so guards can rise inside their own base and a dead prisoner turns on
    their rescuer.
- **Blood moons drive the story.** The agent never cleared from the air, and its
  level goes up and down. Blood moons are the main source of escalation, specials,
  and samples. Nothing ramps up day by day.
- **The cloud.** The red sky on a blood moon is the agent thickening in the air,
  and it sends the dead into a frenzy. That's why blood moons come at random: they
  follow the wind, not a calendar. When the cloud is heavy the agent mutates, which
  is where the specials (Tank, Spitter, Snatcher, Jogger) come from. NPCs and
  quartermasters warn when the sky is turning ("Sky's going red tonight").
- **The world carries on after the ending.** There are no credits and no restart.
  The sandbox keeps going, changed by the cure and by which faction made it.
- **The cure stops everyone turning, players too.** Once the cure is out, a body
  shot just kills, and anything that hangs on players turning, such as a backpack
  zombie, ends with it.
- **Each faction took in a scientist.** The lab's research team scattered after the
  leak, and each faction took in a scientist or their data. Each wants the cure for
  its own reasons, and the winner changes the world:

  | Faction | Wants the cure to | If it wins |
  | --- | --- | --- |
  | Whiteriver | Give it out free | Settlements come back and the roads get safer |
  | The Duke | Hand it out for loyalty | Checkpoints and tolls on the roads; the Duke rules what's left |
  | Free Traders | Sell it | Markets come back and every trader charges for the cure |
  | Bandits | Hold it for ransom or burn it | The cure is lost: the air never clears, a hard-mode world |
  | Player faction | Up to its members | Its members choose at the end |

  A player faction has no scientist to begin with. Its first story contract is
  rescuing one from a rival base.
- **Scientists stay home.** An NPC faction's scientist stands at a fixed, safe spot
  in its tier 5 base, beside the quartermaster's desk, or in its highest tier base
  if it has no tier 5. If that base falls, the scientist moves to the faction's next
  best base; they also move up when the faction takes a higher tier base. A faction
  with no base has nowhere to keep one until it takes a base
  back. Scientists talk to players about who they are, why their faction wants the
  cure, and what they need.
- **Act 1: The broadcast.** A few minutes after a player first spawns, a survivor's
  radio message from the lab reaches them, once: a message on screen and a "Lab
  broadcast" note in their pack. It says a cure can be made and that the factions
  hold the pieces. Players learn standing, contracts, and specials. The act ends for
  each player when they join a faction or reach Friendly with one: that faction's
  scientist asks for them, with a message and a marker on the scientist. The server
  saves each player's story progress, like their standing.
- **Act 2: The research.** Each faction has a research meter, 0 to 100, one for the
  whole world, shown on the faction screen. It goes up with:
  - Samples from specials, mostly blood moon ones. Blood moon specials always drop
    them; specials on other nights rarely do. Handing them to a quartermaster pays
    standing and adds to that faction's research.
  - Data and equipment from new CG-only POIs that only quartermasters send you to:
    field clinics, air monitoring stations, the lab's evacuation sites. Their
    rewards are tuned for this mod, drivable cars included.
  - Researchers rescued from rival bases. They ride back in salvaged cars.
  - New contracts to steal a rival's research or sabotage its lab. These fit the
    Bandits well.

  These are story contracts (#104, `StoryContracts.cs`): rescue a scientist (a
  player faction's first, which grants its scientist; a research boost for an NPC
  faction), bring back a researcher, steal research, and sabotage a lab. The data
  to steal and the equipment to wreck are blocks the server puts beside the rival's
  scientist when the holder comes near, the way the Bandit generator goes beside the
  quartermaster. A theft moves what it takes to the giver, except for the Bandits,
  who pay standing and keep none. Two more send players to the story POIs
  (`StoryPois.cs`): recover a clinic's, air station's or evacuation site's data or
  equipment, and fetch the original strain from ground zero. The POI's objective is
  restocked (`StoryPois.Restock`) when the holder comes near; the job counts the item
  once the holder has it while on the lot (the server's copy of their inventory, as
  with samples). When they walk into the giver's scientist's base, their game is
  told to hand it over and says how many it took, and the job pays once it took one.
  As with samples, inventories are the player's game's. The strain is recorded on the
  faction (`Research.HasStrain`, `StrainDelivered`, saved) for the cure (#108), is
  offered once per faction (again if a failed cure loses it), and never after the
  race; a second strain job for a faction that has one is called off. When the race
  is won, story contracts in progress are called off too. A theft
  moves nothing while the giver can't gain research, and a lab wrecked for several
  players at once costs the rival once.

  Rival NPC factions fill their meters off-screen, the way distant wars already run
  as numbers: on its own, an NPC faction finishes in about 60 game days. Every meter
  jumps on a blood moon, about 6 for an NPC faction (less when blood moons come so
  often that jumps alone would cover most of the race), plus a share of what players
  brought it since the last one, so each red night is a step in the race. A player
  faction's meter stays locked until it has a scientist, and fills only from its
  players' work. A broken faction's meter freezes until it holds a base again. A
  disbanded player faction's meter is forgotten with the rest of its state, so a new
  faction in the slot starts from nothing. Notes and audio logs in the CG POIs piece
  together what happened at the lab.
- **The race ends for everyone.** The first faction to fill its meter finishes the
  research, and that's a world event: every player hears it, members of other
  factions and players who never joined one included. So players in rival factions
  are racing each other, and a player who never picks a side can still lose.
- **Act 3: Ground zero.** The leak site is the last and biggest CG POI. The air is
  thickest there and specials breed. The scientist needs the original strain from
  its core. Making the cure at the faction's tier 5 base then sets off a blood moon
  the player triggers: the worst cloud yet, plus every rival faction. Holding out
  until morning finishes the cure, and it goes back the way the virus came, into
  the air.
- **Who has to make the cure (#108, `Cure.cs`).** An NPC faction no player belongs
  to wins off-screen the moment its meter reaches 100, as the race always did. A
  faction with players (members, or a player faction) stops at 100: its research is
  done (finished research neither grows nor can be stolen or wrecked back below
  100), and reaching 100 unlocks making the cure, which also needs the strain. If
  its last member leaves, it wins off-screen too. A member asks the faction's
  scientist ("Make the cure"); only one faction can be making it at a time, and not
  during a blood moon.
- **The cure's night.** Starting the cure calls vanilla's own
  `AIDirectorBloodMoonComponent.SetForToday(keepNextDay)`, what the game's "horde
  night" event uses, so it's a real blood moon: the red sky, vanilla's horde, the
  dusk-to-dawn timing, and the scheduled one still comes after it. Asked before
  dusk, the sky goes red at dusk; after dusk, at once. The base is whichever
  `ScientistBase` gives. That night the horde's spawn groups are bigger
  (`Settings.CureHorde`, 2x; everywhere, since the cloud is at its worst), the
  scientist's base draws more specials (`CureSpecials`, 3x, and a higher cap), and
  every other active faction that isn't an ally sends raid waves of 5 at it every
  150 s, up to 8 alive each (`CureRaids` scales all three). Raiders, war or cure, spawn
  35 to 55 m out from the gate (`Npcs.FindBeforeGate`), up to 35 degrees to either side, or
  on any side if there's nowhere to put them there. They head for the
  scientist's spot, which is on the ground floor (a war raid heads for the
  quartermaster's spot, also on the ground floor: a base's middle may have no floor
  near it, as some forts' middles have none). Raiders, war or cure, run full AI: vanilla
  gives full AI only to the 20 entities nearest each player, and with the garrison
  and the horde about, raiders at the walls otherwise barely move. Player factions have no
  rivals in the faction table, so this is the rule rather than `IsRivalOf`; for the
  night, the maker's and the attackers' NPCs fight each other and each other's
  members (`Cure.AtWar` in `Npcs.IsEnemy`). Waves top a faction up to its cap, never
  past it. The horde's alive caps (the spawn group's and the party's 30) scale with
  it, or a binding cap would hide the bigger quota. A base nobody is near can't be
  fought live, so it loses 15 strength per attacker per game hour, on the game
  clock (a paused, empty server doesn't wear it down); so does a live base for each
  attacker whose waves find no loaded ground near it for 45 s. An attacking
  faction with no base sends nobody, and its members are told so; players who join
  mid-night hear about the cure when they spawn. The scientist stays at the
  cure's base for the night even if the faction takes a higher tier one, and the
  raiders still out at dawn walk out of the base. Rival factions' members are told where it is. Holding the base when the
  red sky clears (before the blood moon's research jump) wins the race
  (`Research.FinishCure`). The base falling or changing hands (even if
  taken straight back), or the scientist dying under the cure's red sky, fails it: the strain is lost (`Research.LoseStrain`, and
  `StoryPois.Restock` puts it back at ground zero) and the meter keeps its 100. The
  base lost before the night calls it off with the strain kept.
- **A restart mid-night carries on.** The cure is saved in `ContestedGround.xml`
  (faction, base, day, phase, and the blood moon day vanilla had planned, which
  vanilla keeps only in memory and is put back) and vanilla saves its blood moon
  day, so the night goes on when the red sky is back up. NPCs aren't saved, so a
  scientist still down when the server stops counts as bled out (the cure fails),
  even if someone was picking them up; otherwise a restart would bring them back
  whole. If the red sky never comes back (the world
  wasn't saved since the cure set it), the cure is called off with the strain kept
  once that night has passed.
- **After the race** no story contract is offered or kept, the strain included: the
  winner made the cure, or won off-screen with nobody to make it.
- **The world after the cure (#109, `Ending.cs`).** `Research.RaceWon` starts the
  winner's ending, saved in `ContestedGround.xml` (`<Ending kind moons counted day
  applied/>`, with votes and who has been told). Unless the Bandits won,
  `Turning.SetEnabled(false)`, ground zero stops breeding specials, and a special
  that vanilla's horde groups pick (the jogger in `entitygroups.xml`) is picked
  again unless tonight's special roll keeps it (never outside a blood moon). Each
  blood moon after the cure is counted once, by vanilla's blood moon day (so a
  restart mid-night doesn't count it twice, and a horde that starts in the frame the
  sky goes red already uses tonight's count): hordes scale by `1 - CloudThinning x
  moons` down to `ThinnedHordeFloor` (40%), specials at bases the same down to
  `ThinnedSpecialsFloor` (0, so none in the end). Hordes are scaled where vanilla
  sets each spawn group's count (`AIDirectorGameStagePartySpawner.SetupGroup`), and
  the alive caps with them, as on the cure's night.
- **Endings, concrete and modest.** Each has an effect players can see:
  - Whiteriver (the cure free): `FewerHordes` (half) of vanilla's wandering hordes
    don't come (`AIDirectorWanderingHordeComponent.StartSpawning` skips and picks
    the next time), and a player on a road (asphalt or gravel under their feet)
    within 600 m of the ruler's base draws a patrol of its NPCs on the road 50 to
    80 m off, up to 9 out at once (`RoadPatrols`).
  - The Duke (the cure for loyalty): a non-member on a road within 500 m of the
    ruler's base gets a checkpoint, three of its NPCs on the road 40 to 70 m ahead,
    at most three per base and 250 m apart, manned while a player is within 180 m.
    Within 30 m, on the road, a player the ruler doesn't shoot on sight anyway (Hostile, or a
    rival faction's member below Friendly, by the standing rules everywhere) is
    told the toll (`Toll`, 50 dukes), and a guard's talk has "Pay the toll" and
    "I'm not paying" (a server cvar, `cgTollDue`, shows them). Paying takes the
    dukes through the player's game (like samples; the server only accepts an
    answer to a toll it asked for, from a player at a living guard) and buys a game
    day's passage; their game takes it whole or not at all. Lingering within 12 m
    of the guards unpaid for 20 s, leaving on the far side of the checkpoint from
    where they came (on foot or in a car between checks), or refusing, makes the
    ruler's NPCs treat the player as an enemy near its checkpoints for 5 minutes
    (`Npcs.IsEnemy`) and the guards hunt them. Turning back the way they came is
    fine. `CheckpointGuards` (3) sets the guards. Checkpoints, payments and grudges
    aren't saved.
  - Free Traders (the cure sold): `TraderInfo.Spawn` makes a second pass over every
    trader's list and adds one draw of `cgCureMarket` (traders.xml: 3 to 6 picks of
    1 to 3 `cgCureDose`); a trader last stocked before the ending restocks when
    next opened. The dose heals like a first aid kit, stops bleeding and treats
    infection with vanilla's antibiotic effect at full strength (100%, which the
    Infection Rate setting scales, as it does vanilla's).
  - Bandits (the cure lost): turning stays on, specials keep coming (ground zero
    too), and blood moons grow by `BanditHardening` (15%) each, up to
    `BanditHardMax` (2x).
  - A player faction's members vote at its scientist for one of the three peaceful
    endings (`StoryRequest.Vote`), for one game day or until every member has
    voted; most votes wins, a tie goes to free, the Duke's, markets in that order,
    and no votes means free. The winner's own NPCs run the patrols or checkpoints.
    Turning switches off as the vote opens.
- **Everyone is told** once, in chat and on screen, and anyone away hears it on their
  next spawn. The faction screen's winner row says which ending ("Cure made: the
  Duke's roads", "Cure burned"), and NPC talk (quartermasters' "Heard anything
  lately?" included) talks about the ending from the winner's side or the
  outside.
- **After the cure.**
  - The dead stop rising, including players. No new specials appear. Zombies that
    already turned stay.
  - Blood moons keep coming but get weaker as the cloud thins: smaller hordes and
    fewer specials.
  - The winning faction's ending changes the world (table above).
- **Story progress belongs to the server**, like standing and contracts: the
  research meters and each player's story progress are kept in
  `ContestedGround.xml`, and clients get a copy to show. Story steps are contracts,
  so they reuse the contract window, markers, and server-side checks.
- **How the story code fits together.** `Research` keeps the meters: `Add` (or
  `AddFromPlayers` for players' work, which also counts toward the next blood moon's
  bonus), `Blocked` (why a faction can't gain research: no scientist, no base, or
  the race is over), `GrantScientist` for a story contract that brings a player
  faction its scientist, `ScientistBase`, and the saved `Winner` with a `RaceWon`
  event that fires once. `Story` keeps each player's `StoryStep` (saved as a
  number, with gaps for later steps) and the faction it's about, with `Advance` and
  a `StepReached` event. Samples are paid through `Samples.TurnIn`. Story requests
  and server-to-client orders have their own packages, apart from `RequestType`.

## Later

- **Salvage cars.** Roadside cars that aren't wrecked can be repaired or hotwired
  and driven, with part condition, repair kits, and some gas in the tank to siphon
  (siphoning replaces getting gas from scrapping, on every car). A rescued NPC can
  ride with you.

- **Hiring NPCs** and managing their loadouts (weapons and armor). Vanilla has no
  follower system for human NPCs; the drone's owner/follow/stay pattern
  (`EntityDrone`) is the model to copy. NPC armor already comes from their equipment,
  so a hired NPC's loadout would show on its body; it would need syncing, since
  today every machine works the outfit out from the entity id.

- **Faction colors on uniforms.** A tint, armband, or cloth piece in the faction's
  color. Vanilla armor has no dye mods, and the character system only tints skin
  materials (`_Tint` on body, head, and hands), so it would take recolored armor
  variants or guessing at the armor shader's properties.

## Open questions

- Blood moon frequency: 3 to 10 days is the starting point. Tune after playtests.
- War pace, raid size, guard counts, and standing amounts all need playtesting.
- Story: the leak site has to exist on every generated map. rwgmixer
  `min_count` only raises a prefab's score and doesn't guarantee one (prison forts
  at min 4 came out 2 to 4 per 6k world), so it may need placing in code, or a
  fallback such as a lab block in the biggest existing POI.
