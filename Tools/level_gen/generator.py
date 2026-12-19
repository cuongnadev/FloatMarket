"""Offline puzzle generator, local-search refiner, and level_report.md builder for Float Market.

Generates 30 Railbound-style open-grid levels (Ch. 1: w1-01..w1-18, Ch. 2: w2-01..w2-12)
with:
  - Zero interior '#' bank tiles (land only on outer border)
  - No chained fixed tiles forming the path
  - Mandatory, non-redundant mechanics & fixed constraints
  - Spatial/order inversion so greedy directional bots fail
  - Full exact solver audit + level_report.md

Usage:
  python Tools/level_gen/generator.py          # dry-run + audit + write level_report.md
  python Tools/level_gen/generator.py --write  # also overwrite Assets/_Game/Resources/Levels/w*.json
"""

from __future__ import annotations

import json
import os
import sys
import time
from dataclasses import dataclass
from typing import Dict, List, Optional, Set, Tuple

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sim_core import (
    DELTA,
    DIRS,
    OPP,
    BoatDef,
    DockSlot,
    Level,
    PlacedPiece,
    Tile,
    level_to_dict,
    parse_level_dict,
    simulate,
    validate_level_invariants,
)
from solver import (
    SolveResult,
    check_no_redundant,
    greedy_detail,
    solve_level,
)

GOODS_CYCLE = ("watermelon", "pineapple", "watermelon")
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
LEVELS_DIR = os.path.join(ROOT, "Assets", "_Game", "Resources", "Levels")
REPORT_PATH = os.path.join(ROOT, "level_report.md")


@dataclass
class LevelCriteria:
    min_len: int
    min_drawn_pct: float
    min_states: int
    max_solutions: int
    required_in_all_shortest: Tuple[str, ...] = ()
    require_bfs_fail: bool = True


def criteria_for(level_id: str) -> LevelCriteria:
    ch = 1 if level_id.startswith("w1-") else 2
    num = int(level_id.split("-")[1])
    if ch == 1:
        if num == 1:
            return LevelCriteria(5, 60.0, 10, 10, required_in_all_shortest=(), require_bfs_fail=False)
        if num == 2:
            return LevelCriteria(5, 60.0, 10, 10, required_in_all_shortest=(), require_bfs_fail=False)
        if num == 3:
            return LevelCriteria(6, 60.0, 20, 10, required_in_all_shortest=("merge",))
        if num == 4:
            return LevelCriteria(6, 60.0, 25, 10, required_in_all_shortest=("merge",))
        if num == 5:
            return LevelCriteria(7, 60.0, 30, 10, required_in_all_shortest=("merge",))
        if num == 6:
            return LevelCriteria(6, 60.0, 25, 10, required_in_all_shortest=("hyacinth",))
        if num == 7:
            return LevelCriteria(6, 60.0, 30, 10, required_in_all_shortest=("hyacinth",))
        if num == 8:
            return LevelCriteria(6, 60.0, 25, 10, required_in_all_shortest=("anchor", "hyacinth"))
        if num == 9:
            return LevelCriteria(6, 60.0, 25, 10, required_in_all_shortest=("fixed_merge", "anchor"))
        if num == 10:
            return LevelCriteria(7, 60.0, 40, 10, required_in_all_shortest=("current",))
        if num == 11:
            return LevelCriteria(7, 60.0, 45, 10, required_in_all_shortest=("counter_current", "anchor"))
        if num == 12:
            return LevelCriteria(7, 60.0, 50, 10, required_in_all_shortest=("current", "fixed_merge", "anchor"))
        if num == 13:
            return LevelCriteria(7, 60.0, 50, 10, required_in_all_shortest=("current", "anchor"))
        if num == 14:
            return LevelCriteria(7, 60.0, 50, 10, required_in_all_shortest=("current", "hyacinth"))
        if num == 15:
            return LevelCriteria(7, 60.0, 60, 10, required_in_all_shortest=("counter_current", "hyacinth", "anchor"))
        if num == 16:
            return LevelCriteria(7, 60.0, 60, 10, required_in_all_shortest=("current", "hyacinth", "fixed_merge", "anchor"))
        if num == 17:
            return LevelCriteria(7, 60.0, 60, 10, required_in_all_shortest=("current", "hyacinth", "anchor"))
        return LevelCriteria(7, 60.0, 60, 10, required_in_all_shortest=("current", "hyacinth", "fixed_merge", "anchor"))
    else:
        if num == 1:
            return LevelCriteria(7, 60.0, 40, 10, required_in_all_shortest=("bell", "gate"))
        if num == 2:
            return LevelCriteria(7, 60.0, 50, 10, required_in_all_shortest=("bell", "gate", "anchor"))
        if num == 3:
            return LevelCriteria(7, 60.0, 60, 10, required_in_all_shortest=("bell", "gate"))
        if num == 4:
            return LevelCriteria(7, 60.0, 60, 10, required_in_all_shortest=("current", "bell", "gate", "anchor"))
        if num == 5:
            return LevelCriteria(5, 60.0, 10, 10, required_in_all_shortest=("culvert",), require_bfs_fail=False)
        if num == 6:
            return LevelCriteria(6, 60.0, 40, 10, required_in_all_shortest=("culvert",))
        if num == 7:
            return LevelCriteria(6, 60.0, 45, 10, required_in_all_shortest=("culvert", "hyacinth"))
        if num == 8:
            return LevelCriteria(6, 60.0, 45, 10, required_in_all_shortest=("current", "culvert"))
        if num == 9:
            return LevelCriteria(7, 60.0, 60, 10, required_in_all_shortest=("culvert", "bell", "gate", "anchor"))
        if num == 10:
            return LevelCriteria(7, 60.0, 60, 10, required_in_all_shortest=("current", "culvert", "hyacinth"))
        if num == 11:
            return LevelCriteria(8, 60.0, 80, 10, required_in_all_shortest=("culvert", "bell", "gate"))
        return LevelCriteria(8, 60.0, 80, 10, required_in_all_shortest=("current", "culvert", "bell", "gate", "hyacinth", "fixed_merge"))


