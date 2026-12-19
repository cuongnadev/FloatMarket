"""Offline exact iterative-deepening DFS solver, multi-variant greedy tester,
and no-redundant-tile ablation analyzer for Float Market levels.

Used strictly offline in Tools/level_gen/.
"""

from __future__ import annotations

import heapq
import os
import sys
from collections import deque
from dataclasses import dataclass, field
from typing import Dict, FrozenSet, List, Optional, Set, Tuple

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from sim_core import (
    ANCHOR_WAIT_TICKS,
    DELTA,
    DIRS,
    HYACINTH_SLOW_TICKS,
    MAX_GATE_CHANNELS,
    OPP,
    Level,
    PlacedPiece,
    SimStats,
    parse_level_dict,
    simulate,
    validate_level_invariants,
)


@dataclass
class SolveResult:
    solvable: bool = False
    num_solutions: int = 0
    shortest_len: int = 999
    states_explored: int = 0
    hit_node_limit: bool = False
    first_solution: Optional[Tuple[Dict[Tuple[int, int], PlacedPiece], Set[Tuple[int, int]]]] = None
    first_stats: Optional[SimStats] = None
    shortest_solutions_stats: List[SimStats] = field(default_factory=list)
    mechanics_used: Set[str] = field(default_factory=set)
    drawn_pct: float = 0.0
    drawn_pct_incl_ends: float = 0.0


def _compute_min_bounds(lv: Level):
    """0-1 Dijkstra reverse bounds from each boat's dock slot (x, y, heading) -> (min_empty, min_ticks)."""
    n_boats = len(lv.boats)
    min_empty: List[Dict[Tuple[int, int, str], int]] = []
    min_ticks: List[Dict[Tuple[int, int, str], int]] = []

    # Build reverse edges ignoring gates/collisions/hyacinth waits (optimistic => admissible)
    rev_edges: Dict[Tuple[int, int, str], List[Tuple[Tuple[int, int, str], int, int]]] = {}

    def add_rev(src_state, dst_state, empty_cost, tick_cost):
        rev_edges.setdefault(dst_state, []).append((src_state, empty_cost, tick_cost))

    for y in range(lv.height):
        for x in range(lv.width):
            t = lv.grid[(x, y)]
            if t.kind in ("Bank", "Mother"):
                continue
            for h in DIRS:
                dx, dy = DELTA[h]
                nx, ny = x + dx, y + dy
                if not lv.in_bounds(nx, ny):
                    continue
                nt = lv.grid[(nx, ny)]
                if nt.kind in ("Bank", "Mother"):
                    continue
                in_side = OPP[h]
                if nt.kind == "Empty":
                    for out_d in DIRS:
                        if out_d == in_side:
                            continue
                        add_rev((x, y, h), (nx, ny, out_d), 1, 1)
                elif nt.kind == "Current":
                    if nt.flow_dir and in_side == OPP[nt.flow_dir]:
                        # Sub-step B grants a free extra step along flow_dir: lower bound tick cost is 0 on arrival!
                        add_rev((x, y, h), (nx, ny, nt.flow_dir), 0, 0)
                elif nt.kind == "Culvert":
                    if nt.open_side == in_side and (nx, ny) in lv.culvert_partner:
                        partner = lv.culvert_partner[(nx, ny)]
                        p_open = lv.grid[partner].open_side
                        if p_open:
                            # Entering culvert takes 1 tick, emerging takes 1 tick (or 0 if boosted; >= 1 total)
                            add_rev((x, y, h), (partner[0], partner[1], p_open), 0, 1)
                elif nt.kind == "Merge":
                    if nt.merge_out and in_side in nt.sides and in_side != nt.merge_out:
                        add_rev((x, y, h), (nx, ny, nt.merge_out), 0, 1)
                else:
                    if len(nt.sides) == 2 and in_side in nt.sides:
                        out_d = nt.sides[1] if nt.sides[0] == in_side else nt.sides[0]
                        add_rev((x, y, h), (nx, ny, out_d), 0, 1)

    for b_idx in range(n_boats):
        slot = lv.slots[b_idx]
        goal = (slot.x, slot.y, slot.in_dir)

        # Min empty tiles needed (optimistic)
        dist_e: Dict[Tuple[int, int, str], int] = {goal: 0}
        pq = [(0, goal)]
        while pq:
            d, s = heapq.heappop(pq)
            if d > dist_e[s]:
                continue
            for prev_s, ec, _ in rev_edges.get(s, ()):
                nd = d + ec
                if nd < dist_e.get(prev_s, 9999):
                    dist_e[prev_s] = nd
                    heapq.heappush(pq, (nd, prev_s))
        min_empty.append(dist_e)

        # Min ticks needed (optimistic: Current arrival has cost 0, normal 1, Culvert tunnel 1)
        dist_t: Dict[Tuple[int, int, str], int] = {goal: 0}
        pq2 = [(0, goal)]
        while pq2:
            d, s = heapq.heappop(pq2)
            if d > dist_t[s]:
                continue
            for prev_s, _, tc in rev_edges.get(s, ()):
                nd = d + tc
                if nd < dist_t.get(prev_s, 9999):
                    dist_t[prev_s] = nd
                    heapq.heappush(pq2, (nd, prev_s))
        min_ticks.append(dist_t)

    return min_empty, min_ticks


def _detect_mechanics_used(lv: Level, stats: SimStats) -> Set[str]:
    used: Set[str] = set()
    if stats.cleared_hyacinths:
        used.add("hyacinth")
    if stats.boosted_currents:
        used.add("current")
        for cx, cy in stats.boosted_currents:
            if lv.grid[(cx, cy)].flow_dir == "W":
                used.add("counter_current")
    if stats.rung_bells:
        used.add("bell")
    if stats.traversed_gates:
        used.add("gate")
    if stats.traversed_culverts:
        used.add("culvert")
    if stats.used_anchors:
        used.add("anchor")
    if stats.traversed_fixed_merges:
        used.add("fixed_merge")
    if stats.player_merges_used:
        used.add("merge")
    return used


def _canonical_key(
    pieces: Dict[Tuple[int, int], PlacedPiece],
    anchors: Set[Tuple[int, int]],
    stats: SimStats,
):
    used_p = tuple(
        sorted(
            (pos, tuple(sorted(pieces[pos].sides)), pieces[pos].merge_out)
            for pos in stats.used_pieces
            if pos in pieces
        )
    )
    used_a = tuple(sorted(stats.used_anchors & anchors))
    return (used_p, used_a)


