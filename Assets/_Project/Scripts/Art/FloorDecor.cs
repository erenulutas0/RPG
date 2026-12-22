using System;
using System.Collections.Generic;

namespace Cryptforge.Art
{
    // Where a floor's decor is drawn, back to front (FloorDecorView gives each its order in the scene).
    public enum FloorDecorLayer : byte
    {
        // Behind an enclosed floor, past its walls; may turn.
        Far = 0,
        // Flat on the paving, under every ring, warning and actor.
        Ground = 1,
        // A light's or a shade's pool on the ground, over Ground; may flicker.
        Glow = 2,
        // On an enclosed floor's walls.
        Wall = 3,
        // Stands on an enclosed floor and sorts with the actors.
        Standing = 4,
        // Along the court's outer edge, open to the void.
        Rim = 5,
        // Over the actors, past a floor's south edge.
        Over = 6
    }

    // One placed picture of a floor's decor: the floor point it is placed at and its height there, its box round that drawn
    // point, its place on the floor's page (U0 > U1 when mirrored), its tint, how much its light breathes (0-1) and how fast
    // it turns (degrees a second). Public fields: FloorDecorSet serialises them, Tools/ArtReview/PackFloorDecor.py writes them.
    [Serializable]
    public struct FloorDecorPiece
    {
        public FloorDecorLayer Layer;
        public float X, Y, Lift;
        public float Left, Bottom, Width, Height;
        public float U0, V0, U1, V1;
        public byte R, G, B, A;
        public float Flicker, Spin;

        public float DrawnX => X;
        public float DrawnY => Y * .5f + Lift;
        public Rgba Colour => new Rgba(R, G, B, A);
    }

    // A floor's decor as meshes, planned once from its pieces, engine-free: the pictures of one layer are one mesh on the
    // floor's one page, in the order they are listed, so a layer is one draw. Presentation only; no rule reads it.
    //   On the court (floors 1-3) ground and glow end where the floor does: the pit, the void and the notch beside the gate
    // are cut out (CourtFaces). On an enclosed floor the walls are drawn over them.
    public sealed class FloorDecorPlan
    {
        // Glow that flickers: its mesh's vertices belong to these pieces, index for index.
        public readonly List<int> FlameOwners = new List<int>();
        // Pieces drawn on their own: the turning ones and those that stand among the actors.
        public readonly List<int> Turning = new List<int>();
        public readonly List<int> Standing = new List<int>();

