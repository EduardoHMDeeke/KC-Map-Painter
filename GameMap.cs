using System.Collections.Generic;
using Assets.Code;
using UnityEngine;

// The only part that touches the game's world. It reads the map the game is showing and
// builds painted maps the same way the game loads a saved one.
namespace EddsMapPainter
{
    // What the game had on every tile when its map was read, so that tiles
    // the player leaves alone get exactly the same trees and fish back.
    // Everything is in the order of the canvas.
    public sealed class OriginalMap
    {
        public int Width;
        public int Height;
        public byte[] Spots;
        public int[] Trees;
        public int[] Fish;
        public float[] FishChance;
    }

    public static class GameMap
    {
        private const int StoneInDeposit = 4000; // The same amounts the game gives a new deposit.
        private const int IronInDeposit = 1500;

        // The canvas shows the map the way the game's camera does when a kingdom starts.
        // For the game that is a quarter turn: x runs down the canvas and z runs to the right.
        private static int CanvasIndex(int x, int z, int gridWidth, int gridHeight)
        {
            return (gridWidth - 1 - x) * gridHeight + z;
        }

        public static OriginalMap Read()
        {
            World world = World.inst;
            Cell[] cells = world.GetCellsData();
            FishSystem.FishSystemSaveData fish = new FishSystem.FishSystemSaveData();
            fish.Pack(FishSystem.inst);

            OriginalMap map = new OriginalMap();
            map.Width = world.GridHeight;
            map.Height = world.GridWidth;
            map.Spots = new byte[cells.Length];
            map.Trees = new int[cells.Length];
            map.Fish = new int[cells.Length];
            map.FishChance = new float[cells.Length];

            for (int i = 0; i < cells.Length; i++)
            {
                Cell cell = cells[i];
                int spot = CanvasIndex(cell.x, cell.z, world.GridWidth, world.GridHeight);
                TreeSystem.TreeCellData trees = TreeSystem.inst.GetTreeCellDataAt(cell.x, cell.z);
                if (trees != null) map.Trees[spot] = trees.TreeAmount;
                if (fish.fishPerCell != null) map.Fish[spot] = fish.fishPerCell[i];
                if (fish.probabilities != null) map.FishChance[spot] = fish.probabilities[i];
                map.Spots[spot] = SpotFor(cell, map.Trees[spot] > 0, map.Fish[spot] > 0);
            }
            return map;
        }

        private static byte SpotFor(Cell cell, bool hasTrees, bool hasFish)
        {
            if (cell.Type == ResourceType.Water)
            {
                return Spot.Make(cell.deepWater ? Ground.DeepSea : Ground.ShallowWater, hasFish ? Feature.Fish : Feature.None);
            }

            Ground ground = cell.fertile <= 0 ? Ground.Barren : cell.fertile == 1 ? Ground.Fertile : Ground.VeryFertile;
            switch (cell.Type)
            {
                case ResourceType.Stone: return Spot.Make(ground, Feature.Stone);
                case ResourceType.IronDeposit: return Spot.Make(ground, Feature.Iron);
                case ResourceType.UnusableStone: return Spot.Make(ground, Feature.Rock);
                case ResourceType.WitchHut: return Spot.Make(ground, Feature.WitchHut);
                case ResourceType.EmptyCave: return Spot.Make(ground, Feature.Cave);
                case ResourceType.WolfDen: return Spot.Make(ground, Feature.Cave);
            }
            return Spot.Make(ground, hasTrees ? Feature.Trees : Feature.None);
        }

        // Replaces the world with the painted map. "original" may be null.
        public static void Build(PaintMap map, OriginalMap original)
        {
            if (original != null && (original.Width != map.Width || original.Height != map.Height)) original = null;
            World world = World.inst;

            // The same start as loading a save. The reset also removes the old map's caves.
            Player.inst.Reset();
            AIBrainsContainer.inst.ClearAIs();
            MakeSaveData(map, original).Unpack(world);

            foreach (Transform child in world.caveContainer.transform)
            {
                EmptyCave cave = child.GetComponent<EmptyCave>();
                if (cave != null) cave.replaceOnKeepPlacement = true; // Lets it become a wolf den later.
            }
            foreach (Cell cell in world.GetCellsData())
            {
                byte spot = map[CanvasIndex(cell.x, cell.z, world.GridWidth, world.GridHeight)];
                if (Spot.FeatureOf(spot) == Feature.WitchHut) world.AddWitchHut(cell.x, cell.z);
            }
            MakeFishData(map, original).Unpack(FishSystem.inst);

            Water.inst.SetupSaltwater();
            Water.inst.UpdateWaterTexture();
            ColourSea(world);
            TerrainGen.inst.UpdateTextures();

            world.GenerateLandMassIds(true);
            world.FindValidStartLandmasses();
            MarkFarmland(world);

            // The rest is what the game does at the end of making a random map.
            TerrainGen.inst.SetSnowFade(0f);
            TerrainGen.inst.snowOn = false;
            TerrainGen.inst.ClearOverlay(true);
            TerrainGen.inst.FadeOverlay(1f);
            Player.inst.ResetPerLandMassData();
            world.worldGenerationComplete.Invoke();
            foreach (Cell cell in world.GetCellsData()) cell.StorePostGenerationType();
            world.SetupInitialPathCosts();
            if (RivalKingdomSettingsUI.inst != null) RivalKingdomSettingsUI.inst.UpdateSlotAvailability();

            // Show the whole map the same way up as the canvas.
            Cam.inst.SetTrackingPos(world.GetCellData(world.GridWidth / 2, world.GridHeight / 2).Center);
            Cam.inst.desiredTheta = 0f;
        }