def _compute_drawn_pct(lv: Level, stats: SimStats) -> Tuple[float, float]:
    n_player = len(stats.used_pieces)
    n_fixed_int = len(stats.used_fixed_interior)
    denom_int = n_player + n_fixed_int
    pct_int = (100.0 * n_player / denom_int) if denom_int > 0 else 100.0
    n_ends = len(lv.boats) + len(lv.slots)
    denom_all = denom_int + n_ends
    pct_all = (100.0 * n_player / denom_all) if denom_all > 0 else 100.0
    return pct_int, pct_all


def _can_exit_direction(lv: Level, nx: int, ny: int, out_d: str) -> bool:
    dx, dy = DELTA[out_d]
    tx, ty = nx + dx, ny + dy
    if not lv.in_bounds(tx, ty):
        return False
    tt = lv.grid[(tx, ty)]
    if tt.kind in ("Bank", "Mother"):
        return False
    if tt.kind == "Empty":
        return True
    in_side = OPP[out_d]
    if tt.kind == "Current":
        return tt.flow_dir is not None and in_side == OPP[tt.flow_dir]
    if tt.kind == "Culvert":
        return tt.open_side == in_side
    return in_side in tt.sides


def solve_level(
    lv: Level,
    max_solutions: int = 10,
    budget_override: Optional[int] = None,
    node_limit: int = 250000,
    max_ticks_cap: Optional[int] = None,
    use_iterative_deepening: bool = True,
    count_beyond_shortest: bool = True,
    anchor_budget_override: Optional[int] = None,
) -> SolveResult:
    """Exact simultaneous tick-by-tick solver using iterative-deepening DFS."""
    res = SolveResult()
    if not lv.boats:
        return res

    max_budget = lv.budget_total if budget_override is None else budget_override
    anchor_budget = lv.budget_anchor if anchor_budget_override is None else anchor_budget_override
    max_ticks = lv.max_ticks if max_ticks_cap is None else min(lv.max_ticks, max_ticks_cap)

    min_empty, min_ticks = _compute_min_bounds(lv)
    n_boats = len(lv.boats)
    sorted_boats = sorted(lv.boats, key=lambda b: b.n)
    starts_set = {(b.x, b.y) for b in sorted_boats}
    slots_set = {(s.x, s.y) for s in lv.slots}
    slot_pos_to_idx = {(s.x, s.y): i for i, s in enumerate(lv.slots)}

    # Check initial feasibility
    init_e_lb = 0
    for i, b in enumerate(sorted_boats):
        lb = min_empty[i].get((b.x, b.y, b.heading), 9999)
        if lb >= 9999:
            return res
        init_e_lb = max(init_e_lb, lb)

    if init_e_lb > max_budget:
        return res

    init_gate_open = [False] * MAX_GATE_CHANNELS
    for t in lv.grid.values():
        if t.kind == "Gate" and 0 <= t.channel_id < MAX_GATE_CHANNELS:
            init_gate_open[t.channel_id] = t.initial_open

    seen_solutions: Set = set()
    total_nodes = 0
    first_found_nodes = 0
    hit_limit = False

    def order_exit_dirs(b_idx: int, nx: int, ny: int, heading: str) -> List[str]:
        slot = lv.slots[b_idx]
        in_side = OPP[heading]
        cands = []
        for out_d in DIRS:
            if out_d == in_side:
                continue
            if not _can_exit_direction(lv, nx, ny, out_d):
                continue
            lb = min_empty[b_idx].get((nx, ny, out_d), 9999)
            if lb >= 9999:
                continue
            dist = abs(nx + DELTA[out_d][0] - slot.x) + abs(ny + DELTA[out_d][1] - slot.y)
            cands.append((lb, dist, 0 if out_d == heading else 1, out_d))
        cands.sort()
        return [c[3] for c in cands]

    def exact_min_empty_from(b_idx: int, start_pos: Tuple[int, int], start_h: str, placed: Dict[Tuple[int, int], PlacedPiece], rem: int) -> bool:
        """Exact 0-1 BFS checking whether boat b_idx can reach its dock using <= rem NEW empty cells."""
        slot = lv.slots[b_idx]
        goal = (slot.x, slot.y, slot.in_dir)
        start_s = (start_pos[0], start_pos[1], start_h)
        if start_s == goal:
            return True
        dq = deque([(start_s, 0)])
        best = {start_s: 0}
        while dq:
            (x, y, h), cost = dq.popleft()
            if cost > best.get((x, y, h), 9999):
                continue
            dx, dy = DELTA[h]
            nx, ny = x + dx, y + dy
            if not lv.in_bounds(nx, ny):
                continue
            nt = lv.grid[(nx, ny)]
            if nt.kind in ("Bank", "Mother"):
                continue
            in_side = OPP[h]
            next_states = []
            if nt.kind == "Empty":
                if (nx, ny) in placed:
                    ep = placed[(nx, ny)]
                    if len(ep.sides) == 2:
                        if in_side in ep.sides:
                            out_d = ep.sides[1] if ep.sides[0] == in_side else ep.sides[0]
                            next_states.append(((nx, ny, out_d), 0))
                        elif n_boats >= 2:
                            # Optimistically allow merging into existing 2-way tile for 0 new cells
                            s3 = (ep.sides[0], ep.sides[1], in_side)
                            for d in s3:
                                if OPP[d] in s3 and d != in_side:
                                    next_states.append(((nx, ny, d), 0))
                    else:
                        if ep.merge_out and in_side in ep.sides and in_side != ep.merge_out:
                            next_states.append(((nx, ny, ep.merge_out), 0))
                        elif ep.merge_out and in_side == ep.merge_out and ep.switch_out:
                            next_states.append(((nx, ny, ep.switch_out), 0))
                else:
                    for out_d in DIRS:
                        if out_d != in_side:
                            next_states.append(((nx, ny, out_d), 1))
            elif nt.kind == "Current":
                if nt.flow_dir and in_side == OPP[nt.flow_dir]:
                    next_states.append(((nx, ny, nt.flow_dir), 0))
            elif nt.kind == "Culvert":
                if nt.open_side == in_side and (nx, ny) in lv.culvert_partner:
                    partner = lv.culvert_partner[(nx, ny)]
                    p_open = lv.grid[partner].open_side
                    if p_open:
                        next_states.append(((partner[0], partner[1], p_open), 0))
            elif nt.kind == "Merge":
                if nt.merge_out and in_side in nt.sides and in_side != nt.merge_out:
                    next_states.append(((nx, ny, nt.merge_out), 0))
            else:
                if len(nt.sides) == 2 and in_side in nt.sides:
                    out_d = nt.sides[1] if nt.sides[0] == in_side else nt.sides[0]
                    next_states.append(((nx, ny, out_d), 0))
            for ns, ec in next_states:
                nc = cost + ec
                if nc > rem:
                    continue
                if ns == goal:
                    return True
                if nc < best.get(ns, 9999):
                    best[ns] = nc
                    if ec == 0:
                        dq.appendleft((ns, nc))
                    else:
                        dq.append((ns, nc))
        return False

    def can_reach_dock_under_budget(
        boats_state: List[Tuple],
        placed: Dict[Tuple[int, int], PlacedPiece],
        tick: int,
        piece_limit: int,
    ) -> bool:
        rem = piece_limit - len(placed)
        if rem < 0:
            return False
        for i, bs in enumerate(boats_state):
            pos, h, wait, docked, in_tun = bs
            if docked:
                continue
            if in_tun:
                partner = lv.culvert_partner.get(pos)
                if partner is None:
                    return False
                p_open = lv.grid[partner].open_side
                if p_open is None:
                    return False
                start_p, start_h = partner, p_open
                lb_e = min_empty[i].get((partner[0], partner[1], p_open), 9999)
                lb_t = min_ticks[i].get((partner[0], partner[1], p_open), 9999) + 1
            else:
                start_p, start_h = pos, h
                lb_e = min_empty[i].get((pos[0], pos[1], h), 9999)
                lb_t = min_ticks[i].get((pos[0], pos[1], h), 9999) + wait
            if tick + lb_t > max_ticks:
                return False
            if lb_e > rem:
                if not placed or not exact_min_empty_from(i, start_p, start_h, placed, rem):
                    return False
        return True

    def try_upgrade_to_merge(
        cell: Tuple[int, int],
        existing: PlacedPiece,
        in_side: str,
        used_in: Dict[Tuple[int, int], Set[str]],
        used_out: Dict[Tuple[int, int], Set[str]],
    ) -> List[PlacedPiece]:
        """Returns legal 3-way straight-trunk Merge upgrades (if any) consistent with prior boat passages."""
        if n_boats < 2 or len(existing.sides) != 2:
            return []
        s0, s1 = existing.sides
        if in_side in (s0, s1):
            return []
        sides3 = tuple(sorted((s0, s1, in_side)))
        # Straight trunk invariant: must contain an opposite pair
        outs = []
        prev_ins = used_in.get(cell, set())
        prev_outs = used_out.get(cell, set())
        for d in sides3:
            if OPP[d] not in sides3:
                continue
            # All previous exits must match merge_out (no switch_out creation unless already entered from merge_out)
            if prev_outs and prev_outs != {d}:
                continue
            if d in prev_ins:
                continue
            if in_side == d:
                continue
            outs.append(PlacedPiece(sides=sides3, merge_out=d))
        return outs

    def run_dfs_with_limit(piece_limit: int) -> None:
        nonlocal total_nodes, first_found_nodes, hit_limit

        # Track visited single-boat-like cycles to stop useless loops
        # Key includes exact placed footprint, anchors, boat states, gates, cleared hyacinths
        visited_states: Set = set()

        def dfs_substep(
            tick: int,
            is_sub_b: bool,
            boats_state: List[Tuple],
            gate_open: Tuple[bool, ...],
            cleared_h: FrozenSet[Tuple[int, int]],
            placed: Dict[Tuple[int, int], PlacedPiece],
            anchors: Set[Tuple[int, int]],
            decided_no_anchor: Set[Tuple[int, int]],
            used_in: Dict[Tuple[int, int], Set[str]],
            used_out: Dict[Tuple[int, int], Set[str]],
            moved_sub_a: Tuple[bool, ...],
            progress_history: Dict[int, Set[Tuple]],
        ) -> None:
            nonlocal total_nodes, first_found_nodes, hit_limit
            if hit_limit or len(seen_solutions) >= max_solutions:
                return
            total_nodes += 1
            if total_nodes > node_limit:
                hit_limit = True
                return

            # Guard against looping endlessly with identical state
            if not is_sub_b:
                state_sig = (
                    tuple(boats_state),
                    gate_open,
                    cleared_h,
                    tuple(sorted(anchors)),
                    tuple(sorted((k, v.sides, v.merge_out) for k, v in placed.items())),
                )
                if state_sig in visited_states:
                    return
                visited_states.add(state_sig)

                if not can_reach_dock_under_budget(boats_state, placed, tick, piece_limit):
                    return

                # Prepare Sub-step A moving flags & decremented waits
                next_boats_wait: List[Tuple] = []
                moving_indices: List[int] = []
                for i, (pos, h, wait, docked, in_tun) in enumerate(boats_state):
                    if docked:
                        next_boats_wait.append((pos, h, wait, True, False))
                    elif in_tun:
                        next_boats_wait.append((pos, h, wait, False, True))
                        moving_indices.append(i)
                    elif wait > 0:
                        next_boats_wait.append((pos, h, wait - 1, False, False))
                    else:
                        next_boats_wait.append((pos, h, 0, False, False))
                        moving_indices.append(i)
                cur_boats = next_boats_wait
            else:
                cur_boats = boats_state
                moving_indices = []
                for i, (pos, h, wait, docked, in_tun) in enumerate(cur_boats):
                    if (
                        moved_sub_a[i]
                        and not docked
                        and not in_tun
                        and wait == 0
                        and lv.grid[pos].kind == "Current"
                    ):
                        moving_indices.append(i)
                if not moving_indices:
                    dfs_substep(
                        tick + 1,
                        False,
                        cur_boats,
                        gate_open,
                        cleared_h,
                        placed,
                        anchors,
                        decided_no_anchor,
                        used_in,
                        used_out,
                        (False,) * n_boats,
                        progress_history,
                    )
                    return

            # Precompute each moving boat's destination and legal tile transitions
            move_options_per_boat: List[Tuple[int, List[Tuple]]] = []
            fixed_dest_map: Dict[int, Tuple] = {}
            for i in moving_indices:
                pos, h, wait, docked, in_tun = cur_boats[i]
                if in_tun:
                    partner = lv.culvert_partner.get(pos)
                    if partner is None:
                        return
                    p_open = lv.grid[partner].open_side
                    if p_open is None:
                        return
                    fixed_dest_map[i] = (partner, p_open, False, True, None, None)
                    continue
                dx, dy = DELTA[h]
                dest = (pos[0] + dx, pos[1] + dy)
                if not lv.in_bounds(dest[0], dest[1]):
                    return
                dt = lv.grid[dest]
                if dt.kind in ("Bank", "Mother"):
                    return
                in_side = OPP[h]
                if dt.kind == "Empty":
                    if dest in placed:
                        ep = placed[dest]
                        if len(ep.sides) == 2:
                            if in_side in ep.sides:
                                out_d = ep.sides[1] if ep.sides[0] == in_side else ep.sides[0]
                                fixed_dest_map[i] = (dest, out_d, False, False, None, (in_side, out_d))
                            else:
                                upgrades = try_upgrade_to_merge(dest, ep, in_side, used_in, used_out)
                                if not upgrades:
                                    return
                                opts = []
                                for up in upgrades:
                                    opts.append((dest, up.merge_out, False, False, up, (in_side, up.merge_out)))
                                move_options_per_boat.append((i, opts))
                        else:
                            if ep.merge_out is None or in_side not in ep.sides:
                                return
                            if in_side == ep.merge_out:
                                if ep.switch_out is not None:
                                    fixed_dest_map[i] = (dest, ep.switch_out, False, False, None, (in_side, ep.switch_out))
                                else:
                                    return
                            else:
                                fixed_dest_map[i] = (dest, ep.merge_out, False, False, None, (in_side, ep.merge_out))
                    else:
                        if len(placed) >= piece_limit:
                            return
                        outs = order_exit_dirs(i, dest[0], dest[1], h)
                        if not outs:
                            return
                        opts = []
                        for out_d in outs:
                            np = PlacedPiece(sides=tuple(sorted((in_side, out_d))))
                            opts.append((dest, out_d, False, False, np, (in_side, out_d)))
                        move_options_per_boat.append((i, opts))
                elif dt.kind == "Current":
                    if dt.flow_dir is None or in_side != OPP[dt.flow_dir]:
                        return
                    fixed_dest_map[i] = (dest, dt.flow_dir, False, False, None, None)
                elif dt.kind == "Gate":
                    if len(dt.sides) != 2 or in_side not in dt.sides:
                        return
                    if not (0 <= dt.channel_id < MAX_GATE_CHANNELS) or not gate_open[dt.channel_id]:
                        return
                    out_d = dt.sides[1] if dt.sides[0] == in_side else dt.sides[0]
                    fixed_dest_map[i] = (dest, out_d, False, False, None, None)
                elif dt.kind == "Culvert":
                    if dt.open_side is None or in_side != dt.open_side:
                        return
                    fixed_dest_map[i] = (dest, h, True, False, None, None)
                elif dt.kind == "Merge":
                    if dt.merge_out is None or in_side not in dt.sides:
                        return
                    if in_side == dt.merge_out:
                        if dt.switch_out is not None:
                            fixed_dest_map[i] = (dest, dt.switch_out, False, False, None, None)
                        else:
                            return
                    else:
                        fixed_dest_map[i] = (dest, dt.merge_out, False, False, None, None)
                else:
                    if len(dt.sides) != 2 or in_side not in dt.sides:
                        return
                    out_d = dt.sides[1] if dt.sides[0] == in_side else dt.sides[0]
                    fixed_dest_map[i] = (dest, out_d, False, False, None, None)

            # Check immediate static collisions among fixed moves and stationary boats
            moving_set = set(moving_indices)
            static_occupied = {cur_boats[j][0] for j in range(n_boats) if j not in moving_set}

            def expand_choices(idx_pos: int, chosen: Dict[int, Tuple]) -> None:
                if hit_limit or len(seen_solutions) >= max_solutions:
                    return
                if idx_pos < len(move_options_per_boat):
                    bi, opts = move_options_per_boat[idx_pos]
                    dest_cell = opts[0][0]
                    already_new = 0
                    for k, v in chosen.items():
                        if v[4] is not None and v[0] not in placed:
                            already_new += 1
                    is_brand_new = dest_cell not in placed
                    if is_brand_new and len(placed) + already_new + 1 > piece_limit:
                        return
                    for opt in opts:
                        # Avoid two boats simultaneously assigning conflicting pieces to the same Empty cell
                        conflict = False
                        for k, v in chosen.items():
                            if v[0] == opt[0] and v[4] is not None and opt[4] is not None:
                                conflict = True
                                break
                        if conflict:
                            continue
                        # Quick collision check against stationary boats
                        if opt[0] in static_occupied:
                            continue
                        chosen[bi] = opt
                        expand_choices(idx_pos + 1, chosen)
                        del chosen[bi]
                    return

                # Combine fixed_dest_map and chosen
                all_moves: Dict[int, Tuple] = dict(fixed_dest_map)
                all_moves.update(chosen)

                # Validate collisions across all moving boats
                for i1 in moving_indices:
                    d1, _, next_tun1, emg1, _, _ = all_moves[i1]
                    if d1 in static_occupied:
                        return
                    for i2 in moving_indices:
                        if i1 >= i2:
                            continue
                        d2, _, next_tun2, emg2, _, _ = all_moves[i2]
                        if d1 == d2:
                            return
                        if not emg1 and not emg2 and d1 == cur_boats[i2][0] and d2 == cur_boats[i1][0]:
                            return
                        if next_tun1 and next_tun2 and lv.culvert_partner.get(d1) == d2:
                            return

                # Apply placed pieces and used_in/used_out deltas
                added_keys: List[Tuple[int, int]] = []
                old_pieces: Dict[Tuple[int, int], Optional[PlacedPiece]] = {}
                in_adds: List[Tuple[Tuple[int, int], str]] = []
                out_adds: List[Tuple[Tuple[int, int], str]] = []

                for bi, (_, _, _, _, new_p, io_pair) in all_moves.items():
                    dest = all_moves[bi][0]
                    if new_p is not None:
                        old_pieces[dest] = placed.get(dest)
                        placed[dest] = new_p
                        added_keys.append(dest)
                    if io_pair is not None:
                        in_d, out_d = io_pair
                        s_in = used_in.setdefault(dest, set())
                        if in_d not in s_in:
                            s_in.add(in_d)
                            in_adds.append((dest, in_d))
                        s_out = used_out.setdefault(dest, set())
                        if out_d not in s_out:
                            s_out.add(out_d)
                            out_adds.append((dest, out_d))

                # Determine which arrived cells are newly eligible for Anchor placement decision
                anchor_candidates: List[Tuple[int, int]] = []
                if anchor_budget > len(anchors):
                    seen_cand = set()
                    for bi in moving_indices:
                        dest, _, next_tun, emg, _, _ = all_moves[bi]
                        if emg or next_tun or dest in starts_set or dest in slots_set:
                            continue
                        if dest in anchors or dest in decided_no_anchor or dest in seen_cand:
                            continue
                        if dest in placed:
                            p = placed[dest]
                            is_straight = len(p.sides) == 2 and OPP[p.sides[0]] == p.sides[1]
                        else:
                            t = lv.grid[dest]
                            is_straight = (
                                t.kind == "Channel"
                                and len(t.sides) == 2
                                and OPP[t.sides[0]] == t.sides[1]
                            )
                        if is_straight:
                            seen_cand.add(dest)
                            anchor_candidates.append(dest)

                def apply_and_recurse(extra_anchors: Tuple[Tuple[int, int], ...], no_anc_cells: Tuple[Tuple[int, int], ...]) -> None:
                    nonlocal first_found_nodes
                    for a in extra_anchors:
                        anchors.add(a)
                    for na in no_anc_cells:
                        decided_no_anchor.add(na)

                    next_boats = list(cur_boats)
                    next_gate = list(gate_open)
                    next_cleared = set(cleared_h)

                    for bi in moving_indices:
                        dest, next_h, next_tun, emg, _, _ = all_moves[bi]
                        if emg:
                            next_boats[bi] = (dest, next_h, 0, False, False)
                            continue
                        if next_tun:
                            next_boats[bi] = (dest, next_h, 0, False, True)
                            continue
                        new_wait = 0
                        if dest in anchors:
                            new_wait = ANCHOR_WAIT_TICKS
                        else:
                            tile = lv.grid[dest]
                            if tile.kind == "Hyacinth" and dest not in next_cleared:
                                next_cleared.add(dest)
                                new_wait = HYACINTH_SLOW_TICKS
                            elif tile.kind == "Bell" and 0 <= tile.channel_id < MAX_GATE_CHANNELS:
                                next_gate[tile.channel_id] = not next_gate[tile.channel_id]
                        next_boats[bi] = (dest, next_h, new_wait, False, False)

                    # Sequential docking
                    dock_ok = True
                    prev_all = True
                    for s_idx, slot in enumerate(lv.slots):
                        occ_idx = None
                        for bi in range(n_boats):
                            if not next_boats[bi][4] and next_boats[bi][0] == (slot.x, slot.y):
                                occ_idx = bi
                                break
                        if occ_idx is None:
                            prev_all = False
                            continue
                        if next_boats[occ_idx][3]:
                            continue
                        if not prev_all:
                            prev_all = False
                            continue
                        if next_boats[occ_idx][1] != slot.in_dir or sorted_boats[occ_idx].n != s_idx + 1:
                            dock_ok = False
                            break
                        pos_o, h_o, _, _, _ = next_boats[occ_idx]
                        next_boats[occ_idx] = (pos_o, h_o, 0, True, False)

                    if dock_ok:
                        # Check victory!
                        if all(b[3] for b in next_boats):
                            won, _, _, stats = simulate(lv, placed, anchors)
                            if won:
                                if not res.solvable:
                                    res.solvable = True
                                    first_found_nodes = total_nodes
                                    res.first_solution = (
                                        {k: PlacedPiece(v.sides, v.merge_out, v.switch_out) for k, v in placed.items() if k in stats.used_pieces},
                                        set(stats.used_anchors & anchors),
                                    )
                                    res.first_stats = stats
                                key = _canonical_key(placed, anchors, stats)
                                if key not in seen_solutions:
                                    seen_solutions.add(key)
                                    p_len = len(stats.used_pieces)
                                    if p_len < res.shortest_len:
                                        res.shortest_len = p_len
                                        res.shortest_solutions_stats = [stats]
                                    elif p_len == res.shortest_len:
                                        res.shortest_solutions_stats.append(stats)
                        else:
                            # Recurse into Sub-step B (if coming from Sub-step A) or next tick
                            if not is_sub_b:
                                sub_a_flags = tuple(i in moving_set for i in range(n_boats))
                                # Check if any boat actually boosts on Current
                                any_b = any(
                                    sub_a_flags[i]
                                    and not next_boats[i][3]
                                    and not next_boats[i][4]
                                    and next_boats[i][2] == 0
                                    and lv.grid[next_boats[i][0]].kind == "Current"
                                    for i in range(n_boats)
                                )
                                if any_b:
                                    dfs_substep(
                                        tick,
                                        True,
                                        next_boats,
                                        tuple(next_gate),
                                        frozenset(next_cleared),
                                        placed,
                                        anchors,
                                        decided_no_anchor,
                                        used_in,
                                        used_out,
                                        sub_a_flags,
                                        progress_history,
                                    )
                                else:
                                    dfs_substep(
                                        tick + 1,
                                        False,
                                        next_boats,
                                        tuple(next_gate),
                                        frozenset(next_cleared),
                                        placed,
                                        anchors,
                                        decided_no_anchor,
                                        used_in,
                                        used_out,
                                        (False,) * n_boats,
                                        progress_history,
                                    )
                            else:
                                dfs_substep(
                                    tick + 1,
                                    False,
                                    next_boats,
                                    tuple(next_gate),
                                    frozenset(next_cleared),
                                    placed,
                                    anchors,
                                    decided_no_anchor,
                                    used_in,
                                    used_out,
                                    (False,) * n_boats,
                                    progress_history,
                                )

                    for a in extra_anchors:
                        anchors.discard(a)
                    for na in no_anc_cells:
                        decided_no_anchor.discard(na)

                # Branch anchor choices (0 anchors first, then 1+ if budget allows)
                if not anchor_candidates:
                    apply_and_recurse((), ())
                else:
                    def branch_anchors(ci: int, picked: List[Tuple[int, int]], skipped: List[Tuple[int, int]]) -> None:
                        if hit_limit or len(seen_solutions) >= max_solutions:
                            return
                        if ci == len(anchor_candidates):
                            apply_and_recurse(tuple(picked), tuple(skipped))
                            return
                        c = anchor_candidates[ci]
                        # Try no anchor first
                        skipped.append(c)
                        branch_anchors(ci + 1, picked, skipped)
                        skipped.pop()
                        # Try anchor if budget remains
                        if len(anchors) + len(picked) < anchor_budget:
                            picked.append(c)
                            branch_anchors(ci + 1, picked, skipped)
                            picked.pop()

                    branch_anchors(0, [], [])

                # Undo placed / used_in / used_out
                for dest in reversed(added_keys):
                    prev = old_pieces[dest]
                    if prev is None:
                        del placed[dest]
                    else:
                        placed[dest] = prev
                for dest, d in in_adds:
                    used_in[dest].discard(d)
                    if not used_in[dest]:
                        del used_in[dest]
                for dest, d in out_adds:
                    used_out[dest].discard(d)
                    if not used_out[dest]:
                        del used_out[dest]

            expand_choices(0, {})

        init_boats = [(b.x, b.y) for b in sorted_boats]
        init_state = [(init_boats[i], sorted_boats[i].heading, 0, False, False) for i in range(n_boats)]
        dfs_substep(
            1,
            False,
            init_state,
            tuple(init_gate_open),
            frozenset(),
            {},
            set(),
            set(),
            {},
            {},
            (False,) * n_boats,
            {},
        )

    if use_iterative_deepening:
        for lim in range(init_e_lb, max_budget + 1):
            run_dfs_with_limit(lim)
            if hit_limit or len(seen_solutions) >= max_solutions:
                break
            if res.solvable and not count_beyond_shortest:
                break
    else:
        run_dfs_with_limit(max_budget)

    res.num_solutions = len(seen_solutions)
    res.states_explored = first_found_nodes if res.solvable else total_nodes
    res.hit_node_limit = hit_limit
    if res.solvable and res.shortest_solutions_stats:
        best = res.shortest_solutions_stats[0]
        res.mechanics_used = _detect_mechanics_used(lv, best)
        res.drawn_pct, res.drawn_pct_incl_ends = _compute_drawn_pct(lv, best)
    elif res.solvable and res.first_stats:
        res.mechanics_used = _detect_mechanics_used(lv, res.first_stats)
        res.drawn_pct, res.drawn_pct_incl_ends = _compute_drawn_pct(lv, res.first_stats)
    return res


