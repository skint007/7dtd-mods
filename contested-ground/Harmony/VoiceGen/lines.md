# Contested Ground NPC voice lines

Six voices: 3 male, 3 female. Each NPC gets one voice (male or female to match its body, picked from its
entity id like its looks), and uses it for every line. Each voice also carries two of the six
personalities (see "Personalities" below), and the NPC gets one of its voice's two, also from its entity id.

generate_voices.py reads the `- id: "text"` lines below. A `Voices: m1 f2` line under a heading records that
section in only those voices; sections without one are recorded in all six. A line's id names its pool,
which Harmony/NpcVoices.cs uses to pick when it plays: the id without its last word (`war_duke_2` is in
`war_duke`, `idle_quiet` in `idle`). `special_<kind>`, `fight_reload` and `fight_got` are pools of one.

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
- idle_generator: "If that generator quits again, I'm sleeping in the truck."
- idle_rain: "Rain's the only thing that keeps the smell down."
- idle_cards: "Anyone want to lose some dukes at cards later?"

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
- war_whiteriver_4: "We hand out what we find. That's what makes us different."
- war_duke_4: "Pay the toll, keep your teeth. Simple rules."
- war_traders_4: "A full wagon beats a full magazine. Most days."
- war_bandits_4: "Whoever ends up with that cure, we'll take it off them."

Player-founded factions share these.

- war_player_1: "New flag, same dead. We'll hold."
- war_player_2: "Nobody gave us this place. We took it."

## Faction greetings
Said now and then instead of a friendly greeting, by NPCs of that faction.

- greet_whiteriver_own: "Whiteriver looks after its own. And its friends."
- greet_duke_manners: "Mind your manners. This is the Duke's ground."
- greet_traders_trade: "Got anything to trade? No? Next time, then."
- greet_bandits_outsider: "You're all right. For an outsider."
- greet_player_flag: "Good to see a friendly flag."

## Friendly, in passing
An NPC that isn't fighting, when a player they don't treat as an enemy walks close by.

- friend_good: "Good to see you."
- friend_safe: "Stay safe out there."
- friend_hey: "Hey, friend."
- friend_road: "Watch yourself on the road."
- friend_side: "Glad you're on our side."
- friend_qm: "Need anything, see the quartermaster."
- friend_sharp: "Looking sharp."
- friend_luck: "Good luck out there."
- friend_live: "Nice to see a live one."
- friend_canteen: "Keep your canteen full."

## Hunt squad, searching
Hunters walking toward a player they haven't found yet.

- search_see: "Do you see them?"
- search_hiding: "Stop hiding! Come out!"
- search_way: "They went this way. I'm sure of it."
- search_spread: "Spread out. Check every corner."
- search_tracks: "Fresh tracks. They're close."
- search_forever: "You can't hide forever!"
- search_know: "I know you're out there."
- search_smell: "I can smell your fire smoke."

## Hunt squad, found you
A hunter that has just found its target.

- found_there: "There you are!"
- found_found: "Found you!"
- found_run: "Nowhere left to run!"
- found_side: "You picked the wrong side."
- found_boss: "The boss wants you dead. Nothing personal."
- found_end: "End of the road, friend."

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
- fight_flank: "They're flanking! Watch the left!"
- fight_firing: "Keep firing!"

## Special zombies
When an NPC spots one.

- special_tank: "Tank! Get back!"
- special_spitter: "Spitter! Watch the acid!"
- special_snatcher: "Snatcher! Stay together!"
- special_jogger: "Runner, coming in fast!"

## Personalities

Each NPC has one personality, picked from its entity id among the two its voice carries. It says these
lines as well as the shared idle and greeting pools: `<personality>_idle` now and then, `<personality>_friend`
as a greeting. Each personality is recorded in one male and one female voice, which keeps the clip count down.

### Veteran
Voices: m3 f1

- veteran_idle_corners: "Check your corners. Then check them again."
- veteran_idle_winter: "First winter after the leak, we boiled boot leather. You learn."
- veteran_idle_kids: "These new kids think a rifle makes them a soldier."
- veteran_idle_boots: "Sleep in your boots. You never know."
- veteran_idle_count: "I stopped counting the dead a long time ago."
- veteran_friend_swivel: "Keep your head on a swivel."

### Tired
Voices: m3 f2

- tired_idle_sleep: "I haven't slept a full night since the leak."
- tired_idle_watch: "Who's got next watch? Please say it's not me."
- tired_idle_feet: "My feet are done. The rest of me isn't far behind."
- tired_idle_same: "Same walls, same dead, same day. Every day."
- tired_idle_sit: "If I sit down, I'm not getting back up."
- tired_friend_long: "Oh. Hey. Long day."

### Bitter
Voices: m1 f2