        private static bool IsUntouched(PaintMap map, OriginalMap original, int index)
        {
            return original != null && original.Spots[index] == map[index];
        }

        private static World.WorldSaveData MakeSaveData(PaintMap map, OriginalMap original)
        {
            World.WorldSaveData data = new World.WorldSaveData();
            data.gridWidth = map.Height;
            data.gridHeight = map.Width;
            data.seed = 0; // Painted maps have no seed, and the game hides a seed of 0.
            data.placedCavesWitches = true; // Stops the game from adding its own.
            data.placedFish = true;
            data.hasStoneUI = false;

            Cell blank = new Cell(0, 0, 0);
            data.cellSaveData = new Cell.CellSaveData[map.Count];
            for (int cellIndex = 0; cellIndex < map.Count; cellIndex++)
            {
                int x = cellIndex % data.gridWidth;
                int z = cellIndex / data.gridWidth;
                int i = CanvasIndex(x, z, data.gridWidth, data.gridHeight);
                byte spot = map[i];
                Ground ground = Spot.GroundOf(spot);
                Feature feature = Spot.FeatureOf(spot);

                Cell.CellSaveData cell = new Cell.CellSaveData(blank);
                cell.type = TypeFor(spot);
                cell.fertile = Spot.IsLand(spot) ? (int)ground - (int)Ground.Barren : 0;
                cell.deepWater = ground == Ground.DeepSea;
                cell.saltWater = false;
                cell.amount = 0;
                if (feature == Feature.Trees)
                {
                    // New forest tiles get as many trees as the game's own editor would give them.
                    cell.amount = IsUntouched(map, original, i) ? original.Trees[i] : Random.Range(1, 5);
                }
                data.cellSaveData[cellIndex] = cell;

                if (feature == Feature.Stone) data.resourceTrackers.Add(Deposit(x, z, cell.type, FreeResourceType.Stone, StoneInDeposit));
                if (feature == Feature.Iron) data.resourceTrackers.Add(Deposit(x, z, cell.type, FreeResourceType.IronOre, IronInDeposit));
            }
            return data;
        }

        private static ResourceType TypeFor(byte spot)
        {
            if (!Spot.IsLand(spot)) return ResourceType.Water;
            switch (Spot.FeatureOf(spot))
            {
                case Feature.Stone: return ResourceType.Stone;
                case Feature.Iron: return ResourceType.IronDeposit;
                case Feature.Rock: return ResourceType.UnusableStone;
                case Feature.WitchHut: return ResourceType.WitchHut;
                case Feature.Cave: return ResourceType.EmptyCave;
            }
            return ResourceType.None;
        }

        // How much stone or iron a tile still has.
        private static ResourceTracker.ResourceTrackerSaveData Deposit(int x, int z, ResourceType type, FreeResourceType resource, int amount)
        {
            ResourceTracker.ResourceTrackerSaveData deposit = new ResourceTracker.ResourceTrackerSaveData();
            deposit.x = x;
            deposit.z = z;
            deposit.type = type;
            deposit.maxResources = ResourceAmount.Make(resource, amount);
            return deposit;
        }

        private static FishSystem.FishSystemSaveData MakeFishData(PaintMap map, OriginalMap original)
        {
            FishSystem.FishSystemSaveData data = new FishSystem.FishSystemSaveData();
            data.version = 1;
            data.fishPerCell = new int[map.Count];
            data.probabilities = new float[map.Count];
            int gridWidth = map.Height;
            int gridHeight = map.Width;
            for (int cellIndex = 0; cellIndex < map.Count; cellIndex++)
            {
                int i = CanvasIndex(cellIndex % gridWidth, cellIndex / gridWidth, gridWidth, gridHeight);
                if (Spot.IsLand(map[i])) continue;
                bool hasFish = Spot.FeatureOf(map[i]) == Feature.Fish;
                bool untouched = IsUntouched(map, original, i);
                if (hasFish) data.fishPerCell[cellIndex] = untouched ? original.Fish[i] : FishSystem.inst.MaxFishPerTile;
                data.probabilities[cellIndex] = untouched ? original.FishChance[i] : hasFish ? 1f : 0f;
            }
            return data;
        }