def _lay_path_on_map(
    lv: Level,
    path: List[Tuple[int, int]],
    placed: Dict[Tuple[int, int], PlacedPiece],
    start_heading: str,
) -> bool:
    """Writes a path onto placed (supporting straight-trunk merges when hitting an existing 2-way tile)."""
    for idx in range(1, len(path)):
        px, py = path[idx - 1]
        cx, cy = path[idx]
        if abs(cx - px) + abs(cy - py) != 1:
            # Culvert teleport jump between paired doors
            continue
        step_d = next(d for d in DIRS if (px + DELTA[d][0], py + DELTA[d][1]) == (cx, cy))
        in_side = OPP[step_d]
        t = lv.grid[(cx, cy)]
        if t.kind != "Empty":
            continue
        if idx + 1 >= len(path):
            return False
        nx, ny = path[idx + 1]
        if abs(nx - cx) + abs(ny - cy) != 1:
            return False
        out_d = next(d for d in DIRS if (cx + DELTA[d][0], cy + DELTA[d][1]) == (nx, ny))
        if (cx, cy) not in placed:
            placed[(cx, cy)] = PlacedPiece(sides=tuple(sorted((in_side, out_d))))
        else:
            ep = placed[(cx, cy)]
            if in_side in ep.sides and out_d in ep.sides:
                continue
            if len(ep.sides) == 2 and in_side not in ep.sides:
                s3 = tuple(sorted((ep.sides[0], ep.sides[1], in_side)))
                if out_d in s3 and OPP[out_d] in s3:
                    placed[(cx, cy)] = PlacedPiece(sides=s3, merge_out=out_d)
                else:
                    return False
            elif len(ep.sides) == 3 and in_side in ep.sides and ep.merge_out == out_d:
                continue
            else:
                return False
    return True


