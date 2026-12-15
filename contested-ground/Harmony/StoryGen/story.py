"""Shared pieces for the story POIs (cg_story_* and cg_groundzero): a Site that writes a wilderness POI with no quest
tags (only quartermasters send players there, through story contracts), the objective block and the team member's
case, and copying a piece of a vanilla POI (a tent) to stamp.

Coordinates are prefab-local as in otm.py: x east, y up, z north, the entrance on the south side (z = 0), terrain in
y 0-2 and the ground floor at y = 3.

Build: `python3 -I <script>.py` writes raw/<prefab>.*; build.sh weathers it into final/ and runs `7dtd-kit poi design`.
"""
import os
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
MOD = HERE.parents[1]
# The mod's own blocks (objective blocks, cases, salvage cars) place and render like vanilla ones.
os.environ["SDTDKIT_MODS"] = str(MOD)
sys.path.insert(0, str(HERE))

import numpy as np                                     # noqa: E402
import otm                                             # noqa: E402
from otm import GROUND, P, Site, d, f, paint          # noqa: E402,F401
from tts import Prefab, read_nim, write_nim            # noqa: E402

GAME = os.environ["SEVEN_DAYS_TO_DIE"]
RAW = HERE / "raw"
PIECES = Path("/tmp/claude-story/pieces")


