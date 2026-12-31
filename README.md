# 7dtd-mods

Mods for 7 Days to Die.

| Mod | Status | Description |
| --- | --- | --- |
| [`repair-power-generator`](repair-power-generator) | tested in-game | A repair kit that converts POI quest generators into real, wireable power sources. |
| [`vanilla-pip-scopes`](vanilla-pip-scopes) | client testing needed | PiP lenses for the vanilla 2x, 4x, and 8x scopes on v3.x. |
| [`lever-action-44`](lever-action-44) | untested in-game | Makes the lever action rifle use standard, HP, and AP .44 Magnum ammo. |
| [`team-ping`](team-ping) | tested in-game | Ping what you're looking at; party members see it in the world, on the compass, and on the map. |
| [`combine-upgrades`](combine-upgrades) | tested in-game | Combine two same-level mods, workstation tools, batteries, or solar cells at the combine station to make one a level higher. |
| [`party-map`](party-map) | tested in-game | Party members who are online share the map they uncover. |
| [`common-sense`](common-sense) | untested in-game | Horns, shouts, and car alarms attract zombies, your character yells one-liners after some takedowns, and zombies and animals hunt each other. |
| [`poi-gps`](poi-gps) | tested in-game | Stuck in a building? Press a key and a glowing path shows the way to the loot room for a few seconds. Client-side. |
| [`health-bars`](health-bars) | tested in single player | A health bar over hurt zombies, NPCs, animals and other players within 15 m that you can see. |
| [`ammo-crates`](ammo-crates) | untested in-game | Pack 1000 loose rounds into a crate and open it to get them back. |
| [`more-paints`](more-paints) | tested in single player | Twenty new paint textures: light and dark woods, copper, brass, aluminum and other metals, tiles, marble and slate. |
| [`first-person-body`](first-person-body) | tested in single player | Look down in first person and see your own body, legs and feet in the armor you're wearing. |
| [`lean`](lean) | tested in single player | Lean left and right to peek and shoot around corners. Other players see your body lean. |
| [`contested-ground`](contested-ground) | untested in-game | Factions take over the trader compounds and fight over the map. Standing, contracts, NPC guards and raids, random blood moons with special zombies, and harder-hitting headshots. |
| [`ranch-house`](ranch-house) | tested on a dedicated server | A tier 1 residential POI: a small ranch house with an attached garage and a car parked inside. |
| [`dead-mans-putt`](dead-mans-putt) | tested in single player | A tier 2 pirate mini golf course POI: the clubhouse, three holes past a shipwreck and a lighthouse, and a skull that leads down to the crew's stash. Clear, Fetch and Infested quests. |
| [`last-stops`](last-stops) | tested in single player | Five quest locations, one per tier, from a roadside egg stand to a hospital campus. |
| [`strange-detours`](strange-detours) | partly played in single player | Sixteen quest locations, tiers 1 to 5: a giant boot, a treehouse village, a full-size ark, an indoor ski slope, an amusement park, a spaceport and more. |

## Installing

Copy a mod folder into `<game>/Mods/`.

## Releasing

CI releases a mod when its `Version` in `ModInfo.xml` changes on `main`.

1. For a mod with C# source, run its `build.sh` and commit the rebuilt DLL along with the
   source change. CI doesn't compile anything. It ships the committed DLL, and fails a
   release whose source changed since the last release when the DLL didn't.
2. Bump `Version` in the mod's `ModInfo.xml`.
3. Open a PR. CI checks the mod's XML and that it packages.
4. Merge. For each mod whose `Version` changed and has no `<mod>-v<version>` release yet,
   CI uploads the zip to Nexus Mods and then creates the GitHub release, whose notes list the
   PRs since the mod's last release that touch its folder. Other edits to a mod, such as a
   README fix, don't release it.

The zip holds the mod folder with every tracked file except `build.sh` and the C# source,
so players can extract it straight into `Mods/`. To build one locally:

```sh
python3 .github/scripts/package_mod.py lean dist
```

### Nexus Mods setup

A mod uploads to Nexus only when it has a file ID in [`nexus/nexus.json`](nexus/nexus.json).
Mods without one still get a GitHub release.

1. Create the mod page and upload the first file by hand, using a zip built with
   `package_mod.py`. Paste the description from the mod's file in [`nexus/`](nexus). CI
   uploads from the next version bump on.
2. On the mod page's Files tab, turn on **Advanced** and copy the file's ID into
   `nexus/nexus.json`.
3. Add a Nexus API key from <https://www.nexusmods.com/settings/api-keys> as the repo
   secret `NEXUS_API_KEY`. This is needed once, for all mods.

Each upload adds a new version to that file, archives the previous version, and updates the
mod page's version to match. The page description isn't uploaded, so update it by hand when
it changes.
