using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Cryptforge.Art;
using Cryptforge.Combat;
using NUnit.Framework;

namespace Cryptforge.Tests
{
    // docs/65 step B1 on demand (2026-12-05), docs/65 3.5's micro-benchmark on the desktop: the hero's field rebuilt as the
    // hero walks layout A from E to S and back at 3.5 units a second, at 60 frames a second, with 40 enemies stepping each
    // frame as PackMotion will on the open map through B0's seam (the stopping point turned until IsStoppingPoint holds,
    // the pursuit down the field, the step's sight check, the leash and a respawn from the ring by path). It times the
    // rebuild apart from the enemies' frame, and the rebuild from every walker node of each layout, whole and bounded to
    // the leash's 24 units. Explicit, so a plain `dotnet test` skips it:
    //
    //   dotnet test Tools/CombatChecks -c Release -p:NuGetAudit=false --filter "FullyQualifiedName~OpenMapBenchmark"
    //
    // Writes TestResults/openmap/benchmark.md (OPENMAP_OUT overrides the folder).
    [Explicit("docs/65 B1's micro-benchmark: run it by name.")]
    public sealed class OpenMapBenchmark
    {
        private const float Frame = 1f / 60f;
        private const float HeroSpeed = 3.5f;
        private const int Enemies = 40;
        // Every enemy's walk (docs/65 1.2 row 2: Tank 0.9, Captain 1.4, Grunt 1.6, Mite 2.2, Runner 3.0) and reach.
        private static readonly float[] Speeds = { .9f, 1.4f, 1.6f, 2.2f, 3f };
        private const float Reach = 1.5f;

        [Test]
        public void TheRebuildWithFortyEnemies()
        {
            var text = new StringBuilder();
            text.Append("# Open map: the hero's field rebuilt, 40 enemies stepping (docs/65 3.5, desktop)\n\n");
            text.Append("Machine: ").Append(Environment.ProcessorCount).Append(" logical processors, ")
                .Append(System.Runtime.InteropServices.RuntimeInformation.OSDescription).Append(", ")
                .Append(System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription).Append(", Release.\n\n");

            // Warm the JIT on a short run, then measure.
            Walk(OpenMapLayouts.CraneWay, 1, out _);
            Walk(OpenMapLayouts.CraneWay, 6, out string walkReport);
            text.Append(walkReport);

            text.Append("\n## The rebuild alone, from every walker node\n\n| Layout | Nodes | Whole: mean | p50 | p99 | max | Bounded to 24 units: mean | p99 |\n|---|---|---|---|---|---|---|---|\n");
            foreach (OpenMapLayout layout in OpenMapLayouts.All)
            {
                OpenMap map = layout.Build();
                var nav = new OpenMapNav(map);
                var field = new OpenMapField(map.NodeCount);
                var nodes = new List<int>();
                for (int node = 0; node < map.NodeCount; node++)
                    if (map.Clear(node))
                        nodes.Add(node);
                foreach (int node in nodes.Take(50))
                    nav.Build(field, node);
                var whole = new List<double>();
                var bounded = new List<double>();
                for (int pass = 0; pass < 3; pass++)
                    foreach (int node in nodes)
                    {
                        long start = Stopwatch.GetTimestamp();
                        nav.Build(field, node);
                        whole.Add(Micro(Stopwatch.GetTimestamp() - start));
                        start = Stopwatch.GetTimestamp();
                        nav.Build(field, node, 240);
                        bounded.Add(Micro(Stopwatch.GetTimestamp() - start));
                    }
                text.Append("| ").Append(layout.Key).Append(" ").Append(layout.Name).Append(" | ").Append(nodes.Count).Append(" | ")
                    .Append(U(whole.Average())).Append(" | ").Append(U(Percentile(whole, .5))).Append(" | ").Append(U(Percentile(whole, .99)))
                    .Append(" | ").Append(U(whole.Max())).Append(" | ").Append(U(bounded.Average())).Append(" | ").Append(U(Percentile(bounded, .99))).Append(" |\n");
            }
            text.Append("\nTimes in microseconds (Stopwatch, ").Append(Stopwatch.IsHighResolution ? "high resolution" : "low resolution").Append(").\n");
            string folder = OutFolder();
            File.WriteAllText(Path.Combine(folder, "benchmark.md"), text.ToString());
            TestContext.Out.WriteLine(text.ToString());
        }