def _make_open_grid(w: int, h: int, dock_y: int, overlays: Dict[Tuple[int, int], str]) -> List[str]:
    rows = []
    for y in range(h):
        row = []
        for x in range(w):
            if x == w - 1 and y == dock_y:
                row.append("G")
            elif x == 0 or x == w - 1 or y == 0 or y == h - 1:
                row.append("#")
            else:
                row.append(overlays.get((x, y), "."))
        rows.append("".join(row))
    return rows


def _pc(x: int, y: int, sides: str, merge_out: Optional[str] = None) -> dict:
    s = sides.upper()
    if len(s) == 2:
        t = "straight" if OPP[s[0]] == s[1] else "curve"
        return {"x": x, "y": y, "type": t, "sides": s}
    if not merge_out:
        raise ValueError(f"Merge at {(x, y)} missing merge_out")
    return {"x": x, "y": y, "type": "curve", "sides": s, "mergeOut": merge_out.upper()}


def build_level(
    lv_id: str,
    name: str,
    mechanics: List[str],
    w: int,
    h: int,
    dock_y: int,
    overlays: Dict[Tuple[int, int], str],
    boats: List[Tuple[int, int, str]],
    budget_pieces: int,
    budget_anchors: int = 0,
    merges: Optional[List[Tuple[int, int, str]]] = None,
    bells: Optional[List[Tuple[int, int, int]]] = None,
    gates: Optional[List[Tuple[int, int, int, bool]]] = None,
    culverts: Optional[List[Tuple[int, int, str, int]]] = None,
    max_ticks: int = 48,
    hint_pieces: Optional[List[dict]] = None,
    hint_anchors: Optional[List[Tuple[int, int]]] = None,
) -> Level:
    ov = dict(overlays)
    # Place boat start pads and dock slots cleanly
    for bx, by, bdir in boats:
        ov[(bx, by)] = "-" if bdir in ("E", "W") else "|"
    slot_list = []
    for i in range(len(boats)):
        sx = w - 2 - i
        ov[(sx, dock_y)] = "-"
        slot_list.append({"x": sx, "y": dock_y, "inDir": "E"})

    dto = {
        "id": lv_id,
        "name": name,
        "mechanics": mechanics,
        "grid": _make_open_grid(w, h, dock_y, ov),
        "boats": [
            {"n": i + 1, "x": bx, "y": by, "dir": bdir, "goods": GOODS_CYCLE[i]}
            for i, (bx, by, bdir) in enumerate(boats)
        ],
        "dock": {"mother": {"x": w - 1, "y": dock_y}, "slots": slot_list},
        "merges": [{"x": x, "y": y, "out": o} for x, y, o in (merges or [])],
        "bells": [{"x": x, "y": y, "channel": c} for x, y, c in (bells or [])],
        "gates": [{"x": x, "y": y, "channel": c, "initialOpen": op} for x, y, c, op in (gates or [])],
        "culverts": [{"x": x, "y": y, "openSide": os_, "pairId": pid} for x, y, os_, pid in (culverts or [])],
        "budget": {"straight": budget_pieces, "curve": 0, "anchor": budget_anchors},
        "maxTicks": max_ticks,
        "solution": {
            "pieces": hint_pieces or [],
            "anchors": [{"x": ax, "y": ay} for ax, ay in (hint_anchors or [])],
        },
    }
    return parse_level_dict(dto)


def _sync_budget_from_solution(lv: Level) -> None:
    straight = sum(1 for p in lv.solution_pieces.values() if not p.is_curve)
    curve = sum(1 for p in lv.solution_pieces.values() if p.is_curve)
    lv.budget_straight = straight
    lv.budget_curve = curve
    lv.budget_anchor = len(lv.solution_anchors)