def _greedy_walk_variant(lv: Level, mode: str) -> bool:
    """Attempts to connect boats 1..K sequentially using a naive greedy heuristic (0 anchors)."""
    placed: Dict[Tuple[int, int], PlacedPiece] = {}
    sorted_boats = sorted(lv.boats, key=lambda b: b.n)

    for b_idx, b in enumerate(sorted_boats):
        slot = lv.slots[b_idx]
        goal = (slot.x, slot.y)
        cur = (b.x, b.y)
        heading = b.heading
        path = [cur]
        visited = {cur}
        ok = False

        for _ in range(lv.width * lv.height):
            if cur == goal:
                ok = (heading == slot.in_dir)
                break
            dx, dy = DELTA[heading]
            nxt = (cur[0] + dx, cur[1] + dy)
            if not lv.in_bounds(nxt[0], nxt[1]):
                break
            nt = lv.grid[nxt]
            if nt.kind in ("Bank", "Mother"):
                break
            in_side = OPP[heading]
            if nxt == goal:
                if heading == slot.in_dir:
                    path.append(nxt)
                    ok = True
                break
            if nt.kind != "Empty":
                # Fixed tile: follow forced direction
                if nt.kind == "Current":
                    if nt.flow_dir is None or in_side != OPP[nt.flow_dir]:
                        break
                    out_d = nt.flow_dir
                elif nt.kind == "Culvert":
                    if nt.open_side != in_side or nxt not in lv.culvert_partner:
                        break
                    partner = lv.culvert_partner[nxt]
                    p_open = lv.grid[partner].open_side
                    if not p_open or partner in visited:
                        break
                    path.append(nxt)
                    visited.add(nxt)
                    cur = partner
                    heading = p_open
                    path.append(cur)
                    visited.add(cur)
                    continue
                elif nt.kind == "Merge":
                    if nt.merge_out is None or in_side not in nt.sides or in_side == nt.merge_out:
                        break
                    out_d = nt.merge_out
                else:
                    if len(nt.sides) != 2 or in_side not in nt.sides:
                        break
                    out_d = nt.sides[1] if nt.sides[0] == in_side else nt.sides[0]
                if nxt in visited:
                    break
                path.append(nxt)
                visited.add(nxt)
                cur = nxt
                heading = out_d
                continue

            # Empty cell: if already placed, try straight/merge compatibility
            if nxt in visited:
                break
            if nxt in placed:
                ep = placed[nxt]
                if len(ep.sides) == 2 and in_side in ep.sides:
                    out_d = ep.sides[1] if ep.sides[0] == in_side else ep.sides[0]
                    path.append(nxt)
                    visited.add(nxt)
                    cur = nxt
                    heading = out_d
                    continue
                elif len(ep.sides) == 3 and in_side in ep.sides and in_side != ep.merge_out:
                    path.append(nxt)
                    visited.add(nxt)
                    cur = nxt
                    heading = ep.merge_out
                    continue
                elif len(ep.sides) == 2 and in_side not in ep.sides:
                    # Try merging into existing tile toward goal
                    s3 = tuple(sorted((ep.sides[0], ep.sides[1], in_side)))
                    cands = [d for d in ep.sides if OPP[d] in s3]
                    if cands:
                        out_d = min(cands, key=lambda d: abs(nxt[0] + DELTA[d][0] - goal[0]) + abs(nxt[1] + DELTA[d][1] - goal[1]))
                        path.append(nxt)
                        visited.add(nxt)
                        cur = nxt
                        heading = out_d
                        continue
                break

            # Choose greedy exit toward goal
            cands = []
            for d in DIRS:
                if d == in_side:
                    continue
                if not _can_exit_direction(lv, nxt[0], nxt[1], d):
                    continue
                tx, ty = nxt[0] + DELTA[d][0], nxt[1] + DELTA[d][1]
                md = abs(tx - goal[0]) + abs(ty - goal[1])
                if mode == "straight":
                    tie = (0 if d == heading else 1, 0 if d in ("E", "W") else 1, DIRS.index(d))
                elif mode == "hv":
                    tie = (0 if d in ("E", "W") else 1, 0 if d == heading else 1, DIRS.index(d))
                else:  # vh
                    tie = (0 if d in ("N", "S") else 1, 0 if d == heading else 1, DIRS.index(d))
                cands.append((md, tie, d))
            if not cands:
                break
            cands.sort()
            out_d = cands[0][2]
            path.append(nxt)
            visited.add(nxt)
            cur = nxt
            heading = out_d

        if not ok:
            return False
        if not _lay_path_on_map(lv, path, placed, b.heading):
            return False

    if len(placed) > lv.budget_total:
        return False
    won, _, _, _ = simulate(lv, placed, set())
    return won