class StorySite(Site):
    """A story POI. `kind` is clinic, airstation, evac or groundzero (StoryPois.cs reads the prefab name)."""

    def __init__(self, base, title, tier, size, *, theme, yoffset=-3, zoning="Industrial", generated=True):
        super().__init__(base, title, tier, size, "wilderness", yoffset=yoffset)
        self.base = base
        self.rng = __import__("random").Random(base)
        sx, sy, sz = size
        # No QuestTags: vanilla traders never send anyone here. Tags wilderness puts it in the countryside; one
        # per 2 km at most, and the kinds keep apart from each other (ThemeTags). generated=False (ground zero):
        # no Tags, so world generation never places it; the server places exactly one (StoryPois.cs).
        world_gen = [("AllowedTownships", "wilderness"), ("Tags", "wilderness"), ("ThemeTags", theme),
                     ("ThemeRepeatDistance", 800), ("DuplicateRepeatDistance", 2000)] if generated else []
        self.b.props = [("CopyAirBlocks", "True"), ("ExcludeDistantPOIMesh", "False"), ("ExcludePOICulling", "False"),
                        ("DifficultyTier", tier), ("TraderArea", "False"), ("RotationToFaceNorth", 2),
                        ("Zoning", zoning), ("YOffset", yoffset), ("EditorGroups", "Contested Ground, story"),
                        *world_gen, ("PrefabSize", f"{sx}, {sy}, {sz}")]
        self.objective = None                        # (block, cell)
        self.cases = []
        self.outdoor = {}                            # name -> Room: tents and yards that hold sleepers
        self.after_mouldings = []                    # callables run after mouldings, before lights and dressing

    def road_exit(self, x, z, w=3):
        """Where world generation runs the drive in: a RoadExit marker on the south edge."""
        self.b.props += [("POIMarkerSize", f"{w}, 1, 1"), ("POIMarkerStart", f"{x}, {GROUND}, {z}"),
                         ("POIMarkerGroup", "new"), ("POIMarkerTags", ""), ("POIMarkerType", "RoadExit"),
                         ("POIMarkerPartToSpawn", ""), ("POIMarkerPartRotations", 2), ("POIMarkerPartSpawnChance", 1)]

    def yard(self, name, x0, z0, x1, z1, y=GROUND, h=4, **kw):
        """An outdoor encounter area (a tent, a yard): it gets sleepers in route order like a room, but no paint,
        lights, mouldings or dressing, and nothing is carved."""
        r = otm.Room(name, "yard", x0, z0, x1, z1, y, h, 0, 0, 0, dress=0, lights=0, fetch=False, **kw)
        self.outdoor[name] = r
        return r

    def sleepers(self, seen):
        rooms = dict(self.rooms)
        self.rooms.update(self.outdoor)
        try:
            return super().sleepers(seen)
        finally:
            self.rooms.clear()
            self.rooms.update(rooms)

    def lay(self, x, y, z, name, rot=None):
        """A prop with no front (body bags, rubble, junk), at the first turn whose footprint is free; False when
        none fits."""
        turns = [rot] if rot is not None else self.rng.sample(range(4), 4)
        for r in turns:
            need = [(x, y, z)] + self.b.other_cells(x, y, z, name, r)
            if all(self.b.inb(*c) and self.b.is_air(*c) for c in need):
                self.b.put(x, y, z, name, r)
                return True
        return False

    # ---- detail: what vanilla buildings have that a carved box doesn't ---------------------------------------------
    def stud_wall(self, x0, z0, x1, z1, toward, tex, y0=GROUND, y1=None, keep_ends=True):
        """A partition wall built half thick (a stud wall), pushed against its `toward` side, where it is still a
        plain cube. Its end cells stay whole where it meets another wall, so no gap shows at the junction."""
        b = self.b
        y1 = y1 if y1 is not None else y0 + 3
        cells = [(x, z) for x in range(min(x0, x1), max(x0, x1) + 1) for z in range(min(z0, z1), max(z0, z1) + 1)]
        if keep_ends:
            cells = cells[1:-1]
        for x, z in cells:
            for y in range(y0, y1 + 1):
                n = b.name(x, y, z)
                if n.endswith(":cube") and not f.by_door(b, x, y0, z):
                    d.put_toward(b, x, y, z, n.split(":")[0] + ":cubeHalf", toward, tex=tex)

    def joists(self, room, every=2, tex=0, along="x"):
        """Exposed floor joists under the ceiling, every `every` cells (a hall's ceiling, a shed's)."""
        b = self.b
        top = room.y + room.h - 1
        for x, z in room.cells:
            k = (z - room.z0) if along == "x" else (x - room.x0)
            if k % every == 0 and b.is_air(x, top, z) and not b.is_air(x, top + 1, z) and not f.over_stairs(b, x, top, z):
                d.put_toward(b, x, top, z, "woodShapes:floorJoist", "top", tex=tex)

    def broken_tiles(self, room, n, tex=0):
        """Cracked floor tiles in a room's floor."""
        b = self.b
        cells = [(x, z) for x, z in room.cells if b.name(x, room.y - 1, z).endswith(":cube") and b.is_air(x, room.y, z)]
        for x, z in self.rng.sample(cells, min(n, len(cells))):
            b.put(x, room.y - 1, z, b.name(x, room.y - 1, z).split(":")[0] + ":cubeTileBroken", 0, tex)

    def chimney(self, x, z, y0, y1, tex=0):
        """A brick chimney stack from y0 up through the roof, capped."""
        b = self.b
        for y in range(y0, y1 + 1):
            if b.is_air(x, y, z) or b.name(x, y, z).startswith("woodShapes:"):
                b.put(x, y, z, "brickShapes:cube", 0, tex)
        d.put_toward(b, x, y1 + 1, z, "brickShapes:cubeHalf", "bottom", tex=tex)
        b.put(x, y1 + 2, z, "steelShapes:pole", 0, paint(P["rust"]))

    def downpipes(self, x0, z0, x1, z1, y0, y1, tex=0):
        """A thin downpipe up each outside corner of a box."""
        b = self.b
        for x, z, side in ((x0 - 1, z0, "east"), (x1 + 1, z0, "west"), (x0 - 1, z1, "east"), (x1 + 1, z1, "west")):
            if b.inb(x, y0, z) and all(b.is_air(x, y, z) for y in range(y0, y1 + 1)):
                for y in range(y0, y1 + 1):
                    d.put_toward(b, x, y, z, "steelShapes:poleSideCentered", side, tex=tex)

    def lean_to(self, x0, z0, x1, z1, y, low, tex=0, mat="corrugatedMetalShapes"):
        """A one-slope roof over x0..x1, z0..z1 falling toward `low`: a course of ramps that rises a cell per cell from
        y at the low edge (a shed's roof, a carport's)."""
        b = self.b
        if low in ("north", "south"):
            rows = list(range(z0, z1 + 1)) if low == "south" else list(range(z1, z0 - 1, -1))
            cells = lambda r: [(x, r) for x in range(x0, x1 + 1)]           # noqa: E731
        else:
            rows = list(range(x0, x1 + 1)) if low == "west" else list(range(x1, x0 - 1, -1))
            cells = lambda r: [(r, z) for z in range(z0, z1 + 1)]           # noqa: E731
        for i, r in enumerate(rows):
            for x, z in cells(r):
                if b.is_air(x, y + i, z):
                    d.put_facing(b, x, y + i, z, f"{mat}:ramp", low, tex=tex)
        return y + len(rows) - 1

    def place_objective(self, x, y, z, block, back, like=None):
        """The block a story contract sends players to, back to a wall. `like`: a vanilla block with the same model
        whose front is known, for a block the facing table can't vouch for (the hardened case)."""
        if like:
            import fronts
            self.b.put(x, y, z, block, fronts.rot_back_to(like, back))
        else:
            assert self.back(x, y, z, block, back), ("objective did not fit", block, (x, y, z))
        self.objective = (block, (x, y, z))

    def place_case(self, x, y, z, block, back=None):
        """A team member's case: the notes and audio log of this place."""
        ok = self.back(x, y, z, block, back) if back else (self.b.put(x, y, z, block, self.rng.randrange(4)) or True)
        assert ok, ("case did not fit", block, (x, y, z))
        self.cases.append((block, (x, y, z)))

    def stash(self, r, spots, extra=()):
        """The loot room's haul for the tier, without the infested cache (no quest tags)."""
        t = self.tier
        items = ["cntLootChestHero" + (f"InsecureT{t}" if t <= 2 else ""), "cntMedicLootPileA",
                 "cntAmmoPileSmall" if t < 2 else "cntAmmoPileMedium", "cntStoreCratesRandomLootHelper"]
        if t > 1:
            items += ["cntFoodPileMedium"]
        if t > 2:
            items += ["cntStoreCratesRandomLootHelper", "cntMedicLootPileB"]
        if t > 3:
            items += ["cntAmmoPileMedium", "cntFoodPileSmall"]
        if t == 5:
            items += ["cntStoreCratesRandomLootHelper"] * 3
        items += list(extra)
        for c in spots:
            if not items:
                break
            x, y, z = c
            if self.b.is_air(x, y, z) and f.free_floor(self.b, x, y, z):
                if "ChestHero" in items[0]:
                    if not any(self.back(x, y, z, items[0], s) for s in otm.SIDES):
                        continue
                else:
                    self.b.put(x, y, z, items[0], self.rng.randrange(4))
                items.pop(0)
        assert not items, ("stash short", items)

    def finish(self, out_dir=RAW, **kw):
        """Site.finish without the quest rally marker (no quest tags), then report where the objective is."""
        assert self.objective, "no objective block"
        b = self.b
        self.merge_doors()
        self.paint_pass()
        self.mouldings()
        for hook in self.after_mouldings:
            hook()
        self.lights()
        self.decor()
        self.dress()
        f.tidy(b)
        self.settle()
        seen = self.reachable()
        missing = [n for n, r in self.rooms.items() if sum((x, r.y, z) in seen for x, z in r.cells) < 3]
        assert not missing, ("rooms out of reach", missing)
        ox, oy, oz = self.objective[1]
        assert any((ox + dx, oy, oz + dz) in seen for dx, dz in f.STEP.values()), "objective out of reach"
        self.fetch_and_bonus(seen)
        counts = self.sleepers(seen)
        out = Path(out_dir)
        out.mkdir(parents=True, exist_ok=True)
        b.save(str(out / self.base))
        print("OK", self.base, "rooms", len(self.rooms), "sleepers", sum(counts.values()), "reach", len(seen), flush=True)
        block, (x, y, z) = self.objective
        print(f"objective {block} at {x}, {y}, {z}; cases " + ", ".join(f"{n} at {c}" for n, c in self.cases))
        return counts


