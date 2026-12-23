"""Vendored from the Off the Map v2 build tools (~/Downloads/games/7dtd/pois/_tools/offmap/v2/otm.py, 2026-12-15)
so the story POI scripts build from the repo; story.py subclasses Site. Unchanged apart from this docstring,
reading the kit checkout from KIT, as build.sh does, and a fixed total in sleepers().

Off the Map v2: each POI is a hand-drawn plan, not a grid of identical cells.

A building is carved: `shell()` fills a solid box (walls, floor slab and roof in one), `room()` hollows out a room
of any size and height inside it, so whatever stays solid between two rooms is the wall. Doors and openings are
cut into those walls, stairs climb between storeys, and `paint_pass()` paints every face from the room it faces
(walls, floor, ceiling) or the outside (the shell's facade paint). Each POI script lays out its own rooms and
furnishes them by what the room is for; `finish()` adds lights, dressing, fetch spots, sleepers and the route
check, and writes the raw prefab.

Coordinates are prefab-local: x east, y up, z north; the street side (the entrance) is south (z = 0).
Terrain fills y 0-2; the ground floor stands at y = 3 (YOffset -3).
"""
import math
import os
import random
import sys
from pathlib import Path

KIT = Path(os.environ.get("KIT", "/home/skint007/projects/games/7dtd-agent-kit")) / "src/sdtdkit/poi/scripts"
sys.path.insert(0, str(KIT))
os.environ.setdefault("SEVEN_DAYS_TO_DIE", "/spare/SteamLibrary/steamapps/common/7 Days To Die")

import numpy as np                                    # noqa: E402
from prefab_builder import Builder, paint, sleeper_plan, sleeper_wakes   # noqa: E402,F401
import furnish as f                                   # noqa: E402
import details as d                                   # noqa: E402
import exterior as ex                                 # noqa: E402,F401
import fronts                                         # noqa: E402,F401

GROUND = 3
C = "concreteShapes:cube"
BRICK = "brickShapes:cube"
M = "corrugatedMetalShapes:"
W = "woodShapes:"
SIDES = ("north", "east", "south", "west")
FACE_OF = {"north": "south", "south": "north", "east": "west", "west": "east"}   # face of a wall cell that looks back

# Paint ids (Data/Config/painting.xml).
P = dict(brick=1, concrete=2, tile5=3, vent=4, rust=15, carpet1=26, tile1=29, carpet2=36, tile2=37, carpet6=42,
         adobe_tan=45, adobe_white=48, drywall_creme=50, corrugated=57, woodfloor=59, drywall_ceiling=62,
         brick01=64, brick_brown=65, plaster=68, granite=72, polished_wood=75, concrete_wall=76, brick_decayed=84,
         metal_plate=87, duct=90, concrete_reinforced=91, tile_industrial=92, tanbrick=96, painted_brick=100,
         drop_ceiling=106, carpet3=107, reinforced_plate=110, steel_floor=111, steel_wall=112, tile4=114, oak=118,
         crown_oak=121, drop_ceiling2=124, tile6=134, tread2=142, tread=143, metal_base=144, tarpaper=148,
         tanbrick2=150, white=151, yellow=152, blue=153, wallpaper3=154, orange=155, red=156, carpet5=157,
         carpet4=168, green=160, grey=161, dark_grey=162, drywall=165, plywood=167, granite_black=169,
         marble=170, wallpaper1=173, wainscot=175, wallpaper2=176, wainscot_oak=178, wood_ceiling=179,
         broken=182, metal_roof=183, shingles=66, clay_roof=47, green_roof=136, blue_roof=140, mustard=139)


class Room:
    def __init__(self, name, kind, x0, z0, x1, z1, y, h, floor, wall, ceil, **kw):
        self.name, self.kind = name, kind
        self.x0, self.z0, self.x1, self.z1 = min(x0, x1), min(z0, z1), max(x0, x1), max(z0, z1)
        self.y, self.h = y, h
        self.floor, self.wall, self.ceil = floor, wall, ceil
        self.quiet = kw.get("quiet", False)            # no sleepers
        self.group = kw.get("group", "GroupGenericZombie")
        self.cap = kw.get("cap")                       # most sleepers it may hold (None: from its size)
        self.loot = kw.get("loot", False)              # the loot room at the end of the route
        self.dress = kw.get("dress", 1.0)              # floor junk and wall hangings, 0 for none
        self.lights = kw.get("lights", 5)              # spacing of ceiling lights, 0 for none
        self.fetch = kw.get("fetch", True)             # may hold a fetch satchel spot
        self.crown = kw.get("crown")                   # crown moulding paint, None for none
        self.base = kw.get("baseboard")                # baseboard paint, None for none
        self.wall_in = kw.get("wall_in")               # {side: paint} to vary one wall
        self.zones = kw.get("zones")                   # sleeper zones (x0, z0, x1, z1[, y]); None: split by size

    @property
    def cells(self):
        return [(x, z) for x in range(self.x0, self.x1 + 1) for z in range(self.z0, self.z1 + 1)]

    @property
    def area(self):
        return (self.x1 - self.x0 + 1) * (self.z1 - self.z0 + 1)

    def side_cells(self, side):
        """The wall cells on that side of the room (x, z), outside the floor rectangle."""
        if side == "north":
            return [(x, self.z1 + 1) for x in range(self.x0, self.x1 + 1)]
        if side == "south":
            return [(x, self.z0 - 1) for x in range(self.x0, self.x1 + 1)]
        if side == "east":
            return [(self.x1 + 1, z) for z in range(self.z0, self.z1 + 1)]
        return [(self.x0 - 1, z) for z in range(self.z0, self.z1 + 1)]

    def inner(self, side, i=0):
        """The floor cells along that wall, i cells in from it."""
        if side == "north":
            return [(x, self.z1 - i) for x in range(self.x0, self.x1 + 1)]
        if side == "south":
            return [(x, self.z0 + i) for x in range(self.x0, self.x1 + 1)]
        if side == "east":
            return [(self.x1 - i, z) for z in range(self.z0, self.z1 + 1)]
        return [(self.x0 + i, z) for z in range(self.z0, self.z1 + 1)]

    def __contains__(self, c):
        x, y, z = c
        return self.x0 <= x <= self.x1 and self.z0 <= z <= self.z1 and self.y <= y < self.y + self.h


