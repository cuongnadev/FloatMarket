"""Exact 1:1 Python port of GheGame.Core (Simulation.cs, AsciiGridParser.cs, CoreConstants.cs, Validator.cs).

Used strictly offline in Tools/level_gen/ to solve, validate, and test puzzles.
Never included in the Unity game build.
"""

from __future__ import annotations

from dataclasses import dataclass, field
from typing import Dict, FrozenSet, List, Optional, Set, Tuple

ANCHOR_WAIT_TICKS = 2
HYACINTH_SLOW_TICKS = 1
CURRENT_MAX_EXTRA_STEPS = 1
MAX_GATE_CHANNELS = 2
MAX_BOATS = 3
DEFAULT_MAX_TICKS = 64

DIRS: Tuple[str, ...] = ("N", "E", "S", "W")
DELTA: Dict[str, Tuple[int, int]] = {
    "N": (0, -1),
    "E": (1, 0),
    "S": (0, 1),
    "W": (-1, 0),
}
OPP: Dict[str, str] = {"N": "S", "S": "N", "E": "W", "W": "E"}

OBSTACLE_KINDS: FrozenSet[str] = frozenset(
    {"Hyacinth", "Current", "Bell", "Gate", "Culvert"}
)
MECHANIC_KINDS: FrozenSet[str] = frozenset(
    {"Hyacinth", "Current", "Bell", "Gate", "Culvert", "Merge"}
)


@dataclass
class Tile:
    kind: str
    sides: Tuple[str, ...] = ()
    is_fixed: bool = False
    merge_out: Optional[str] = None
    switch_out: Optional[str] = None
    flow_dir: Optional[str] = None
    channel_id: int = 0
    initial_open: bool = False
    pair_id: int = 0
    open_side: Optional[str] = None

    def clone(self) -> "Tile":
        return Tile(
            kind=self.kind,
            sides=self.sides,
            is_fixed=self.is_fixed,
            merge_out=self.merge_out,
            switch_out=self.switch_out,
            flow_dir=self.flow_dir,
            channel_id=self.channel_id,
            initial_open=self.initial_open,
            pair_id=self.pair_id,
            open_side=self.open_side,
        )

    def has_side(self, d: str) -> bool:
        return d in self.sides


@dataclass
class BoatDef:
    n: int
    x: int
    y: int
    heading: str
    goods: str = "watermelon"


@dataclass
class DockSlot:
    x: int
    y: int
    in_dir: str = "E"


@dataclass
class PlacedPiece:
    sides: Tuple[str, ...]
    merge_out: Optional[str] = None
    switch_out: Optional[str] = None

    @property
    def is_curve(self) -> bool:
        return len(self.sides) == 2 and OPP[self.sides[0]] != self.sides[1]


@dataclass
class Level:
    id: str
    name: str
    width: int
    height: int
    grid: Dict[Tuple[int, int], Tile]
    raw_rows: List[str]
    boats: List[BoatDef]
    mother: Tuple[int, int]
    slots: List[DockSlot]
    budget_straight: int
    budget_curve: int
    budget_anchor: int
    max_ticks: int = DEFAULT_MAX_TICKS
    mechanics: List[str] = field(default_factory=list)
    solution_pieces: Dict[Tuple[int, int], PlacedPiece] = field(default_factory=dict)
    solution_anchors: Set[Tuple[int, int]] = field(default_factory=set)
    culvert_partner: Dict[Tuple[int, int], Tuple[int, int]] = field(default_factory=dict)

    @property
    def budget_total(self) -> int:
        return self.budget_straight + self.budget_curve

    def in_bounds(self, x: int, y: int) -> bool:
        return 0 <= x < self.width and 0 <= y < self.height

    def clone_with_removed_cell(self, pos: Tuple[int, int]) -> "Level":
        return self.clone_with_removed_cells({pos})

    def clone_with_removed_cells(self, positions: Set[Tuple[int, int]]) -> "Level":
        new_grid = {k: v.clone() for k, v in self.grid.items()}
        new_rows = [list(r) for r in self.raw_rows]
        for (px, py) in positions:
            new_grid[(px, py)] = Tile("Empty", (), is_fixed=False)
            new_rows[py][px] = "."
        new_partner = {
            k: v
            for k, v in self.culvert_partner.items()
            if k not in positions and v not in positions
        }
        return Level(
            id=self.id,
            name=self.name,
            width=self.width,
            height=self.height,
            grid=new_grid,
            raw_rows=["".join(r) for r in new_rows],
            boats=list(self.boats),
            mother=self.mother,
            slots=list(self.slots),
            budget_straight=self.budget_straight,
            budget_curve=self.budget_curve,
            budget_anchor=self.budget_anchor,
            max_ticks=self.max_ticks,
            mechanics=list(self.mechanics),
            solution_pieces={},
            solution_anchors=set(),
            culvert_partner=new_partner,
        )


