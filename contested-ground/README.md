# Contested Ground

Factions hold fortified bases across the map and fight over them. You gain or lose
standing with them, join one, run contracts against its rivals, and help it take
and hold bases. Blood moons come at random with smaller hordes, and they hit
faction bases too, along with new special zombies. Underneath it all is a race:
every faction's scientist is working on a cure for what's in the air, and the
first to finish it wins.

[DESIGN.md](DESIGN.md) has the full plan and what's still to come.

## Factions

The mod adds five hand-built forts, and world generation places them like other
POIs. Each one becomes a faction base. On a new save the bases are split between
four factions in contiguous regions, each grown from a tier 5 fort when the map
has one per faction (see the base table below):

| Faction | Allies | Rivals | You start at |
| --- | --- | --- | --- |
| Whiteriver | Free Traders | The Duke, Bandits | Neutral (0) |
| The Duke | none | Whiteriver, Free Traders, Bandits | Neutral (0) |
| Free Traders | Whiteriver | The Duke, Bandits | Neutral (10) |
| Bandits | none | everyone | Hostile (-60) |

Bases show on the map and compass in their faction's color. Fallen bases are
grey. Traders are neutral and work as in vanilla, except that they stay open
day and night and each has a Bandit dead drop in its yard (see [Traders](#traders)
and [Getting on with the Bandits](#getting-on-with-the-bandits)).

Bases only come from world generation, so play a new generated (RWG) world with
the mod installed. Navezgane and the pregenerated maps have no bases.

| Base | Tier | Size | Sentry towers |
| --- | --- | --- | --- |
| The Duke's Casino | 5 | 100 x 100 | 4 corner towers on the wall walk |
| Relief Station | 5 | 96 x 96 | 4 guard towers on the HESCO wall walk: two flanking the gate, two in the back corners |
| Mill Market | 5 | 96 x 96 | 4 lookouts on the lumber wall walk: a log crib and the scale house flanking the gate, the grain elevator and the grain bin in the back corners |
| Salvage Yard | 5 | 96 x 96 | 4 corner lookouts on the car-bale wall walk: a stack of crushed cars, a bus on stilts, the baler's cab and the yard crane's cab |
| Rail Yard | 5 | 96 x 96 | 4 corner towers on the wall walk: a signal box, a water tower, a floodlight tower, a tower of ties |
| Radio Relay Station | 4 | 64 x 68 | 4 guard towers on the wall walk, one in the middle of each side |
| Truck Stop | 3 | 60 x 60 | 4 corner lookouts on stacked containers |
| Fortified Farmstead | 2 | 52 x 52 | 4 corner blockhouses off the fighting step |
| Roadside Watch Post | 1 | 35 x 35 | 4 corner towers off the rampart |

The higher a base's tier, the more guards it has. World generation aims for one
Duke's Casino, one Relief Station, one Mill Market, one Salvage Yard and 4 or 5
rail yards, though a map can end up with fewer. The Duke starts from a casino,
Whiteriver from a relief station, the Free Traders from a mill market and the
Bandits from a salvage yard when the world has one; any other faction starts
from the rail yards. When there aren't enough to go round, the factions left over
start from the highest-tier bases that remain.

Players can also found factions of their own (see
[Founding a faction](#founding-a-faction)).

The Duke's Casino was built for the mod: a walled roadside casino with a toll
checkpoint at the gate, slot banks, a table pit, the cashier's cage, an arcade,
the Duke's office upstairs and crew quarters in the hotel tower. So was the
Roadside Watch Post: a back-road gas station walled in with scrap sheets and
sandbags, a catwalk rampart round three sides, a tower in each corner, the
quartermaster behind the shop counter, bunks for the garrison, and a workbench,
forge, chemistry station and campfire in the yard that you can use. And the
Fortified Farmstead: a working farm inside a spiked log palisade, with a plank
fighting step all the way round (over the gate too), a log blockhouse in each
corner, the quartermaster at the counter in the farmhouse's office, a mess
kitchen and bunk rooms, and a red barn whose workbench, forge and chemistry
station you can use, with the crop field, chicken run and well in the yard.
And the Truck Stop: a highway truck stop walled in with shipping containers
lined end to end, a wall walk on their tops, a lookout on two stacked
containers in each corner, and a wide truck gate between two box trailers; the
quartermaster works behind the diner counter, the garrison sleeps in the motel,
and the repair garage's workbench, forge and chemistry station are yours to use,
with the diesel canopy, a parked rig and dew collectors in the yard.
And the Radio Relay Station: a hilltop relay station ringed with concrete T-wall
panels, a walk behind them all the way round, a concrete guard tower in the
middle of each side and a gatehouse over the open gate, with a barrier chicane
on the road. Its red and white lattice mast stands in a fenced compound. The
quartermaster works the dispatch counter in the brick station building, next to
the equipment room's racks and radios; the garrison bunks upstairs. The
generator shed's workbench, forge, chemistry station and cement mixer are yours
to use, and the yard has a dish array, fuel tanks and the generator bank.
And the Rail Yard: a freight yard on a branch line, walled in with a crib of
stacked railway ties six high and the yard's freight cars pulled up end to end
along the east side, with the walk on the crib's top and the car roofs and a
steel signal gantry carrying it over the open gate. Its four towers are the
brick signal box, the water tower (the lookout is the deck under the tank), a
steel floodlight tower and a tower cribbed up out of ties. The quartermaster
works the ticket window in the depot, next to the dispatch room and the mess;
the crew sleeps in the bunkhouse. The engine shed's workbench, forge, chemistry
station and cement mixer are yours to use, beside a switcher in for repair, and
the yard has the turntable, the goods shed with a boxcar at its dock, a caboose,
stacked rails under a gantry crane, the fuel tank and the water column.
And Whiteriver's Relief Station: a National Guard field hospital and relief camp
that Whiteriver runs, ringed with HESCO baskets under razor wire and a chain-link
fence, the walk on the baskets' top, plywood guard towers either side of an open
vehicle checkpoint and in the back corners. People coming in pass through the
decontamination tent and the intake tent; the quartermaster hands out supplies
over the counter in the command post, with Whiteriver's research lab behind it.
The field hospital's white tents hold triage and the ward, and the isolation
ward has its own fenced yard; the garrison sleeps in the barracks tents. The
lab's chemistry station and the motor pool's workbench, forge and cement mixer
are yours to use, and the yard has the helipad, the supply yard, the generators,
the water tank and the vehicle wash.
And the Free Traders' Mill Market: an old timber and grain mill turned into a
market town, walled in with the yard's own lumber stacks behind galvanised sheet,
the walk on the stacks' top and through the sawmill shed's loft. A log-crib
lookout and the scale house flank the open gate and its weighbridge; the grain
elevator and the grain bin hold the back corners. Inside the gate the market
square has its stalls round the well, and the quartermaster trades over the
counter in the exchange, with the old assay room behind it where the Free
Traders' scientist works. There's the grist mill with its silos and the old wheel
in the dry race, the sawmill and the log yard, the warehouse, the caravan yard,
the tavern, the bunkhouse and the fuel point. The assay room's chemistry station
and the sawmill's workbench, forge and cement mixer are yours to use.
And the Bandits' Salvage Yard: an auto salvage yard the Bandits took and
fortified from its own junk, walled in with crushed cars stacked four high, the
walk on the scrap-steel bales behind them and over the open gate on a steel
bridge. A stack of crushed cars with a sheet hut on top, a school bus up on
stilts, the baler's cab and the yard crane's cab hold the corners. The
quartermaster deals through a barred window in the parts office, and "Doc"
Grey's makeshift lab is in the back room behind him. There's the garage and chop
shop, the rows of sorted wrecks, the crusher and its bales, the scrap mountain
under the crane's magnet, the trailer camp with its fire-barrel mess and the
bunk bus, the holding pen, the latrine and the fuel point. The lab's chemistry
station and the salvage shop's workbench, forge and cement mixer are yours to
use.
Every fort is our own build. None of the forts have zombies, traps, valuable
loot, or locked doors, and quests never send players to them.

### Standing

Standing with each faction runs from -100 to 100:

| Rank | Standing | At that faction's bases |
| --- | --- | --- |
| Hostile | -100 to -50 | Its quartermaster and NPCs won't talk to you, its NPCs shoot on sight, and it sends hunt squads after you near its land (from level 5, or sooner if you attack a faction NPC). |
| Unfriendly | -49 to -11 | No contracts. Its NPCs shoot on sight if you're a member of one of its rivals. |
| Neutral | -10 to 24 | Contracts available. Its NPCs shoot on sight if you're a member of one of its rivals. |
| Friendly | 25 to 59 | You can join. Its NPCs leave you alone even if you're a member of a rival, unless you attack them. |
| Honored | 60 to 100 | |

Whatever you gain or lose with
a faction, its allies move half as much the same way and its rivals half as much
the other way. Killing its NPCs is the exception: each rival gives 1 standing a
kill, up to 10 a day.

You gain standing by:

- Finishing a faction's contracts, and Bandit jobs for the Bandits (see below).
- Killing zombies at one of its bases during a blood moon (up to 25 a night), and
  killing special zombies near its bases.
- Handing over mutant samples.
- Claiming a fallen base for it.
- Donating building materials to its bases' supply chests, once repairs use them:
  1 standing per 250 dukes of materials used, at trader value, up to 10 a day.

You lose standing by killing its NPCs (see [Downed and bleeding
out](#downed-and-bleeding-out)), abandoning or failing its contracts, and
leaving it.

### Getting on with the Bandits

Everyone starts Hostile with the Bandits (-60), and they're rivals of everyone, so
their quartermaster and NPCs won't talk to you and their NPCs shoot on sight. They still
deal with anyone through Bandit jobs, at any standing, Hostile included:

- **Dead drops.** Every trader's yard has a Bandit dead drop: a dark mailbox near
  the trader's building. Press the interact key on it for the Bandit jobs on offer.
- **Job notes.** Bandit job notes turn up in mailboxes, desks and file cabinets
  (1 in 20), and every trader sells one or two. Read one (Read in the inventory,
  or use it in hand) and it starts a Bandit job against a rival base near you,
  picked at random, and is used up. If you already have a contract, or no rival base
  is within 4 km, it says so and you keep the note.
- **Their quartermaster.** From Neutral, the Bandit quartermaster offers these
  jobs next to the usual contracts.

Bandit jobs are contracts like any other: one at a time, marked on your map,
shown on the faction screen, and abandoning or failing one costs standing with the
Bandits as usual. They're against the two rival bases nearest you (within 4 km),
never one of your own faction's:

| Job | What to do | Reward |
| --- | --- | --- |
| Robbery | Take anything from the base's supply chest. You may open it for the job (standing at it), and whenever it's empty there's a strongbox (worth nothing) in it to take. The chest is marked on your compass. | 13 standing |
| Sabotage | Destroy the generator the Bandits want gone, beside the quartermaster and marked on your compass. It only counts while you're at the base. | 13 standing, and the base loses 15 strength |
| Rescue | Free a Bandit prisoner (the Rescue contract below). | 15 standing |

The Bandits are everyone's rival, so whatever you gain with them, every other
faction takes half of it off you: 6 (8 for a rescue). Four jobs take you from
Hostile to Neutral. The faction
screen shows this path until you're Friendly with the Bandits.

### The faction screen

Open the inventory and click the **Factions** tab (the shield at the right end of the
top bar), or type `factions` in the console (F1). It shows:

- Your standing with each faction, its allies and rivals, how many bases it holds,
  and what your rank means there (whether you can join, whether its NPCs shoot you).
  A faction with no bases left is marked broken.
- How far each faction's cure research has got (see
  [The race for the cure](#the-race-for-the-cure)).
- How to get on with the Bandits, until you're Friendly with them.
- Your contract: what to do, where, and the reward, with a button to abandon it.
- Every base, nearest first, with its owner, tier, strength, distance, and direction,
  and whether it's under attack.

The HUD in the top left shows the base or territory you're in and your rank there,
and a warning when a hunt squad is after you. Your contract is in the quest tracker
(see [Contracts](#contracts)).

### The quartermaster

Every base with an owner has a quartermaster standing near its middle, marked on
the compass and map with a speech bubble. Walk up to them (within about 3.5 m)
and press the interact key to talk to them. If they won't talk, a tooltip says
why (you're Hostile with their faction, or another window is open). Picking an
option closes the dialog and shows their answer. Talk to them to:

- Open the faction screen.
- Pick a contract from the work they have on offer.
- Hand over mutant samples (3 standing each, up to 10 at a time; the rest stay
  in your pack). Each one also adds to the faction's cure research.
- Join the faction (needs Friendly), or leave yours (costs 20 standing, or nothing
  if your faction has no bases left).
- Drop your contract.

A fallen base has no quartermaster until a faction claims it. If one is killed,
another takes their place once the fighting stops. When a base changes hands, its
old quartermaster walks out and leaves once nobody can see them, and won't talk
to you on the way out. The new owner's quartermaster takes the desk once the old
one has left it.

### The cook

Every base with an owner has a cook in the fort's kitchen (at the range in the farmhouse, the diner, the relay
station's mess, the rail yard's old baggage room, the field kitchen trailer, the tavern, the salvage yard's cookhouse
and the casino; behind the shop counter at the watch post, which has no kitchen). Beside them stands the pantry, a
wooden crate the server puts there.

- **Only members of the base's faction can open the pantry.** Friendly players who aren't members are turned away,
  as is everyone at a fallen base.
- **Put the makings in the pantry**: meat, eggs, crops, water, cans, honey, whatever you have. The cook makes any
  food or drink the game has a recipe for, from what's there, and puts the dish back in the pantry. They have
  their own kitchen: no campfire, fuel, cooking pot or grill needed, and no recipe to learn. A dish can be the
  makings of another (boiled water for tea, grilled meat for stew).
- **One dish a minute**, for as long as there's something to make. The minute is the game's running time, so the
  cook keeps going while you're away: come back and they've caught up on what they could make meanwhile (up to 60
  dishes at a time). Time with nothing to make isn't saved up.
- **They rotate**: they make whichever dish the pantry holds fewest of, so one dish doesn't use up every
  ingredient, and they stop making a dish once the pantry holds 10 of it.
- **The food is nobody's.** Any member can take any of it; putting makings in earns no standing.
- **Tell them what you'd like.** Talk to the cook and ask "What's cooking?": they say what's in the pantry, what
  they'll make next, or why they can't. Members can then tell them how many of each dish to keep (5, 10, 20 or
  40), to make a dish first, or never to make it (hold that dish in your hand when you ask), or to forget all
  that. Each base's cook keeps their own list; a base that changes hands gets a new cook who knows nothing of it.
- The cook doesn't fight. If they're killed, another takes their place once the fighting stops. When a base changes
  hands the old cook leaves with the quartermaster; the pantry and what's in it stay for the new owner's members.
  A broken pantry spills what's in it, and the server puts a new, empty one back.

### Talking to anyone

Every NPC can be talked to, not only quartermasters and scientists: guards,
sentries, officers, patrols, neutral wanderers and prisoners. (Scientists keep their
own dialog.) Walk up and press the interact key. They
won't talk if you're Hostile with their faction, while they're in a fight, on a hunt
or a raid, or with another window open; a tooltip says which. A quartermaster's
dialog has the same talk behind "Heard anything lately?".

What they say is put together from what's going on in the world when you ask, so
it changes as the war does:

- **Heard anything lately?** The last few days' news: bases that changed hands,
  fell or were attacked, specials seen near a base, and how close the next blood
  moon is ("Sky's going red tonight").
- **What's around here?** The three nearest bases, how far and which way, who
  holds them and how strongly, and whether someone is attacking one right now.
- **How's the war going?** Who holds the most bases, who's down to the fewest,
  who has lost them all, how many changed hands since yesterday, and what this NPC
  makes of it.
- **Tell me about yourself.** Their name, what they did before, where they're
  from, the first week, what they miss, and why they're with their side. The same
  NPC always tells the same story, a little more each time you ask, in the words of
  their personality.
- **What do you know about the outbreak?** What people say about the lab leak and
  the cure, what their faction wants the cure for, and hints at where to look.

They greet you out loud as you start. They tell you things you haven't heard
lately before repeating themselves. `cgtalk <npc id>` prints what an NPC would say
to you, for testing.

### Founding a faction

Any trader has a new option in their dialog: "I want to start a faction of my
own." It opens a window where you name your faction and pick one of three
banners: Rose (Biker uniform), Violet (Ranger uniform), or Teal (Nomad uniform).
A banner someone else's faction flies is taken until that faction disbands.

- It costs 25,000 dukes and needs level 10, and you can't already be in a faction.
  The dukes come out of your pack when you press **Found it**. If the server turns
  you down anyway (another player took the banner or the name a moment before),
  what you paid counts toward your next try, and the window says so.
- Names are 3 to 24 letters, numbers, spaces, and `' - . &`, and can't match
  another faction's.
- You start as its only member, Honored (60) with it.
- It has no base yet, so it's broken: no guards, patrols, or contracts. Hold a
  fallen base for 30 seconds to claim it, the same as any faction. From then on
  its bases get guards, sentries, and a quartermaster in your uniform, and it
  fights the distant war like the others. Unlike the NPC factions, it never gets a
  base back in the distant war on its own: only a member's claim brings it back.
- Its rivals are the Bandits, like everyone's. It starts Neutral with the other
  factions and has no allies.
- Other players join at its quartermaster like any faction, at Friendly (25). So
  until it holds a base, nobody else can join.
- When its last member leaves, online or not, it disbands: everyone is told, its
  bases fall and are open to claim, contracts it gave end at no cost, everyone's
  standing with it is forgotten, and its banner is free again.

The faction screen shows four factions a page; with player factions there's a
second page.

### Contracts

Ask a quartermaster for work and a window lists what they have: each contract
type against the two nearest bases of the giver's rivals (within 4 km). The Bandit
quartermaster also offers robbery and sabotage (see
[Getting on with the Bandits](#getting-on-with-the-bandits)), and a Bandit dead
drop offers the three Bandit jobs. Every
row shows the job, the target base and its owner, how far away it is and in
which direction, and the reward. Click **Take** on the one you want. If the base
changed hands or you walked off in the meantime, the quartermaster turns you
down and you can ask again.

You can hold one regular contract and one story contract (see
[Story contracts](#story-contracts)) at a time. The window lists the contracts you
hold first, each with a **Drop** button, then the work on offer for a slot you
have free, story contracts first in gold. With more than ten rows it has pages.

If the target base falls you can still finish the job, and if the giver's side
takes it first, the contract pays out. If the giver loses every base, see
[A faction with no bases](#a-faction-with-no-bases).

#### Tracking a contract

A contract you take goes in your quest journal (Contract started) and is tracked
on the HUD like a vanilla quest. The
journal entry has the job, its objectives and the reward. The tracker ticks the
objectives off as they happen: the distance to the base, then for a rescue
"Clear the guards near the prisoner: 2 left" and "Reach the prisoner", or for intel
the seconds left to scout. Track and untrack it in the journal like any quest, and
its **Remove** button abandons the contract, the same as the faction screen's
button. When the contract ends you get the vanilla popup: Contract completed,
Contract failed, Contract abandoned, or Contract called off when the target base
changed hands or fell. A story contract has its own journal entry beside your
regular one, with "Story contract" popups.

If a contract ends while you're away or still loading in, for example because the
player faction that gave it disbanded, you get its popup once you're back in the
world, and the reason in chat.

The contract's waypoint is on the map and compass, with the distance on screen
while it's tracked: the target base, or the supply chest or generator a Bandit job
is about. Once the officer or prisoner has spawned, the compass points at them
instead, and an icon over their head marks them while you can see them: a red
skull for an officer to kill, a green open lock for a prisoner to free. Walls,
floors and terrain hide it; glass doesn't. Only you see your contract's markers.

Your contracts aren't saved with your character: the server keeps them and puts
them back in your journal when you join.

A prisoner you free doesn't vanish: they walk out with you until they're clear of
the base, then head for the nearest base of their own side and leave once nobody
can see them. Their jailers stay where they are and leave the same way.

| Contract | What to do | Reward |
| --- | --- | --- |
| Assassination | Kill the officer at the base. | 20 standing, and the base loses 30 strength. |
| Rescue | Clear the guards near the prisoner, then reach them. | 15 standing. |
| Intel | Stay within 45 m of the base for 20 seconds. | 10 standing, and the base loses 15 strength. |
| Raid | Take the base with a squad of the giver's. | 30 standing, and the giver gets the base. |

On a raid, the giver's squad gathers in front of the base's gate once you're within
200 m, out of its sentries' sight: 5 fighters at a tier 1 base, up to 9 at a tier 5.
The waypoint leads to them. They attack when you reach them, or as soon as the base
is in a fight or you hurt one of its people; if you open fire from another side, they come to you. Stay with them:
NPCs only move within about 80 m of a player. Every guard who dies costs the base 6 strength, whoever kills them,
and at 0 the giver takes it, even if you're a member of another faction. Guards keep
getting reinforcements as in any fight. If the squad is wiped out, the next one
comes 2 minutes later while you're at the base, or you can finish it alone. Leave,
and the squad leaves too, but the base stays as weak as you left it, apart from
what it regains over time. Everyone at the base with the same contract shares one
squad, and each of them is paid. If the base falls with nobody to take it, the raid
still pays as long as the attack had begun.

#### Story contracts

Story contracts are the race for the cure's work (see
[The race for the cure](#the-race-for-the-cure)). A quartermaster offers them in the
contract window to members and anyone Friendly with its faction, against the bases
nearest its own. They're held beside your regular contract, and dropping one costs
nothing: you can take it again. Failing one costs nothing either.

| Story contract | What to do | Reward |
| --- | --- | --- |
| Rescue a scientist | Clear the guards near a scientist held at a rival base, then reach them. Offered while a player faction has no scientist, and always by the NPC factions. | 25 standing. A player faction gets its scientist, and its research starts; anyone else gets 5 research. |
| Bring back a researcher | Free a researcher held at a rival base, then bring them to your faction's scientist alive. They follow you, and get in the car you drive if it has a free seat. If they die, the contract fails. | 25 standing and 8 research. |
| Steal research | Reach a rival's scientist and take the research data beside them (press the interact key on the laptop). | 20 standing, and up to 5 of the rival's research moves to the faction that asked. |
| Sabotage a lab | Wreck the lab equipment beside a rival's scientist while you're near the base. | 20 standing, and the rival loses 5 research. |
| Recover research | Go to the nearest field clinic, air monitoring station or evacuation site, take the data or equipment from its records cabinet, sampler analysis bench or lab equipment case, and bring it to your faction's scientist. | 20 standing and 6 research. |
| The original strain | Take the original strain from the freezer at the core of ground zero and bring it to your faction's scientist. Once per faction. | 30 standing, and the scientist has what the cure needs. |

The story site's objective is stocked again whenever you come near on the job, so
there's always one to take. It counts once you have it while you're there; if you
lose it on the way home, go back for another. The scientist takes it when you walk
into their base. Once the race is won, only the winner offers the strain.

The Bandits offer the theft from Neutral, like their other jobs, and pay only
standing for it: the rival still loses the research. A player faction's quartermaster
only exists once it holds a base, so that's where its first story contract comes
from. If you leave a freed researcher behind, or leave the game, they wait where
you last saw them, marked on your compass. If you drop the contract they make their
own way home. When the race is won, story contracts stop: any you hold are called
off, except the winner's strain. The research amounts are world settings.

### Bases and territory

Each base has a strength from 0 to 100.

- Away from players, the war is played out as numbers every 4 in-game hours.
  Bases regain strength and raid their rivals' bases, and a raided base can
  change hands.
- Near a player (within 200 m, and for 30 seconds after they leave), a base is
  live. Guards stand there, as many as its tier plus 1 per 25 strength, and enemy
  squads attack it for real, coming at it from in front of its gate. Each guard
  that dies costs the base strength; its quartermaster, scientist and cook don't
  count. While a base is fighting players or
  rival NPCs, 1 or 2 more defenders arrive every 30 seconds where no player can see
  them appear (inside the base if they can, outside if not), up to 4 more than its
  usual guards, until its strength drops below 10. Guards don't get reinforcements
  while a player is working an assassination or rescue there.
- A base that drops to 0 goes to whoever brought it down: the raiding faction,
  or the faction of the player who killed its last guards. With neither, it
  falls and is open to anyone. A faction member who holds a fallen base for 30
  seconds claims it.
- Patrols of the local faction, and neutral wanderers, turn up near players in
  faction territory.
- A faction you're Hostile with may send a squad of 2 to 4 after you when you're
  within 1.5 km of one of its bases. They come from the direction of its nearest
  base and walk your way in short, wandering legs for up to 8 minutes, then go for
  you once they're within 50 m. The
  HUD shows how far away the nearest one is. The worse your standing, the more often
  they come (at most every 15 minutes per faction).
- Riflemen keep watch from the base's towers, 1 to 4 by strength, and are
  replaced once the fighting stops. They walk the catwalk from tower to tower,
  stop at each one for 20 to 40 seconds to look all around, then move on. Where
  the walk doesn't go all the way round (the watch post's and the truck stop's
  gates), they walk to the end and back. They watch all around and see out to
  65 m, so they pick off what comes at the walls from outside. Once they spot
  something they stop where they are and shoot.
- Bases have no trader protection, but inside a base's compound nobody can place
  blocks, pick them up, upgrade them, or swap them for anything but what breaking
  them or picking their lock leaves. Land claims can't go in a base or close
  enough to cover any of it, and don't harden base blocks. Members of the base's faction, and players Friendly
  or better with it, can repair damaged blocks by hand (a land claim's Repair All
  skips them); nobody repairs a fallen base.
  Anyone can still damage and break blocks, so bases can be raided.
- Each owned base has a supply chest beside its quartermaster. Members of the
  base's faction, and players Friendly or better with it, can open it, and so can a
  player on a Bandit job to rob it; others are turned away. Stock it with building materials (wood, cobblestone, concrete mix,
  forged iron, steel, and whatever else the base's blocks are made of) and, while a
  player is near, the base repairs itself from it: up to 5 blocks every 30 seconds,
  the most damaged first, then the lowest, then those nearest the chest. Damaged
  blocks are healed, broken-down blocks swapped back, and destroyed blocks put
  back as the fort was built, with their paint. Each repair takes what the claw hammer would. It pauses
  while the base is raided or its guards are fighting players or rival NPCs, and
  while the base has fallen. It never builds where someone is standing, and
  never replaces anything else in the gap, so blocks players put there stay.
  Containers that come with loot, beds, blocks wired to others such as a light
  switch, and blocks world generation picked at random (cars, lanterns) are only
  healed, never put back. A repair never brings anything down: a block standing on
  blocks all the way down to the ground goes back, and one that hangs off others (a
  roof, a ceiling, a ledge) only when the game's own stability check says it, and
  the span it hangs from, will hold. So does a block on the ground right beside a
  hanging one, such as the free end of a span, since the game counts its weight
  against the span. These are checked together, as the game will check them once
  they're all in, so two that only hold with each other go back in the same pass.
  The best supported go first, so a span is rebuilt outward from what holds it; a
  span already carrying all it can stays short. A hanging block bigger than one cell, such as a ceiling light, or one
  resting on a block the game treats as grounded when it isn't, such as a flotation
  block, is only healed. Terrain the
  fort is built on, such as asphalt, is filled back in. The chest can be broken,
  which spills what's in it; the server puts a new, empty one back.
- What you put in a supply chest earns standing with the base's faction when
  repairs use it, not when you put it in. Each 250 dukes' worth of your materials
  used (at the trader's price) is 1 standing, up to 10 a game day per faction.
  Repairs use the oldest donations of each material first, so your wood earns
  nothing while it sits unused, whoever's concrete gets spent. Taking items back
  out takes them off what you gave. Take out what others gave and you owe it
  back: what you put in next, in any base's chest, goes back to them first, so
  moving someone's donation out and in again doesn't make it yours. What was in a
  broken chest no longer counts, and what you gave a base earns nothing while
  another faction holds it. Its allies and rivals shift by their usual share. Credit past the day's cap, or
  earned while you're offline, is paid later: the next day, or when you're back.
- Zombies don't spawn inside a base (biome spawns and wandering hordes), but they
  can walk in. Blood moon hordes spawn as usual.

### A faction with no bases

A faction that loses its last base is broken, not gone. Everyone is told in chat
("The Duke has lost their last base."), and its members get a message of their own
saying what it means for them. While it's broken:

- It keeps its members and everyone's standing with it, and still shows on the
  faction screen, marked **(broken)**.
- It sends no new fighters: no guards, patrols, raids, or hunts. Its hunt squads
  call off the hunt. Its fighters still out (contract jailers included) finish the
  fight they're in, then leave once no player can see them (20 seconds after their
  last target or attacker, and never closer than 25 m to a player). Those not
  fighting leave as soon as no player can see them. A base its stragglers or members bring down falls rather than going
  to it.
- It has no quartermaster, so it gives no contracts. A contract it gave you still
  pays if you finish it, but the base it hurts can't go to the broken faction: at 0
  it falls. Dropping that contract, or failing it, costs you nothing.
- The Bandits' dead drops and job notes don't need a base, so they keep giving
  Bandit jobs while the Bandits are broken, on the same terms.
- Its members can leave it at no standing cost, at any quartermaster or with
  `faction leave`.

It comes back when it holds a base again: a member holds a fallen base for 30
seconds to claim it, or, now and then in the distant war (about 1 war round in 10),
it retakes a fallen base nobody is near. Player factions only come back by a claim.
Everyone is told when it's back.

### NPCs

NPCs are built like players, so they walk, run, aim, shoot, and swing like
players do. Each faction wears one uniform, so you can tell sides apart:

| Faction | Wears |
| --- | --- |
| Whiteriver | Commando armor |
| The Duke | Enforcer armor |
| Free Traders | Lumberjack armor |
| Bandits | Raider armor |
| Neutral wanderers | Preacher, Miner, or Athletic armor |

Officers always wear a helmet. Prisoners wear rags. The armor protects them, so aim
for the head.

Faction NPCs fight zombies, their faction's rivals, and players who are Hostile
with them or belong to a rival faction and aren't Friendly with them. A new player
gets 5 minutes before NPCs treat them that way, and a player respawning after death
gets 1 minute, in case the spawn point is next to a hostile base; no patrols or hunt
squads come for them meanwhile. Attacking a faction NPC ends it. Hunt squads also leave
players below level 5 alone, until they attack a faction NPC; the server remembers that
across relogs and restarts. NPCs spot you the way
zombies do: out to 60 m in good light, only closer in shadow or at night, and not through
walls. Anyone who attacks one gets fought back,
seen or not, and its friends nearby join in. Guards walk around their base,
raiders run to their target, and hunters search their way toward you. NPCs walk
and run slower than a player, and open unlocked doors. Gunners shoot at targets
they can see within their gun's range, including players on walls and roofs, and
stop once you're behind cover. Only your head showing over a wall? They aim for it.
Out of sight or out of range, they run after you until they have a shot again, but stop
a few meters short rather than run into you. While shooting they step closer, sideways, or back
(right away if you're within 4 m), except sentries and quartermasters, who hold their spot. They don't shoot through their friends
and can't hurt them.

Gunners carry real guns, with the gun's magazine and fire rate. They have no
spare ammo to loot, but they still run dry and reload, so a pause in the shooting
is your chance. Faction gunners carry pistols (40%), SMGs, pump shotguns or AK-47s
(20% each). Bandits carry pipe pistols, pipe shotguns, pipe rifles or pipe machine
guns. Neutral wanderers carry pipe pistols, double barrels or pipe rifles.
Officers carry an AK-47 (bandits a pipe machine gun), and sentries a hunting
rifle (bandits a pipe rifle). Shotguns only open up within about 20 m, rifles from
up to 60 m.

Each NPC is a rookie (40%), regular (40%) or veteran (20%). At 12 m a
rookie's shots land up to 0.8 m from your chest, a regular's up to 0.65 m and a
veteran's up to 0.55 m, so even veterans miss often. Closer in they get better,
down to 40% of that at point-blank range. Farther out, every miss gets wider. Moving makes it worse: either the NPC walking or you running. Rookies also
pause longer between shots, reload slower and take 1.5 seconds to open fire;
veterans take 0.6 seconds. Back on a target they just lost a clear shot at, any of
them fires again within 0.3 seconds.
Officers are always veterans. Zombies go after NPCs the way they go after bandits.

A hurt NPC patches itself up once the fight is over. Below 70% health, with nobody
to fight and no damage taken for 20 seconds, it kneels, wraps a bandage for a few
seconds, and gets 30% of its health back. Each NPC carries 3 bandages and never gets more, so hit and
run still wears guards down. Hit it or turn up while it's bandaging and it drops
everything to fight, keeping the bandage. Prisoners and quartermasters don't bandage.
The numbers are world settings (see [Settings](#settings)).

### NPC voices

NPCs talk, out loud, for everyone nearby to hear. Each one has one of six voices,
three men and three women, matching its body, and keeps it for every line. Each one
also has a personality: veteran, tired, bitter, joker, jumpy or cheerful. Its
personality has lines of its own, so two guards side by side sound like different
people. They don't talk over each other: no NPC starts a line while another within
50 m, or one a player near it could also hear, is talking, and none of them says
any of its last six lines again while it has others to say (when it hasn't, it picks
the one it said longest ago). None of it draws zombies.

| When | What they say |
| --- | --- |
| A guard, sentry, officer, patrol or wanderer with nothing to fight, every 45 to 120 seconds, with a player within 25 m | Fresh news if there is any (below). Otherwise their personality's own lines ("Check your corners. Then check them again."), their role's ("You can see the whole valley from up here. Nothing good in it."), their faction's war talk ("The Duke pays on time. That's more than Whiteriver ever did."), chatter anyone might say, or what people say about the lab leak ("They say it's in the air. Every breath, we're carrying it.") |
| Two of them on the same side standing within 8 m (35% of idle lines) | One asks the other something ("You ever think about going home?") and the other answers once they've finished ("Try not to. It doesn't help.") |
| News: a blood moon tonight, or one of their faction's bases attacked, lost or taken in the last 15 minutes (in the distant war, only a base changing hands counts) | "Sky's going red tonight.", "We lost a base. Good people were in there." Each NPC tells a piece of news once, and nobody within earshot of them repeats it for 10 minutes. A friend nearby may answer ("Don't remind me.") |
| An NPC of their own side died within 25 m in the last 2 minutes | Once their fight is over, one or two of them say something: "Somebody put one in their head. They'd want that." |
| You walk within 4 m of one that isn't fighting and doesn't treat you as an enemy (30% chance, at most every 2 minutes per NPC) | A greeting, sometimes in their personality's or their faction's words: "Good to see you.", "Oh. Hey. Long day.", "Mind your manners. This is the Duke's ground." |
| A prisoner, when you walk within 4 m (60% chance, at most every minute), and when you free them | "Hey! Over here! Get me out of here!", then "Thank you. I thought I'd die in there." |
| A hunt squad searching for you, every 15 to 30 seconds, one of them at a time, also while closing in on you before they see you | "Do you see them?", "You can't hide forever!" |
| A hunter that first sees you | "There you are!", "Nowhere left to run!" |
| An NPC that starts a fight, and every 10 to 20 seconds in one | "Contact! Contact!", "Hold the line!" |
| A gunner that starts to reload (40% chance) | "Reloading! Cover me!" |
| Its target dies (50% chance) | "Got one!" |
| It targets a special zombie | "Tank! Get back!", "Spitter! Watch the acid!" |

Quartermasters only greet people, speak for one of their own who died near them, and talk in a fight.
`cg say <npc id> <line group>` makes an NPC say a line from a group, for testing
(`cg say <npc id> chat` has it ask a friend standing close a question).

The voices are ElevenLabs premade voices: Callum, Adam, and Bill, and Sarah,
Matilda, and Lily. The clips are plain WAV files in `Voices/`
(`<line id>_<voice>.wav`, 16-bit PCM), so you can swap in your own recordings with
the same names.

## The race for the cure

What's in the air came out of a research lab, and the lab's scientists scattered
when it leaked. Each faction took one in, and each wants the cure for its own
reasons. The first to finish it decides what it's for.

- **The broadcast.** A few minutes after you first spawn, your radio picks up a
  message from the lab: a cure can be made, and the factions hold the pieces. A
  **Lab Broadcast** note with the whole message goes in your pack.
- **The scientist asks for you.** Once you join a faction, or reach Friendly with
  one, its scientist wants to see you. They're marked on your map and compass until
  you've talked to them. A player faction has no scientist until one is brought in
  from a rival base (a story contract from its quartermaster), so its research
  can't start before then.
- **Scientists** stand beside the quartermaster at their faction's tier 5 base, or
  its highest tier base if it has none. Walk up and press the interact key to talk:
  ask who they are, why their faction wants the cure, what they need, and how far
  along the research is. If their base falls, they move to the faction's next best
  base, and they move up when it takes a higher tier one.
- **Research.** Each faction has a cure research meter, 0 to 100%, shown on the
  faction screen. Mutant samples handed to a quartermaster add to it (1% each), and
  so do [story contracts](#story-contracts), which can also steal a rival's
  research or set it back. The
  NPC factions also work on their own: left alone, one finishes in about 60 game
  days. When a blood moon ends, every NPC faction gets 6% more (less if blood moons
  come every few days), and every faction
  gets half again of what players brought it since the last one. A faction with
  no bases has its research on hold.
- **The race.** An NPC faction nobody plays for wins the moment its research
  reaches 100%. A faction with players in it (members, or a player faction) has
  to make the cure itself first (below). Either way everyone hears about the win,
  whether they joined a faction or not, and after that nobody else's research
  moves. Then the world changes (see [After the cure](#after-the-cure)).

### Making the cure

When your faction's research reaches 100% and its scientist has the original
strain from ground zero (a [story contract](#story-contracts)), any member can
ask the scientist to make the cure: talk to them and pick "We have the research
and the strain. Make the cure." Only one faction can be making it at a time.

- **It sets off a blood moon tonight**, at the scientist's base (the faction's tier
  5 base, or its highest tier one). Ask during the day and the sky goes red at
  dusk; ask after dusk and it goes red at once. The blood moon that was due still
  comes as planned. You can't start it during a blood moon.
- **It's the worst night yet.** The horde is twice the size of a normal blood
  moon's, and the base draws three times the specials.
- **Every rival comes for it.** Every other faction that isn't your ally sends
  squads at the base all night, a wave every couple of minutes, and their players
  are told where it is, so they can join in. A base nobody is near loses strength
  to them anyway.
- **Hold the base until morning** and keep the scientist alive. When the red sky
  clears with your faction still holding the base, the cure is made and your
  faction wins the race.
- **If the base falls or the scientist dies** that night, the strain is lost (it's
  back at ground zero) and the research is kept. Fetch the strain again and try
  another night.
- A server restart in the middle of the night doesn't end it: the night carries
  on when the server is back.

The faction screen shows a faction whose research is done ("Research done: make
the cure", or "needs the strain"), and the one making the cure tonight.

### After the cure

The world carries on after the race, changed by it. Everyone is told what changed
(players who were away hear it when they're next in the world), the winner's row
on the faction screen says which ending it chose, and NPCs and quartermasters talk
about it.

- **The cure is in the air** (unless the Bandits won). Nobody goes down or turns
  any more, players included: a body shot just kills. The dead who already rose
  stay. Ground zero stops breeding specials, and no special joins a horde outside
  a blood moon.
- **Blood moons thin out.** They keep coming, but each one after the cure has a
  smaller horde and fewer specials than the last: 20% less each time, down to 40%
  of a normal horde and no specials at all.
- **The winner's ending:**

  | Winner | What changes |
  | --- | --- |
  | Whiteriver | The cure is given out free and settlements come back: half the wandering hordes never come, and Whiteriver patrols walk the roads near its bases. |
  | The Duke | The cure goes to the loyal. On roads near the Duke's bases, a checkpoint of three guards stops anyone who isn't the Duke's (anyone the Duke's people shoot on sight anyway gets no offer): talk to a guard and pay 50 dukes for a day's passage, or turn back. Go through without paying, hang about at the guards, or say you won't pay, and they open fire. |
  | Free Traders | The cure is sold and markets come back: every trader stocks about twice as much and sells Doses of the Cure, which heal like a first aid kit, stop bleeding and treat infection like a strong dose of antibiotics. |
  | Bandits | They burned the cure. The air never clears: the dead keep rising, specials keep coming, and every blood moon is 15% bigger than the last, up to twice a normal one. |
  | Your player faction | Its members vote at its scientist, within a game day of the win, for one of the three peaceful endings above, which its own NPCs then run. A tie goes to free, then the Duke's way, then markets; with no votes, the cure is given out free. |

## The Contested Ground preset

New games default to the **Contested Ground** sandbox preset. It's vanilla
Adventurer difficulty with these changes:

| Option | Vanilla | Contested Ground |
| --- | --- | --- |
| Entity Health Bars | No | Yes: the health of the enemy you aim at, at the top of the screen |
| Show Entity Damage | No | Yes: damage numbers float up from what you hit |
| Blood Moon Frequency | 7 days | 3 days |
| Blood Moon Range | 0 days | 7 days, so each blood moon lands 3 to 10 days after the last |
| Blood Moon Count | 8 per player | 6 per player |

You can still pick another preset or change any option on the new game screen.
Health bars and damage numbers are world options, so they're on or off for
everyone in the world; the game has no per-player setting for them.

## Traders

Traders stay open around the clock: no closing time, and nobody gets sent out
of the compound at night. The map shows "Traders: Open all day, closed blood
moon nights" instead of the next opening or closing time. This is part of the
mod, not the preset, so it applies to every world and server.

- Traders close for the blood moon night, from ten minutes before dusk until
  dawn. They warn first, send players out of the compound, and won't talk
  until morning.
- The **Trader Hours** sandbox option only matters on "Always Open", which
  keeps traders open through the blood moon too.
- Vending machines work as in vanilla.
- Each trader's yard has a Bandit dead drop, and every trader sells Bandit job
  notes (see [Getting on with the Bandits](#getting-on-with-the-bandits)). The server
  puts the dead drop there the first time a player comes near the compound, on any
  world: generated, pregenerated, or Navezgane, new or already played.

## Blood moons

During a blood moon:

- Special zombies spawn near every live base and head for it. Each one inside a
  base drains its strength until it's killed.
- Bases no player came near during the night lose 10 to 40 strength by morning,
  and may fall.

### Special zombies

| Zombie | What it does |
| --- | --- |
| Tank | Huge and very tough. Tears through walls and throws whoever it hits. |
| Jogger | A fast runner that chases you down. Also shows up in blood moon hordes, and now and then in a wandering horde. |
| Spitter | Spits acid that eats through walls. |
| Snatcher | Grabs a player and drags them away from their group for a few seconds. Kill it to break free. |

On a blood moon every special drops a **mutant sample** (a Tank drops 3). On
other nights only about 1 in 10 does. Traders buy them, and quartermasters take
them for standing and cure research.

## The lab and the story POIs

The dead walk because of a lab leak: the Calder Ridge Laboratory was working on an
inhaled treatment when a storm took out its power and the agent went up the
exhaust stack. Four kinds of place out in the wilderness hold what the faction
scientists need for a cure, and what the lab team left behind.

| Place | Tier | What's there |
| --- | --- | --- |
| Calder Ridge Field Clinic | 2 | A grange hall turned field clinic, with triage tents out front. The clinic's case files are in the doctor's office. |
| Air Monitoring Station 14 | 3 | A research station with a lattice weather tower. The filter cartridges from the day of the leak are on the lab's analysis bench. |
| Evacuation Point C | 4 | A school gym where the lab staff were evacuated. The lab's hard drives are in an equipment case in the command post. |
| Calder Ridge Laboratory (ground zero) | 5 | The lab itself, the biggest POI in the mod. The original strain is in Freezer 4, down in the core. |

Quartermasters send you to them; vanilla traders don't. Each has drivable salvage
cars or trucks parked outside, and loot of its own: medical supplies at the clinic,
electronics at the station, ammo, car parts and repair kits at the evacuation point.

Every world gets at least one of each, with ground zero exactly once. On a
generated world they come from world generation, and the server places ground zero
the first time the world starts. On Navezgane, pregenerated maps, or a world from
before this version, the server places one of each kind on flat open ground away
from towns, traders and roads, somewhere nobody has explored yet. It shows up once
you get there.

**Notes and audio logs.** Each place has a lab team member's case with notes and a
pocket recorder in it. Read a note from your inventory (or use it in hand); it
isn't used up. Play a recorder the same way, and play it again to stop it. Only
you hear it, and its words are in the item's description. Together they tell what
the lab was making, who paid for it, how it got out, and where the team went.

**Ground zero.** The air is thickest at the lab. While anyone is inside its fence,
the agent keeps changing the dead: specials (Tanks, Joggers, Spitters and
Snatchers) turn up in its rooms every 30 to 60 seconds, a few at a time, and come
looking for you, as long as the server is under its zombie limit. You'll see a green haze and a **Thick Air** note on the HUD while
you're there.

## Starter kit

A new character starts with primitive armor (all four pieces, already worn), a
pipe pistol and 80 rounds of 9mm ammo, along with 2 jars of boiled water, a can of
chili, a torch, a first aid bandage and 3 bandages. There's no note from the Duke
and no White River starter quest: Contested Ground opens with the lab's broadcast
instead. The kit is quality 1. You get it when your character first joins the
world, not when you respawn or rejoin. With the Permadeath death penalty, dying
wipes your character and you get the kit again, like vanilla's starting items.

## Arcade machines

Fifteen arcade machines for building POIs, in the creative menu under Decor
(search "arcade"). None of them are placed in the world yet. They are long
dead: no power, no loot, and a wrench gets electrical parts, polymers and wood
out of them.

| Block | Machine | Size (w x h x d) |
| --- | --- | --- |
| `cgArcadeUprightSpace` | Void Lancer, a classic black upright | 1 x 2 x 1 |
| `cgArcadeUprightGator` | Gator Gulch, a yellow cartoon upright | 1 x 2 x 1 |
| `cgArcadeUprightLunar` | Lunar Freight, a 70s woodgrain upright | 1 x 2 x 1 |
| `cgArcadeFighter` | Knuckle Kings, a wide two-player cabinet | 1 x 2 x 1 |
| `cgArcadeGunShooter` | Graveyard Shift, a light-gun cabinet | 1 x 2 x 1 |
| `cgArcadeRacer` | Dust Devil Rally, a sit-down racer | 1 x 2 x 2 |
| `cgArcadeCocktail` | Crumb Chasers, a cocktail table | 1 x 1 x 1 |
| `cgArcadePinballMine` | Mother Lode pinball | 1 x 2 x 2 |
| `cgArcadePinballHowl` | Night Howler pinball | 1 x 2 x 2 |
| `cgArcadeAlleyRoller` | Alley Roller (roll balls up a lane into rings) | 1 x 2 x 3 |
| `cgArcadeAirHockey` | Polar Puck air hockey | 1 x 2 x 2 |
| `cgArcadeClaw` | Lucky Grab claw machine | 1 x 2 x 1 |
| `cgArcadeHoops` | Buzzer Beater basketball | 1 x 3 x 2 |
| `cgArcadeWhack` | Gopher Gulch whack-a-gopher | 1 x 2 x 1 |
| `cgArcadeTokens` | Token machine | 1 x 2 x 1 |

The games and their artwork are made up for the mod. A machine's front faces
whoever places it.

The models are prefabs in the asset bundle `Resources/CgArcade.unity3d`, so both
the server and every player need the mod.

## Casino games

Thirteen casino pieces for building POIs, in the creative menu under Decor
(search "casino"). None of them are placed in the world yet. They are long
dead like the arcade machines: a wrench gets electrical parts, scrap iron and
polymers out of the machines, and wood and cloth out of the tables. A slot
machine sometimes still holds a few Duke's Casino Tokens.

| Block | Piece | Size (w x h x d) |
| --- | --- | --- |
| `cgCasinoSlotTumbleweed` | Lucky Tumbleweed, a western reel slot with a pull handle | 1 x 2 x 1 |
| `cgCasinoSlotAtomic` | Atomic Sevens, a 50s reel slot with a pull handle | 1 x 2 x 1 |
| `cgCasinoSlotPaydirt` | Paydirt, a gold-rush reel slot with a pull handle | 1 x 2 x 1 |
| `cgCasinoVideoDoubloons` | Deep Sea Doubloons, an upright video slot | 1 x 2 x 1 |
| `cgCasinoVideoCosmic` | Cosmic Cash, an upright video slot | 1 x 2 x 1 |
| `cgCasinoVideoPoker` | Aces High, a slant-top video poker machine | 1 x 2 x 1 |
| `cgCasinoSlotStool` | A swivel stool for the slots | 1 x 1 x 1 |
| `cgCasinoJackpotSign` | Progressive jackpot sign; set it on top of two slots | 2 x 1 x 1 |
| `cgCasinoTableRoulette` | Roulette table (double zero) with its wheel | 2 x 1 x 1 |
| `cgCasinoTablePoker` | Oval poker table, a hand left on the felt | 2 x 1 x 1 |
| `cgCasinoTableBlackjack` | Blackjack table with a card shoe and chip rack | 2 x 1 x 1 |
| `cgCasinoTableCraps` | Craps table with dice and a stick | 3 x 1 x 1 |
| `cgCasinoMoneyWheel` | Big-six money wheel on its counter | 2 x 3 x 1 |

The games, artwork and the Lucky Buzzard Casino on the felt are made up for the
mod. A piece's front faces whoever places it; at the tables that is the players'
side, with the dealer's side away from you.

The models are prefabs in a second asset bundle, `Resources/CgCasino.unity3d`.

## Lab props

Nine pieces of lab equipment, in the creative menu under Decor (search "lab").
Ground zero uses all of them, and the field clinic and the air monitoring station
use a few. They're dead like the arcade machines: a wrench
gets scrap iron, mechanical and electrical parts out of them.

| Block | Piece | Size (w x h x d) |
| --- | --- | --- |
| `cgLabFreezer` | Ultra-low sample freezer, shut. It holds what a steel fridge holds, and once emptied it stands open. | 1 x 2 x 1 |
| `cgLabFreezerAjar` | The same freezer, its door left open and nothing in it | 1 x 2 x 1 |
| `cgLabAutoclave` | Steam autoclave with a round pressure door, its lines up to the ceiling | 2 x 3 x 3 |
| `cgLabBioCabinet` | Biosafety cabinet on its stand, the sash glass smashed | 2 x 2 x 1 |
| `cgLabFilterBank` | Exhaust HEPA filter housing, its duct up to a ceiling 3 blocks up | 2 x 3 x 1 |
| `cgLabFilterBankOpen` | The housing with its doors off and its filters on the floor | 2 x 3 x 1 |
| `cgLabDeconShower` | Decontamination shower panel. Its back goes against a wall. | 1 x 3 x 1 |
| `cgLabChamberPort` | A steel wall block with a round viewing port, as hard as steel | 1 x 1 x 1 |
| `cgLabChamberHatch` | A test chamber's pressure door, blown out and lying on rubble | 2 x 1 x 2 |

Freezer 4 at ground zero, where the original strain is, is a third freezer:
the one still running, with frost on its door. It hums, and its display (-79) and
alarm lamp glow in the dark. It's the story block `cgStoryStrainFreezer`, not in the creative menu.

The models are prefabs in a third asset bundle, `Resources/CgLab.unity3d`.

## Rail props

Five pieces of railway gear for the rail yard, in the creative menu under Decor
(search "rail"). A wrench gets scrap iron out of them.

| Block | Piece | Size (w x h x d) |
| --- | --- | --- |
| `cgRailSemaphore` | Semaphore signal at stop on a lattice mast, its arm out to the left | 1 x 8 x 1 |
| `cgRailWaterColumn` | Cast-iron water column, its arm and leather bag reaching 3 blocks to the left | 1 x 4 x 1 |
| `cgRailSignalHead` | Three-light signal head. Its back bolts to what's behind it, so it can hang. | 1 x 1 x 1 |
| `cgRailLeverFrame` | Signal box lever frame, sixteen levers in their colours | 6 x 2 x 1 |
| `cgRailWheelset` | A freight car's wheelset off its truck | 2 x 1 x 1 |

The arms have no collider, so they hang over a road or a platform without
blocking it. The models are in `Resources/CgRail.unity3d`.

## Seat machines

The big machines in two of the faction seats, in the creative menu under Decor.

| Block | Piece | Size (w x h x d) |
| --- | --- | --- |
| `cgMillWaterwheel` | The mill market's old wheel, dry, a few buckets and a spoke gone. Its axle runs out of the right side. | 2 x 5 x 5 |
| `cgMillStones` | A pair of millstones on their timber hurst, with the hopper and the meal spout | 3 x 2 x 3 |
| `cgYardCrusher` | The salvage yard's car crusher, a car flattened in its bed and the press held up | 7 x 7 x 3 |
| `cgYardCrane` | A yard crane's lattice mast and jib. The jib and the magnet reach 7 blocks to the left. | 2 x 10 x 1 |

The mill's two are wood. A wrench gets scrap iron out of the salvage yard's.
The jib and the magnet have no collider, and the crusher's bay is open. The models are in `Resources/CgSeat.unity3d`.

## Air station instruments

Three instruments for Air Monitoring Station 14, in the creative menu under
Decor. A wrench gets scrap iron and electrical parts out of them.

| Block | Piece | Size (w x h x d) |
| --- | --- | --- |
| `cgAirMetHead` | The top of a met tower: a railed grating, cup anemometer, wind vane, radiation shield, red obstruction light and lightning rod | 2 x 3 x 2 |
| `cgAirInlet` | A PM10 sampler inlet on its three-legged stand and a concrete paver | 1 x 2 x 1 |
| `cgAirHiVol` | A high-volume air sampler in its peaked aluminium shelter | 1 x 2 x 1 |

The models are in `Resources/CgAir.unity3d`.

## Salvage cars

Some of the cars by the roads and in towns can still be got going: about one in
four of the cars the game places in a spot (sedans, SUVs, minivans, pickups,
box trucks) is a salvage car instead. There are six, with the proportions of
real cars of their kind and made-up styling:

| Car | Like | Seats | Trunk |
| --- | --- | --- | --- |
| Hatchback | a compact five-door | 4 | 27 slots |
| Sedan | a midsize four-door | 4 | 36 |
| Station Wagon | a midsize estate | 4 | 54 |
| Pickup Truck | a full-size crew cab | 4 | 70 |
| Cargo Van | a full-size high-roof van | 2 | 90 |
| Box Truck | a 15 ft moving truck | 2 | 120 |

No two look the same. Each car's look is rolled from where it stands: one of
32 paints, how far its paint has rusted through, how much grime and dust lie on
it, how faded it is, which of its wheels it wears and which windows are broken.
Now and then one has a door or hood from another car, or still in primer. Some
vans, box trucks and pickups belong to a (made-up) company and wear its livery,
and the odd sedan or hatchback is a taxi or a driving school's car. Builders
can still pick a paint: each car has a block per colour beside the one that
rolls everything.

Hold E on one for what you can do with it:

- **Look it over**: opens the car's report. It shows the car, its paint and
  how it has been kept, then a row each for the engine, battery, tyres, gas tank,
  gas and ignition: a bar for its condition, what fixing it takes, and whether
  you have that on you. At the bottom it says what still stops the car from
  being driven. In a trader's compound, a faction base or someone else's land
  claim it says you can work on the car there but not take anything from it. Its buttons do what the hold-E menu does (repair, fit, take out,
  siphon, hotwire, drive it away). After a timed job the report opens again on the
  same car. It keeps up with changes while open, someone else's too, and closes
  when you walk away.
- **Siphon the gas** with a siphon hose (crafted from polymer scrap and duct
  tape, or found in garages and cars). The gas comes out into gas cans.
- **Hotwire** it with a wire tool, if the keys aren't in it (about one in eight
  has them). The battery must work. Each level of Grease Monkey makes it more
  likely to work; a wrong pair of wires can set the alarm off, which calls in a
  few of the dead.
- **Repair the engine** with a repair kit (each one is +30%) and a wrench,
  ratchet, impact driver, claw hammer or nail gun in your pack. The engine needs
  25% to run.
- **Fit a battery** (a lead car battery) when its battery is dead, or **take the
  battery** out of a car whose battery still works.
- **Fit a tyre** for each flat one, or **take a wheel** off a car to get a tyre.
  Flat tyres show on the car.
- **Patch the tank** with 2 duct tape when it leaks.
- **Drive it away** once nothing stops it. The car becomes one you can drive,
  looking just as it did by the road, with the gas that was in it, and the engine's condition as its
  health. Whatever was in the glovebox goes into the trunk, and you own the car:
  lock it, refuel it with gas cans and repair it with repair kits like a 4x4. It
  can't be picked up into your pack.

The cars start in a state rolled from the world seed and their place, so every
player sees the same car, and it only changes when someone works on it.

Every car in the game holds gas now, from none to 150 (up to 100 to 200 on the salvage
cars, by size), which a siphon hose takes out; scrapping a car with a wrench no
longer gives gas. Scrapping one gives the odd tyre instead.

The models are in `Resources/CgCars.unity3d`, so both the server and every player
need the mod. `cgcar` in the console shows the state and commands of the car
you're looking at, and runs one by name; `cgcar look` says how it is dressed.

## Headshots and body shots

When a player hits a living target:

- Headshots do 3x damage, up from vanilla's 2x.
- Chest, arm, and leg hits do 75% damage.

This covers guns, bows, melee, and PvP. Perks add on top, and the world's
Headshot Multiplier option still multiplies headshots.

## Downed and bleeding out

Everyone breathed in the agent, so only a headshot kills outright. Any other
killing blow, on a player or a faction NPC, leaves them down instead. (With the
game's Headshots Only or Headshot Finisher setting, a body shot on an NPC does
what vanilla does and doesn't down it.)

- **Players** who are down crawl slowly, can't use weapons, tools, ladders or
  vehicles, and see the world blur and grey. The Downed buff counts down the 60
  seconds until they bleed out and die (see [The dead rise](#the-dead-rise)).
  Others see them propped up on their back, a hand on the wound.
  Another player can pick them up by holding the interact key on them for 5
  seconds, which gets a bandage out: it isn't one of yours and isn't used up, and
  what you held is back in your hands afterwards. Faction NPCs pick up players in their faction, an allied one, or
  Friendly with them. A first aid kit used on
  yourself while down stops the bleeding and gets you up 10 seconds later;
  bandages don't. You get up with a quarter of your health.
- **NPCs** who are down fall onto their back, propped up on one arm with a hand on
  the wound, and bleed out in 30 seconds. Their own side and allies kneel by them
  with a bandage and pick them up, once no enemy of theirs is within about 15 m.
  Players can pick up any NPC whose faction doesn't shoot them on sight, and
  neutral wanderers.
- Zombies and NPCs leave someone who is down alone. Players and faction NPCs can
  still finish them off: any hit from one kills, and a headshot still counts as a
  headshot. Zombies and animals can't (a vulture that still gets a peck in does
  nothing). A
  blow in the first second and a half doesn't count, so the rest of a burst or a
  zombie's next swing doesn't finish you the moment you go down.
- Killing a faction's NPC only costs standing and base strength once they
  actually die, finished off or bled out, and it counts for whoever downed them.
  Downing and picking up someone again earns nothing.
- Logging off while down doesn't save you: you're still down when you come back,
  with the time you had left. Players can't pick anyone up through a wall or a
  shut door.

The times are world settings (below). A downed prisoner who dies fails a Rescue
contract, so pick them up.

## The dead rise

A player or faction NPC who dies of anything but a headshot gets back up 5 to 10
seconds later as one of the turned. A turned body looks as it did in life, face,
uniform and all, so a guard can rise inside its own base and you can tell whose
it was. It walks, swings and falls like a zombie, though: each one gets one of six
zombie walks at random. It moves slower than the living, claws with its bare hands, and goes after
every player and NPC it sees, whatever their side. Its armor is only for show.
Zombies, turrets and motion sensors treat it as a zombie. Killing it costs no
standing, and it drops what the NPC would have.

- **Players** who bleed out, or are finished off while down by anything but a
  headshot, rise too, with their own face and the armor they died in. They respawn
  as usual. The body carries the pack vanilla would have dropped: kill it and the
  pack drops where it falls, as your backpack, marked on your map. Anyone can loot
  it. If nobody is near, the body goes away and comes back with the pack when a
  player is close again, across restarts too.
- **Prisoners** who die still fail the Rescue contract. Their body is just another
  turned.
- **Scientists** go down like anyone, but don't rise: they come back after a fight
  as before.

Once the cure is out, nobody goes down or turns any more: a body shot just kills.
Bodies that already turned stay.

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
| NPC bandages | 3 | 0 (none) to 10 |
| NPCs bandage below | 70% health | 10% to 100% |
| NPC bandage wait | 20 s out of a fight | 5 s to 120 s |
| NPC bandage heal | 30% of full health | 5% to 100% |
| Player bleed-out time | 60 s | 10 s to 300 s |
| NPC bleed-out time | 30 s | 5 s to 300 s |
| Pick-up time | 5 s | 1 s to 30 s |
| First aid kit time while down | 10 s | 1 s to 60 s |
| War pace | 100% | 0% (no distant war) to 200% |
| NPC patrols | 100% | 0% (none) to 200% |
| Blood moon specials | 100% | 0% (none) to 200% |
| Hunt squads | 100% | 0% (none) to 200% |
| Rival research (game days) | 60 | 10 to 200 |
| Blood moon research | 6 | 0 to 20 |
| Blood moon bonus for players' work | 50% | 0% to 200% |
| Research per sample | 1 | 0 to 5 |
| Samples on other nights | 10% | 0% to 100% |
| Lab broadcast delay (minutes) | 3 | 0 to 30 |
| Research per rescued scientist | 5 | 0 to 20 |
| Research per researcher brought home | 8 | 0 to 20 |
| Research stolen per theft | 5 | 0 to 20 |
| Research lost per wrecked lab | 5 | 0 to 20 |
| Research per story site recovery | 6 | 0 to 20 |
| Ground zero specials | 100% | 0% (none) to 200% |
| Cure night horde | 2x | 1x to 4x |
| Cure night specials | 3x | 1x to 5x |
| Cure night raids | 100% | 0% (none) to 300% |
| Cloud thinning per blood moon (after the cure) | 20% | 0% to 100% |
| Smallest horde after the cure | 40% | 0% to 100% |
| Fewest specials after the cure | 0% | 0% to 100% |
| Bandit ending: blood moons harder by | 15% | 0% to 100% |
| Bandit ending: hardest blood moon | 2x | 1x to 4x |
| Whiteriver ending: hordes that don't come | 50% | 0% to 100% |
| Whiteriver ending: road patrols | 100% | 0% (none) to 200% |
| Duke ending: toll in dukes | 50 | 0 to 1000 |
| Duke ending: guards per checkpoint | 3 | 1 to 6 |

On a dedicated server, Gears keeps them in `WorldModSettings.xml` in the save
folder. Without Gears, the defaults apply.

Blood moon timing, health bars, and damage numbers stay in the game's own sandbox
options, on the same New Game screen.

## Commands

Players can use the console (F1):

```text
factions                 open the faction screen
faction                  your standing with every faction
faction join             join the faction whose base you're at
faction leave            leave your faction
faction contract         show your contracts, or open the list of contracts here (a base or a Bandit dead drop)
faction contract list    open the list of contracts here even with a contract
faction contract abandon drop your contract
faction contract abandon story   drop your story contract (free)
```

Admins have `cg` for testing: `cg status`, `cg tick`, `cg bloodmoon`,
`cg capture`, `cg strength`, `cg standing`, `cg member`, `cg found`, `cg disband`, `cg npc`, `cg npcs`,
`cg special`, `cg raid`, `cg hunt`, `cg debug`, `cg perf`, `cg observe`, `cg posts`, `cg chest`, `cg cook`,
`cg deaddrops`, `cg storypois`, `cg rebuild`, `cg say`, and `cg selftest`.
Run `help cg` for details. The story has its own admin command, `cgstory`: on its
own it lists every faction's research and where its scientist is, and
`cgstory set`, `add`, `scientist`, `bloodmoon`, `player`, `broadcast`, `step`,
`samples`, `turnin` and `meet` change or test it, `cgstory offers`, `take`,
`give`, `drop` and `data` test story contracts, and `cgstory strain <faction>`
and `cgstory cure [start <faction>|fail|finish]` test making the cure (`help cgstory`).
`cgending` shows the ending, how big blood moons are now, the Duke's checkpoints and
where each player stands; `cgending set <free|rule|markets|lost|vote>`, `resolve`,
`vote`, `moons` and `trader` (restock the nearest trader and count its doses) test it. `cgdowned` lists
who is down; `cgdowned hit <id> <damage> [head|body] [from id]` hits an entity as a
blow would, `cgdowned up <id>` picks someone up, and `cgdowned turning [on|off]`
lists who is rising and turns downing and rising on or off (what the cure will do).
To see NPCs in action:

- `cg raid` sends a rival squad at the faction base you're nearest (you need to be
  within 200 m of it, and it needs guards to fight).
- `cg hunt` sends a hunt squad after you.
- `cg npc duke ranged` spawns a Duke gunner in front of you.
- `cg npcs` lists every NPC with its health, target, and what its AI is doing.
- `cg found player1 Rust Saints` founds a player faction for you, free and
  anywhere; `cg disband <id or whole name>` ends one.
- `cg deaddrops` lists every trader compound with its Bandit dead drop, and places
  any missing in the compounds that are loaded.
- `cg storypois` lists the story POIs with where they are and where their objective
  is, and how many specials ground zero has going. `cg storypois restock` puts the
  data (or the strain) back in each loaded objective that lost it.
- `cg chest <base>` shows the base's supply chest, what's in it that was
  donated and not used yet, and what the base needs, with costs. `cg chest <base> add resourceConcreteMix 50` stocks it,
  `cg chest <base> wreck 6` breaks blocks beside it, and `cg chest <base> repair`
  runs a round of repairs now.
- `cg cook <base>` shows the base's cook and their spot, the pantry and what's in it, what they'll make next (or
  why nothing), what members told them, and how many dishes are due. `cg cook <base> add foodRawMeat 10` stocks
  the pantry, `cg cook <base> empty` empties it, `cg cook <base> now 3` cooks three dishes at once, `keep <n>`,
  `like <dish>`, `never <dish>` and `forget` set what members would tell them, and `dishes` lists every recipe the
  cook knows.

NPCs only attack their enemies: zombies, rival factions' NPCs, and players who are
Hostile with them or in a rival faction and below Friendly with them. To get shot at, make yourself Hostile, for
example `cg standing duke -80`.

`cg debug` makes the host or server write NPC diagnostics to the game log (lines
starting with `[CG-NPC]`): targets, attacks, hits, walks, and a snapshot of each NPC
near a player every 5 seconds. They're off until then, and `cg debug` again turns them
off.

`cg perf start` measures how long the mod's systems and its costliest checks take, `cg perf`
shows it so far, and `cg perf stop` ends it.

## Installation

1. Copy `contested-ground` into `<game>/Mods/`. For multiplayer, install it on
   the server and every client.
2. Restart the game or server.

Gears is optional. If you use it, install it everywhere too. A client without
it deals damage with the defaults instead of the server's settings.

Dedicated servers don't use presets. To get the same settings, set this in
`serverconfig.xml`:

```xml
<property name="SandboxCode" value="AAAJABJACJADJANBAOBARFBNCBWDBXFBZB"/>
```

That's vanilla's default Adventurer code with `ANB` (health bars), `AOB` (damage
numbers), `BWD` (blood moon frequency 3), `BXF` (range 7), and `BZB` (count 6)
added. If your server already uses a custom code, add those five to the end of
it instead, and first delete any entry it already has for the same option (the
same first two letters, like `ANA`): the game refuses a code that sets an option
twice.

Uses a Harmony DLL, so EAC must be off.

Base ownership and strength, and each player's standing, membership,
contract, and supply chest donations, are saved in `ContestedGround.xml` in the save folder. The server keeps
that player state itself, so a modified client can't change it, and it isn't lost
when a player leaves before their game catches up. On the first load of a save from
an older version, each player's standing, membership, and contract carry over the
first time they join. A world
generated with the mod needs it installed: the bases are its prefabs. Saves from
older versions, whose bases were trader compounds, rebuild their bases from the
forts on load (a pregenerated world ends up with none).

## Building

```sh
./build.sh /path/to/7-days-to-die
```

This builds `Harmony/ContestedGround.csproj` and copies `ContestedGround.dll`
into the mod folder.

The NPC voice lines are in `Harmony/VoiceGen/lines.md`.
`Harmony/VoiceGen/generate_voices.py` records the missing clips with ElevenLabs
(it needs `ffmpeg` and an API key in `~/.config/elevenlabs/7dtd-mods.env`) and
writes `Config/sounds.xml` to match. `--dry-run` shows what it would record and
how many characters that costs, and `--placeholder` writes short tones instead,
for testing.

The arcade machines, casino games, lab, rail, seat and air station props are
built by the Blender scripts in `Harmony/ArcadeGen` and packed into
`Resources/CgArcade.unity3d`, `CgCasino.unity3d`, `CgLab.unity3d`,
`CgRail.unity3d`, `CgSeat.unity3d` and `CgAir.unity3d` by the Unity project there
(see its README).

## Verification

Checked on a headless v3.4 dedicated server:

- The mod loads, every XML patch applies, and `cg selftest` passes: every
  entity class, item, buff, map marker, base prefab, dialog, XML-named C# type,
  NPC outfit, and NPC voice sound node resolves.
- A new 6k generated world placed all five forts, 12 in all, at every rotation.
  They became 12 bases, split 3/3/3/3, and survive a restart unchanged. A save
  from the trader-compound version rebuilt its bases from the forts.
- On every fort and rotation checked, the sentry posts land on the tower floors
  with room to stand, and the quartermaster's spot is on the ground floor.
- Every point on the sentries' rounds (12 forts, all five kinds, all four
  rotations) has a floor and room to stand, and the sentry AI, driven point by
  point, goes round in order and stops only at the towers.
- Bases get their tier from their fort, and a rebuild seeds three factions from
  that world's three prisons and the fourth from the Crack-a-Book farthest from
  them.
- The Duke's Casino (0.16.0): new 6k generated worlds placed one casino (two
  before it was capped at one), and the Duke started from it. On the generated
  casino at rotations 0 and 2 every sentry post and round point has a floor and
  room to stand, the quartermaster's spot is the floor in front of the cashier's
  cage, nothing in the lot would fall, and a live base filled with Duke guards,
  sentries walking the wall, the quartermaster and the supply chest.
- Bases near an observer fill up with guards, sentries on their towers, and a
  quartermaster.
- War ticks capture bases, blood moon losses make bases fall, and admin
  captures and strength changes report correctly.
- The base rules refuse placing blocks (also over grass, or a big block reaching
  in from outside) and nearby land claims, upgrades (also skipping a tier),
  pickups, and repairs by outsiders or at a fallen base, and allow damage,
  breaking, downgrades and doors. None of the game's 1533 downgrades counts as
  building. A
  placement sent by a client is dropped and put back. A block swapped for one
  that isn't its downgrade (cobblestone to bedrock), a downgrade that turns a big
  block, and a change to one of a big block's other cells are refused, while all
  1579 downgrades, lock pick downgrades and placeholder picks still go through.
  A reset that answers an older change than the client's latest to that cell is
  dropped, and the server answers that client's later changes there for 10
  seconds, so the last answer is for the latest change. Spawn points in a base, or
  within 4 blocks of it, are rejected.
- The UI patches' XPaths all match the vanilla XUi files.
- Player faction state saves and loads across a restart, a player from an older
  save imports their standing, membership, and contract from their cvars once, and a
  client's change to those cvars is dropped while other cvars still go through.
- With a placeholder clip for every line and voice, the server reads all 318
  clips and `cg selftest` finds a sound node for each (756 clips since the
  personalities, roles and news lines). NPC voice triggers fired
  when targets, reloads, and kills were forced on guards: a line when a fight
  starts and every 10 to 20 seconds in it, reloads and kills at about their
  chances, the right line for each special zombie, and only one of two guards
  4 m apart talking at once.
- NPC personalities and news (v3.5 server, AI kept running by an anchor, a
  stand-in player): two guards put 2 m apart traded a question and its answer, in
  their own voices, three times running; a captured base, an attack and a blood moon
  day turned into "We lost a base", "Patch the walls" and "Sky's going red tonight"
  from guards on their own; a guard's friend 20 m away spoke up for them when they
  died, and one 27 m away didn't; a prisoner called out when the player came close.
- Talking to NPCs, with a v3.5 game client (the agent client) on a v3.5
  dedicated server: pressing the interact key on a guard opened the talk with
  their greeting shown above the topics; each topic brought the server's answer
  (the three nearest bases with their holders and strength, the war, the
  guard's own story, the outbreak), also after the guard had walked a few
  metres off. A quartermaster's dialog opened after the server's check, showing
  their opening line, and its "Heard anything lately?" went on to the talk. At
  Hostile, the interact key gave "Whiteriver won't talk to you." A guard standing
  in a broken window frame first answered "Get closer" at 2.5 m; it talks now.
- Supply chests: each owned base got its chest beside the quartermaster the first
  time it was live, and after a restart the same chest, with its contents, was
  found instead of a new one. Each fort's prefab, read on the server and turned
  like its placement, matches the world block for block and paint for paint at
  rotations 0 to 3. Broken blocks came back over two rounds (5, then 1),
  with their paint, a broken-down window and a broken-open gun safe were swapped
  back, a 2x2 ceiling light came back whole with its light settings, dented asphalt was filled back in, and the chest lost exactly the hammer cost. A block put in a
  gap was left alone, and nothing was built where an NPC stood. Repairs paused
  for a raid and a fallen base.

The race for the cure was checked on a v3.5 dedicated server with the 12-base
generated world, a stand-in player, and a v3.5 game client:

- Each faction's scientist works at its tier 5 base (the Bandits, with none, at
  their tier 4) and stood beside the quartermaster once the base was live.
- The lab broadcast reached the client after 3 minutes of play, in chat with the
  Lab Broadcast note in its pack, and only once, across a restart too. Reaching
  Friendly with Whiteriver brought Dr. Okafor's summons and a marker that moved
  onto her once her base loaded; talking to her cleared it. The step was saved
  and came back after a restart.
- The faction screen showed each faction's research. Samples handed to a
  quartermaster paid standing and research, counted on the server from the
  client's inventory and paid once the client had taken them out; naming another
  NPC than the quartermaster was refused.
- A forced blood moon: a special killed during it dropped a sample, and at dawn
  every NPC faction gained 6 and Whiteriver half again of what players had
  brought. Taking Whiteriver's prison moved its scientist to its next base, a
  faction with no base froze, and a faction reaching 100 won the race for everyone.
  Meters, the winner and scientists' bases came back after a restart.

Making the cure was checked on a v3.5 dedicated server with the 12-base generated
world, a stand-in player who was a member of the Duke, and the base kept live with
`cg observe`:

- At 100 the Duke's research held ("research done") instead of winning, and the
  cure was refused without the strain. With it, starting the cure set vanilla's
  blood moon for that night (`BloodMoon SetDay: day 1`), and at dusk the red sky
  came up with the horde's spawn groups doubled (2 to 4) and Whiteriver, the Free
  Traders and the Bandits each sending waves of 5 at the base, up to 10 alive each.
- Whiteriver's raiders took the base mid-night: the cure failed, the Duke lost the
  strain and kept its 100. On another night, killing the scientist failed it too.
  A base nobody was near lost strength to the attackers (91 to 82 in 30 s).
- A restart mid-night carried on: the saved cure (`<Cure ... phase="night"/>`) was
  read back and the night went on at the same base. Holding the base until the red
  sky cleared made the cure and won the race for the Duke.
- An NPC faction with no players (the Free Traders) won the moment it reached 100.

Then with the v3.5 agent client as a Duke member on the same server:

- The Duke scientist's dialog showed "We have the research and the strain. Make
  the cure." only once both were in. Picking it started the cure: the chat
  announcement, the member's instructions, the scientist's reply on screen, and
  "Making the cure tonight" on the faction screen.
- At dusk the red sky came up over the fort and the HUD read "under attack by
  Whiteriver", then by the Bandits; specials' acid hit the yard. With the player
  only watching, Whiteriver took the base mid-night and the cure failed. A
  restart mid-night carried on, and on a night the base was kept at strength the
  cure was made at dawn and the client got the win in chat.

Bandit jobs were checked with a v3.5 game client on a v3.5 dedicated server:

- Dead drops: every trader compound got one, 12 on a generated world and 15 on
  Pregen06k01, covering all five vanilla traders. They survive a restart, and
  looking again adds none. Each stands near the trader's building, clear of its
  doors and stairs. Pressing the interact key on one at -60 with the Bandits opened
  the contract window with the three Bandit jobs.
- Robbery: the target chest got a strongbox and a compass marker, the robber
  (Neutral with its owner) could open it, and taking the strongbox finished the job
  (Bandits up, everyone else down 6).
- Job notes: Read in the inventory started a job, used up the note, and opened the
  contract window. Reading another with a contract kept the note and said why. The
  running server's trader stock and mailbox, desk and file cabinet loot carry them.
- Sabotage: the generator went in beside the quartermaster with a compass marker;
  once it was gone (removed by a networked block edit) with the player there, the
  job paid and the base lost 15 strength.
- Rescue: a Bandit prisoner with two jailers; refused while guards stood near,
  paid once they were cleared.
- The Bandit quartermaster at Neutral lists all ten jobs, and abandoning one costs
  3. With the Bandits broken, a dead drop still gives jobs, the faction screen says
  so, and dropping one costs nothing.
- The faction screen shows how to get on with the Bandits.

Contract tracking was checked with a v3.5 game client joined to a v3.5 dedicated
server, as a remote player:

- Taking an intel, rescue or assassination contract from a quartermaster showed
  "Contract started", put it in the quest journal with the server's description,
  objectives and reward, and tracked it on the HUD with the distance counting down.
  The old one-line HUD contract went away.
- The tracker followed the server: the walk to the base ticked off on arrival, intel
  counted its seconds down, and a rescue showed "Clear the guards near the prisoner:
  2 left" until both jailers were gone.
- Finishing intel and a rescue showed "Contract completed" and kept them in the
  journal as completed; a prisoner killed with `kill` showed "Contract failed"; the
  journal's Remove button and the faction request showed "Contract abandoned"; a
  target base that fell showed "Contract called off". Each took the entry off the
  tracker, and the officer or prisoner and jailers went with it.
- The prisoner's green lock and the officer's red skull showed over their heads in
  view and on the compass, and only on the compass from outside a closed vault door.
- A contract held through a server restart came back in the journal when the player
  rejoined, tracked, without a "Contract started" popup, and so did one after a quick
  rejoin that kept the player's entity id.
- Once the prisoner spawned, the on-screen waypoint gave way to the map-only marker,
  and the lock showed over them in view but not from behind the outpost's wall.

Not checked in-game: killing the officer yourself (the payout is the same code as
before; the journal side is the same "completed" path as intel and rescue), robbery
and sabotage in the journal, a host's own contract on a listen server (the server
calls the journal directly instead of sending it), and two players with contracts
at once.

Not checked in-game: breaking the generator with a weapon, the job note in a
trader's window, and picking the work option in the quartermaster's dialog (the
same request was sent directly).

Raid contracts were checked with a v3.5 game client joined to a v3.5 dedicated server:

- A Whiteriver quartermaster's window offered the raid against both nearest Bandit
  bases, and taking and dropping it worked. It survived a server restart.
- At a tier 1 base the squad gathered 90 m in front of the gate and stood there,
  unseen by the sentries, until the player walked up. Then it ran in and fought.
- A shot at a guard from 70 m out on another side brought the squad to the player,
  whether it was already waiting at the gate or not there yet.
- With the player killing guards the base went to Whiteriver, the contract showed
  "Contract completed: Raid", and the standing was paid.
- A squad that was wiped out was replaced after its wait (3 minutes then, 2 now).

Not checked in-game: two players on one raid, a raid on a blood moon or the cure's
night, and a whole fight at a tier 4 or 5 base.

NPC bandages were checked on a v3.5 dedicated server with the area kept active:

- Hurt NPCs bandaged 20 seconds later for 30% of their health (a gunner from 80 to
  134 of 180, a fighter from 100 to 160 of 200), again right away while still under
  70%, and not after their third. A prisoner and a quartermaster stayed hurt.
- A zombie arriving mid-bandage stopped it with the bandage kept and the gun back
  in hand. The gunner bandaged 21 seconds after the zombie died.
- A bandage cut a guard's walk short, and the walk carried on afterwards.
- Seen from a v3.5 game client on that server: the NPC's gun turned into a bandage,
  it brought both hands together at its chest to wrap it, the gun came back, and
  its health bar went from 80 to 134 of 180. Whether the bandage sound reaches the
  client wasn't checked (the test client plays no audio).

A dedicated server with nobody connected never builds terrain collision, so NPCs
can't move there and their AI doesn't run. Whether sentries actually manage the
stairs and catwalks between their points is untested. NPC movement, animations, and combat,
talking to quartermasters, the faction screen and HUD, contracts, claims, hunts,
the snatcher drag, map markers, the contract window, the base rules' messages
and repairs by members and friends, opening the supply chest, the faction state
copy reaching a joining player's screen, and hearing the NPC voices (and the idle,
greeting, and hunt lines, which need a player nearby) are untested in-game. The contract offers were
checked headless: the list the server builds, the package that carries it, and
that a pick the quartermaster no longer offers (wrong base, unknown base, or a
target that changed hands) is turned down.
