// LevelGridPreviewDrawer.cs — IMGUI grid preview renderer for FloatMarketToolWindow.
// Draws outer land border, open-water playfield, boats, Mother/slots, fixed tiles,
// mechanics (Hyacinth, Current, Bell, Gate, Culvert pairs), and optional solution overlay.

using System.Collections.Generic;
using GheGame.Core;
using UnityEditor;
using UnityEngine;

namespace GheGame.Editor.LevelGen
{
    public static class LevelGridPreviewDrawer
    {
        private static readonly Color ColSand = new Color(0.86f, 0.75f, 0.49f);
        private static readonly Color ColWater = new Color(0.14f, 0.44f, 0.52f);
        private static readonly Color ColGridLine = new Color(1f, 1f, 1f, 0.16f);
        private static readonly Color ColMother = new Color(0.68f, 0.25f, 0.18f);
        private static readonly Color ColSlot = new Color(0.24f, 0.65f, 0.68f);
        private static readonly Color ColFixed = new Color(0.95f, 0.90f, 0.76f);
        private static readonly Color ColHyacinth = new Color(0.22f, 0.72f, 0.34f);
        private static readonly Color ColCurrent = new Color(0.24f, 0.86f, 0.96f);
        private static readonly Color ColChan0 = new Color(0.96f, 0.52f, 0.12f); // Orange
        private static readonly Color ColChan1 = new Color(0.68f, 0.32f, 0.90f); // Purple
        private static readonly Color ColCulv0 = new Color(0.12f, 0.80f, 0.76f); // Teal
        private static readonly Color ColCulv1 = new Color(0.94f, 0.36f, 0.62f); // Pink
        private static readonly Color ColSol = new Color(1.00f, 0.92f, 0.24f, 0.92f);
        private static readonly Color[] BoatCols =
        {
            new Color(0.88f, 0.24f, 0.20f),
            new Color(0.96f, 0.78f, 0.18f),
            new Color(0.22f, 0.50f, 0.92f)
        };