def _greedy_shortest_bfs(lv: Level) -> bool:
    """Connects each boat 1..K along its independent shortest BFS path (ignoring timing/collisions)."""
    placed: Dict[Tuple[int, int], PlacedPiece] = {}
    sorted_boats = sorted(lv.boats, key=lambda b: b.n)

    for b_idx, b in enumerate(sorted_boats):
        slot = lv.slots[b_idx]
        goal = (slot.x, slot.y, slot.in_dir)
        start = (b.x, b.y, b.heading)
        q = deque([start])
        parent: Dict[Tuple[int, int, str], Optional[Tuple[int, int, str]]] = {start: None}
        found = None
        while q:
            x, y, h = q.popleft()
            if (x, y, h) == goal:
                found = (x, y, h)
                break
            dx, dy = DELTA[h]
            nx, ny = x + dx, y + dy
            if not lv.in_bounds(nx, ny):
                continue
            nt = lv.grid[(nx, ny)]
            if nt.kind in ("Bank", "Mother"):
                continue
            in_side = OPP[h]
            if nt.kind == "Empty":
                for d in DIRS:
                    if d == in_side:
                        continue
                    if not _can_exit_direction(lv, nx, ny, d):
                        continue
                    st = (nx, ny, d)
                    if st not in parent:
                        parent[st] = (x, y, h)
                        q.append(st)
            elif nt.kind == "Current":
                if nt.flow_dir and in_side == OPP[nt.flow_dir]:
                    st = (nx, ny, nt.flow_dir)
                    if st not in parent:
                        parent[st] = (x, y, h)
                        q.append(st)
            elif nt.kind == "Culvert":
                if nt.open_side == in_side and (nx, ny) in lv.culvert_partner:
                    partner = lv.culvert_partner[(nx, ny)]
                    p_open = lv.grid[partner].open_side
                    if p_open:
                        st = (partner[0], partner[1], p_open)
                        if st not in parent:
                            parent[st] = (x, y, h)
                            q.append(st)
            elif nt.kind == "Merge":
                if nt.merge_out and in_side in nt.sides and in_side != nt.merge_out:
                    st = (nx, ny, nt.merge_out)
                    if st not in parent:
                        parent[st] = (x, y, h)
                        q.append(st)
            else:
                if len(nt.sides) == 2 and in_side in nt.sides:
                    out_d = nt.sides[1] if nt.sides[0] == in_side else nt.sides[0]
                    st = (nx, ny, out_d)
                    if st not in parent:
                        parent[st] = (x, y, h)
                        q.append(st)
        if found is None:
            return False
        states = []
        s = found
        while s is not None:
            states.append(s)
            s = parent[s]
        states.reverse()
        # Apply edges cleanly (skipping culvert teleport jump inside _lay_path_on_map)
        for k in range(1, len(states)):
            px, py, ph = states[k - 1]
            cx, cy, ch = states[k]
            if lv.grid[(cx, cy)].kind != "Empty":
                continue
            in_side = OPP[ph]
            out_d = ch
            pos = (cx, cy)
            if pos not in placed:
                placed[pos] = PlacedPiece(sides=tuple(sorted((in_side, out_d))))
            else:
                ep = placed[pos]
                if in_side in ep.sides and out_d in ep.sides:
                    continue
                if len(ep.sides) == 2 and in_side not in ep.sides:
                    s3 = tuple(sorted((ep.sides[0], ep.sides[1], in_side)))
                    if out_d in s3 and OPP[out_d] in s3:
                        placed[pos] = PlacedPiece(sides=s3, merge_out=out_d)
                    else:
                        return False
                elif len(ep.sides) == 3 and in_side in ep.sides and ep.merge_out == out_d:
                    continue
                else:
                    return False

    if len(placed) > lv.budget_total:
        return False
    won, _, _, _ = simulate(lv, placed, set())
    return won