@dataclass
class SimStats:
    ticks: int = 0
    visited_cells: Set[Tuple[int, int]] = field(default_factory=set)
    used_pieces: Set[Tuple[int, int]] = field(default_factory=set)
    used_anchors: Set[Tuple[int, int]] = field(default_factory=set)
    used_fixed_interior: Set[Tuple[int, int]] = field(default_factory=set)
    cleared_hyacinths: Set[Tuple[int, int]] = field(default_factory=set)
    rung_bells: Set[Tuple[int, int]] = field(default_factory=set)
    boosted_currents: Set[Tuple[int, int]] = field(default_factory=set)
    traversed_gates: Set[Tuple[int, int]] = field(default_factory=set)
    traversed_culverts: Set[Tuple[int, int]] = field(default_factory=set)
    traversed_fixed_merges: Set[Tuple[int, int]] = field(default_factory=set)
    traversed_fixed_channels: Set[Tuple[int, int]] = field(default_factory=set)
    player_merges_used: Set[Tuple[int, int]] = field(default_factory=set)
    fail_boat_n: int = 0
    fail_cell: Tuple[int, int] = (0, 0)


def parse_char(ch: str) -> Tile:
    if ch == "#":
        return Tile("Bank", (), True)
    if ch == ".":
        return Tile("Empty", (), False)
    if ch == "-":
        return Tile("Channel", ("W", "E"), True)
    if ch == "|":
        return Tile("Channel", ("N", "S"), True)
    if ch == "┌":
        return Tile("Channel", ("E", "S"), True)
    if ch == "┐":
        return Tile("Channel", ("W", "S"), True)
    if ch == "└":
        return Tile("Channel", ("N", "E"), True)
    if ch == "┘":
        return Tile("Channel", ("N", "W"), True)
    if ch == "h":
        return Tile("Hyacinth", ("W", "E"), True)
    if ch == "H":
        return Tile("Hyacinth", ("N", "S"), True)
    if ch == ">":
        return Tile("Current", ("W", "E"), True, flow_dir="E")
    if ch == "<":
        return Tile("Current", ("E", "W"), True, flow_dir="W")
    if ch == "^":
        return Tile("Current", ("S", "N"), True, flow_dir="N")
    if ch == "v":
        return Tile("Current", ("N", "S"), True, flow_dir="S")
    if ch == "p":
        return Tile("Bell", ("W", "E"), True)
    if ch == "P":
        return Tile("Bell", ("N", "S"), True)
    if ch == "d":
        return Tile("Gate", ("W", "E"), True)
    if ch == "D":
        return Tile("Gate", ("N", "S"), True)
    if ch == "O":
        return Tile("Culvert", (), True)
    if ch == "├":
        return Tile("Merge", ("N", "S", "E"), True)
    if ch == "┤":
        return Tile("Merge", ("N", "S", "W"), True)
    if ch == "┬":
        return Tile("Merge", ("W", "E", "S"), True)
    if ch == "┴":
        return Tile("Merge", ("W", "E", "N"), True)
    if ch == "G":
        return Tile("Mother", (), True)
    raise ValueError(f"Unknown grid symbol: {ch!r}")


