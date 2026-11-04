# Common Sense

Fixes for things that seem to be missing from the game. This first batch is about noise and how zombies and animals react to each other.

## What it changes

**Horns attract zombies.** Honking counts as loud noise from the driver, using vanilla's horn value of 60 (a pistol shot is 52). Nearby zombies come to check it out, sleepers can wake, and it adds a little heat. Vanilla gives horns a noise value but never passes it to the AI, because the game only listens to sounds played on a player and the horn plays on the vehicle. Only the horn changes. Engines and doors stay as quiet as vanilla. The noise counts against the driver, or a passenger if the driver's seat is empty. Honking an empty vehicle from outside makes no noise.

**Shout to get attention.** Press **X** on foot to shout. It's quieter than a pistol shot or a horn. Crouching alone doesn't quiet it, but the From the Shadows perk still does, as it does for every noise you make while crouched. Zombies within roughly 25 m come looking, and deer and other timid animals run. The game has no shout clip, so this reuses the player's power attack yell, matched to the player's voice. There's a 1.5 second cooldown. In a vehicle, X is still the horn, and X still rotates a block selection when one is active.

**Zombies hunt animals.** Zombies go after deer, pigs, wolves, bears, and other living animals they spot within about 12 m, the same range vanilla gives them for rabbits and chickens. They leave zombie dogs, dire wolves, and other zombie animals alone. During a blood moon, zombies don't go after animals and stay on the players, though a zombie an animal attacks can still fight back.

**Predators hunt zombies.** Wolves, bears, and mountain lions already attack zombies in vanilla, but only within 5 to 8 m. Now wolves spot zombies at 16 m, and bears and mountain lions at 12 m.

## Settings

Edit `settings.xml` in the mod folder to change the shout key. `ShoutKey` takes a Unity `KeyCode` name such as `X`, `Mouse3`, or `Mouse4`. Each player's copy only affects that player.

## Status

Initial v3.x implementation, untested in-game.

## Installation

Install on the **server and every client**. EAC must be disabled.

1. Build the DLL or download a packaged release.
2. Copy the entire `common-sense` folder into `<game>/Mods/`.

The server handles horns and AI targeting. Each player needs the mod for the shout key. It adds no network messages, so a client without it can still join, but that player can't shout. It changes no items, recipes, loot, or progression.

## Building

Requires the .NET SDK and a 7 Days to Die v3.x installation:

```sh
./build.sh /path/to/7-days-to-die
```

The build writes `CommonSense.dll` into this mod folder.
