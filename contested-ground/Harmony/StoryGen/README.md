# StoryGen

Dev tools for the story POIs (#106, #107). They live under Harmony/, which doesn't ship.

| File | What it does |
| --- | --- |
| `clinic.py`, `airstation.py`, `evac.py`, `groundzero.py` | Build each prefab from its plan (the docstring says what the real place is and the route). |
| `story.py` | The shared site: no quest tags, the objective block, the team member's case, outdoor encounter areas, detail helpers, copying a vanilla tent. |
| `otm.py` | The carving library, vendored from the Off the Map v2 tools. |
| `build.sh <script>...` | Build into `raw/`, raise the sleepers to vanilla's (`poi edit rebalance-sleepers`, kit 0.18.0), weather into `final/`, run `7dtd-kit poi design` and `poi lint`, copy into `Prefabs/POIs/`. |
| `render.sh <prefab> <out prefix> [ymax]` | Six renders: four corners, a cutaway, the top. |
| `lore.py` | Every story text: item names, notes, audio log scripts, POI names. |
| `write_localization.py` | Writes lore.py into `Config/Localization.csv` (only the story rows). |
| `generate_logs.py` | Records the audio logs with ElevenLabs into `AudioLogs/` (`--dry-run` first: it spends credits). |

Needs the 7dtd-agent-kit checkout (`KIT`, default `~/projects/games/7dtd-agent-kit`) and the game
(`SEVEN_DAYS_TO_DIE`). The scripts set `SDTDKIT_MODS` to this mod, so its own blocks (objectives, cases, salvage
cars) place and render.

The objective blocks a story contract checks, in prefab coordinates (x east, y up, z north; `StoryPois` gives world
positions):

| POI | Block | At | Holds |
| --- | --- | --- | --- |
| `cg_story_clinic` | `cgStoryClinicRecords` | 28, 3, 36 | `cgStoryPatientFiles` |
| `cg_story_airstation` | `cgStoryAirSampler` | 12, 8, 22 | `cgStoryAirFilters` |
| `cg_story_evac` | `cgStoryEvacCase` | 11, 8, 28 | `cgStoryLabDrives` |
| `cg_groundzero` | `cgStoryStrainFreezer` | 70, 3, 64 | `cgStoryOriginalStrain` |