def parse_level_dict(dto: dict) -> Level:
    rows = list(dto["grid"])
    height = len(rows)
    width = len(rows[0])
    grid: Dict[Tuple[int, int], Tile] = {}
    mother: Optional[Tuple[int, int]] = None

    for y, row in enumerate(rows):
        if len(row) != width:
            raise ValueError(f"{dto.get('id')}: inconsistent row length at y={y}")
        for x, ch in enumerate(row):
            t = parse_char(ch)
            if t.kind == "Mother":
                if mother is not None:
                    raise ValueError(f"{dto.get('id')}: multiple Mother 'G' tiles")
                mother = (x, y)
            grid[(x, y)] = t

    for m in dto.get("merges", []) or []:
        t = grid[(m["x"], m["y"])]
        if t.kind != "Merge":
            raise ValueError(f"Expected Merge at {(m['x'], m['y'])}, got {t.kind}")
        t.merge_out = m["out"].upper()

    for b in dto.get("bells", []) or []:
        t = grid[(b["x"], b["y"])]
        if t.kind != "Bell":
            raise ValueError(f"Expected Bell at {(b['x'], b['y'])}, got {t.kind}")
        t.channel_id = int(b["channel"])

    for g in dto.get("gates", []) or []:
        t = grid[(g["x"], g["y"])]
        if t.kind != "Gate":
            raise ValueError(f"Expected Gate at {(g['x'], g['y'])}, got {t.kind}")
        t.channel_id = int(g["channel"])
        t.initial_open = bool(g.get("initialOpen", False))

    culvert_by_pair: Dict[int, List[Tuple[int, int]]] = {}
    for c in dto.get("culverts", []) or []:
        pos = (c["x"], c["y"])
        t = grid[pos]
        if t.kind != "Culvert":
            raise ValueError(f"Expected Culvert at {pos}, got {t.kind}")
        os_dir = c["openSide"].upper()
        pid = int(c["pairId"])
        t.open_side = os_dir
        t.pair_id = pid
        t.sides = (os_dir,)
        culvert_by_pair.setdefault(pid, []).append(pos)

    culvert_partner: Dict[Tuple[int, int], Tuple[int, int]] = {}
    for pid, doors in culvert_by_pair.items():
        if len(doors) == 2:
            culvert_partner[doors[0]] = doors[1]
            culvert_partner[doors[1]] = doors[0]

    if mother is None:
        m_dto = dto["dock"]["mother"]
        mother = (m_dto["x"], m_dto["y"])

    boats = [
        BoatDef(
            n=int(b["n"]),
            x=int(b["x"]),
            y=int(b["y"]),
            heading=b["dir"].upper(),
            goods=b.get("goods", "watermelon"),
        )
        for b in dto.get("boats", [])
    ]
    boats.sort(key=lambda b: b.n)

    slots = [
        DockSlot(x=int(s["x"]), y=int(s["y"]), in_dir=(s.get("inDir") or "E").upper())
        for s in dto.get("dock", {}).get("slots", [])
    ]

    bud = dto.get("budget", {}) or {}
    sol_pieces: Dict[Tuple[int, int], PlacedPiece] = {}
    sol_anchors: Set[Tuple[int, int]] = set()
    sol_dto = dto.get("solution")
    if sol_dto:
        for p in sol_dto.get("pieces", []) or []:
            pos = (int(p["x"]), int(p["y"]))
            sides = tuple(ch.upper() for ch in p["sides"].strip())
            mo = p["mergeOut"].upper() if p.get("mergeOut") else None
            so = p["switchOut"].upper() if p.get("switchOut") else None
            sol_pieces[pos] = PlacedPiece(sides=sides, merge_out=mo, switch_out=so)
        for a in sol_dto.get("anchors", []) or []:
            sol_anchors.add((int(a["x"]), int(a["y"])))

    return Level(
        id=dto["id"],
        name=dto.get("name", dto["id"]),
        width=width,
        height=height,
        grid=grid,
        raw_rows=rows,
        boats=boats,
        mother=mother,
        slots=slots,
        budget_straight=int(bud.get("straight", 0)),
        budget_curve=int(bud.get("curve", 0)),
        budget_anchor=int(bud.get("anchor", 0)),
        max_ticks=int(dto.get("maxTicks", DEFAULT_MAX_TICKS)),
        mechanics=list(dto.get("mechanics", []) or []),
        solution_pieces=sol_pieces,
        solution_anchors=sol_anchors,
        culvert_partner=culvert_partner,
    )


