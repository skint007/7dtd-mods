"""Shared pieces for the faction forts (cg_base_*): a Site that writes a wilderness POI with no quest tags, sleepers or
loot room (a fort works like a trader compound: quests never send anyone there), the wall walk sentries use, corner
towers, and the checks every fort must pass before it ships.

What the mod's code needs from a fort (BasePrefabs.cs, NpcSpawner.cs, SupplyChest.cs):
- a sentry round: tower posts (T) joined by walkable cells (W), prefab-local feet positions;
- the quartermaster's desk: one ground-floor cell (feet at GROUND) where the quartermaster stands; the supply chest
  goes on the nearest free floor and the scientist at least 3 cells away;
- the cook's spot in the kitchen (feet) and the pantry's cell beside it: empty floor, no door on any side, and cutting
  no way through (BasePrefab.WithKitchen; Kitchen.cs places the pantry there);
- a gate NPCs walk through (no door to open) and stairs, not ladders, everywhere guards go.

Coordinates are prefab-local as in StoryGen/otm.py: x east, y up, z north, the gate on the south side (z = 0),
terrain in y 0-2 and the ground floor at y = 3 (YOffset -3).

Build: `python3 -I <script>.py` writes raw/<prefab>.*; build.sh weathers it into final/ and runs `7dtd-kit poi design`.
"""
import os
import random
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
MOD = HERE.parents[1]
os.environ["SDTDKIT_MODS"] = str(MOD)
sys.path.insert(0, str(HERE.parent / "StoryGen"))   # otm.py, the carving library the story POIs use

import otm                                             # noqa: E402
from otm import GROUND, P, Site, d, f, paint          # noqa: E402,F401

RAW = HERE / "raw"


class FortSite(Site):
    """A faction fort. `base` is the prefab name BasePrefabs.cs lists."""

    def __init__(self, base, tier, size, *, theme, yoffset=-3, seat=None):
        super().__init__(base, base, tier, size, "wilderness", yoffset=yoffset)
        self.base = base
        self.rng = random.Random(base)
        sx, sy, sz = size
        # No QuestTags: traders never send anyone to a fort. Tags wilderness puts it in the countryside.
        self.b.props = [("CopyAirBlocks", "True"), ("ExcludeDistantPOIMesh", "False"), ("ExcludePOICulling", "False"),
                        ("DifficultyTier", tier), ("TraderArea", "False"), ("RotationToFaceNorth", 2),
                        ("Zoning", "none"), ("YOffset", yoffset), ("EditorGroups", "Contested Ground, forts"),
                        ("AllowedTownships", "wilderness"), ("Tags", "wilderness"), ("ThemeTags", theme),
                        ("DuplicateRepeatDistance", 1500), ("AllowTopSoilDecorations", "False"),
                        ("PrefabSize", f"{sx}, {sy}, {sz}")]
        self.desk = None          # quartermaster's feet cell
        self.route = []           # sentry round: ("T" | "W", (x, y, z)) feet cells
        self.loop = True
        self.must_reach = {}      # name -> feet cell the walker must reach from the gate
        self.after_mouldings = [] # callables run after mouldings, before lights and dressing

    def road_exit(self, x, z, w=3):
        """Where world generation runs the drive in: a RoadExit marker on the south edge."""
        self.b.props += [("POIMarkerSize", f"{w}, 1, 1"), ("POIMarkerStart", f"{x}, {GROUND}, {z}"),
                         ("POIMarkerGroup", "new"), ("POIMarkerTags", ""), ("POIMarkerType", "RoadExit"),
                         ("POIMarkerPartToSpawn", ""), ("POIMarkerPartRotations", 2), ("POIMarkerPartSpawnChance", 1)]

    # ---- props without a measured front ----------------------------------------------------------------------------
    def lay(self, x, y, z, name, rot=None):
        """A prop with no front (barrels, pallets, junk), at the first turn whose footprint is free."""
        turns = [rot] if rot is not None else self.rng.sample(range(4), 4)
        for r in turns:
            need = [(x, y, z)] + self.b.other_cells(x, y, z, name, r)
            if all(self.b.inb(*c) and self.b.is_air(*c) for c in need):
                self.b.put(x, y, z, name, r)
                return True
        return False

    # ---- finishing ------------------------------------------------------------------------------------------------
    def dress(self):
        """Debris and wall decor in every room, and only a little loose loot (a trash pile or two), as a trader's has."""
        for r in self.rooms.values():
            if not r.dress:
                continue
            keep = {(x, z) for x, y, z in self.keep if y == r.y}
            rng = random.Random(self.base + "dress" + r.name)
            f.dress_room(self.b, rng, r.x0, r.x1, r.z0, r.z1, r.y, floor_rate=0.04 * r.dress,
                         wall_every=max(3, int(7 / r.dress)), loot_rate=0.015, keep_clear=keep)

    def check_round(self, seen):
        """Every point of the sentry round stands on something and the walker reaches it from the gate; each hop
        between points is walkable (the walker, started at each point, reaches the next)."""
        b = self.b
        bad = []
        for kind, (x, y, z) in self.route:
            if not f.standable(b, x, y, z):
                bad.append(("not standable", kind, (x, y, z)))
            elif (x, y, z) not in seen:
                bad.append(("out of reach", kind, (x, y, z)))
        assert not bad, ("sentry round", bad)
        pts = [c for _, c in self.route]
        hops = list(zip(pts, pts[1:] + ([pts[0]] if self.loop else [])))
        for a, c in hops:
            assert c in f.walk(b, a), ("sentry hop", a, c)

    def finish(self, out_dir):
        b = self.b
        self.merge_doors()
        self.paint_pass()
        self.mouldings()
        for fn in self.after_mouldings:
            fn()
        self.lights()
        self.decor()
        self.dress()
        f.tidy(b)
        self.settle()
        seen = f.walk(b, self.entry)
        missing = [n for n, r in self.rooms.items() if sum((x, r.y, z) in seen for x, z in r.cells) < 3]
        assert not missing, ("rooms out of reach", missing)
        lost = {n: c for n, c in self.must_reach.items() if c not in seen}
        assert not lost, ("places out of reach", lost)
        assert self.desk and self.desk in seen and f.standable(b, *self.desk), ("quartermaster desk", self.desk)
        self.check_round(seen)
        out = Path(out_dir)
        out.mkdir(parents=True, exist_ok=True)
        b.save(str(out / self.base))
        print("OK", self.base, "rooms", len(self.rooms), "reach", len(seen), flush=True)
        print("DESK", self.desk)
        print("ROUND", " ".join(f"{k}{c}" for k, c in self.route))