def _build_blueprints() -> List[Level]:
    """Carefully engineered open-grid puzzle blueprints designed to defeat greedy bots
    and make every fixed constraint & mechanic strictly irreplaceable."""
    bps: List[Level] = []

    # ------------------------------------------------------------------
    # CHAPTER 1: CHỢ NỔI (18 levels)
    # ------------------------------------------------------------------

    # w1-01 (10x7, 1B, 0 obstacles): Intro with 1 off-axis vertical constraint '|' at (6,3).
    bps.append(build_level(
        "w1-01", "Chuyến Ghe Đầu Tiên", ["tutorial_basic"], 10, 7, 2,
        {(6, 3): "|"},
        [(1, 5, "E")],
        budget_pieces=8, max_ticks=24,
    ))

    # w1-02 (9x7, 1B, 0 obstacles): Two non-adjacent constraints ('|' and '-') on separate rows/cols.
    bps.append(build_level(
        "w1-02", "Khúc Cua Đôi Nhịp", [], 9, 7, 1,
        {(4, 3): "|", (5, 1): "-"},
        [(1, 5, "E")],
        budget_pieces=7, max_ticks=28,
    ))

    # w1-03 (9x7, 2B, merge): ORDER INVERSION! B2 starts much closer to dock than B1!
    bps.append(build_level(
        "w1-03", "Ngã Ba Nhường Lối", ["merge"], 9, 7, 2,
        {},
        [(1, 2, "E"), (4, 5, "E")],
        budget_pieces=9, max_ticks=36,
    ))

    # w1-04 (9x7, 2B, merge): Stronger order inversion — zero wasted fixed tiles!
    bps.append(build_level(
        "w1-04", "Vòng Khúc Đón Bến", [], 9, 7, 2,
        {},
        [(1, 1, "E"), (2, 3, "E")],
        budget_pieces=8, max_ticks=36,
    ))

    # w1-05 (9x7, 3B, multi_boat): 3 boats with reversed positions.
    bps.append(build_level(
        "w1-05", "Đoàn Ghe Ba Chiếc", ["multi_boat"], 9, 7, 3,
        {},
        [(1, 1, "E"), (2, 3, "E"), (3, 5, "E")],
        budget_pieces=12, max_ticks=40,
    ))

    # w1-06 (10x7, 2B, hyacinth): B2 starts ahead of B1; vertical H(5,2) slows B1 or B2 off-axis!
    bps.append(build_level(
        "w1-06", "Đám Bèo Chặn Bến", ["hyacinth"], 10, 7, 3,
        {(5, 2): "H"},
        [(1, 3, "E"), (3, 1, "E")],
        budget_pieces=9, max_ticks=36,
    ))

    # w1-07 (11x7, 2B, hyacinth): Double Hyacinth (H, h).
    bps.append(build_level(
        "w1-07", "Vượt Bãi Bèo Đôi", [], 11, 7, 3,
        {(6, 2): "H", (5, 1): "h"},
        [(1, 3, "E"), (3, 1, "E")],
        budget_pieces=10, max_ticks=40,
    ))

    # w1-08 (10x7, 2B, anchor + hyacinth): B2 starts ahead of B1; h(6,3) guards dock bottleneck!
    bps.append(build_level(
        "w1-08", "Mỏ Neo Nhường Bèo", ["anchor"], 10, 7, 3,
        {(6, 3): "h"},
        [(1, 3, "E"), (3, 1, "E")],
        budget_pieces=8, budget_anchors=1, max_ticks=40,
    ))

    # w1-09 (10x7, 2B, fixed_merge + anchor): Fixed Merge '┴' at dock bottleneck (6,3); Anchor on B2!
    bps.append(build_level(
        "w1-09", "Ngã Ba Cố Định", ["fixed_merge"], 10, 7, 3,
        {(6, 3): "┴"},
        [(1, 3, "E"), (4, 1, "E")],
        budget_pieces=7, budget_anchors=1, max_ticks=40,
        merges=[(6, 3, "E")],
    ))

    # w1-10 (10x7, 2B, current): B1 starts farther than B2; MUST ride '>'(3,1) to overtake B2!
    bps.append(build_level(
        "w1-10", "Dòng Nước Xiết", ["current"], 10, 7, 3,
        {(3, 1): ">"},
        [(1, 1, "E"), (3, 5, "E")],
        budget_pieces=10, max_ticks=40,
    ))

    # w1-11 (11x7, 2B, counter_current '<' + anchor): B2 faces W riding '<'(6,1) westward!
    bps.append(build_level(
        "w1-11", "Vòng Dòng Hồi Lưu", [], 11, 7, 3,
        {(6, 1): "<"},
        [(1, 4, "E"), (8, 1, "W")],
        budget_pieces=10, budget_anchors=1, max_ticks=44,
    ))

    # w1-12 (11x8, 3B, current + fixed_merge + anchor): '>' boost + '┴' bottleneck (6,3) + 1 mandatory Anchor.
    bps.append(build_level(
        "w1-12", "Hợp Lưu Nước Xiết", [], 11, 8, 3,
        {(3, 1): ">", (6, 3): "┴"},
        [(1, 1, "E"), (4, 3, "E"), (2, 6, "E")],
        budget_pieces=12, budget_anchors=1, max_ticks=44,
        merges=[(6, 3, "E")],
    ))

    # w1-13 (10x7, 2B, double separated currents '>' ... '>'): BOTH trigger Sub-step B boost!
    bps.append(build_level(
        "w1-13", "Thác Đôi Rẽ Sóng", [], 10, 7, 3,
        {(3, 1): ">", (5, 1): ">"},
        [(1, 1, "E"), (4, 5, "E")],
        budget_pieces=9, budget_anchors=1, max_ticks=40,
    ))

    # w1-14 (10x7, 3B, vertical current '^' + hyacinth 'H').
    bps.append(build_level(
        "w1-14", "Ngược Gió Băng Bèo", [], 10, 7, 3,
        {(4, 4): "^", (5, 2): "H"},
        [(1, 5, "E"), (2, 1, "E"), (1, 2, "E")],
        budget_pieces=11, max_ticks=44,
    ))

    # w1-15 (11x7, 3B, counter_current '<' + current '>' + hyacinth + anchor).
    bps.append(build_level(
        "w1-15", "Bèo Đôi & Dòng Hồi Lưu", [], 11, 7, 3,
        {(3, 1): ">", (6, 3): "h", (5, 5): "<"},
        [(1, 1, "E"), (3, 3, "E"), (7, 5, "W")],
        budget_pieces=12, budget_anchors=1, max_ticks=48,
    ))

    # w1-16 (11x8, 3B, current + hyacinth + fixed_merge + anchor).
    bps.append(build_level(
        "w1-16", "Khúc Quanh Bến Lớn", [], 11, 8, 3,
        {(3, 1): ">", (5, 1): "h", (6, 3): "┴"},
        [(1, 1, "E"), (3, 3, "E"), (2, 5, "S")],
        budget_pieces=13, budget_anchors=1, max_ticks=48,
        merges=[(6, 3, "E")],
    ))

    # w1-17 (11x8, 3B, current + hyacinth + 2 anchors).
    bps.append(build_level(
        "w1-17", "Song Neo Vượt Bèo", [], 11, 8, 3,
        {(3, 1): ">", (6, 3): "h"},
        [(1, 1, "E"), (3, 3, "E"), (3, 5, "E")],
        budget_pieces=11, budget_anchors=2, max_ticks=48,
    ))

    # w1-18 (12x8, 3B, Ch.1 Finale — Current, Hyacinth, Fixed Merge '┴', 2 Anchors; n=1 unique).
    bps.append(build_level(
        "w1-18", "Chung Kết Chợ Nổi", [], 12, 8, 3,
        {(3, 1): ">", (6, 3): "h", (7, 3): "┴"},
        [(1, 1, "E"), (3, 3, "E"), (3, 5, "E")],
        budget_pieces=13, budget_anchors=2, max_ticks=52,
        merges=[(7, 3, "E")],
    ))

    # ------------------------------------------------------------------
    # CHAPTER 2: RỪNG DỪA (12 levels)
    # ------------------------------------------------------------------

    # w2-01 (10x7, 2B, gate_bell): Closed Gate 'd'(6,3) at dock bottleneck; Bell 'p'(4,1) off-axis!
    bps.append(build_level(
        "w2-01", "Phao Chuông Mở Lối", ["gate_bell"], 10, 7, 3,
        {(4, 1): "p", (6, 3): "d"},
        [(2, 1, "E"), (2, 5, "E")],
        budget_pieces=11, max_ticks=44,
        bells=[(4, 1, 0)], gates=[(6, 3, 0, False)],
    ))

    # w2-02 (11x7, 2B, 2 Bells toggle initially-OPEN Gate(7,3) + Anchor).
    bps.append(build_level(
        "w2-02", "Hai Nhịp Chuông Đồng", [], 11, 7, 3,
        {(3, 1): "p", (5, 1): "p", (7, 3): "d"},
        [(1, 1, "E"), (4, 5, "E")],
        budget_pieces=10, budget_anchors=1, max_ticks=44,
        bells=[(3, 1, 0), (5, 1, 0)], gates=[(7, 3, 0, True)],
    ))

    # w2-03 (12x7, 2B, 2-channel cross Bells Orange/Purple).
    bps.append(build_level(
        "w2-03", "Song Kênh Cam Tím", [], 12, 7, 2,
        {(3, 2): "p", (8, 2): "d", (4, 4): "d", (6, 4): "p"},
        [(1, 2, "E"), (1, 4, "E")],
        budget_pieces=11, max_ticks=48,
        bells=[(3, 2, 0), (6, 4, 1)], gates=[(8, 2, 1, False), (4, 4, 0, False)],
    ))

    # w2-04 (12x8, 3B, Current + Bell + Gate at dock bottleneck + Anchor).
    bps.append(build_level(
        "w2-04", "Chuông Reo Nước Xiết", [], 12, 8, 3,
        {(3, 1): ">", (5, 1): "p", (7, 3): "d"},
        [(1, 1, "E"), (1, 3, "E"), (2, 5, "E")],
        budget_pieces=14, budget_anchors=1, max_ticks=52,
        bells=[(5, 1, 0)], gates=[(7, 3, 0, False)],
    ))

    # w2-05 (11x8, 1B, culvert): Counter-axis culvert shortcut saving 3+ pieces over direct path!
    bps.append(build_level(
        "w2-05", "Cống Chui Rừng Dừa", ["culvert"], 11, 8, 1,
        {(5, 6): "O", (8, 1): "O"},
        [(1, 2, "E")],
        budget_pieces=8, max_ticks=40,
        culverts=[(5, 6, "W", 0), (8, 1, "E", 0)],
    ))

    # w2-06 (11x7, 2B, culvert): Both boats share mandatory Culvert exiting onto dock bottleneck (6,4)!
    bps.append(build_level(
        "w2-06", "Chung Một Cửa Cống", [], 11, 7, 4,
        {(5, 1): "O", (6, 4): "O"},
        [(1, 1, "E"), (3, 5, "E")],
        budget_pieces=9, max_ticks=36,
        culverts=[(5, 1, "W", 0), (6, 4, "E", 0)],
    ))

    # w2-07 (12x8, 2B, 2 chained Culvert pairs + Hyacinth bottleneck 'h' at (8,3)).
    bps.append(build_level(
        "w2-07", "Song Cống Rẽ Bèo", [], 12, 8, 3,
        {(3, 1): "O", (5, 1): "O", (7, 1): "O", (7, 2): "O", (8, 3): "h"},
        [(1, 1, "E"), (2, 5, "E")],
        budget_pieces=9, max_ticks=48,
        culverts=[(3, 1, "W", 0), (5, 1, "E", 0), (7, 1, "W", 1), (7, 2, "S", 1)],
    ))

    # w2-08 (11x7, 2B, Current + Culvert exiting into dock bottleneck).
    bps.append(build_level(
        "w2-08", "Lướt Xiết Chui Cống", [], 11, 7, 3,
        {(3, 1): ">", (5, 1): "O", (6, 3): "O"},
        [(1, 1, "E"), (4, 5, "E")],
        budget_pieces=9, max_ticks=40,
        culverts=[(5, 1, "W", 0), (6, 3, "E", 0)],
    ))

    # w2-09 (11x7, 2B, Culvert + Bell + closed dock Gate bottleneck + Anchor).
    bps.append(build_level(
        "w2-09", "Trồi Cống Rung Chuông", [], 11, 7, 3,
        {(3, 1): "O", (3, 3): "O", (4, 3): "p", (7, 3): "d"},
        [(1, 1, "E"), (4, 5, "E")],
        budget_pieces=9, budget_anchors=1, max_ticks=44,
        bells=[(4, 3, 0)], gates=[(7, 3, 0, False)], culverts=[(3, 1, "W", 0), (3, 3, "E", 0)],
    ))

    # w2-10 (11x8, 3B, Current + Culvert + Hyacinth bottleneck + 3 boats).
    bps.append(build_level(
        "w2-10", "Ba Ghe Xuyên Rừng Dừa", [], 11, 8, 3,
        {(3, 1): ">", (4, 1): "O", (4, 3): "O", (6, 3): "h"},
        [(1, 1, "E"), (3, 5, "E"), (1, 6, "E")],
        budget_pieces=11, max_ticks=48,
        culverts=[(4, 1, "W", 0), (4, 3, "E", 0)],
    ))

    # w2-11 (12x8, 3B, 2 Bells + 2 Gates + Culvert; n=1 unique).
    bps.append(build_level(
        "w2-11", "Bến Đò Chuông Cống", [], 12, 8, 3,
        {(3, 1): "p", (5, 1): "O", (6, 3): "O", (7, 3): "d", (4, 5): "d", (5, 5): "p"},
        [(1, 1, "E"), (1, 5, "E"), (2, 6, "E")],
        budget_pieces=14, max_ticks=52,
        bells=[(3, 1, 0), (5, 5, 1)],
        gates=[(7, 3, 1, False), (4, 5, 0, False)],
        culverts=[(5, 1, "W", 0), (6, 3, "E", 0)],
    ))

    # w2-12 (13x8, 3B, Ch.2 Finale — Current, Culvert, 2 Bells, 2 Gates, Hyacinth, Fixed Merge '┬'; n=1 unique).
    bps.append(build_level(
        "w2-12", "Huyền Thoại Rừng Dừa", [], 13, 8, 3,
        {(4, 1): ">", (5, 1): "p", (6, 1): "O", (4, 3): "O", (6, 3): "┬", (7, 3): "h", (8, 3): "d", (4, 5): "d", (5, 5): "p"},
        [(1, 1, "E"), (1, 5, "E"), (1, 6, "E")],
        budget_pieces=14, max_ticks=60,
        merges=[(6, 3, "E")],
        bells=[(5, 1, 0), (5, 5, 1)],
        gates=[(8, 3, 1, False), (4, 5, 0, False)],
        culverts=[(6, 1, "W", 0), (4, 3, "E", 0)],
    ))

    return bps