- bitter_idle_pay: "They call this pay? I've found more in a dead man's pockets."
- bitter_idle_lab: "Some lab coat got careless, and now we all breathe it."
- bitter_idle_brass: "The brass eat first. We get what's left."
- bitter_idle_hope: "Hope's for people with full stomachs."
- bitter_idle_cure: "A cure. Sure. And I'm the Duke's mother."
- bitter_friend_want: "What do you want?"

### Joker
Voices: m1 f1

- joker_idle_bar: "Zombie walks into a bar. Nobody laughs. Everyone's dead."
- joker_idle_diet: "Best diet I ever tried. Lose weight or get eaten."
- joker_idle_mower: "My old neighbor's still out there. Still has my lawnmower."
- joker_idle_tip: "Pro tip: the dead really hate it when you aim for the head."
- joker_idle_review: "Lovely view, terrible neighbors. Two stars."
- joker_friend_dead: "Hey, you're not dead! Looks good on you."

### Jumpy
Voices: m2 f3

- jumpy_idle_hear: "Did you hear that? Tell me you heard that."
- jumpy_idle_trees: "Something moved in the trees. I swear it did."
- jumpy_idle_air: "You ever think about what's in the air? Every single breath?"
- jumpy_idle_dark: "It's getting dark. I hate it when it gets dark."
- jumpy_idle_shadow: "Is that a shadow or one of them? I can't tell anymore."
- jumpy_friend_sneak: "Whoa! Don't sneak up on me like that."

### Cheerful
Voices: m2 f3

- cheerful_idle_sun: "Sun's out, walls are up, nobody's bitten me. Good day."
- cheerful_idle_garden: "Get a garden going here and we'll eat like kings."
- cheerful_idle_close: "They're close to a cure. I can feel it."
- cheerful_idle_song: "My grandma sang on night watch. I'm starting to see why."
- cheerful_idle_win: "Still breathing. That's a win in my book."
- cheerful_friend_made: "Hey there! Glad you made it."

## Roles
Said as idle chatter by NPCs in that role: guards at a base, patrols on the road, sentries on a tower,
officers, and neutral wanderers. Prisoners call out to a player who comes close, and thank the
one who frees them.

- role_guard_walls: "Walls hold if we hold."
- role_guard_gate: "Nobody comes through that gate without a word from me."
- role_patrol_moving: "Keep moving. Standing still out here gets you eaten."
- role_patrol_loop: "Loop's almost done. Then it's back behind the wire."
- role_sentry_valley: "You can see the whole valley from up here. Nothing good in it."
- role_sentry_wind: "Movement at the tree line. No. Just the wind."
- role_officer_rounds: "Count your rounds. I won't ask twice."
- role_officer_reports: "I want those reports by sundown."
- role_wanderer_sides: "Pick a side out here and it gets you killed. I don't pick."
- role_wanderer_counties: "Walked three counties last month. They're all the same now."
- role_prisoner_help: "Hey! Over here! Get me out of here!"
- role_prisoner_please: "Please. They're going to kill me."
- role_freed_thanks: "Thank you. I thought I'd die in there."
- role_freed_owe: "I owe you. I won't forget it."

## Talking to each other
Two idle NPCs on the same side standing close: one asks, the other answers from the matching
`answer_<topic>` pool. News and story lines can start a talk too, and get an `answer_any`.

- ask_home_1: "You ever think about going home?"
- ask_home_2: "You still think about home?"
- answer_home_every: "Every day. Nothing left to go back to."
- answer_home_try: "Try not to. It doesn't help."
- ask_war_1: "Think they'll come for us tonight?"
- ask_war_2: "You think they'll hit us again soon?"
- answer_war_always: "They always do."
- answer_war_try: "Let them try."
- ask_cure_1: "You believe they'll really make a cure?"
- ask_cure_2: "Heard anything new about the cure?"
- answer_cure_see: "I'll believe it when I see it."
- answer_cure_rumors: "Only rumors. Always rumors."
- answer_any_heard: "Yeah. I heard."
- answer_any_remind: "Don't remind me."
- answer_any_tell: "Tell me about it."

## World news
Idle chatter about what just happened. Each NPC says each piece of news once.

- news_bloodmoon_red: "Sky's going red tonight."
- news_bloodmoon_thick: "Smell that? The air's getting thick. Blood moon tonight."
- news_attacked_back: "Patch the walls. They'll be back."
- news_lost_base: "We lost a base. Good people were in there."
- news_took_base: "We took another base. About time."
- news_mate_head: "Somebody put one in their head. They'd want that."
- news_mate_good: "Damn it. They were a good one."

## Story
The lab leak and the cure, as people tell it.

- story_air: "They say it's in the air. Every breath, we're carrying it."
- story_lab: "Folks say it started at a lab. Something they were making that got loose."
- story_head: "Anyone who dies gets back up. Unless you take the head."
- story_scientists: "Word is every faction's hiding one of the lab's scientists."
