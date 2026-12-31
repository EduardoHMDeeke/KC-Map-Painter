using System;
using System.Collections.Generic;

// Scatters fish the way the game does when it makes a random map.
// Nothing in this file uses Unity or the game, so it can be tested on its own.
namespace EddsMapPainter
{
    // Some schools of fish that the game puts around an island.
    public sealed class FishSchools
    {
        public readonly int Radius;
        public readonly int Count;
        public readonly bool PerThousandTiles; // Then bigger islands get more of them.

        public FishSchools(int radius, int count, bool perThousandTiles)
        {
            Radius = radius;
            Count = count;
            PerThousandTiles = perThousandTiles;
        }

        // The casts look useless, but they round every step like the game does. Otherwise islands
        // of some sizes, like 3000 tiles, would get one school less.
        public int CountFor(int islandSize)
        {
            if (!PerThousandTiles) return Count;
            float perTile = (float)(Count / 1000f);
            return (int)Math.Ceiling((float)(islandSize * perTile));
        }
    }

    // How the game scatters fish on random maps of one size.
    public sealed class FishRules
    {
        public List<FishSchools> EveryIsland;

        // Dealt out like cards: one to each island, and round again until there are none left.
        public readonly List<List<FishSchools>> Extras = new List<List<FishSchools>>();
    }

    public static class Fishes
    {
        private sealed class Coast
        {
            public Island Island;
            public readonly List<int> Shallow = new List<int>();
            public readonly List<int> SeaBeside = new List<int>();

            // The game picks from the shallow water, but painted islands can also go straight down into deep sea.
            public List<int> Tiles { get { return Shallow.Count > 0 ? Shallow : SeaBeside; } }
        }

        private struct School
        {
            public int X;
            public int Z;
            public int Radius;
        }

        // Marks the tiles that get fish, or returns null if there is no coast for them to live at.
        // With the same random numbers these are exactly the tiles that the game would pick.
        public static bool[] Scatter(PaintMap map, FishRules rules, Random random)
        {
            List<Coast> coasts = FindCoasts(map);
            if (coasts.Count == 0) return null;

            bool[] fish = new bool[map.Count];
            foreach (Coast coast in coasts) AddSchools(map, coast, rules.EveryIsland, random, fish);
            for (int i = 0; i < rules.Extras.Count; i++) AddSchools(map, coasts[i % coasts.Count], rules.Extras[i], random, fish);

            for (int i = 0; i < fish.Length; i++) fish[i] &= !Spot.IsLand(map[i]);
            ThinOut(fish, PaintMap.MaxFishTiles, random);
            return fish;
        }

        // The islands in the order in which the game finds them. It sees the map a quarter turn
        // rotated, so on the canvas that is column by column from the left, each from the top down.
        private static List<Coast> FindCoasts(PaintMap map)
        {
            List<Coast> coasts = new List<Coast>();
            Dictionary<Island, Coast> coastOf = new Dictionary<Island, Coast>();
            for (int x = 0; x < map.Width; x++)
            {
                for (int z = map.Height - 1; z >= 0; z--)
                {
                    int index = map.IndexOf(x, z);
                    Island island = map.IslandAt(index);
                    if (island == null || island.Size == 1) continue; // The game turns single tiles into sea.

                    Coast coast;
                    if (!coastOf.TryGetValue(island, out coast))
                    {
                        coast = new Coast();
                        coast.Island = island;
                        coastOf[island] = coast;
                        coasts.Add(coast);
                    }
                    if (!Spot.IsLand(map[index]))
                    {
                        coast.Shallow.Add(index);
                        continue;
                    }
                    AddIfDeepSea(map, x - 1, z, coast.SeaBeside);
                    AddIfDeepSea(map, x + 1, z, coast.SeaBeside);
                    AddIfDeepSea(map, x, z - 1, coast.SeaBeside);
                    AddIfDeepSea(map, x, z + 1, coast.SeaBeside);
                }
            }
            coasts.RemoveAll(delegate(Coast coast) { return coast.Tiles.Count == 0; });
            return coasts;
        }

        private static void AddIfDeepSea(PaintMap map, int x, int z, List<int> tiles)
        {
            if (map.Contains(x, z) && map.IslandAt(map.IndexOf(x, z)) == null) tiles.Add(map.IndexOf(x, z));
        }

        private static void AddSchools(PaintMap map, Coast coast, List<FishSchools> kinds, Random random, bool[] fish)
        {
            List<School> placed = new List<School>();
            foreach (FishSchools kind in kinds)
            {
                int count = kind.CountFor(coast.Island.Size);
                for (int i = 0; i < count; i++)
                {
                    School school = PickPlace(map, coast, kind.Radius, random);
                    if (IsNearAnother(school, placed))
                    {
                        // The game draws three more places and takes the last one, even if that is no better.
                        for (int again = 0; again < 3; again++) school = PickPlace(map, coast, kind.Radius, random);
                    }
                    AddSchool(map, school, random, fish);
                    placed.Add(school);
                }
            }
        }

        private static School PickPlace(PaintMap map, Coast coast, int radius, Random random)
        {
            int index = coast.Tiles[random.Next(coast.Tiles.Count)];
            School school = new School();
            school.X = index % map.Width;
            school.Z = index / map.Width;
            school.Radius = radius;
            return school;
        }

        private static bool IsNearAnother(School school, List<School> placed)
        {
            foreach (School other in placed)
            {
                int dx = school.X - other.X;
                int dz = school.Z - other.Z;
                int reach = school.Radius + other.Radius;
                if (dx * dx + dz * dz < reach * reach) return true;
            }
            return false;
        }

        // Every tile close to the middle gets fish. Further out it becomes less and less likely.
        private static void AddSchool(PaintMap map, School school, Random random, bool[] fish)
        {
            float full = school.Radius * 0.7f;
            float end = school.Radius * 1.5f;
            int reach = (int)end + 1;
            for (int z = school.Z + reach; z >= school.Z - reach; z--)
            {
                for (int x = school.X - reach; x <= school.X + reach; x++)
                {
                    if (!map.Contains(x, z)) continue;

                    // The game measures from the middle of the school's tile to the corner of the others.
                    float dx = school.X + 0.5f - x;
                    float dz = school.Z - 0.5f - z;
                    float squared = dx * dx + dz * dz;
                    if (squared > end * end) continue;
                    float chance = 1f - ((float)Math.Sqrt(squared) - full) / (end - full);
                    if ((float)random.NextDouble() <= chance) fish[map.IndexOf(x, z)] = true;
                }
            }
        }

        // The game can only hold so many fish. A random map never gets there, but one with lots of
        // small islands can. Then a few are left out everywhere instead of all of them at one end.
        private static void ThinOut(bool[] fish, int most, Random random)
        {
            int left = 0;
            foreach (bool here in fish)
            {
                if (here) left++;
            }
            if (left <= most) return;

            int room = most;
            for (int i = 0; i < fish.Length; i++)
            {
                if (!fish[i]) continue;
                if (random.Next(left) < room) room--;
                else fish[i] = false;
                left--;
            }
        }
    }
}