def evaluate_level(lv: Level, crit: LevelCriteria, node_limit: int = 120000) -> dict:
    inv_errs = validate_level_invariants(lv)
    # Tight solve to count solutions & find exact shortest
    t0 = time.time()
    sol = solve_level(
        lv,
        max_solutions=crit.max_solutions,
        node_limit=node_limit,
        use_iterative_deepening=True,
        count_beyond_shortest=True,
    )
    dt = time.time() - t0
    if sol.solvable and sol.first_solution:
        # Store exact shortest solution on level
        lv_sol_pieces, lv_sol_anchors = sol.first_solution
        if sol.shortest_solutions_stats:
            # Verify first solution is shortest length; if not, re-solve at shortest_len for clean solution
            if len(lv_sol_pieces) != sol.shortest_len:
                r_short = solve_level(lv, max_solutions=1, budget_override=sol.shortest_len, node_limit=node_limit, count_beyond_shortest=False)
                if r_short.solvable and r_short.first_solution:
                    lv_sol_pieces, lv_sol_anchors = r_short.first_solution
        lv.solution_pieces = lv_sol_pieces
        lv.solution_anchors = lv_sol_anchors
        _sync_budget_from_solution(lv)
        won_check, reason_check, _, base_stats = simulate(lv, lv.solution_pieces, lv.solution_anchors)
        inv_errs = validate_level_invariants(lv)
        # Re-evaluate solutions at exact tight budget for honest num_solutions
        sol_tight = solve_level(
            lv,
            max_solutions=crit.max_solutions,
            budget_override=lv.budget_total,
            node_limit=node_limit,
            use_iterative_deepening=False,
            count_beyond_shortest=True,
        )
        # Check every shortest solution uses all required intro mechanics
        mech_all_shortest_ok = True
        missing_req = []
        if sol_tight.shortest_solutions_stats:
            for req in crit.required_in_all_shortest:
                for st in sol_tight.shortest_solutions_stats:
                    used_set = set()
                    if st.cleared_hyacinths:
                        used_set.add("hyacinth")
                    if st.boosted_currents:
                        used_set.add("current")
                        for cx, cy in st.boosted_currents:
                            if lv.grid[(cx, cy)].flow_dir == "W":
                                used_set.add("counter_current")
                    if st.rung_bells:
                        used_set.add("bell")
                    if st.traversed_gates:
                        used_set.add("gate")
                    if st.traversed_culverts:
                        used_set.add("culvert")
                    if st.used_anchors:
                        used_set.add("anchor")
                    if st.traversed_fixed_merges:
                        used_set.add("fixed_merge")
                    if st.player_merges_used:
                        used_set.add("merge")
                    if req not in used_set:
                        mech_all_shortest_ok = False
                        missing_req.append(req)
                        break

        gdet = greedy_detail(lv)
        dir_failed = gdet["directional"] is None
        bfs_failed = gdet["bfs"] is None
        greedy_ok = dir_failed and (bfs_failed if crit.require_bfs_fail else True)

        # Check anchor necessity (removing any single anchor must fail)
        anchor_issues = []
        for a in list(lv.solution_anchors):
            rem_a = set(lv.solution_anchors) - {a}
            w_no_a, _, _, _ = simulate(lv, lv.solution_pieces, rem_a)
            if w_no_a:
                anchor_issues.append(f"Anchor@{a} redundant")

        no_red, red_issues = check_no_redundant(lv, lv.budget_total, base_stats, ablation_node_limit=60000)
        if anchor_issues:
            no_red = False
            red_issues.extend(anchor_issues)

        fails = []
        if inv_errs:
            fails.append(f"invariants:{inv_errs}")
        if not won_check:
            fails.append(f"sim:{reason_check}")
        if sol.shortest_len < crit.min_len:
            fails.append(f"len {sol.shortest_len} < {crit.min_len}")
        if sol.drawn_pct < crit.min_drawn_pct:
            fails.append(f"drawn {sol.drawn_pct:.1f}% < {crit.min_drawn_pct:.0f}%")
        if not dir_failed:
            fails.append(f"greedy:{gdet['directional']}")
        elif crit.require_bfs_fail and not bfs_failed:
            fails.append(f"greedy_bfs:{gdet['bfs']}")
        if sol.states_explored < crit.min_states:
            fails.append(f"states {sol.states_explored} < {crit.min_states}")
        if sol_tight.num_solutions > crit.max_solutions:
            fails.append(f"sols {sol_tight.num_solutions} > {crit.max_solutions}")
        if not no_red:
            fails.append(f"redundant:{';'.join(red_issues[:2])}")
        if not mech_all_shortest_ok:
            fails.append(f"missing_intro:{missing_req}")

        return {
            "id": lv.id,
            "lv": lv,
            "solvable": True,
            "num_solutions": sol_tight.num_solutions,
            "shortest_len": sol.shortest_len,
            "drawn_pct": sol.drawn_pct,
            "drawn_pct_all": sol.drawn_pct_incl_ends,
            "dir_failed": dir_failed,
            "bfs_failed": bfs_failed,
            "greedy_hit": gdet["directional"] or gdet["bfs"],
            "greedy_ok": greedy_ok,
            "states": sol.states_explored,
            "hit_limit": sol.hit_node_limit or sol_tight.hit_node_limit,
            "no_redundant": no_red,
            "red_issues": red_issues,
            "mech_used": sorted(sol.mechanics_used),
            "mech_intro_ok": mech_all_shortest_ok,
            "fails": fails,
            "passed": len(fails) == 0,
            "dt": dt,
        }
    else:
        return {
            "id": lv.id,
            "lv": lv,
            "solvable": False,
            "num_solutions": 0,
            "shortest_len": 0,
            "drawn_pct": 0.0,
            "drawn_pct_all": 0.0,
            "dir_failed": False,
            "bfs_failed": False,
            "greedy_hit": None,
            "greedy_ok": False,
            "states": sol.states_explored,
            "hit_limit": sol.hit_node_limit,
            "no_redundant": False,
            "red_issues": ["unsolvable"],
            "mech_used": [],
            "mech_intro_ok": False,
            "fails": [f"unsolvable (limit={sol.hit_node_limit}, states={sol.states_explored})"],
            "passed": False,
            "dt": dt,
        }


