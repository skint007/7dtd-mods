# FortGen

Dev tools for the faction forts we build ourselves (DESIGN.md, "Our own forts"). They live under Harmony/, which
doesn't ship.

| File | What it does |
| --- | --- |
| `fort.py` | The shared site: a wilderness POI with no quest tags, sleepers or loot room, a little loose loot, and the checks every fort must pass before it saves: every room and named place reachable from the gate, the quartermaster's desk standable, every point of the sentry round standable and each hop walkable. Builds on `../StoryGen/otm.py`. |
| `watchpost.py` | `cg_base_watchpost`, tier 1 (the docstring has the plan). It prints the desk and the round to copy into `BasePrefabs.cs`. |
| `farmstead.py` | `cg_base_farmstead`, tier 2: the palisaded farm (the docstring has the plan). Prints its desk and round the same way. |
| `truckstop.py` | `cg_base_truckstop`, tier 3: the truck stop walled in with the game's shipping containers (the docstring has the plan). Prints its desk and round the same way, and also checks each hop of the round stays on the walk. |
| `relay.py` | `cg_base_relay`, tier 4: the radio relay station in its ring of T-walls (the docstring has the plan). Prints its desk and round the same way, checks each hop stays on the walk, and builds the mast from the vanilla cell tower's lattice pieces. |
| `railyard.py` | `cg_base_railyard`, tier 5: the rail yard in its crib wall of ties, the freight cars on the east siding (the docstring has the plan). Prints its desk and round the same way, checks each hop stays on the walk, and copies the lattices under the water and floodlight towers from the game's water tower parts. `--quick` saves a raw build without the checks, for renders while building. |
| `relief.py` | `cg_base_relief`, tier 5, Whiteriver's seat: the relief station in its ring of HESCO baskets (the docstring has the plan). Prints its desk and round the same way, checks each hop of the round stays on the walk, and prints where the scientist stands at each of the four placements. `--quick` saves a raw build without the checks. |
| `mill.py` | `cg_base_mill`, tier 5, the Free Traders' seat: the mill market in its wall of lumber packs behind galvanised sheet, the walk running through the sawmill shed's loft (the docstring has the plan). Prints its desk and round the same way, checks each hop of the round stays on the walk, and prints where the scientist stands at each of the four placements. `--quick` saves a raw build without the checks. |
| `scrapyard.py` | `cg_base_scrapyard`, tier 5, the Bandits' seat: the salvage yard in its wall of crushed car bales, the walk on scrap-steel bales behind it and over the gate on a steel bridge (the docstring has the plan). Prints its desk and round the same way, checks each hop of the round stays on the walk, checks that every cell three out from the desk is a wall, a closed door or the lab, and prints where the scientist stands at each of the four placements. `--quick` saves a raw build without the checks. |
| `build.sh <script>...` | Build into `raw/`, weather into `final/`, run `7dtd-kit poi design` and `poi lint`, copy into `Prefabs/POIs/`. |
| `render.sh <prefab> <out prefix> [ymax]` | Six renders: four corners, a cutaway, the top. Keep them in `previews/` (ignored). |

Needs the 7dtd-agent-kit checkout (`KIT`, default `~/projects/games/7dtd-agent-kit`) and the game
(`SEVEN_DAYS_TO_DIE`).

`poi design` reports `live-workstation` for every fort on purpose: the workbench, forge, chemistry station,
cement mixer, campfire and dew collector are working ones the garrison's side can use.

Test a fort on a server: `prefab_place` it on flat empty ground on a fresh instance (Pregen06k01 at 716, 796 is
clear), run the bridge's `stability` over its bounds, then `cg rebuild`, `cg observe <base>`, `cg posts <base>` and
`cg npcs` to see the quartermaster at the desk and the sentries on their round.