def piece(poi, box, name, keep=None, rename=None):
    """Copy box (x0, y0, z0, x1, y1, z1, inclusive) of a vanilla POI into its own prefab to stamp
    (Builder.stamp); with `keep` (name prefixes), only those blocks. Returns the base path."""
    src_base = f"{GAME}/Data/Prefabs/POIs/{poi}"
    src = Prefab(src_base + ".tts")
    _, nim = read_nim(src_base + ".blocks.nim")
    x0, y0, z0, x1, y1, z1 = box
    out = Prefab.__new__(Prefab)
    out.version = 19
    out.sx, out.sy, out.sz = x1 - x0 + 1, y1 - y0 + 1, z1 - z0 + 1
    out.n = out.sx * out.sy * out.sz
    sl = (slice(z0, z1 + 1), slice(y0, y1 + 1), slice(x0, x1 + 1))
    out.blocks = src.blocks[sl].copy()
    out.density, out.damage, out.textures = src.density[sl].copy(), src.damage[sl].copy(), src.textures[sl].copy()
    out.water = src.water[sl].copy()
    if keep:
        ids = [i for i, n in nim.items() if n.startswith(tuple(keep))]
        drop = ~np.isin(out.blocks & 0xFFFF, ids)
        out.blocks[drop] = 0
        out.textures[drop] = 0
        out.damage[drop] = 0
        out.density[drop] = 127
    out.tail = b""
    PIECES.mkdir(parents=True, exist_ok=True)
    base = str(PIECES / name)
    out.save(base + ".tts")
    used = sorted({int(v) & 0xFFFF for v in np.unique(out.blocks)} | {0})
    names = {i: nim.get(i, "air") for i in used}
    for i, n in names.items():                        # e.g. a tent wall's window panel for a plain one
        for old, new in (rename or {}).items():
            n = n.replace(old, new)
        names[i] = n
    write_nim(base + ".blocks.nim", 1, names)
    return base