def level_to_dict(lv: Level) -> dict:
    merges = []
    bells = []
    gates = []
    culverts = []
    for y in range(lv.height):
        for x in range(lv.width):
            t = lv.grid[(x, y)]
            if t.kind == "Merge":
                merges.append({"x": x, "y": y, "out": t.merge_out})
            elif t.kind == "Bell":
                bells.append({"x": x, "y": y, "channel": t.channel_id})
            elif t.kind == "Gate":
                gates.append(
                    {"x": x, "y": y, "channel": t.channel_id, "initialOpen": t.initial_open}
                )
            elif t.kind == "Culvert":
                culverts.append(
                    {"x": x, "y": y, "openSide": t.open_side, "pairId": t.pair_id}
                )

    pieces_out = []
    for (px, py) in sorted(lv.solution_pieces.keys(), key=lambda c: (c[1], c[0])):
        p = lv.solution_pieces[(px, py)]
        entry = {
            "x": px,
            "y": py,
            "type": "curve" if p.is_curve else "straight",
            "sides": "".join(p.sides),
        }
        if len(p.sides) == 3 and p.merge_out:
            entry["mergeOut"] = p.merge_out
        if p.switch_out:
            entry["switchOut"] = p.switch_out
        pieces_out.append(entry)

    anchors_out = [{"x": ax, "y": ay} for (ax, ay) in sorted(lv.solution_anchors, key=lambda c: (c[1], c[0]))]

    return {
        "id": lv.id,
        "name": lv.name,
        "mechanics": list(lv.mechanics),
        "grid": list(lv.raw_rows),
        "boats": [
            {"n": b.n, "x": b.x, "y": b.y, "dir": b.heading, "goods": b.goods}
            for b in sorted(lv.boats, key=lambda z: z.n)
        ],
        "dock": {
            "mother": {"x": lv.mother[0], "y": lv.mother[1]},
            "slots": [{"x": s.x, "y": s.y, "inDir": s.in_dir} for s in lv.slots],
        },
        "merges": merges,
        "bells": bells,
        "gates": gates,
        "culverts": culverts,
        "budget": {
            "straight": lv.budget_straight,
            "curve": lv.budget_curve,
            "anchor": lv.budget_anchor,
        },
        "maxTicks": lv.max_ticks,
        "solution": {
            "pieces": pieces_out,
            "anchors": anchors_out,
        },
    }


def _build_effective_grid(
    lv: Level, pieces: Dict[Tuple[int, int], PlacedPiece]
) -> Dict[Tuple[int, int], Tile]:
    grid = {k: v.clone() for k, v in lv.grid.items()}
    for pos, p in pieces.items():
        if lv.in_bounds(pos[0], pos[1]) and grid[pos].kind == "Empty":
            if len(p.sides) == 3 and p.merge_out is not None:
                grid[pos] = Tile(
                    "Merge", p.sides, is_fixed=False, merge_out=p.merge_out, switch_out=p.switch_out
                )
            else:
                grid[pos] = Tile("Channel", p.sides, is_fixed=False)
    return grid