        // The settings with which the game scatters fish on random maps of this size.
        public static FishRules FishRulesFor(MapSize size)
        {
            World world = World.inst;
            List<World.IslandSignature>[] extras =
            {
                world.smallIslandSignatures, world.islandSignatures, world.largeIslandSignatures, world.extraLargeIslandSignatures
            };

            FishRules rules = new FishRules();
            rules.EveryIsland = SchoolsOf(world.baseDensities[0]);
            foreach (World.IslandSignature extra in extras[System.Array.IndexOf(MapSize.All, size)]) rules.Extras.Add(SchoolsOf(extra));
            return rules;
        }

        private static List<FishSchools> SchoolsOf(World.IslandSignature signature)
        {
            List<FishSchools> schools = new List<FishSchools>();
            foreach (FishSystem.FishSplotData data in signature.fishSplots)
            {
                schools.Add(new FishSchools(data.radius, data.rate, data.rateType == FishSystem.FishSplotData.Rate.Per1000));
            }
            return schools;
        }

        // Loading a map leaves the whole sea floor sand coloured. This gives it the colours of a new
        // map, the same way the game's own editor does.
        private static void ColourSea(World world)
        {
            Material water = Water.inst.waterMat;
            Color shallow = water.GetColor("_Color");
            Color deep = water.GetColor("_DeepColor");
            Color saltShallow = water.GetColor("_SaltColor");
            Color saltDeep = water.GetColor("_SaltDeepColor");

            foreach (Cell cell in world.GetCellsData())
            {
                if (cell.Type != ResourceType.Water || TouchesLand(world, cell)) continue;
                Color color = cell.deepWater ? (cell.saltWater ? saltDeep : deep) : (cell.saltWater ? saltShallow : shallow);
                TerrainGen.inst.SetTerrainPixelColor(cell.x, cell.z, color, color);
            }
        }

        private static bool TouchesLand(World world, Cell cell)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    Cell next = world.GetCellData(cell.x + dx, cell.z + dz);
                    if (next != null && next.Type != ResourceType.Water) return true;
                }
            }
            return false;
        }

        // Rival kingdoms look for places near these spots to build reservoirs. The random generator
        // notes where it put farmland, so do the same for the painted farmland.
        private static void MarkFarmland(World world)
        {
            const int radius = 4;
            const int spacing = 8;
            const int maxPerIsland = 24;

            TerrainGen terrain = TerrainGen.inst;
            terrain.ClearSplots();
            for (int i = 0; i < world.NumLandMasses; i++) terrain.fertilitySplots.Add(new List<TerrainGen.PlacedSplots>());

            // Best farmland first.
            List<Cell> centers = new List<Cell>();
            Dictionary<Cell, int> fertility = new Dictionary<Cell, int>();
            foreach (Cell cell in world.GetCellsData())
            {
                if (cell.landMassIdx < 0 || cell.fertile <= 0 || cell.Type != ResourceType.None) continue;
                int total = FertilityAround(world, cell, radius);
                if (total < 40) continue; // Less than about half a circle of fertile land.
                centers.Add(cell);
                fertility[cell] = total;
            }
            centers.Sort(delegate(Cell a, Cell b)
            {
                int order = fertility[b].CompareTo(fertility[a]);
                return order != 0 ? order : a.index.CompareTo(b.index);
            });

            foreach (Cell cell in centers)
            {
                List<TerrainGen.PlacedSplots> spots = terrain.fertilitySplots.data[cell.landMassIdx];
                if (spots.Count >= maxPerIsland || IsNear(spots, cell.Center, spacing)) continue;
                TerrainGen.PlacedSplots spot = new TerrainGen.PlacedSplots();
                spot.pos = cell.Center;
                spot.radius = radius;
                spots.Add(spot);
            }
        }

        private static int FertilityAround(World world, Cell center, int radius)
        {
            int total = 0;
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (dx * dx + dz * dz > radius * radius) continue;
                    Cell cell = world.GetCellData(center.x + dx, center.z + dz);
                    if (cell != null && cell.Type == ResourceType.None) total += cell.fertile;
                }
            }
            return total;
        }

        private static bool IsNear(List<TerrainGen.PlacedSplots> spots, Vector3 position, float distance)
        {
            foreach (TerrainGen.PlacedSplots spot in spots)
            {
                Vector3 other = spot.pos;
                if ((other - position).sqrMagnitude < distance * distance) return true;
            }
            return false;
        }
    }
}
