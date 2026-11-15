# Common Sense

Fixes for things that seem to be missing from the game. This first batch is about noise and how zombies and animals react to each other.

## What it changes

**Horns attract zombies.** Honking counts as loud noise from the driver, using vanilla's horn value of 60 (a pistol shot is 52). Zombies and other hostiles within 40 m wake up and come to check it out, and it adds a little heat. Vanilla gives horns a noise value but never passes it to the AI, because the game only listens to sounds played on a player and the horn plays on the vehicle. Only the horn changes. Engines and doors stay as quiet as vanilla. The noise counts against the driver, or a passenger if the driver's seat is empty. Honking an empty vehicle from outside makes no noise.

**Horns, shouts, and car alarms reach into POIs.** In vanilla, a POI's sleepers don't exist until you walk up to them, so nothing you do outside can wake them. A horn or a shout now spawns the sleepers in range and wakes them. Only a few rooms spawn at a time across the server, so in a big POI the rest wait their turn for a few seconds. Cleared rooms stay cleared, rooms that only spawn when you open a door or hit a trigger still wait for you, and sleepers that are always passive stay put, unless they share a room group with sleepers the alarm wakes. That's the same thing that happens when you walk in. Anything already fighting keeps fighting. During a blood moon, or when the world is close to its zombie limit, a horn or shout still wakes what's already there but holds off on spawning new rooms. A room that hits the limit with nobody in it counts as cleared, and holding off makes that unlikely.

**Shout to get attention.** Press **X** on foot to shout, or the key you picked in the settings. Zombies and other hostiles within 25 m wake up and come looking, and deer and other timid animals run. Crouching doesn't make it quieter. You can shout again once your line has finished, or after 1.5 seconds for a short one. You can't shout in a vehicle, where X is the horn, or while a block selection is active, where X rotates it.

Each shout is a random voice line, never the same one twice in a row, with separate male and female voices to match your character. Everyone nearby hears the same line you do. There are 12 lines, from "Hey!" and "Over here!" to "Yoo-hoo! Dinner's ready!" and "Hey! Free brains!". Two of them swear. Players with the game's profanity filter on hear "Hey!" in their place, so they can hear "Hey!" twice in a row. The voices are ElevenLabs' Harry and Jessica, generated with Eleven v4, and live in `Voices/` as plain WAV files, so you can swap in your own recordings with the same names (16-bit PCM).

**Takedown quips.** When you kill a zombie or other hostile, or knock one to the ground or onto a knee, there's a 50% chance your character yells an action movie one-liner. Each voice has its own 10 lines. Male lines include "Stay down!", "Rest in pieces!", and "I've had worse dates!" Female lines include "Not today, sweetheart!", "Should've moisturized!", and "Don't call me. I'll call you." None of them swear. Everyone nearby hears it, but unlike a shout it makes no noise for the AI, so it never wakes or draws zombies. Kills by your turrets and traps don't count, and neither do kills by a deployed Junk Turret, Junk Sledge, or drone. The quip starts 0.75 seconds after the takedown, so it doesn't play over the hit and the zombie's death or stagger sounds. Lines never talk over each other: a takedown during a shout gets no quip, and from the takedown until half a second after the quip ends, at most about 4 seconds, pressing the shout key does nothing. The quip clips are `Voices/quip_<line>_m.wav` and `quip_<line>_f.wav`.

**Car alarms.** One in five car wrecks still has a working alarm. Searching one that nobody has searched yet, or hitting it with a wrench, ratchet, or impact driver, sets it off. It wails for 10 seconds, then chirps. Destroying the car, or stripping it to a wreck, cuts the alarm off early, with no chirp. Zombies and other hostiles within 40 m wake up and come to the car the whole time it wails, and it adds heat like vanilla's police car alarm. Each alarm only goes off once. Which cars have one is fixed for each world, so it's the same car for everyone and after a restart. Sedans, minivans, pickups, and SUVs can have an alarm. Burnt and stripped wrecks can't, buses and work trucks don't, and police cars keep vanilla's own alarm. The clips are `Sounds/caralarm_loop.wav` and `Sounds/caralarm_chirp.wav`. The alarm is "caralarm.wav" by soundingoffagain and the chirp is "Car Lock" by hz37, both CC0 on Freesound.

**Zombies hunt animals.** Zombies go after deer, pigs, wolves, bears, and other living animals they spot within about 12 m, the same range vanilla gives them for rabbits and chickens. They leave zombie dogs, dire wolves, and other zombie animals alone. During a blood moon, zombies don't go after animals and stay on the players, though a zombie an animal attacks can still fight back.

**Predators hunt zombies.** Wolves, bears, and mountain lions already attack zombies in vanilla, but only within 5 to 8 m. Now wolves spot zombies at 16 m, and bears and mountain lions at 12 m.

## Settings

You can change the shout key, the quip chance, and the car alarm chance. The shout key and quip chance only affect the player who sets them. The car alarm chance is for the whole game, so only the host's setting counts, or the dedicated server's `settings.xml`.

**With [Gears](https://github.com/s7092910/Gears) 7.x**, open Common Sense in Gears' mod settings menu. Click the shout key and press the new key, the same way you rebind vanilla controls. Like vanilla's controls menu, it won't take F1 to F12. The quip chance and car alarm chance are percentages, and 0 turns them off. Changes apply as soon as you press Apply. The shout key can share a key with a vanilla control, as X does by default, so check that the key you pick doesn't also do something you need. Gears 8 isn't supported yet. With Gears 8 the mod still reads `settings.xml`, and Gears logs errors about Common Sense's outdated settings at startup, which you can ignore.

**Without Gears 7**, edit `settings.xml` in the mod folder. With Gears 7 installed, the file is ignored, except on a dedicated server, which has no menu and always reads `CarAlarmChance` from it.

- `ShoutKey` takes a Unity `KeyCode` name such as `X`, `Mouse3`, `Mouse4`, or `Alpha5`. A few rare keys, such as `Pause` and `ScrollLock`, aren't supported.
- `QuipChance` is the chance from 0 to 1 that a takedown plays a quip. The default is `0.5`, and `0` turns quips off.
- `CarAlarmChance` is the share of cars, from 0 to 1, that have an alarm. The default is `0.2`, and `0` turns car alarms off. Only the host's or dedicated server's copy counts. Changing it changes which cars have alarms, but cars that have already gone off stay quiet.

## Status

Initial v3.x implementation, untested in-game.

## Installation

Install on the **server and every client**. EAC must be disabled.

1. Build the DLL or download a packaged release.
2. Copy the entire `common-sense` folder into `<game>/Mods/`.

Gears is optional. The mod folder carries its own copy of `GearsAPI.dll` so it loads without Gears.

The server handles horns, car alarms, and AI targeting. Each player needs the mod for the shout key. It adds no network messages, so a client without it can still join, but that player can't shout or quip and won't hear anyone else's shouts, quips, or car alarms. Their game also logs a missing-clip warning for each one it hears, and vanilla leaves a small unused sound object behind each time, so it's best if everyone installs it. It changes no items, recipes, loot, or progression.

## Building

Requires the .NET SDK and a 7 Days to Die v3.x installation:

```sh
./build.sh /path/to/7-days-to-die
```

The build writes `CommonSense.dll` into this mod folder.
