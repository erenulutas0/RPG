using Cryptforge.Art;
using Cryptforge.Combat;

namespace Cryptforge.Tests
{
    // docs/66 M1's test spots on the new floors, one place for the pure tests (NewFloorTests) and the scene's flows
    // (NewFloorsFlowTests), so the flows stand the hero where the pure tests proved what the rule does there.
    internal static class NewFloorSpots
    {
        // The Choir: nine units east of the bell, in the open lane between the dais and the pillars' ring - a toll's front
        // strikes it.
        public static void Exposed(OpenMap map, out float x, out float y)
        {
            x = ChoirOfGearsLayout.FloorX(map, 9);
            y = ChoirOfGearsLayout.FloorY(map, 0);
        }

        // The Choir: 18 units out along the first pillar's bearing, in its shadow - a toll's front passes it.
        public static void Sheltered(OpenMap map, out float x, out float y)
        {
            BellHall hall = ChoirOfGearsLayout.Hall(map);
            float px = hall.PillarX(0) - hall.CentreX, py = hall.PillarY(0) - hall.CentreY, r = hall.PillarRadius(0);
            x = hall.CentreX + px / r * 18f;
            y = hall.CentreY + py / r * 18f;
        }

        // The Observatory: the basin's floor east of the centre stairway, under a tide's ash (south of its line, y 16), and the
        // middle terrace's floor north of the last minute's band, never under ash - each with room to walk east.
        public const float InAshX = 10.5f, InAshY = 10.5f;
        public const float DryX = 10.5f, DryY = 28.5f;
    }
}