        public OpenMapGreyboxMesh Far { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Ground { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Flame { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Wall { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Rim { get; } = new OpenMapGreyboxMesh();
        public OpenMapGreyboxMesh Over { get; } = new OpenMapGreyboxMesh();
        public int VertexCount => Far.VertexCount + Ground.VertexCount + Flame.VertexCount + Wall.VertexCount + Rim.VertexCount + Over.VertexCount;

        private FloorDecorPlan() { }

        public static FloorDecorPlan Build(IReadOnlyList<FloorDecorPiece> pieces, bool court)
        {
            if (pieces == null)
                throw new ArgumentNullException(nameof(pieces));
            var plan = new FloorDecorPlan();
            // The ground's shapes first, then the still pools of light over them, whatever order they are listed in.
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < pieces.Count; i++)
                {
                    FloorDecorPiece piece = pieces[i];
                    bool glow = piece.Layer == FloorDecorLayer.Glow;
                    if (glow != (pass == 1))
                        continue;
                    switch (piece.Layer)
                    {
                        case FloorDecorLayer.Far:
                            if (piece.Spin != 0f)
                                plan.Turning.Add(i);
                            else
                                Box(plan.Far, piece);
                            break;
                        case FloorDecorLayer.Ground:
                            Lay(plan.Ground, piece, court);
                            break;
                        case FloorDecorLayer.Glow:
                            if (piece.Flicker > 0f)
                            {
                                Lay(plan.Flame, piece, court);
                                while (plan.FlameOwners.Count < plan.Flame.VertexCount)
                                    plan.FlameOwners.Add(i);
                            }
                            else
                                Lay(plan.Ground, piece, court);
                            break;
                        case FloorDecorLayer.Wall:
                            Box(plan.Wall, piece);
                            break;
                        case FloorDecorLayer.Standing:
                            plan.Standing.Add(i);
                            break;
                        case FloorDecorLayer.Rim:
                            Box(plan.Rim, piece);
                            break;
                        case FloorDecorLayer.Over:
                            Box(plan.Over, piece);
                            break;
                        default:
                            throw new ArgumentOutOfRangeException(nameof(pieces), piece.Layer, "Unknown decor layer.");
                    }
                }
            return plan;
        }

        // How bright a flickering light stands at a moment: 1 at its fullest, never below 1 - flicker. Each piece has a phase
        // of its own, so two braziers never breathe together.
        public static float Breath(float flicker, int piece, float seconds)
        {
            float phase = piece * 2.399f;
            float wave = .5f + .3f * (float)Math.Sin(seconds * 7.3f + phase) + .2f * (float)Math.Sin(seconds * 13.1f + phase * 1.7f);
            return 1f - flicker * wave;
        }

        private static void Lay(OpenMapGreyboxMesh mesh, in FloorDecorPiece piece, bool court)
        {
            if (court)
                CourtFaces.Clip(mesh, piece);
            else
                Box(mesh, piece);
        }

        // The whole picture as one quad.
        internal static void Box(OpenMapGreyboxMesh mesh, in FloorDecorPiece piece)
        {
            float x0 = piece.DrawnX + piece.Left, y0 = piece.DrawnY + piece.Bottom;
            float x1 = x0 + piece.Width, y1 = y0 + piece.Height;
            Rgba colour = piece.Colour;
            int a = mesh.Vertex(x0, y0, piece.U0, piece.V0, colour);
            mesh.Vertex(x1, y0, piece.U1, piece.V0, colour);
            mesh.Vertex(x1, y1, piece.U1, piece.V1, colour);
            mesh.Vertex(x0, y1, piece.U0, piece.V1, colour);
            mesh.Quad(a, a + 1, a + 2, a + 3);
        }
    }

    // The court's walking surface as it is drawn: convex faces that never overlap and together cover it - its rooms with the
    // four cut corners, the gate's causeway and landing with the ramp's rise, and the bridge up to the court's south edge.
    // From FoundryMap's own bounds, so a flat picture on the ground ends where the floor does.
    public static class CourtFaces
    {
        private const float Tiny = 1e-4f;
        // Each face's corners x, y, x, y... counter-clockwise on the screen.
        private static readonly float[][] Faces = BuildFaces();
        public static int Count => Faces.Length;

        // How many faces hold a drawn point (0 off the floor, 1 on it; 2 only on a shared edge).
        public static int Holding(float x, float y)
        {
            int holding = 0;
            foreach (float[] face in Faces)
            {
                bool inside = true;
                for (int i = 0; i < face.Length && inside; i += 2)
                {
                    int j = (i + 2) % face.Length;
                    inside = Side(face[i], face[i + 1], face[j], face[j + 1], x, y) >= 0f;
                }
                if (inside)
                    holding++;
            }
            return holding;
        }

        // The part of a picture's box that lies on the floor: the box itself when all of it does, else a fan a face.
        internal static void Clip(OpenMapGreyboxMesh mesh, in FloorDecorPiece piece)
        {
            float x0 = piece.DrawnX + piece.Left, y0 = piece.DrawnY + piece.Bottom, x1 = x0 + piece.Width, y1 = y0 + piece.Height;
            var parts = new List<List<float>>();
            float covered = 0f;
            foreach (float[] face in Faces)
            {
                var part = new List<float> { x0, y0, x1, y0, x1, y1, x0, y1 };
                for (int i = 0; i < face.Length && part.Count > 0; i += 2)
                {
                    int j = (i + 2) % face.Length;
                    part = Cut(part, face[i], face[i + 1], face[j], face[j + 1]);
                }
                float area = Area(part);
                if (area <= Tiny)
                    continue;
                covered += area;
                parts.Add(part);
            }
            if (covered >= piece.Width * piece.Height * .9999f)
            {
                FloorDecorPlan.Box(mesh, piece);
                return;
            }
            Rgba colour = piece.Colour;
            foreach (List<float> part in parts)
            {
                int first = mesh.VertexCount;
                for (int i = 0; i < part.Count; i += 2)
                    mesh.Vertex(part[i], part[i + 1], piece.U0 + (piece.U1 - piece.U0) * (part[i] - x0) / piece.Width,
                        piece.V0 + (piece.V1 - piece.V0) * (part[i + 1] - y0) / piece.Height, colour);
                for (int i = 2; i < part.Count / 2; i++)
                    mesh.Triangle(first, first + i - 1, first + i);
            }
        }

        private static float[][] BuildFaces()
        {
            var faces = new List<float[]>();
            for (int room = 0; room < FoundryMap.RectangleCount; room++)
            {
                float west = FoundryMap.Bound(room, 0), south = FoundryMap.Bound(room, 1), east = FoundryMap.Bound(room, 2), north = FoundryMap.Bound(room, 3);
                if (west < FoundryMap.East)
                {
                    // The court proper, inside FoundryMap.CourtPlane's four cuts.
                    List<float> part = Rectangle(west, south, east, north);
                    part = Keep(part, 1f, 1f, FoundryMap.West + FoundryMap.South + FoundryMap.CornerCut);
                    part = Keep(part, -1f, 1f, -(FoundryMap.East - FoundryMap.South - FoundryMap.CornerCut));
                    part = Keep(part, -1f, -1f, -(FoundryMap.East + FoundryMap.North - FoundryMap.NorthCornerCut));
                    part = Keep(part, 1f, -1f, FoundryMap.West - FoundryMap.North + FoundryMap.NorthCornerCut);
                    Add(faces, part);
                    continue;
                }
                // Past the court the ramp rises between two lines of u: a face each side of them, so every edge stays straight.
                float from = west;
                foreach (float to in new[] { FoundryMap.RampStart, FoundryMap.RampEnd, east })
                {
                    float end = Math.Min(to, east);
                    if (end > from)
                    {
                        Add(faces, Rectangle(from, south, end, north));
                        from = end;
                    }
                }
            }
            // The bridge in its own axes (s = u + v, d = u - v), as far as the court's south edge.
            var bridge = new List<float>();
            void Corner(float s, float d)
            {
                bridge.Add((s + d) * .5f);
                bridge.Add((s - d) * .5f);
            }
            Corner(FoundryMap.BridgeStart, -FoundryMap.BridgeHalfWidth);
            Corner(FoundryMap.BridgeStart, FoundryMap.BridgeHalfWidth);
            Corner(FoundryMap.BridgeEnd, FoundryMap.BridgeHalfWidth);
            Corner(FoundryMap.BridgeEnd, -FoundryMap.BridgeHalfWidth);
            Add(faces, Keep(bridge, 0f, -1f, -FoundryMap.South));
            return faces.ToArray();
        }

        private static List<float> Rectangle(float west, float south, float east, float north) =>
            new List<float> { west, south, east, south, east, north, west, north };

        // The part of a polygon where a*u + b*v >= least.
        private static List<float> Keep(List<float> polygon, float a, float b, float least)
        {
            var kept = new List<float>(polygon.Count + 4);
            for (int i = 0; i < polygon.Count; i += 2)
            {
                int j = (i + 2) % polygon.Count;
                float u = polygon[i], v = polygon[i + 1], nextU = polygon[j], nextV = polygon[j + 1];
                float here = a * u + b * v - least, there = a * nextU + b * nextV - least;
                if (here >= 0f)
                {
                    kept.Add(u);
                    kept.Add(v);
                }
                if (here >= 0f != there >= 0f)
                {
                    float share = here / (here - there);
                    kept.Add(u + (nextU - u) * share);
                    kept.Add(v + (nextV - v) * share);
                }
            }
            return kept;
        }

        // A face of the floor in design units, projected as FoundrySurface.Project does.
        private static void Add(List<float[]> faces, List<float> design)
        {
            if (design.Count < 6)
                return;
            var face = new float[design.Count];
            for (int i = 0; i < design.Count; i += 2)
            {
                FoundryMap.ToFloor(design[i], design[i + 1], out float x, out float y);
                face[i] = x;
                face[i + 1] = y * .5f + FoundryMap.RampHeight(design[i]);
            }
            faces.Add(face);
        }

        private static float Side(float ax, float ay, float bx, float by, float x, float y) => (bx - ax) * (y - ay) - (by - ay) * (x - ax);

        // The part of a polygon on the left of the line from a to b.
        private static List<float> Cut(List<float> polygon, float ax, float ay, float bx, float by)
        {
            // Side is linear, so it is the plane a*x + b*y >= c of Keep.
            return Keep(polygon, -(by - ay), bx - ax, -(by - ay) * ax + (bx - ax) * ay);
        }

        private static float Area(List<float> polygon)
        {
            float twice = 0f;
            for (int i = 0; i < polygon.Count; i += 2)
            {
                int j = (i + 2) % polygon.Count;
                twice += (polygon[i] - polygon[0]) * (polygon[j + 1] - polygon[1]) - (polygon[j] - polygon[0]) * (polygon[i + 1] - polygon[1]);
            }
            return Math.Abs(twice) * .5f;
        }
    }
}