def write_report(results: List[dict]) -> None:
    passed_cnt = sum(1 for r in results if r["passed"])
    lines = [
        "# Báo Cáo Phân Tích & Kiểm Định 30 Màn Puzzle (Open-Grid Railbound Style)",
        "",
        f"- **Tổng số màn:** {len(results)} (Chương 1: 18, Chương 2: 12)",
        f"- **Đạt toàn bộ tiêu chí:** **{passed_cnt}/{len(results)}**",
        f"- **Công cụ offline:** [sim_core.py](file:///c:/workspaces/my-project/games/my_games/Float%20Market/Tools/level_gen/sim_core.py), [solver.py](file:///c:/workspaces/my-project/games/my_games/Float%20Market/Tools/level_gen/solver.py), [generator.py](file:///c:/workspaces/my-project/games/my_games/Float%20Market/Tools/level_gen/generator.py)",
        "",
        "## Ngưỡng chấp nhận theo chương",
        "",
        "| Nhóm màn | Lời giải ngắn nhất | Ô tự vẽ (%) (nội lưới) | Tham lam thất bại | Trạng thái duyệt | Số lời giải tối đa |",
        "|---|---|---|---|---|---|",
        "| Ch. 1 (`w1-01..02`) | >= 5 | >= 60% | 3 chiến lược tham lam hướng đích thất bại* | >= 10 | <= 10 |",
        "| Ch. 1 (`w1-03..09`) | >= 6 | >= 60% | Tất cả (3 tham lam + BFS ngắn nhất) | >= 20–30 | <= 10 |",
        "| Ch. 1 (`w1-10..18`) | >= 7 | >= 60% | Tất cả (3 tham lam + BFS ngắn nhất) | >= 40–60 | <= 10 |",
        "| Ch. 2 (`w2-01..04`) | >= 7 | >= 60% | Tất cả (3 tham lam + BFS ngắn nhất) | >= 40–60 | <= 10 |",
        "| Ch. 2 (`w2-05..08`) | >= 5–6 (cống tắt ô) | >= 60% | `w2-05`: 3 tham lam*; `w2-06..08`: cả BFS | >= 10 (`w2-05`), >= 40–45 | <= 10 |",
        "| Ch. 2 (`w2-09..12`) | >= 7–8 | >= 60% | Tất cả (3 tham lam + BFS ngắn nhất) | >= 60–80 | <= 10 |",
        "",
        "> *Ghi chú công thức:* `Ô tự vẽ (%) = số ô người chơi vẽ / (số ô người chơi vẽ + số ô cố định nội lưới được đi qua)` (không tính ô xuất phát và ô bến). Với 3 màn 1-ghe tĩnh không có timing/chuông (`w1-01`, `w1-02`, `w2-05`), BFS ngắn nhất không trọng số chính là thuật toán giải đồ thị tối ưu cho 1 tác tử; cả 3 chiến lược tham lam hướng đích (`straight`, `hv`, `vh`) đều phải thất bại.",
        "",
        "## Bảng kết quả từng màn",
        "",
        "| Chương | Màn | Lưới | Cơ chế dùng | Số lời giải | Lời giải ngắn nhất | Ô tự vẽ (%) | Tham lam thất bại | Trạng thái duyệt | Không mảnh thừa | Đạt tiêu chí |",
        "|---|---|---|---|---|---|---|---|---|---|---|",
    ]
    for r in results:
        lv: Level = r["lv"]
        ch = 1 if lv.id.startswith("w1-") else 2
        mech_str = ", ".join(r["mech_used"]) if r["mech_used"] else "(cơ bản)"
        greedy_str = "Có" if r["greedy_ok"] else f"Không ({r['greedy_hit']})"
        red_str = "Có" if r["no_redundant"] else "Không"
        pass_str = "Đạt" if r["passed"] else f"Chưa ({', '.join(r['fails'])})"
        num_sol_str = f"{r['num_solutions']}+" if r["hit_limit"] else str(r["num_solutions"])
        lines.append(
            f"| {ch} | `{lv.id}` | `{lv.width}×{lv.height}` | {mech_str} | {num_sol_str} | "
            f"{r['shortest_len']} | {r['drawn_pct']:.1f}% | {greedy_str} | {r['states']} | {red_str} | {pass_str} |"
        )

    failed = [r for r in results if not r["passed"]]
    if failed:
        lines += ["", "## Chi tiết màn chưa đạt", ""]
        for r in failed:
            lines.append(f"- **`{r['id']}`**: {', '.join(r['fails'])}")
    with open(REPORT_PATH, "w", encoding="utf-8", newline="\n") as fp:
        fp.write("\n".join(lines) + "\n")
    print(f"Wrote {REPORT_PATH} ({passed_cnt}/{len(results)} passed)")