def desk(b, rng, x, y, z, open_side, chair="officeChair01Black", monitor=False, name="cntDeskMetalGreyRandomLootHelper"):
    """furnish.desk with the chair always facing the desk (a few pushed back a step): furnish.desk turns one chair in
    five, which `poi design` reads as seats facing away once a room has a dozen desks."""
    r = f.DESK_ROT[open_side]
    b.put(x, y, z, name, r)
    if monitor:
        b.put(x, y + 1, z, "decoComputerMonitorKeyboardMouse", r)
    ux, uz = f.STEP[open_side]
    face = f.fronts.rot_facing(chair, f.OPPOSITE[open_side])
    dist = 2 if rng.random() < 0.2 else 1
    for cx, cz in ((x + ux * dist, z + uz * dist), (x + ux, z + uz)):
        if not f.by_door(b, cx, y, cz) and f.put_if_free(b, cx, y, cz, chair, face):
            return


def roof_cover(site, x0, z0, x1, z1, tex):
    """Roofing laid flat on a flat roof inside its parapet: a plate on every plain cube that is open to the sky."""
    b = site.b
    for x in range(x0, x1 + 1):
        for z in range(z0, z1 + 1):
            top = max((y for y in range(b.sy) if not b.is_air(x, y, z)), default=None)
            if top is not None and top + 1 < b.sy and b.name(x, top, z).endswith(":cube") and not b.inside[z, top + 1, x]:
                d.put_toward(b, x, top + 1, z, "concreteShapes:plate", "bottom", tex=tex)


def chair_rail(site, room):
    """Swap a room's baseboards for baseboards with a chair rail (call after mouldings: site.after_mouldings)."""
    b = site.b
    r = site.rooms[room]
    for side in otm.SIDES:
        for x, z in r.side_cells(side):
            n = b.name(x, r.y, z)
            if n.endswith(":cubeBaseboard"):
                b.put(x, r.y, z, n + "ChairRail", b.rot(x, r.y, z), int(b.textures[z, r.y, x]))