def simulate(
    lv: Level,
    pieces: Dict[Tuple[int, int], PlacedPiece],
    anchors: Set[Tuple[int, int]],
    max_ticks_override: Optional[int] = None,
) -> Tuple[bool, str, int, SimStats]:
    """Exact port of GheGame.Core.Simulation.Run."""
    grid = _build_effective_grid(lv, pieces)
    stats = SimStats()

    gate_open = [False] * MAX_GATE_CHANNELS
    for t in grid.values():
        if t.kind == "Gate" and 0 <= t.channel_id < MAX_GATE_CHANNELS:
            gate_open[t.channel_id] = t.initial_open

    culvert_partner = lv.culvert_partner
    starts_set = {(b.x, b.y) for b in lv.boats}
    slots_set = {(s.x, s.y) for s in lv.slots}

    # Boat state dicts (sorted ascending by N)
    boats = [
        {
            "n": b.n,
            "pos": (b.x, b.y),
            "heading": b.heading,
            "wait": 0,
            "docked": False,
            "in_tunnel": False,
            "is_moving": False,
            "dest": (b.x, b.y),
            "next_heading": b.heading,
            "next_in_tunnel": False,
            "is_tunnel_emerge": False,
        }
        for b in sorted(lv.boats, key=lambda z: z.n)
    ]

    cleared_hyacinths: Set[Tuple[int, int]] = set()
    max_ticks = max_ticks_override if max_ticks_override is not None else lv.max_ticks

    def validate_substep_moves(gate_snap: List[bool]) -> Optional[Tuple[str, int, Tuple[int, int]]]:
        for b in boats:
            if not b["is_moving"]:
                continue
            b["next_in_tunnel"] = False
            b["is_tunnel_emerge"] = False
            if b["in_tunnel"]:
                exit_door = culvert_partner.get(b["pos"])
                if exit_door is None or grid[exit_door].open_side is None:
                    return ("BrokenChannel", b["n"], b["pos"])
                b["dest"] = exit_door
                b["next_heading"] = grid[exit_door].open_side
                b["is_tunnel_emerge"] = True
                continue
            dx, dy = DELTA[b["heading"]]
            dest = (b["pos"][0] + dx, b["pos"][1] + dy)
            b["dest"] = dest
            if not lv.in_bounds(dest[0], dest[1]):
                return ("BrokenChannel", b["n"], dest)
            dt = grid[dest]
            if dt.kind in ("Bank", "Empty", "Mother"):
                return ("BrokenChannel", b["n"], dest)
            in_side = OPP[b["heading"]]
            if dt.kind == "Current":
                if dt.flow_dir is None or in_side != OPP[dt.flow_dir]:
                    return ("AgainstCurrent", b["n"], dest)
                b["next_heading"] = dt.flow_dir
            elif dt.kind == "Gate":
                if len(dt.sides) != 2 or in_side not in dt.sides:
                    return ("WrongSide", b["n"], dest)
                if not (0 <= dt.channel_id < MAX_GATE_CHANNELS) or not gate_snap[dt.channel_id]:
                    return ("HitClosedGate", b["n"], dest)
                b["next_heading"] = dt.sides[1] if dt.sides[0] == in_side else dt.sides[0]
            elif dt.kind == "Culvert":
                if dt.open_side is None or in_side != dt.open_side:
                    return ("WrongSide", b["n"], dest)
                b["next_heading"] = b["heading"]
                b["next_in_tunnel"] = True
            elif dt.kind == "Merge":
                if dt.merge_out is None or in_side not in dt.sides:
                    return ("WrongSide", b["n"], dest)
                if in_side == dt.merge_out:
                    if dt.switch_out is not None:
                        b["next_heading"] = dt.switch_out
                    else:
                        return ("WrongSide", b["n"], dest)
                else:
                    b["next_heading"] = dt.merge_out
            else:
                if len(dt.sides) != 2 or in_side not in dt.sides:
                    return ("WrongSide", b["n"], dest)
                b["next_heading"] = dt.sides[1] if dt.sides[0] == in_side else dt.sides[0]
        return None

    def validate_substep_collisions() -> Optional[Tuple[str, int, Tuple[int, int]]]:
        count = len(boats)
        for i in range(count):
            a = boats[i]
            if not a["is_moving"]:
                continue
            for j in range(count):
                if i == j:
                    continue
                other = boats[j]
                if not other["is_moving"]:
                    if a["dest"] == other["pos"]:
                        return ("Collision", a["n"], a["dest"])
                else:
                    if a["dest"] == other["dest"]:
                        return ("Collision", min(a["n"], other["n"]), a["dest"])
                    if (
                        not a["is_tunnel_emerge"]
                        and not other["is_tunnel_emerge"]
                        and a["dest"] == other["pos"]
                        and other["dest"] == a["pos"]
                    ):
                        fail_n = min(a["n"], other["n"])
                        fail_c = a["dest"] if a["n"] <= other["n"] else other["dest"]
                        return ("Collision", fail_n, fail_c)
                    if (
                        a["next_in_tunnel"]
                        and other["next_in_tunnel"]
                        and culvert_partner.get(a["dest"]) == other["dest"]
                    ):
                        fail_n = min(a["n"], other["n"])
                        fail_c = a["dest"] if a["n"] <= other["n"] else other["dest"]
                        return ("Collision", fail_n, fail_c)
        return None

    def apply_substep(is_sub_b: bool) -> None:
        for b in boats:
            if not b["is_moving"]:
                continue
            dest = b["dest"]
            b["pos"] = dest
            b["heading"] = b["next_heading"]
            stats.visited_cells.add(dest)
            if is_sub_b:
                pass
            if dest in pieces and not lv.grid[dest].is_fixed:
                stats.used_pieces.add(dest)
                if len(pieces[dest].sides) == 3:
                    stats.player_merges_used.add(dest)
            elif dest not in starts_set and dest not in slots_set and lv.grid[dest].is_fixed:
                stats.used_fixed_interior.add(dest)
                fk = lv.grid[dest].kind
                if fk == "Merge":
                    stats.traversed_fixed_merges.add(dest)
                elif fk == "Channel":
                    stats.traversed_fixed_channels.add(dest)
                elif fk == "Gate":
                    stats.traversed_gates.add(dest)
                elif fk == "Culvert":
                    stats.traversed_culverts.add(dest)

            if b["is_tunnel_emerge"]:
                b["in_tunnel"] = False
                stats.traversed_culverts.add(dest)
                continue
            if b["next_in_tunnel"]:
                b["in_tunnel"] = True
                stats.traversed_culverts.add(dest)
                continue

            tile = grid[dest]
            if dest in anchors:
                b["wait"] = ANCHOR_WAIT_TICKS
                stats.used_anchors.add(dest)
            elif tile.kind == "Hyacinth" and dest not in cleared_hyacinths:
                cleared_hyacinths.add(dest)
                stats.cleared_hyacinths.add(dest)
                b["wait"] = HYACINTH_SLOW_TICKS
            elif tile.kind == "Bell" and 0 <= tile.channel_id < MAX_GATE_CHANNELS:
                gate_open[tile.channel_id] = not gate_open[tile.channel_id]
                stats.rung_bells.add(dest)

    def process_docking() -> Optional[Tuple[str, int, Tuple[int, int]]]:
        if not lv.slots:
            return None
        prev_all_docked = True
        for s_idx, slot in enumerate(lv.slots):
            required_order = s_idx + 1
            occupant = None
            for b in boats:
                if not b["in_tunnel"] and b["pos"] == (slot.x, slot.y):
                    occupant = b
                    break
            if occupant is None:
                prev_all_docked = False
                continue
            if occupant["docked"]:
                continue
            if not prev_all_docked:
                prev_all_docked = False
                continue
            if occupant["heading"] != slot.in_dir:
                return ("WrongSide", occupant["n"], (slot.x, slot.y))
            if occupant["n"] != required_order:
                return ("WrongOrder", occupant["n"], (slot.x, slot.y))
            occupant["docked"] = True
            occupant["wait"] = 0
        return None

    for tick in range(1, max_ticks + 1):
        stats.ticks = tick
        for b in boats:
            b["next_in_tunnel"] = False
            b["is_tunnel_emerge"] = False
            if b["docked"]:
                b["is_moving"] = False
            elif b["in_tunnel"]:
                b["is_moving"] = True
            elif b["wait"] > 0:
                b["wait"] -= 1
                b["is_moving"] = False
            else:
                b["is_moving"] = True

        err = validate_substep_moves(gate_open[:])
        if err is not None:
            stats.fail_boat_n, stats.fail_cell = err[1], err[2]
            return False, err[0], tick, stats
        err = validate_substep_collisions()
        if err is not None:
            stats.fail_boat_n, stats.fail_cell = err[1], err[2]
            return False, err[0], tick, stats

        moved_sub_a = [b["is_moving"] for b in boats]
        apply_substep(False)

        err = process_docking()
        if err is not None:
            stats.fail_boat_n, stats.fail_cell = err[1], err[2]
            return False, err[0], tick, stats

        any_boost = False
        for i, b in enumerate(boats):
            boost = (
                CURRENT_MAX_EXTRA_STEPS > 0
                and moved_sub_a[i]
                and not b["docked"]
                and not b["in_tunnel"]
                and b["wait"] == 0
                and grid[b["pos"]].kind == "Current"
            )
            b["is_moving"] = boost
            b["next_in_tunnel"] = False
            b["is_tunnel_emerge"] = False
            if boost:
                stats.boosted_currents.add(b["pos"])
                any_boost = True

        if any_boost:
            err = validate_substep_moves(gate_open[:])
            if err is not None:
                stats.fail_boat_n, stats.fail_cell = err[1], err[2]
                return False, err[0], tick, stats
            err = validate_substep_collisions()
            if err is not None:
                stats.fail_boat_n, stats.fail_cell = err[1], err[2]
                return False, err[0], tick, stats
            apply_substep(True)
            err = process_docking()
            if err is not None:
                stats.fail_boat_n, stats.fail_cell = err[1], err[2]
                return False, err[0], tick, stats

        if all(b["docked"] for b in boats):
            return True, "Won", tick, stats

    return False, "Timeout", max_ticks + 1, stats