        public static void DrawPreview(Rect area, Level level, bool showSolutionOverlay)
        {
            EditorGUI.DrawRect(area, new Color(0.11f, 0.14f, 0.16f));
            if (level == null || level.Grid == null)
            {
                GUI.Label(area, "Không có dữ liệu màn để preview.", EditorStyles.centeredGreyMiniLabel);
                return;
            }

            float pad = 10f;
            int w = level.Width;
            int h = level.Height;
            float cellSize = Mathf.Min((area.width - pad * 2f) / w, (area.height - pad * 2f) / h);
            float boardW = cellSize * w;
            float boardH = cellSize * h;
            float originX = area.x + (area.width - boardW) * 0.5f;
            float originY = area.y + (area.height - boardH) * 0.5f;

            var centerStyle = new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Mathf.RoundToInt(cellSize * 0.40f), 9, 16)
            };
            var miniStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Mathf.RoundToInt(cellSize * 0.24f), 7, 10)
            };

            var culvCenters = new Dictionary<int, List<Vector2>>();

            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    Rect r = new Rect(originX + x * cellSize, originY + y * cellSize, cellSize, cellSize);
                    Tile t = level.Grid[x, y];

                    // Base cell color
                    Color bg = t.Kind == TileKind.Bank ? ColSand : (t.Kind == TileKind.Mother ? ColMother : ColWater);
                    EditorGUI.DrawRect(r, bg);

                    // Subtle grid border
                    Handles.color = ColGridLine;
                    Handles.DrawLine(new Vector3(r.xMin, r.yMin), new Vector3(r.xMax, r.yMin));
                    Handles.DrawLine(new Vector3(r.xMin, r.yMin), new Vector3(r.xMin, r.yMax));

                    // Coordinate on perimeter border
                    if (t.Kind == TileKind.Bank && (y == 0 || x == 0))
                    {
                        miniStyle.normal.textColor = new Color(0.25f, 0.20f, 0.12f, 0.7f);
                        GUI.Label(r, y == 0 && x == 0 ? "" : (y == 0 ? x.ToString() : y.ToString()), miniStyle);
                        continue;
                    }

                    Vector2 c = r.center;
                    if (t.Kind == TileKind.Mother)
                    {
                        centerStyle.normal.textColor = Color.white;
                        GUI.Label(r, "G", centerStyle);
                    }
                    else if (t.Kind == TileKind.Hyacinth)
                    {
                        EditorGUI.DrawRect(Inset(r, cellSize * 0.14f), ColHyacinth);
                        centerStyle.normal.textColor = Color.white;
                        GUI.Label(r, t.HasSide(Dir.N) ? "H" : "h", centerStyle);
                    }
                    else if (t.Kind == TileKind.Current)
                    {
                        EditorGUI.DrawRect(Inset(r, cellSize * 0.16f), ColCurrent);
                        centerStyle.normal.textColor = new Color(0.06f, 0.20f, 0.28f);
                        GUI.Label(r, DirArrow(t.FlowDir ?? Dir.E), centerStyle);
                    }
                    else if (t.Kind == TileKind.Bell)
                    {
                        Color cc = t.ChannelId == 0 ? ColChan0 : ColChan1;
                        DrawCircle(c, cellSize * 0.30f, cc);
                        centerStyle.normal.textColor = Color.white;
                        GUI.Label(r, "B", centerStyle);
                    }
                    else if (t.Kind == TileKind.Gate)
                    {
                        Color cc = t.ChannelId == 0 ? ColChan0 : ColChan1;
                        EditorGUI.DrawRect(Inset(r, cellSize * 0.12f), cc);
                        centerStyle.normal.textColor = Color.white;
                        GUI.Label(r, t.InitialOpen ? "O" : "X", centerStyle);
                    }
                    else if (t.Kind == TileKind.Culvert)
                    {
                        Color cc = t.PairId == 0 ? ColCulv0 : ColCulv1;
                        DrawCircle(c, cellSize * 0.34f, cc);
                        centerStyle.normal.textColor = Color.white;
                        GUI.Label(r, "O" + DirArrow(t.OpenSide ?? Dir.E), centerStyle);
                        if (!culvCenters.TryGetValue(t.PairId, out var pts))
                        {
                            pts = new List<Vector2>(2);
                            culvCenters[t.PairId] = pts;
                        }
                        pts.Add(c);
                    }
                    else if (t.Kind == TileKind.Merge)
                    {
                        DrawSides(c, cellSize * 0.45f, t.Sides, ColFixed, 4f);
                        DrawCircle(c, cellSize * 0.16f, new Color(0.95f, 0.62f, 0.20f));
                    }
                    else if (t.Kind == TileKind.Channel)
                    {
                        DrawSides(c, cellSize * 0.46f, t.Sides, ColFixed, 3f);
                    }
                }
            }

            // Draw dashed Culvert pair connector lines
            Handles.BeginGUI();
            foreach (var kv in culvCenters)
            {
                if (kv.Value.Count == 2)
                {
                    Handles.color = kv.Key == 0 ? ColCulv0 : ColCulv1;
                    Handles.DrawDottedLine(kv.Value[0], kv.Value[1], 4f);
                }
            }
            Handles.EndGUI();

            // Draw Dock Slots
            for (int i = 0; i < level.Slots.Count; i++)
            {
                Cell sc = level.Slots[i].Pos;
                Rect sr = new Rect(originX + sc.X * cellSize, originY + sc.Y * cellSize, cellSize, cellSize);
                EditorGUI.DrawRect(Inset(sr, cellSize * 0.18f), ColSlot);
                centerStyle.normal.textColor = Color.white;
                GUI.Label(sr, "s" + (i + 1), centerStyle);
            }

            // Optional solution path & anchor overlay
            if (showSolutionOverlay && level.Solution != null)
            {
                if (level.Solution.Pieces != null)
                {
                    for (int i = 0; i < level.Solution.Pieces.Count; i++)
                    {
                        PlacedPiece p = level.Solution.Pieces[i];
                        Vector2 pc = new Vector2(originX + (p.Pos.X + 0.5f) * cellSize, originY + (p.Pos.Y + 0.5f) * cellSize);
                        DrawSides(pc, cellSize * 0.48f, p.Sides, ColSol, 3.5f);
                        if (p.Sides.Length == 3) DrawCircle(pc, cellSize * 0.14f, Color.white);
                    }
                }
                if (level.Solution.Anchors != null)
                {
                    for (int i = 0; i < level.Solution.Anchors.Count; i++)
                    {
                        Cell a = level.Solution.Anchors[i];
                        Rect ar = new Rect(originX + a.X * cellSize, originY + a.Y * cellSize, cellSize, cellSize);
                        DrawCircle(ar.center, cellSize * 0.25f, new Color(0.15f, 0.15f, 0.18f, 0.92f));
                        centerStyle.normal.textColor = ColSol;
                        GUI.Label(ar, "A", centerStyle);
                    }
                }
            }

            // Draw Boat starts on top
            for (int i = 0; i < level.Boats.Count; i++)
            {
                BoatDef b = level.Boats[i];
                Rect br = new Rect(originX + b.Start.X * cellSize, originY + b.Start.Y * cellSize, cellSize, cellSize);
                Color bc = BoatCols[Mathf.Clamp(b.N - 1, 0, BoatCols.Length - 1)];
                DrawCircle(br.center, cellSize * 0.36f, bc);
                centerStyle.normal.textColor = b.N == 2 ? Color.black : Color.white;
                GUI.Label(br, b.N + DirArrow(b.Heading), centerStyle);
            }
        }

        private static Rect Inset(Rect r, float d) => new Rect(r.x + d, r.y + d, r.width - d * 2f, r.height - d * 2f);

        private static void DrawCircle(Vector2 center, float radius, Color color)
        {
            Handles.BeginGUI();
            Handles.color = color;
            Handles.DrawSolidDisc(center, Vector3.forward, radius);
            Handles.EndGUI();
        }

        private static void DrawSides(Vector2 center, float len, Dir[] sides, Color color, float width)
        {
            if (sides == null) return;
            Handles.BeginGUI();
            Handles.color = color;
            for (int i = 0; i < sides.Length; i++)
            {
                Cell d = sides[i].Delta();
                Vector2 end = center + new Vector2(d.X * len, d.Y * len);
                Handles.DrawAAPolyLine(width, center, end);
            }
            Handles.EndGUI();
        }

        private static string DirArrow(Dir d)
        {
            switch (d)
            {
                case Dir.N: return "↑";
                case Dir.E: return "→";
                case Dir.S: return "↓";
                case Dir.W: return "←";
                default: return "→";
            }
        }
    }
}