def greedy_can_solve(lv: Level, include_bfs: bool = True) -> Tuple[bool, Optional[str]]:
    for mode in ("straight", "hv", "vh"):
        if _greedy_walk_variant(lv, mode):
            return True, f"greedy_{mode}"
    if include_bfs and _greedy_shortest_bfs(lv):
        return True, "greedy_shortest_bfs"
    return False, None


def greedy_detail(lv: Level) -> Dict[str, Optional[str]]:
    dir_fail_by = None
    for mode in ("straight", "hv", "vh"):
        if _greedy_walk_variant(lv, mode):
            dir_fail_by = f"greedy_{mode}"
            break
    bfs_by = "greedy_shortest_bfs" if _greedy_shortest_bfs(lv) else None
    return {"directional": dir_fail_by, "bfs": bfs_by}


def check_no_redundant(
    lv: Level,
    base_shortest_len: int,
    base_stats: SimStats,
    ablation_node_limit: int = 80000,
) -> Tuple[bool, List[str]]:
    """Verifies every fixed interior tile / mechanic unit is strictly necessary."""
    starts = {(b.x, b.y) for b in lv.boats}
    slots = {(s.x, s.y) for s in lv.slots}
    issues: List[str] = []

    # Group Culverts by pairId so both doors are ablated together
    culvert_groups: Dict[int, Set[Tuple[int, int]]] = {}
    units: List[Tuple[str, Set[Tuple[int, int]]]] = []
    for y in range(lv.height):
        for x in range(lv.width):
            if (x, y) in starts or (x, y) in slots:
                continue
            t = lv.grid[(x, y)]
            if t.kind in ("Bank", "Empty", "Mother"):
                continue
            if t.kind == "Culvert":
                culvert_groups.setdefault(t.pair_id, set()).add((x, y))
            else:
                units.append((f"{t.kind}@{(x, y)}", {(x, y)}))

    for pid, cells in sorted(culvert_groups.items()):
        units.append((f"CulvertPair{pid}@{sorted(cells)}", cells))

    # First ensure every obstacle mechanic in the grid is actively triggered in base solution
    for y in range(lv.height):
        for x in range(lv.width):
            t = lv.grid[(x, y)]
            pos = (x, y)
            if t.kind == "Hyacinth" and pos not in base_stats.cleared_hyacinths:
                issues.append(f"Hyacinth@{pos} not cleared")
            elif t.kind == "Bell" and pos not in base_stats.rung_bells:
                issues.append(f"Bell@{pos} not rung")
            elif t.kind == "Gate" and pos not in base_stats.traversed_gates:
                issues.append(f"Gate@{pos} not traversed")
            elif t.kind == "Culvert" and pos not in base_stats.traversed_culverts:
                issues.append(f"Culvert@{pos} not traversed")
            elif t.kind == "Current" and pos not in base_stats.boosted_currents:
                issues.append(f"Current@{pos} not boosted")
            elif t.kind == "Merge" and pos not in base_stats.traversed_fixed_merges:
                issues.append(f"FixedMerge@{pos} not traversed")
            elif t.kind == "Channel" and t.is_fixed and pos not in starts and pos not in slots:
                if pos not in base_stats.traversed_fixed_channels:
                    issues.append(f"FixedChannel@{pos} not traversed")

    if issues:
        return False, issues

    for label, cells in units:
        ablated = lv.clone_with_removed_cells(cells)
        kinds = {lv.grid[c].kind for c in cells}
        if "Bell" in kinds:
            # Removing a Bell must make level unsolvable under tight budget (proving the Bell/Gate pairing is needed)
            r = solve_level(
                ablated,
                max_solutions=1,
                budget_override=base_shortest_len,
                node_limit=ablation_node_limit,
                use_iterative_deepening=False,
                count_beyond_shortest=False,
            )
            if r.solvable:
                issues.append(f"Redundant {label} (still solvable in <= {base_shortest_len})")
        elif "Gate" in kinds:
            # Removing a closed Gate turns a wall into open air (always easier), so instead test:
            # keeping the Gate WITHOUT any Bell on its channel must make the level unsolvable (cannot bypass!).
            g_pos = next(iter(cells))
            g_ch = lv.grid[g_pos].channel_id
            g_init = lv.grid[g_pos].initial_open
            if not g_init:
                bell_cells = {
                    p for p, t in lv.grid.items() if t.kind == "Bell" and t.channel_id == g_ch
                }
                if not bell_cells:
                    issues.append(f"Unlinked closed {label}")
                else:
                    no_bell_lv = lv.clone_with_removed_cells(bell_cells)
                    r = solve_level(
                        no_bell_lv,
                        max_solutions=1,
                        budget_override=base_shortest_len,
                        node_limit=ablation_node_limit,
                        use_iterative_deepening=False,
                        count_beyond_shortest=False,
                    )
                    if r.solvable:
                        issues.append(f"Bypassable {label} (solvable without channel {g_ch} Bell)")
        else:
            r = solve_level(
                ablated,
                max_solutions=1,
                budget_override=base_shortest_len,
                node_limit=ablation_node_limit,
                use_iterative_deepening=False,
                count_beyond_shortest=False,
            )
            if r.solvable:
                issues.append(f"Redundant {label} (still solvable in <= {base_shortest_len})")
            elif r.hit_node_limit:
                issues.append(f"Inconclusive ablation for {label} (node limit)")

    return len(issues) == 0, issues


def self_test_existing_levels() -> None:
    import glob
    import json

    levels_dir = os.path.join("Assets", "_Game", "Resources", "Levels")
    files = sorted(glob.glob(os.path.join(levels_dir, "w*.json")))
    passed = 0
    for f in files:
        with open(f, encoding="utf-8") as fp:
            lv = parse_level_dict(json.load(fp))
        errs = validate_level_invariants(lv)
        won, reason, tick, stats = simulate(lv, lv.solution_pieces, lv.solution_anchors)
        if errs or not won:
            print(f"FAIL {lv.id}: errs={errs} won={won} reason={reason} T{tick}")
        else:
            passed += 1
    print(f"sim_core self-test: {passed}/{len(files)} passed")
    assert passed == len(files), "sim_core diverged from existing levels!"


if __name__ == "__main__":
    self_test_existing_levels()