def validate_level_invariants(lv: Level) -> List[str]:
    """Checks Validator.ValidateLevel + open-grid Railbound invariants."""
    errors: List[str] = []
    if lv.mother[0] != lv.width - 1:
        errors.append(f"Mother must be on right border x={lv.width - 1}, got {lv.mother}")
    if lv.grid[lv.mother].kind != "Mother":
        errors.append("Grid cell at Mother is not 'G'")

    # Interior open-grid check: zero '#' inside [1..W-2, 1..H-2]
    for y in range(1, lv.height - 1):
        for x in range(1, lv.width - 1):
            if lv.grid[(x, y)].kind == "Bank":
                errors.append(f"Interior Bank '#' at {(x, y)}")

    # Boat starts & headings
    starts_set = set()
    slots_set = {(s.x, s.y) for s in lv.slots}
    for b in lv.boats:
        t = lv.grid[(b.x, b.y)]
        if t.kind != "Channel" or not t.is_fixed:
            errors.append(f"Boat {b.n} start {(b.x, b.y)} is not fixed Channel")
        elif b.heading not in t.sides:
            errors.append(f"Boat {b.n} heading {b.heading} mismatch at {(b.x, b.y)}")
        if (b.x, b.y) in slots_set:
            errors.append(f"Boat {b.n} starts on dock slot {(b.x, b.y)}")
        starts_set.add((b.x, b.y))

    # Dock slots alignment
    for idx, s in enumerate(lv.slots):
        expected = (lv.mother[0] - (idx + 1), lv.mother[1])
        if (s.x, s.y) != expected:
            errors.append(f"Slot s{idx + 1} expected {expected}, got {(s.x, s.y)}")
        t = lv.grid[(s.x, s.y)]
        if t.kind != "Channel" or not t.is_fixed or set(t.sides) != {"W", "E"}:
            errors.append(f"Slot s{idx + 1} at {(s.x, s.y)} must be fixed '-'")
        if s.in_dir != "E":
            errors.append(f"Slot s{idx + 1} inDir must be 'E'")

    # Mechanic distance >= 2 from every boat start & no Current adjacent to Mother
    culvert_pairs: Dict[int, int] = {}
    gate_init: Dict[int, bool] = {}
    for (x, y), t in lv.grid.items():
        if t.kind in OBSTACLE_KINDS:
            for b in lv.boats:
                d = abs(x - b.x) + abs(y - b.y)
                if d < 2:
                    errors.append(f"Obstacle {t.kind} at {(x, y)} dist={d} < 2 from B{b.n}")
            if lv.id in ("w1-01", "w1-02"):
                errors.append(f"{lv.id} intro level cannot contain {t.kind} at {(x, y)}")
        if t.kind == "Merge":
            if lv.id in ("w1-01", "w1-02"):
                errors.append(f"{lv.id} intro level cannot contain Merge at {(x, y)}")
            if len(t.sides) != 3 or t.merge_out is None or t.merge_out not in t.sides:
                errors.append(f"Fixed Merge at {(x, y)} invalid merge_out")
            elif OPP[t.merge_out] not in t.sides:
                errors.append(f"Fixed Merge at {(x, y)} lacks straight trunk")
        elif t.kind == "Current":
            if abs(x - lv.mother[0]) + abs(y - lv.mother[1]) == 1:
                errors.append(f"Current at {(x, y)} adjacent to Mother")
        elif t.kind == "Culvert":
            culvert_pairs[t.pair_id] = culvert_pairs.get(t.pair_id, 0) + 1
        elif t.kind == "Gate":
            if t.channel_id in gate_init and gate_init[t.channel_id] != t.initial_open:
                errors.append(f"Gate channel {t.channel_id} disagrees on initialOpen")
            gate_init[t.channel_id] = t.initial_open

    for pid, cnt in culvert_pairs.items():
        if cnt != 2:
            errors.append(f"Culvert pair {pid} has {cnt} doors (expected 2)")

    # Validate anchor legality in solution
    for a in lv.solution_anchors:
        if a in starts_set or a in slots_set:
            errors.append(f"Anchor {a} on start or dock slot")
        if a in lv.solution_pieces:
            p = lv.solution_pieces[a]
            if len(p.sides) != 2 or OPP[p.sides[0]] != p.sides[1]:
                errors.append(f"Anchor {a} must be on straight channel")
        else:
            t = lv.grid[a]
            if t.kind != "Channel" or len(t.sides) != 2 or OPP[t.sides[0]] != t.sides[1]:
                errors.append(f"Anchor {a} must be on straight channel")

    # Validate straight-trunk invariant for solution merges
    for pos, p in lv.solution_pieces.items():
        if len(p.sides) == 3:
            if not p.merge_out or p.merge_out not in p.sides or OPP[p.merge_out] not in p.sides:
                errors.append(f"Solution Merge at {pos} lacks straight trunk")

    return errors