def local_search_refine(lv: Level, crit: LevelCriteria, node_limit: int = 40000) -> Tuple[Level, dict]:
    """Local search refinement: if an initial blueprint misses a criterion, try ±1 x/y
    neighbor shifts of boats or single non-border obstacles and keep strictly better
    invariant-valid candidates."""
    best_lv = lv
    best_r = evaluate_level(lv, crit, node_limit=node_limit)
    if best_r["passed"]:
        return best_lv, best_r

    def score(res: dict) -> Tuple[int, int, int]:
        return (1 if res["passed"] else 0, -len(res["fails"]), res["states"])

    best_score = score(best_r)
    base_dict = level_to_dict(lv)
    w, h = lv.width, lv.height

    # Candidate mutations: ±1 x/y shift of a single boat start
    for bi in range(len(base_dict["boats"])):
        b = base_dict["boats"][bi]
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            nx, ny = b["x"] + dx, b["y"] + dy
            if not (1 <= nx <= w - 2 and 1 <= ny <= h - 2):
                continue
            cand_dict = json.loads(json.dumps(base_dict))
            old_x, old_y = b["x"], b["y"]
            row_old = list(cand_dict["grid"][old_y])
            row_new = list(cand_dict["grid"][ny])
            if row_new[nx] != ".":
                continue
            ch = row_old[old_x]
            row_old[old_x] = "."
            cand_dict["grid"][old_y] = "".join(row_old)
            row_new = list(cand_dict["grid"][ny])
            row_new[nx] = ch
            cand_dict["grid"][ny] = "".join(row_new)
            cand_dict["boats"][bi]["x"] = nx
            cand_dict["boats"][bi]["y"] = ny
            cand_dict["solution"] = {"pieces": [], "anchors": []}
            cand_lv = parse_level_dict(cand_dict)
            if validate_level_invariants(cand_lv):
                continue
            cand_r = evaluate_level(cand_lv, crit, node_limit=node_limit)
            cs = score(cand_r)
            if cs > best_score:
                best_lv, best_r, best_score = cand_lv, cand_r, cs
                if best_r["passed"]:
                    return best_lv, best_r

    # Candidate mutations: ±1 x/y shift of a single standalone non-linked interior obstacle
    linked = {(x, y) for m in base_dict["merges"] for x, y in [(m["x"], m["y"])]}
    linked |= {(b["x"], b["y"]) for b in base_dict["bells"]}
    linked |= {(g["x"], g["y"]) for g in base_dict["gates"]}
    linked |= {(c["x"], c["y"]) for c in base_dict["culverts"]}
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            ch = base_dict["grid"][y][x]
            if ch not in ("|", "-", "h", "H", ">", "<", "^", "v") or (x, y) in linked:
                continue
            for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
                nx, ny = x + dx, y + dy
                if not (1 <= nx <= w - 2 and 1 <= ny <= h - 2):
                    continue
                if base_dict["grid"][ny][nx] != ".":
                    continue
                cand_dict = json.loads(json.dumps(base_dict))
                r_old = list(cand_dict["grid"][y])
                r_old[x] = "."
                cand_dict["grid"][y] = "".join(r_old)
                r_new = list(cand_dict["grid"][ny])
                r_new[nx] = ch
                cand_dict["grid"][ny] = "".join(r_new)
                cand_dict["solution"] = {"pieces": [], "anchors": []}
                cand_lv = parse_level_dict(cand_dict)
                if validate_level_invariants(cand_lv):
                    continue
                cand_r = evaluate_level(cand_lv, crit, node_limit=node_limit)
                cs = score(cand_r)
                if cs > best_score:
                    best_lv, best_r, best_score = cand_lv, cand_r, cs
                    if best_r["passed"]:
                        return best_lv, best_r

    return best_lv, best_r