        // The hero walks E to S and back passes times; 40 enemies step every frame. The report's table.
        private static void Walk(OpenMapLayout layout, int passes, out string report)
        {
            OpenMap map = layout.Build();
            OpenMapNav nav = map.Nav;
            OpenMapSite e = map.Sites[map.SiteIndex(OpenMapSiteKind.Entry, 1)];
            var route = new List<float>();
            nav.WalkLength(nav.SiteField(map.SiteIndex(OpenMapSiteKind.Stair, 1)), e.X, e.Y, HeroMotion.EdgeMargin, route);
            var points = new List<(float X, float Y)>();
            for (int i = 0; i < route.Count; i += 2)
                points.Add((route[i], route[i + 1]));

            // A pursuit an enemy, the costliest case (PackMotion makes one a pack): every enemy asks the seam itself.
            var pursuit = new IPursuit[Enemies];
            var x = new float[Enemies];
            var y = new float[Enemies];
            var speed = new float[Enemies];
            var leash = new float[Enemies];
            for (int i = 0; i < Enemies; i++)
                pursuit[i] = map.NewPursuit();
            float hx = e.X, hy = e.Y;
            int spawned = 0;
            for (int i = 0; i < Enemies; i++)
                Spawn(nav, i, hx, hy, x, y, speed, ref spawned);

            var rebuilds = new List<double>();
            var enemyFrames = new List<double>();
            var frames = new List<double>();
            int retired = 0, frameCount = 0;
            for (int pass = 0; pass < passes; pass++)
            {
                bool back = pass % 2 == 1;
                for (int leg = 0; leg + 1 < points.Count; leg++)
                {
                    (float ax, float ay) = back ? points[points.Count - 1 - leg] : points[leg];
                    (float bx, float by) = back ? points[points.Count - 2 - leg] : points[leg + 1];
                    float length = (float)Math.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                    int steps = Math.Max(1, (int)Math.Ceiling(length / (HeroSpeed * Frame)));
                    for (int step = 1; step <= steps; step++)
                    {
                        hx = ax + (bx - ax) * step / steps;
                        hy = ay + (by - ay) * step / steps;
                        long frameStart = Stopwatch.GetTimestamp();
                        if (nav.TrackHero(hx, hy))
                            rebuilds.Add(Micro(Stopwatch.GetTimestamp() - frameStart));
                        long enemiesStart = Stopwatch.GetTimestamp();
                        for (int i = 0; i < Enemies; i++)
                        {
                            if (nav.StepLeash(ref leash[i], x[i], y[i], hx, hy, Frame))
                            {
                                retired++;
                                leash[i] = 0f;
                                Spawn(nav, i, hx, hy, x, y, speed, ref spawned);
                                continue;
                            }
                            // Its stopping point at its reach on the line from the hero, turned to stand in the hero's sight.
                            float dx = x[i] - hx, dy = y[i] - hy, d = (float)Math.Sqrt(dx * dx + dy * dy);
                            if (d < 1e-3f)
                                continue;
                            float tx = hx + dx / d * Reach, ty = hy + dy / d * Reach;
                            Turn(map, hx, hy, x[i], y[i], ref tx, ref ty);
                            if ((tx - x[i]) * (tx - x[i]) + (ty - y[i]) * (ty - y[i]) < .01f)
                                continue;
                            pursuit[i].Target(x[i], y[i], hx, hy, ref tx, ref ty);
                            float rx = tx - x[i], ry = ty - y[i], remaining = (float)Math.Sqrt(rx * rx + ry * ry);
                            float stride = Math.Min(remaining, speed[i] * Frame);
                            if (remaining <= 0f)
                                continue;
                            float nx = x[i] + rx / remaining * stride, ny = y[i] + ry / remaining * stride;
                            if (!map.Segment(x[i], y[i], nx, ny, HeroMotion.EdgeMargin))
                                continue;
                            x[i] = nx;
                            y[i] = ny;
                        }
                        long end = Stopwatch.GetTimestamp();
                        enemyFrames.Add(Micro(end - enemiesStart));
                        frames.Add(Micro(end - frameStart));
                        frameCount++;
                    }
                }
            }
            var text = new StringBuilder();
            text.Append("## Layout ").Append(layout.Key).Append(" ").Append(layout.Name).Append(": E to S and back, ").Append(passes)
                .Append(" walks at 3.5 u/s, 60 fps\n\n");
            text.Append(frameCount).Append(" frames (").Append((frameCount / 60f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" s), ")
                .Append(rebuilds.Count).Append(" rebuilds of the hero's field (")
                .Append((rebuilds.Count / (frameCount / 60f)).ToString("0.00", CultureInfo.InvariantCulture)).Append(" a second), ")
                .Append(retired).Append(" enemies leashed and respawned from the ring.\n\n");
            text.Append("| | mean | p50 | p95 | p99 | max |\n|---|---|---|---|---|---|\n");
            Row(text, "The hero's field rebuilt", rebuilds);
            Row(text, "40 enemies' step (stopping point, pursuit, sight, leash)", enemyFrames);
            Row(text, "The frame's whole open-map cost", frames);
            report = text.ToString();
        }

        // PackMotion.TurnOntoPlatform's turn as it asks the seam (B0): 5 degrees a step both ways, up to half a turn, to the
        // first point IsStoppingPoint holds for, the nearer to the enemy on a tie.
        private static readonly float[] TurnCos = Enumerable.Range(0, 37).Select(s => (float)Math.Cos(s * PackMotion.TurnStepDegrees * Math.PI / 180.0)).ToArray();
        private static readonly float[] TurnSin = Enumerable.Range(0, 37).Select(s => (float)Math.Sin(s * PackMotion.TurnStepDegrees * Math.PI / 180.0)).ToArray();

        private static void Turn(IFloorMap map, float heroX, float heroY, float fromX, float fromY, ref float targetX, ref float targetY)
        {
            if (map.IsStoppingPoint(targetX, targetY, heroX, heroY, HeroMotion.EdgeMargin))
                return;
            float offsetX = targetX - heroX, offsetY = targetY - heroY;
            for (int step = 1; step <= 36; step++)
            {
                float ax = heroX + offsetX * TurnCos[step] - offsetY * TurnSin[step], ay = heroY + offsetX * TurnSin[step] + offsetY * TurnCos[step];
                float cx = heroX + offsetX * TurnCos[step] + offsetY * TurnSin[step], cy = heroY - offsetX * TurnSin[step] + offsetY * TurnCos[step];
                bool anticlockwise = map.IsStoppingPoint(ax, ay, heroX, heroY, HeroMotion.EdgeMargin);
                bool clockwise = map.IsStoppingPoint(cx, cy, heroX, heroY, HeroMotion.EdgeMargin);
                if (!anticlockwise && !clockwise)
                    continue;
                if (anticlockwise && clockwise)
                    anticlockwise = (ax - fromX) * (ax - fromX) + (ay - fromY) * (ay - fromY) <= (cx - fromX) * (cx - fromX) + (cy - fromY) * (cy - fromY);
                targetX = anticlockwise ? ax : cx;
                targetY = anticlockwise ? ay : cy;
                return;
            }
        }

        // An enemy from the ring by path round the hero (the first attempt whose spot is free), of the next role's walk.
        private static void Spawn(OpenMapNav nav, int i, float hx, float hy, float[] x, float[] y, float[] speed, ref int spawned)
        {
            for (int attempt = 0; attempt < OpenMapNav.HordeSpotAttempts; attempt++)
            {
                if (!nav.HordeSpot(spawned, attempt, hx, hy, out float sx, out float sy))
                    break;
                bool clear = true;
                for (int j = 0; j < x.Length && clear; j++)
                    clear = j == i || (x[j] - sx) * (x[j] - sx) + (y[j] - sy) * (y[j] - sy) >= .8f * .8f;
                if (!clear)
                    continue;
                x[i] = sx;
                y[i] = sy;
                break;
            }
            speed[i] = Speeds[spawned % Speeds.Length];
            spawned++;
        }

        private static void Row(StringBuilder text, string what, List<double> values)
        {
            if (values.Count == 0)
            {
                text.Append("| ").Append(what).Append(" | - | - | - | - | - |\n");
                return;
            }
            text.Append("| ").Append(what).Append(" | ").Append(U(values.Average())).Append(" | ").Append(U(Percentile(values, .5)))
                .Append(" | ").Append(U(Percentile(values, .95))).Append(" | ").Append(U(Percentile(values, .99))).Append(" | ")
                .Append(U(values.Max())).Append(" |\n");
        }

        private static double Micro(long ticks) => ticks * 1e6 / Stopwatch.Frequency;

        private static string U(double micro) => micro.ToString("0.0", CultureInfo.InvariantCulture) + " us";

        private static double Percentile(List<double> values, double share)
        {
            var sorted = values.OrderBy(v => v).ToList();
            int index = Math.Min(sorted.Count - 1, (int)Math.Ceiling(share * sorted.Count) - 1);
            return sorted[Math.Max(0, index)];
        }

        internal static string OutFolder()
        {
            string folder = Environment.GetEnvironmentVariable("OPENMAP_OUT");
            if (string.IsNullOrEmpty(folder))
                folder = Path.Combine(LocalisationChecks.Root(), "TestResults", "openmap");
            Directory.CreateDirectory(folder);
            return folder;
        }
    }
}
