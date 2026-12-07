# Contested Ground NPC voice lines

Six voices: 3 male, 3 female. Each NPC gets one voice (male or female to match its body, picked from its
entity id like its looks), and uses it for every line. Every voice records every line, since any voice can
belong to any faction.

generate_voices.py reads the `- id: "text"` lines below. A line's id starts with its category, which
Harmony/NpcVoices.cs uses to pick when it plays: `war_<faction id>_`, `special_<kind>` and
`fight_reload`/`fight_got` are their own pools. Any other id joins the pool of its first word.

## Idle chatter
A guard or patrol with nothing to fight, now and then, when a player is within earshot.

- idle_quiet: "Quiet tonight. I don't trust quiet."
- idle_bear: "Saw a feral take down a bear last week. A bear."
- idle_boots: "My boots have more holes than these walls."
- idle_coffee: "Remember coffee? Real coffee?"
- idle_quarry: "Heard screaming out by the old quarry. Didn't go look."
- idle_road: "Every time we clear the road, the dead fill it back up."
- idle_peaches: "Somebody ate my last can of peaches. I know it was you."
- idle_radio: "Found a working radio once. Nothing but static."
- idle_job: "Keep your rifle clean and your head down. That's the whole job."
- idle_insurance: "I used to sell insurance. Can you believe that?"

## War talk (faction-specific idle chatter)
- war_whiteriver_1: "Whiteriver holds this line. Nobody's taking it."
- war_whiteriver_2: "The Duke thinks he owns this county. He doesn't."
- war_whiteriver_3: "Bandits hit another supply run down by the river."
- war_duke_1: "The Duke pays on time. That's more than Whiteriver ever did."
- war_duke_2: "Whiteriver's boys are playing heroes again."
- war_duke_3: "Every base we take, the Duke takes care of us."
- war_traders_1: "Trade keeps people alive. Not guns."
- war_traders_2: "The Duke's men taxed our last caravan to the bone."
- war_traders_3: "Whiteriver watches our backs. Mostly."
- war_bandits_1: "Everything out here belongs to whoever takes it."
- war_bandits_2: "Soldiers, traders, the Duke's thugs. They all bleed the same."
- war_bandits_3: "Next caravan's ours. Spread the word."

## Friendly, in passing
An NPC that isn't fighting, when a player they don't treat as an enemy walks close by.

- friend_good: "Good to see you."
- friend_safe: "Stay safe out there."
- friend_hey: "Hey, friend."
- friend_road: "Watch yourself on the road."
- friend_side: "Glad you're on our side."
- friend_qm: "Need anything, see the quartermaster."
- friend_sharp: "Looking sharp."

## Hunt squad, searching
Hunters walking toward a player they haven't found yet.

- search_see: "Do you see them?"
- search_hiding: "Stop hiding! Come out!"
- search_way: "They went this way. I'm sure of it."
- search_spread: "Spread out. Check every corner."
- search_tracks: "Fresh tracks. They're close."
- search_forever: "You can't hide forever!"
- search_know: "I know you're out there."

## Hunt squad, found you
A hunter that has just found its target.

- found_there: "There you are!"
- found_found: "Found you!"
- found_run: "Nowhere left to run!"
- found_side: "You picked the wrong side."
- found_boss: "The boss wants you dead. Nothing personal."

## Fighting
Any NPC in a fight, when it opens fire and now and then during the fight.

- fight_home: "You should have stayed home!"
- fight_all: "Is that all you've got?"
- fight_down: "Go down already!"
- fight_past: "You're not getting past us!"
- fight_hold: "Hold the line!"
- fight_contact: "Contact! Contact!"
- fight_reload: "Reloading! Cover me!"
- fight_got: "Got one!"

## Special zombies
When an NPC spots one.

- special_tank: "Tank! Get back!"
- special_spitter: "Spitter! Watch the acid!"
- special_snatcher: "Snatcher! Stay together!"
- special_jogger: "Runner, coming in fast!"