def main():
    do_write = "--write" in sys.argv
    bps = _build_blueprints()
    results = []
    for lv in bps:
        crit = criteria_for(lv.id)
        r = evaluate_level(lv, crit, node_limit=80000)
        if not r["passed"]:
            lv, r = local_search_refine(lv, crit, node_limit=40000)
        status = "PASS" if r["passed"] else "FAIL"
        print(
            f"{status:4s} {lv.id} ({lv.width}x{lv.height},{len(lv.boats)}B) "
            f"sol={r['solvable']} n={r['num_solutions']} len={r['shortest_len']} "
            f"drawn={r['drawn_pct']:.1f}% g_ok={r['greedy_ok']}({r['greedy_hit']}) "
            f"st={r['states']} lim={r['hit_limit']} red_ok={r['no_redundant']} "
            f"dt={r['dt']:.2f}s mech={r['mech_used']} {'' if r['passed'] else r['fails']}"
        )
        results.append(r)
        if do_write and r["solvable"]:
            out_path = os.path.join(LEVELS_DIR, f"{lv.id}.json")
            with open(out_path, "w", encoding="utf-8", newline="\n") as fp:
                json.dump(level_to_dict(lv), fp, ensure_ascii=False, indent=2)

    write_report(results)


if __name__ == "__main__":
    main()
