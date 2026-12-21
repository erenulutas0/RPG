using System.Globalization;

namespace Cryptforge.TelemetryReport.Tests;

// Made-up testers for the dashboard's sample page and its tests: the same phones from the same seed, their numbers drawn, not
// measured.
internal static class SamplePhones
{
    private static readonly (string Id, string Boss, string[] Killers)[] Floors =
    {
        ("floor_ember_halls", "enemy_forge_warden", new[] { "enemy_grunt_captain", "pit_eruption", "enemy_forge_warden", "enemy_grunt" }),
        ("floor_quicksilver_vaults", "enemy_glass_regent", new[] { "enemy_glass_regent", "enemy_mirror_sentry", "enemy_runner_fast" }),
        ("floor_gloam_gardens", "enemy_rootmother_myrr", new[] { "enemy_rootmother_myrr", "enemy_pollen_wraith" }),
        ("floor_final_swarm", "", new[] { "enemy_tank_fast", "enemy_grunt_fast" })
    };

    private static readonly string[] Shared = { "weapon_magma_mortar", "weapon_forge_bow", "weapon_cinder_saw", "weapon_daggers" };

    public static void Write(string root, int count, int seed, DateTimeOffset opening)
    {
        var random = new Random(seed);
        for (int i = 0; i < count; i++)
        {
            var phone = new ClosedTestReportTests.PhoneWriter();
            double skill = .25 + .5 * random.NextDouble(), keen = .3 + .6 * random.NextDouble();
            DateTimeOffset first = opening.AddDays(random.Next(3)).AddHours(random.Next(10));
            for (int day = 0; day < 14; day++)
            {
                if (day > 0 && random.NextDouble() > keen * Math.Pow(day, -.7))
                    continue;
                phone.Launch(first.AddDays(day), random.Next(5) == 0 ? "0.1.1" : "0.1.0", day == 0);
                int runs = 1 + (random.NextDouble() < keen ? 1 : 0) + (random.NextDouble() < keen / 2 ? 1 : 0);
                if (day == 0 && random.NextDouble() < .1)
                    runs = 0;
                for (int r = 0; r < runs; r++)
                    Run(phone, random, Math.Min(.9, skill + day * .02));
                if (random.NextDouble() > .06)
                    phone.Write("app_background", "\"run_active\":false", 5);
                if (random.NextDouble() < .05)
                    phone.Write("telemetry_dropped", "\"count\":3,\"failed_writes\":1");
            }
            phone.Save(Path.Combine(root, $"device-{opening.AddDays(20):yyyyMMdd}-1200{i:00}", "telemetry"), tail: random.Next(6) == 0 ? "{\"v\":2,\"seq\":9" : "");
        }
    }

    private static string N(double v) => v.ToString("0.000", CultureInfo.InvariantCulture);

    private static void Run(ClosedTestReportTests.PhoneWriter phone, Random random, double skill)
    {
        bool ilya = random.Next(5) < 2;
        string own = ilya ? "weapon_staff" : "weapon_sword";
        var weapons = new List<string> { own };
        phone.BeginRun();
        phone.Write("run_start", $"\"run_ordinal\":1,\"hero_id\":\"{(ilya ? "hero_cinder_arcanist" : "hero_vanguard")}\",\"weapon_id\":\"{own}\",\"relic_id\":null", 15);
        double active = 0;
        for (int f = 0; f < Floors.Length; f++)
        {
            string place = $"\"floor_index\":{f + 1},\"floor_id\":\"{Floors[f].Id}\",\"room_index\":1";
            phone.Write("room_start", place + ",\"room_kind\":\"" + (f == 3 ? "swarm" : "combat") + "\"");
            if (f == 0)
                phone.Write("first_kill", "\"enemy_id\":\"enemy_grunt\",\"active_sec\":6.000," + place, 5 + random.Next(6));
            for (int offer = 0; offer < 2 && f < 3; offer++)
            {
                string weapon = Shared[random.Next(Shared.Length)];
                phone.Write("upgrade_offered", $"\"choice_ids\":\"{weapon},upgrade_armor,tome_force\"", 60);
                if (!weapons.Contains(weapon) && random.NextDouble() < (weapon == "weapon_forge_bow" ? .75 : .4))
                {
                    weapons.Add(weapon);
                    phone.Write("weapon_acquired", $"\"weapon_id\":\"{weapon}\",\"slot\":{weapons.Count - 1}");
                }
                else
                    phone.Write("upgrade_selected", "\"upgrade_id\":\"upgrade_armor\",\"stacks\":" + (offer + 1 + f * 2));
            }
            for (int altar = 0; altar < 2 && f < 3; altar++)
                if (random.NextDouble() < .6)
                    phone.Write("altar_taken", $"\"altar\":{altar}," + place, 20);
            if (random.NextDouble() < .7)
                phone.Write("chest_opened", place, 10);
            if (f == 0 && random.NextDouble() < .3)
                phone.Write("pit_eruption", $"\"hero_burnt\":false,\"enemies_killed\":{random.Next(8)}," + place, 5);
            double floorSeconds = f == 3 ? 40 + random.Next(60) : 330 + random.Next(150);
            bool dies = random.NextDouble() > skill + (f == 3 ? .15 : .1);
            double played = dies ? floorSeconds * (.3 + .7 * random.NextDouble()) : floorSeconds;
            active += played;
            string build = $"\"active_sec\":{N(active)},\"hero_hp\":{(dies ? 0 : 60)}.000,\"hero_max_hp\":120.000,\"weapon_ids\":\"{string.Join(",", weapons)}\",\"evolutions\":{(f > 0 && random.Next(3) == 0 ? 1 : 0)}";
            if (dies)
            {
                string killer = Floors[f].Killers[random.Next(Floors[f].Killers.Length)];
                phone.Write("run_end", $"\"result\":\"defeat\",\"cause\":\"killed_by:{killer}\",\"floors_completed\":{f}," + build, played);
                break;
            }
            if (f < 3)
                phone.Write("boss_end", place + $",\"enemy_id\":\"{Floors[f].Boss}\",\"result\":\"defeated\",\"boss_harm\":{random.Next(3) * 8}.000,\"boss_slam_hits\":{random.Next(3)}", played);
            else
                phone.Write("swarm_exit", $"\"seconds\":{N(played)}," + place, played);
            phone.Write("forge_selected", "\"option_id\":\"forge_mend\"," + place, 5);
            phone.Write("floor_complete", place + $",\"active_sec\":{N(played)}", 5);
            if (f == 3)
                phone.Write("run_end", "\"result\":\"victory\",\"cause\":\"cleared\",\"floors_completed\":4," + build);
            else if (random.NextDouble() < .1)
            {
                phone.Write("extract_choice", "\"choice\":\"extract\"," + place, 10);
                phone.Write("run_end", $"\"result\":\"extracted\",\"cause\":\"extracted\",\"floors_completed\":{f + 1}," + build);
                break;
            }
            else
                phone.Write("extract_choice", "\"choice\":\"descend\"," + place, 10);
        }
        phone.Run = null;
    }
}