class Site:
    def __init__(self, slug, title, tier, size, zone, *, tags=None, editor=None, yoffset=-3):
        sx, sy, sz = size
        self.slug, self.title, self.tier = slug, title, tier
        self.base = f"otm_{slug}_01"
        self.rng = random.Random(self.base)
        self.b = b = Builder(sx, sy, sz)
        self.sx, self.sy, self.sz = sx, sy, sz
        self.rooms = {}
        self.route = []                 # room names in the order the player meets them
        self.shells = []                # (box, facade paint, material)
        self.gates = {}                 # door parent -> switch / rack cell
        self.keep = set()               # (x, y, z) cells furniture and junk keep off (aisles, thresholds)
        self.entry = None               # feet cell outside the front door
        self.fetch_skip = set()
        b.props = [("QuestTags", "clear, fetch, infested"), ("CopyAirBlocks", "True"), ("ExcludeDistantPOIMesh", "False"),
                   ("ExcludePOICulling", "False"), ("DifficultyTier", tier), ("ShowQuestClearCount", 1),
                   ("TraderArea", "False"), ("RotationToFaceNorth", 2), ("Zoning", zone), ("YOffset", yoffset),
                   ("EditorGroups", editor or zone), ("Tags", tags or zone), ("PrefabSize", f"{sx}, {sy}, {sz}")]
        b.fill(0, 0, 0, sx - 1, GROUND - 1, sz - 1, "terrainFiller")

    # ---- massing ----------------------------------------------------------------------------------
    def shell(self, x0, z0, x1, z1, y0, y1, facade, mat=C, inner=None):
        """A solid box from (x0, y0, z0) to (x1, y1, z1), outer faces painted `facade` (a paint id, or a dict of
        {side: paint} / {"top": roof paint}). Carve rooms out of it afterwards."""
        self.b.fill(x0, y0, z0, x1, y1, z1, mat, tex=paint(inner or P["concrete_wall"]))
        self.shells.append(((x0, y0, z0, x1, y1, z1), facade, mat))

    def room(self, name, kind, x0, z0, x1, z1, y=GROUND, h=4, floor=P["grey"], wall=P["concrete_wall"],
             ceil=P["drop_ceiling"], **kw):
        """Hollow out a room: floor cells x0..x1, z0..z1 at height y, h cells of headroom."""
        r = Room(name, kind, x0, z0, x1, z1, y, h, floor, wall, ceil, **kw)
        assert name not in self.rooms, name
        self.b.clear(r.x0, y, r.z0, r.x1, y + h - 1, r.z1)
        self.b.mark_inside(r.x0, y, r.z0, r.x1, y + h - 1, r.z1)
        self.rooms[name] = r
        return r

    def void(self, x0, z0, x1, z1, y, h, inside=True):
        """Clear a box that is not a room of its own (a stair well, a mezzanine's open side, a light well)."""
        self.b.clear(x0, y, z0, x1, y + h - 1, z1)
        if inside:
            self.b.mark_inside(x0, y, z0, x1, y + h - 1, z1)

    # ---- openings ---------------------------------------------------------------------------------
    def _axis(self, x, y, z):
        """'x' when the wall at this cell runs along x (solid east and west of it), else 'z'."""
        b = self.b
        ew = not b.is_air(x - 1, y, z) and not b.is_air(x + 1, y, z)
        ns = not b.is_air(x, y, z - 1) and not b.is_air(x, y, z + 1)
        if ew and not ns:
            return "x"
        if ns and not ew:
            return "z"
        # in an unfinished wall: open air on both sides along one axis means the wall runs the other way
        return "x" if b.is_air(x, y, z - 1) or b.is_air(x, y, z + 1) else "z"

    def door(self, x, y, z, name="commercialDoorV2Grey", axis=None, locked=False):
        """A door in a wall cell; the wall's direction is read from the blocks round it."""
        axis = axis or self._axis(x, y, z)
        self.b.clear(x, y, z, x, y + 1, z)
        self.b.put(x, y, z, name, 0 if axis == "x" else 1)
        if locked:
            self.b.lock(x, y, z)
        for dy in (0, 1):
            self.b.mark_inside(x, y + dy, z, x, y + dy, z)
        return (x, y, z)

    def pane(self, x, y, z, kind="steel", axis=None, broken=0.0):
        """A framed glass pane in a wall cell (an inside viewing window, a counter screen, a showroom's glazing):
        steel sash or wood frame, turned to the wall, broken at the given chance. Glass cubes read as dark flat
        sheets in game."""
        axis = axis or self._axis(x, y, z)
        shape = "window01"
        if broken and self.rng.random() < broken:
            shape = self.rng.choice(["window01Broken", "window01Broken02", "windowBoarded"])
        name = {"steel": M + shape, "wood": W + shape,
                "bulletproof": "bulletproofShapes:windowIndustrial01BulletproofFull"}[kind]
        self.b.put(x, y, z, name, 0 if axis == "x" else 1)

    def opening(self, x0, z0, x1, z1, y, h=3, trim=None):
        """A doorless opening (an arch, a wide passage, a service hatch): clears the box; `trim` paints its
        lintel and jambs."""
        self.b.clear(min(x0, x1), y, min(z0, z1), max(x0, x1), y + h - 1, max(z0, z1))
        self.b.mark_inside(min(x0, x1), y, min(z0, z1), max(x0, x1), y + h - 1, max(z0, z1))

    def smash(self, x, y, z, w=1, along=None):
        """A ragged hole through a wall (no door): `w` cells wide along the wall."""
        along = along or self._axis(x, y, z)
        if along == "x":
            f.broken_wall(self.b, self.rng, "x", z, x, x + w - 1, y)
        else:
            f.broken_wall(self.b, self.rng, "z", x, z, z + w - 1, y)
        self.b.mark_inside(x, y, z, x + (w - 1 if along == "x" else 0), y + 1, z + (w - 1 if along == "z" else 0))

    def windows(self, room, side, at, rows=(1, 2), kind="glass", rng_broken=0.3):
        """Windows in the outside wall on `side` of a room, at offsets `at` along it (0 = the room's first cell
        from the west / south), `rows` cells above its floor. kind: glass (wooden frames), steel (industrial
        sash), block (high strips: whole steel sashes), clear (shop fronts: framed panes like glass)."""
        r = self.rooms[room] if isinstance(room, str) else room
        cells = r.side_cells(side)
        rot = 0 if side in ("north", "south") else 1
        for i in at:
            x, z = cells[i]
            ox, oz = f.STEP[side]
            if not self.b.inb(x + ox, r.y, z + oz) or self.b.inside[z + oz, r.y + 1, x + ox]:
                continue                                    # not an outside wall
            for dy in rows:
                y = r.y + dy
                if self.b.is_air(x, y, z):
                    continue
                if kind == "block":                     # a high frosted strip: a whole steel sash
                    name = M + "window01"
                else:                                   # "clear" (a shop front) too: framed panes, never glass cubes,
                                                        # which read as flat dark sheets in game (2.1.0 walk)
                    shape = self.rng.choices(["window01", "window01Broken", "window01Broken02", "windowBoarded"],
                                             [1 - rng_broken, rng_broken * .5, rng_broken * .3, rng_broken * .2])[0]
                    name = (M if kind == "steel" else W) + shape
                self.b.put(x, y, z, name, rot)

    def stairs(self, x, y, z, climb, steps, width=1, rail="right", tex=0):
        """Solid stairs (furnish.stair_flight); the first step at (x, y, z). Keeps the approach and the landing
        clear of furniture."""
        dx, dz = f.STEP[climb]
        rx, rz = dz, -dx
        for w in range(width):
            for k in (-1, steps):
                self.keep.add((x + dx * k + rx * w, y + (0 if k < 0 else steps), z + dz * k + rz * w))
            for k in range(steps):
                self.keep.add((x + dx * k + rx * w, y + k + 1, z + dz * k + rz * w))
        return f.stair_flight(self.b, x, y, z, climb, steps, width=width, rail=rail, tex=tex)

    def ladder(self, x, y0, z, y1, back):
        """A metal ladder from y0 to y1 against the wall on `back`, through a hatch it cuts in the slab."""
        for y in range(y0, y1 + 1):
            if not self.b.is_air(x, y, z):
                self.b.put(x, y, z, "air")
            self.b.put(x, y, z, "ladderMetal", f.BACK_TO[back])
        self.b.mark_inside(x, y0, z, x, y1, z)

    # ---- props ------------------------------------------------------------------------------------
    def put(self, x, y, z, name, rot=0, tex=0):
        self.b.put(x, y, z, name, rot, tex)

    def fit(self, name, x0, z0, x1, z1, y, back):
        """Put a model block so it takes exactly the cells x0..x1, z0..z1 over its whole height from y, its back to
        `back`. A multi-block's cells run from its parent by MultiBlockDim, turned with it, so this finds the parent
        that gives that footprint. Refuses cells already taken."""
        b = self.b
        rot = fronts.rot_back_to(name, back)
        h = (b.game.multidim(name) or (1, 1, 1))[1]
        want = {(x, yy, z) for x in range(x0, x1 + 1) for yy in range(y, y + h) for z in range(z0, z1 + 1)}
        for px in range(x0, x1 + 1):
            for pz in range(z0, z1 + 1):
                if {(px, y, pz), *b.other_cells(px, y, pz, name, rot)} == want:
                    taken = [c for c in want if not b.is_air(*c) or c in b.reserved]
                    assert not taken, (name, "cells taken", taken)
                    b.put(px, y, pz, name, rot)
                    return
        raise AssertionError(f"{name}: no parent cell gives the footprint {(x0, z0, x1, z1)}")

    def face(self, x, y, z, name, toward, tex=0, **kw):
        try:
            f.face(self.b, x, y, z, name, toward, tex, **kw)
            return True
        except (ValueError, AssertionError):
            return False

    def back(self, x, y, z, name, side, tex=0, **kw):
        try:
            f.back_to(self.b, x, y, z, name, side, tex, **kw)
            return True
        except (ValueError, AssertionError):
            return False

    def along(self, room, side, name, at, i=0, h=0, face=None):
        """Props with their backs to one wall of a room (or facing `face`), at offsets `at` along it."""
        r = self.rooms[room] if isinstance(room, str) else room
        cells = r.inner(side, i)
        n = 0
        for a in at:
            if 0 <= a < len(cells):
                x, z = cells[a]
                ok = self.face(x, r.y + h, z, name, face) if face else self.back(x, r.y + h, z, name, side)
                n += ok
        return n

    def hang(self, x, y, z, name, side):
        return f.hang(self.b, x, y, z, name, side)

    # ---- painting ---------------------------------------------------------------------------------
    def paint_pass(self):
        """Paint every room's floor, ceiling and walls from inside, then every facade from outside."""
        b = self.b
        for r in self.rooms.values():
            for x, z in r.cells:
                if not b.is_air(x, r.y - 1, z):
                    b.set_paint(x, r.y - 1, z, top=r.floor)
                if b.inb(x, r.y + r.h, z) and not b.is_air(x, r.y + r.h, z):
                    b.set_paint(x, r.y + r.h, z, bottom=r.ceil)
            for side in SIDES:
                paint_ = (r.wall_in or {}).get(side, r.wall)
                for x, z in r.side_cells(side):
                    for y in range(r.y - 1, r.y + r.h + 1):
                        # set_paint names world faces, which only holds at rotation 0: a turned trim piece
                        # (facade courses) would take the room's paint on its outside face
                        if b.inb(x, y, z) and not b.is_air(x, y, z) and b.rot(x, y, z) == 0:
                            b.set_paint(x, y, z, **{FACE_OF[side]: paint_})
        inside = b.inside
        for (x0, y0, z0, x1, y1, z1), facade, mat in self.shells:
            fac = facade if isinstance(facade, dict) else {}
            default = facade if not isinstance(facade, dict) else fac.get("all", P["concrete_wall"])
            for z in range(z0, z1 + 1):
                for y in range(y0, y1 + 1):
                    for x in range(x0, x1 + 1):
                        if b.is_air(x, y, z) or b.rot(x, y, z) != 0:
                            continue
                        faces = {}
                        for side, (dx, dz) in f.STEP.items():
                            nx, nz = x + dx, z + dz
                            if b.inb(nx, y, nz) and b.is_air(nx, y, nz) and not inside[nz, y, nx]:
                                faces[side] = fac.get(side, default)
                        if b.inb(x, y + 1, z) and b.is_air(x, y + 1, z) and not inside[z, y + 1, x]:
                            faces["top"] = fac.get("top", P["tarpaper"])
                        if faces:
                            b.set_paint(x, y, z, **faces)

    # ---- finishing --------------------------------------------------------------------------------
    def floor_spots(self, r, y=None):
        """Free floor cells in a room, away from doors, stairs and kept aisles, shuffled (seeded)."""
        y = r.y if y is None else y
        b = self.b
        out = [(x, y, z) for x, z in r.cells if f.free_floor(b, x, y, z) and f.clear_of_steps(b, x, y, z)
               and not f.by_door(b, x, y, z) and (x, y, z) not in self.keep]
        random.Random(self.base + r.name).shuffle(out)
        return out

    def lights(self):
        b = self.b
        for r in self.rooms.values():
            if not r.lights:
                continue
            s = r.lights
            top = r.y + r.h - 1
            for x in range(r.x0 + s // 2, r.x1 + 1, s):
                for z in range(r.z0 + s // 2, r.z1 + 1, s):
                    if b.is_air(x, top, z) and not b.is_air(x, top + 1, z) and not f.over_stairs(b, x, top, z):
                        b.put(x, top, z, "recessedLight", 2)

    def mouldings(self):
        """Baseboards in every room; crown moulding where asked, else a half-block bulkhead round the ceiling of
        rooms up to 5 tall; steel joists across tall rooms."""
        b = self.b
        for r in self.rooms.values():
            d.baseboard(b, r.x0, r.x1, r.z0, r.z1, r.y, strip=r.base or 0)
            top = r.y + r.h - 1
            if r.crown is not None and r.h <= 5:
                d.crown(b, r.x0, r.x1, r.z0, r.z1, top, material="woodShapes", tex=paint(r.crown))
            elif r.h <= 5 and r.h >= 4 and r.kind not in ("closet", "mantrap", "booth", "bath"):
                for x, z in r.cells:
                    edge = x in (r.x0, r.x1) or z in (r.z0, r.z1)
                    if edge and b.is_air(x, top, z) and not b.is_air(x, top + 1, z) and not f.over_stairs(b, x, top, z) \
                            and all(b.is_air(x, yy, z) for yy in (top - 1,)):
                        d.put_toward(b, x, top, z, "concreteShapes:cubeHalf", "top", tex=paint(r.ceil))
            elif r.h >= 6:
                long_x = (r.x1 - r.x0) >= (r.z1 - r.z0)
                for i, (x, z) in enumerate(r.cells):
                    if (z - r.z0 if long_x else x - r.x0) % 3 == 1 and b.is_air(x, top, z) and not b.is_air(x, top + 1, z):
                        b.put(x, top, z, M + "iBeamCentered", 12 if long_x else 8, paint(P["rust"]))

    def facade(self, box, *, plinth=True, cornice=True, pilasters=6, band_y=(), accent=None, parapet=True, roof_tex=None):
        """Outside detail on one shell: a plinth course at the foot, a cornice under the roof edge, string courses
        at band_y, half-block pilasters every `pilasters` cells where the wall is blank, a parapet capped with half
        blocks and a half-block roof surface inside it."""
        b = self.b
        x0, y0, z0, x1, y1, z1 = box
        acc = accent if accent is not None else P["grey"]
        if plinth:
            d.course(b, x0, x1, z0, z1, GROUND, strip=acc)
        for y in band_y:
            d.course(b, x0, x1, z0, z1, y, strip=acc)
        if cornice:
            d.course(b, x0, x1, z0, z1, y1, strip=acc)
        if pilasters:
            sides = [("south", [(x, z0 - 1) for x in range(x0, x1 + 1)]), ("north", [(x, z1 + 1) for x in range(x0, x1 + 1)]),
                     ("west", [(x0 - 1, z) for z in range(z0, z1 + 1)]), ("east", [(x1 + 1, z) for z in range(z0, z1 + 1)])]
            for side, cells in sides:
                for i, (x, z) in enumerate(cells):
                    if i % pilasters or i in (0, len(cells) - 1):
                        continue
                    wx, wz = x - f.STEP[side][0], z - f.STEP[side][1]
                    col = [y for y in range(GROUND, y1 + 1)]
                    if any(not b.name(wx, y, wz).startswith(("concreteShapes:", "brickShapes:", "steelShapes:"))
                           or "window" in b.name(wx, y, wz) or b.name(wx, y, wz).endswith(("Door", "door"))
                           for y in col):
                        continue
                    if not all(b.inb(x, y, z) and b.is_air(x, y, z) for y in col):
                        continue
                    for y in col:
                        d.put_toward(b, x, y, z, "concreteShapes:cubeHalf", FACE_OF[side], tex=paint(acc))
        if parapet:
            d.parapet(b, x0, x1, z0, z1, y1 + 1, tex=paint(acc))
            for x in range(x0 + 1, x1):
                for z in range(z0 + 1, z1):
                    if b.is_air(x, y1 + 1, z) and not b.is_air(x, y1, z) and not b.name(x, y1, z).startswith(("ladder", "hatch")):
                        d.put_toward(b, x, y1 + 1, z, "concreteShapes:plate", "bottom", tex=paint(roof_tex or P["tarpaper"]))

    def lot_junk(self, n, cells=None):
        """Junk, rubble and loose things on open ground at y = GROUND."""
        b = self.b
        cells = cells or [(x, z) for x in range(1, self.sx - 1) for z in range(1, self.sz - 1)
                          if b.name(x, GROUND - 1, z).startswith("terr") and b.is_air(x, GROUND, z)
                          and (x, GROUND, z) not in self.keep]
        rng = random.Random(self.base + "lot")
        f.scatter(b, rng, cells, GROUND, n, f.FLOOR_JUNK)
        f.scatter(b, rng, cells, GROUND, max(3, n // 8), f.LOOSE_LOOT)
        f.scatter(b, rng, cells, GROUND, max(2, n // 6), f.FLOOR_RUBBLE)

    def dress(self):
        for r in self.rooms.values():
            if not r.dress:
                continue
            keep = {(x, z) for x, y, z in self.keep if y == r.y}
            rng = random.Random(self.base + "dress" + r.name)
            f.dress_room(self.b, rng, r.x0, r.x1, r.z0, r.z1, r.y, floor_rate=0.06 * r.dress,
                         wall_every=max(3, int(7 / r.dress)), loot_rate=0 if r.loot else 0.026, keep_clear=keep)

    UTILITY = {"ups", "switchgear", "fuel", "mech", "dock", "storage", "datahall", "boiler", "workshop", "garage",
               "warehouse", "plant", "sort", "belt", "pump", "shop", "machine", "loading", "server", "laundry", "kiln"}
    TILED = {"office", "noc", "conference", "hall", "corridor", "lobby", "break", "records", "classroom", "clinic", "lab",
             "store", "reception", "ticket", "waiting"}

    def decor(self):
        """Things on walls and ceilings vanilla rooms have: an exit sign over a door, conduit runs in plant rooms,
        cobwebs in corners, drop-ceiling tiles in offices and halls, joists and pipes in plant rooms."""
        b = self.b
        for r in self.rooms.values():
            rng = random.Random(self.base + "decor" + r.name)
            top = r.y + r.h - 1
            # an exit sign over one door in the room's walls, read from inside the room
            if r.h >= 4:
                doors = []
                for side in SIDES:
                    for x, z in r.side_cells(side):
                        c = b.reserved.get((x, r.y, z), (x, r.y, z))
                        n = b.name(*c)
                        if f.kind(b, *c) == "door" and not n.startswith("cnt") and "atch" not in n and c not in doors:
                            doors.append((c, f.OPPOSITE[side]))
                rng.shuffle(doors)
                for c, toward in doors:
                    if f.exit_sign(b, c, toward):
                        break
            if r.kind in self.UTILITY:
                runs = max(2, (r.x1 - r.x0 + r.z1 - r.z0) // 6)
                for _ in range(runs * 3):
                    if runs <= 0:
                        break
                    side = rng.choice(SIDES)
                    cells = r.inner(side)
                    x, z = rng.choice(cells)
                    col = range(r.y + 1, min(top, r.y + 4))
                    wx, wz = x + f.STEP[side][0], z + f.STEP[side][1]
                    if all(b.is_air(x, y, z) and b.name(wx, y, wz).endswith(":cube") and (x, y, z) not in self.keep
                           and (x, y - 1, z) not in self.keep for y in col) and not f.by_door(b, x, r.y, z) \
                            and f.clear_of_steps(b, x, r.y, z):
                        for y in col:
                            self.back(x, y, z, "conduit01" if y < col[-1] else "conduit01End", side)
                        runs -= 1
            # cobwebs in two of the top corners
            for x, z in rng.sample([(r.x0, r.z0), (r.x0, r.z1), (r.x1, r.z0), (r.x1, r.z1)], 2):
                if b.is_air(x, top, z):
                    b.put(x, top, z, "cobweb", rng.randrange(4))
            if r.kind in self.TILED and 4 <= r.h <= 5:
                for x, z in r.cells:
                    if b.is_air(x, top, z) and not b.is_air(x, top + 1, z) and not f.over_stairs(b, x, top, z) \
                            and b.is_air(x, top - 1, z) and (x, z) not in {(c[0], c[2]) for c in self.keep if c[1] > top - 2}:
                        d.put_toward(b, x, top, z, "concreteShapes:plate", "top", tex=paint(r.ceil))
            elif r.kind in self.UTILITY and r.h <= 5:
                long_x = (r.x1 - r.x0) >= (r.z1 - r.z0)
                for x, z in r.cells:
                    k = (z - r.z0) if long_x else (x - r.x0)
                    if k % 3 == 1 and b.is_air(x, top, z) and not b.is_air(x, top + 1, z) and not f.over_stairs(b, x, top, z):
                        b.put(x, top, z, M + "iBeamCentered", 12 if long_x else 8, paint(P["rust"]))

    def stash(self, r, spots, extra=()):
        """The loot room's haul, in the order of `spots` (cells). Tier sets what is in it."""
        t = self.tier
        items = ["cntLootChestHero" + (f"InsecureT{t}" if t <= 2 else ""), f"cntQuestInfestedT{t}LootHelper",
                 "cntAmmoPileSmall" if t < 2 else "cntAmmoPileMedium", "cntMedicLootPileA", "cntStoreCratesRandomLootHelper"]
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
                    if not any(self.back(x, y, z, items[0], s) for s in SIDES):
                        continue
                else:
                    self.b.put(x, y, z, items[0], self.rng.randrange(4))
                items.pop(0)
        assert not items, ("stash short", items)

    LOOSE = ("rubble", "garbage", "newspaper", "rubbish", "blood", "decoComputer", "projector", "cntCoffee", "cntTrash",
             "paper", "glassBroken", "cntBookPile")

    def settle(self):
        """Take away small props left floating (the desk under a monitor was tidied off, junk over a hole)."""
        b = self.b
        for z, y, x in np.argwhere(b.blocks != 0):
            x, y, z = int(x), int(y), int(z)
            n = b.name(x, y, z)
            if y and n.startswith(self.LOOSE) and (x, y, z) not in b.reserved and b.is_air(x, y - 1, z):
                b.put(x, y, z, "air")

    def reachable(self):
        return f.walk(self.b, self.entry, gates=self.gates, traps="avoid")

    def fetch_and_bonus(self, seen):
        t = self.tier
        loot = self.rooms[self.route[-1]]
        lx, lz = (loot.x0 + loot.x1) / 2, (loot.z0 + loot.z1) / 2
        rooms = [r for r in self.rooms.values() if r.fetch and not r.loot and
                 max(abs((r.x0 + r.x1) / 2 - lx), abs((r.z0 + r.z1) / 2 - lz), abs(r.y - loot.y) * 3) >= 8]
        rng = random.Random(self.base + "fetch")
        rng.shuffle(rooms)
        cnt = [0, 5, 6, 8, 10, 16][t]
        extra = [0, 1, 2, 3, 6, 17][t]
        placed = 0
        for i in range(cnt + extra):
            for r in rooms[i % len(rooms):] + rooms[:i % len(rooms)]:
                ok = [p for p in self.floor_spots(r) if p in seen and f.out_of_the_way(self.b, *p)
                      and sum((p[0] + dx, p[1], p[2] + dz) in seen for dx, dz in f.STEP.values()) >= 2]
                if ok:
                    p = ok[0]
                    name = "cntQuestRandomLootHelper" if i < cnt else rng.choice(
                        ["cntMedicLootPileA", "cntFoodPileSmall", "cntStoreCratesRandomLootHelper"])
                    self.b.put(*p, name)
                    placed += 1
                    break
        assert placed == cnt + extra, ("fetch", placed, cnt + extra)

    def _zones(self, r):
        """A room's sleeper zones as sub-rooms: the ones it was given, else strips of about 90 floor cells."""
        if r.zones:
            out = []
            for z in r.zones:
                x0, z0, x1, z1 = z[:4]
                y = z[4] if len(z) > 4 else r.y
                q = Room(r.name, r.kind, x0, z0, x1, z1, y, min(r.h, 4), r.floor, r.wall, r.ceil, group=r.group,
                         loot=r.loot, cap=r.cap)
                out.append(q)
            return out
        n = max(1, round(r.area / 90)) if not r.loot else 1
        if n == 1:
            return [r]
        out = []
        long_x = (r.x1 - r.x0) >= (r.z1 - r.z0)
        lo, hi = (r.x0, r.x1) if long_x else (r.z0, r.z1)
        cuts = [lo + round(i * (hi - lo + 1) / n) for i in range(n + 1)]
        for a, c in zip(cuts, cuts[1:]):
            box = (a, r.z0, c - 1, r.z1) if long_x else (r.x0, a, r.x1, c - 1)
            out.append(Room(r.name, r.kind, *box, r.y, r.h, r.floor, r.wall, r.ceil, group=r.group, cap=r.cap))
        return out

    def sleepers(self, seen):
        """Sleeper volumes in route order (rooms off the route after the one they open from), the loot room last."""
        rooms = [self.rooms[n] for n in self.route if not self.rooms[n].loot]
        rooms += [r for r in self.rooms.values() if r.name not in self.route and not r.loot]
        loot = self.rooms[self.route[-1]]
        assert loot.loot, "the route must end in the loot room"
        order = []
        for r in rooms:
            order += [(r, q) for q in self._zones(r)]
        order.append((loot, loot))
        slots = [[p for p in self.floor_spots(q) if p in seen] for r, q in order]
        caps = []
        for (r, q), s in zip(order, slots):
            if r.quiet:
                caps.append(0)
                continue
            big = 7 if r.loot else max(1, min(6, q.area // 12))
            caps.append(max(0, min(len(s) - 1, r.cap if r.cap is not None else big)))
        # A plan these rooms have the spots for; build.sh raises it to vanilla's with `poi edit rebalance-sleepers`.
        counts = sleeper_plan(self.tier, caps, random.Random(self.base + "sleepers"), total={1: 8, 2: 15, 3: 23, 4: 42, 5: 110}[self.tier])
        # how each room wakes, in vanilla's mix for the tier: some active, some attack, wander, and at tiers 4-5
        # rooms that spawn when the player walks in (Builder.ambush); the loot room attacks
        wakes = sleeper_wakes(self.tier, counts, random.Random(self.base + "wakes"), loot_room=len(order) - 1)
        rng = random.Random(self.base + "poses")
        for (r, q), cells, n, wake in zip(order, slots, counts, wakes):
            if not n:
                continue
            last = r.loot
            box = (q.x0, q.y, q.z0, q.x1, q.y + min(q.h, 4) - 1, q.z1)
            if wake == "trigger":
                self.b.ambush(*box, r.group, n - (n >= 4), n)
            else:
                self.b.sleeper_volume(*box, r.group, n - (n >= 4 and not last), n, priority=last, boss=last, trigger=wake)
            count = min(len(cells) - 1, max(2, 2 * n))
            for j, p in enumerate(cells[:count + max(1, n // 2)]):
                self.b.put(*p, ("sleeper" if j < count else "infestedSleeper") +
                           rng.choice(["Idle", "Sit", "SideLeft", "Back", "Stomach"]), rng.randrange(4))
        out = {}
        for (r, q), n in zip(order, counts):
            out[r.name] = out.get(r.name, 0) + n
        return out

    def merge_doors(self):
        """Two single doors of one make side by side in a wall become the game's double door (a wider row pairs
        off from the west / south): a row of singles reads as separate doors with no frame between them. A lock
        on either leaf locks the double; a key rack's or switch's wiring moves to the double's parent."""
        b = self.b
        singles = {}
        for z, y, x in np.argwhere(b.blocks != 0):
            c = (int(x), int(y), int(z))
            n = b.name(*c)
            if (c in b.reserved or n.startswith("cnt") or "atch" in n or b.game.props(n).get("BlockTag") != "Door"
                    or (b.game.multidim(n) or (1, 1, 1))[:2] != (1, 2) or b.rot(*c) >= 4):
                continue
            singles[c] = n
        done = set()
        for c in sorted(singles):
            if c in done:
                continue
            n = singles[c]
            step = (1, 0) if b.rot(*c) % 2 == 0 else (0, 1)
            o = (c[0] + step[0], c[1], c[2] + step[1])
            if o in done or singles.get(o) != n or b.rot(*o) % 2 != b.rot(*c) % 2 or not f.double_of(b, n):
                continue
            locked = any(int(b.blocks[q[2], q[1], q[0]]) >> 22 & 4 for q in (c, o))
            trig = [b.triggers.pop(q) for q in (c, o) if q in b.triggers]
            gate = next((self.gates.pop(q) for q in (c, o) if q in self.gates), None)
            par = f.double_door(b, (c[0], c[2]), (o[0], o[2]), c[1], n, locked=locked)
            if trig:
                b.triggers[par] = trig[0]
            if gate is not None:
                self.gates[par] = gate
            for q in (c, o):
                for dy in (0, 1):
                    b.mark_inside(q[0], q[1] + dy, q[2], q[0], q[1] + dy, q[2])
            done |= {c, o}
        return len(done) // 2

    def finish(self, out_dir, *, check_route=True):
        b = self.b
        self.merge_doors()
        self.paint_pass()
        self.mouldings()
        self.lights()
        self.decor()
        self.dress()
        f.tidy(b)
        self.settle()
        seen = self.reachable()
        missing = [n for n, r in self.rooms.items() if sum((x, r.y, z) in seen for x, z in r.cells) < 3]
        assert not missing, ("rooms out of reach", missing)
        self.fetch_and_bonus(seen)
        counts = self.sleepers(seen)
        if self.entry:
            ex_ = self.entry
            b.put(ex_[0], ex_[1], ex_[2] - 1 if ex_[2] > 1 else ex_[2], "questRallyMarker")
        out = Path(out_dir)
        out.mkdir(parents=True, exist_ok=True)
        b.save(str(out / self.base))
        print("OK", self.base, "rooms", len(self.rooms), "sleepers", sum(counts.values()), "reach", len(seen), flush=True)
        return counts


# ---- shared furniture patterns ---------------------------------------------------------------------

def sign(site, text, x, y, z, facing="south", bg=P["dark_grey"], ink=P["white"], board=True):
    """Letters on a board, read from `facing` (letters run left to right as seen from there)."""
    b = site.b
    dx = {"south": 1, "north": -1}.get(facing, 0)
    dz = {"east": 1, "west": -1}.get(facing, 0)
    ox, oz = f.STEP[facing]
    for j, c in enumerate(text.lower()):
        if c == " ":
            continue
        cx, cz = x + dx * j, z + dz * j
        if board and b.is_air(cx - ox, y, cz - oz):
            b.put(cx - ox, y, cz - oz, C, tex=paint(bg))
        d.put_facing(b, cx, y, cz, M + "signLetter_" + c, facing, tex=paint(ink))


def fence(site, path, y=GROUND, gates=(), openings=(), hand=None, post_every=4):
    """A chain-link fence along `path` (turning points; repeat the first to close a loop): exterior.fence, which
    puts each panel on the right edge of its cell, corner pieces where the line turns and posts by the gates.
    `gates` get gate blocks (two side by side a double gate); `openings` are left open (a driveway)."""
    return ex.fence(site.b, path, y, gates=gates, openings=openings, hand=hand, post_every=post_every)


def fence_line(site, x0, z0, x1, z1, y=GROUND, gate=None, hand=None):
    """A straight chain-link fence from (x0, z0) to (x1, z1); `gate` cells are left open (a driveway or a gap for
    a gate put in by hand). For a line that turns, or a yard, use fence() with the whole path so corners join."""
    return fence(site, [(x0, z0), (x1, z1)], y, openings=gate or (), hand=hand)
