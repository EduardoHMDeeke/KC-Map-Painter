using System;
using System.Collections.Generic;

// The painted map: its tiles, the painting tools, undo, the limits and the island check.
// Nothing in this file uses Unity or the game, so it can be tested on its own.
namespace EddsMapPainter
{
    public enum Ground { DeepSea = 0, ShallowWater = 1, Barren = 2, Fertile = 3, VeryFertile = 4 }

    public enum Feature { None = 0, Trees = 1, Stone = 2, Iron = 3, Rock = 4, WitchHut = 5, Cave = 6, Fish = 7 }

    // The tiles in the list on the left, in the same order as the brushes of the game's own editor.
    public enum Tile { Barren, Fertile, VeryFertile, Forest, ShallowWater, DeepSea, Rock, Stone, Iron, WitchHut, Cave, Fish }

    public enum MirrorMode { Off, LeftRight, TopBottom, Both }

    // Why the last thing painted was refused, so the screen can say so.
    public enum Refusal { None, SeaBorder, DeepBorder, Limit, FillCounted }

    // One tile packed into a byte: the ground in the low 3 bits, what stands on it above that.
    public static class Spot
    {
        public const byte Sea = 0;

        public static byte Make(Ground ground, Feature feature) { return (byte)((int)ground | ((int)feature << 3)); }
        public static Ground GroundOf(byte spot) { return (Ground)(spot & 7); }
        public static Feature FeatureOf(byte spot) { return (Feature)(spot >> 3); }
        public static bool IsLand(byte spot) { return (spot & 7) >= (int)Ground.Barren; }

        public static bool IsValid(byte spot)
        {
            int ground = spot & 7;
            int feature = spot >> 3;
            if (ground > (int)Ground.VeryFertile || feature > (int)Feature.Fish) return false;
            if (feature == (int)Feature.None) return true;
            return IsLand(spot) != (feature == (int)Feature.Fish);
        }

        // What a spot turns into when a tile is painted over it, as in the game's own editor.
        public static byte Paint(byte old, Tile tile)
        {
            bool land = IsLand(old);
            Ground ground = GroundOf(old);
            switch (tile)
            {
                case Tile.Barren: return Make(Ground.Barren, Feature.None);
                case Tile.Fertile: return Make(Ground.Fertile, Feature.None);
                case Tile.VeryFertile: return Make(Ground.VeryFertile, Feature.None);
                case Tile.ShallowWater: return Make(Ground.ShallowWater, Feature.None);
                case Tile.DeepSea: return Make(Ground.DeepSea, Feature.None);
                case Tile.Fish: return Make(land ? Ground.DeepSea : ground, Feature.Fish);
                case Tile.Forest: return Make(land ? ground : Ground.Fertile, Feature.Trees);
                case Tile.WitchHut: return Make(land ? ground : Ground.Fertile, Feature.WitchHut);
                case Tile.Cave: return Make(land ? ground : Ground.Fertile, Feature.Cave);
                case Tile.Rock: return Make(land ? ground : Ground.Barren, Feature.Rock);
                case Tile.Stone: return Make(land ? ground : Ground.Barren, Feature.Stone);
                case Tile.Iron: return Make(land ? ground : Ground.Barren, Feature.Iron);
            }
            throw new ArgumentOutOfRangeException("tile");
        }

        // The tile that would paint this spot, for the tile picker.
        public static Tile TileOf(byte spot)
        {
            switch (FeatureOf(spot))
            {
                case Feature.Trees: return Tile.Forest;
                case Feature.Stone: return Tile.Stone;
                case Feature.Iron: return Tile.Iron;
                case Feature.Rock: return Tile.Rock;
                case Feature.WitchHut: return Tile.WitchHut;
                case Feature.Cave: return Tile.Cave;
                case Feature.Fish: return Tile.Fish;
            }
            switch (GroundOf(spot))
            {
                case Ground.DeepSea: return Tile.DeepSea;
                case Ground.ShallowWater: return Tile.ShallowWater;
                case Ground.Barren: return Tile.Barren;
                case Ground.Fertile: return Tile.Fertile;
            }
            return Tile.VeryFertile;
        }
    }

    // The game's four map sizes and the most stone and iron its random generator can place on each.
    public sealed class MapSize
    {
        public readonly string Name;
        public readonly int Side;
        public readonly int Stone;
        public readonly int Iron;
        public readonly int StonePerExtraIsland;
        public readonly int IronPerExtraIsland;

        private MapSize(string name, int side, int stone, int iron, int stonePerExtraIsland, int ironPerExtraIsland)
        {
            Name = name;
            Side = side;
            Stone = stone;
            Iron = iron;
            StonePerExtraIsland = stonePerExtraIsland;
            IronPerExtraIsland = ironPerExtraIsland;
        }

        public static readonly MapSize[] All =
        {
            new MapSize("Small", 83, 4, 2, 2, 2),
            new MapSize("Medium", 100, 5, 3, 3, 2),
            new MapSize("Large", 125, 9, 5, 5, 3),
            new MapSize("Extra Large", 225, 20, 13, 13, 7)
        };

        // "Island" type maps are 7 tiles wider than the normal size, so go by the nearest one below.
        public static MapSize For(int width, int height)
        {
            int side = Math.Max(width, height);
            MapSize best = All[0];
            foreach (MapSize size in All)
            {
                if (side >= size.Side) best = size;
            }
            return best;
        }
    }

    // Choices on the painter screen that stay the same when another map is opened.
    public sealed class PaintSettings
    {
        public bool LimitsOn = true;
        public bool AutoCoast = true;
        public MirrorMode Mirror = MirrorMode.Off;
    }

    // Everything connected without crossing deep sea. The game counts shallow water as part of the island.
    public sealed class Island
    {
        public const int MinSize = 201;
        public const int MinFertile = 11;
        public const int MinStone = 1;
        public const int MinTrees = 36;
        public const int MinIronForRival = 1;

        public int Size;
        public int Fertile;
        public int Stone;
        public int Iron;
        public int Trees;

        public bool SizeOk { get { return Size >= MinSize; } }
        public bool FertileOk { get { return Fertile >= MinFertile; } }
        public bool StoneOk { get { return Stone >= MinStone; } }
        public bool TreesOk { get { return Trees >= MinTrees; } }
        public bool IronOk { get { return Iron >= MinIronForRival; } }

        // The game's own rule for placing a keep in Standard mode.
        public bool CanStart { get { return SizeOk && FertileOk && StoneOk && TreesOk; } }

        // The game's own rule for giving an island to a rival kingdom.
        public bool RivalCanStart { get { return CanStart && IronOk; } }

        public int RulesMet
        {
            get { return (SizeOk ? 1 : 0) + (FertileOk ? 1 : 0) + (StoneOk ? 1 : 0) + (TreesOk ? 1 : 0); }
        }
    }

    public sealed class PaintMap
    {
        public const int MinSide = 20;
        public const int MaxSide = 300;

        // The game holds 16,384 fish and puts 3 on a tile, so stay just under that.
        public const int MaxFishTiles = 5400;

        // Each of these tiles becomes about 9 separate rocks in the game, so this many is plenty.
        public const int MaxRockyTiles = 3000;
        public const int MaxCavesWithoutLimits = 400;
        public const int MaxHutsWithoutLimits = 50;

        private const int MaxUndoSteps = 200;
        private const int MaxUndoTiles = 3000000;

        private sealed class Step
        {
            public int[] Tiles;
            public byte[] Before;
            public byte[] After;
        }

        public readonly int Width;
        public readonly int Height;
        public readonly MapSize Size;
        public readonly PaintSettings Settings;

        // Tiles that look different since the screen last drew the map.
        public readonly List<int> Changed = new List<int>();

        private readonly byte[] tiles;
        private readonly bool[] isChanged;
        private readonly int[] featureCount = new int[8];

        private readonly List<Step> undo = new List<Step>();
        private readonly List<Step> redo = new List<Step>();
        private int undoTiles;

        private readonly int[] strokeStamp;
        private readonly byte[] strokeBefore;
        private readonly List<int> strokeTiles = new List<int>();
        private int stroke;

        private readonly int[] visitStamp;
        private readonly int[] visitStack;
        private int visit;
        private readonly int[] mirrored = new int[4];
        private readonly Island[] islandAt;

        public Refusal Refused { get; private set; }
        public Feature RefusedFeature { get; private set; }
        public int Revision { get; private set; }

        public List<Island> Islands { get; private set; }
        public Island BestIsland { get; private set; }
        public int StartIslands { get; private set; }
        public int RivalIslands { get; private set; }
        public int BigIslands { get; private set; }

        public PaintMap(int width, int height, PaintSettings settings) : this(width, height, settings, null)
        {
        }

        public PaintMap(int width, int height, PaintSettings settings, byte[] start)
        {
            if (width < MinSide || height < MinSide || width > MaxSide || height > MaxSide)
                throw new ArgumentOutOfRangeException("width");
            if (start != null && start.Length != width * height) throw new ArgumentException("Wrong number of tiles.", "start");

            Width = width;
            Height = height;
            Size = MapSize.For(width, height);
            Settings = settings;

            int count = width * height;
            tiles = new byte[count];
            isChanged = new bool[count];
            strokeStamp = new int[count];
            strokeBefore = new byte[count];
            visitStamp = new int[count];
            visitStack = new int[count];
            islandAt = new Island[count];

            if (start != null) Array.Copy(start, tiles, count);
            for (int i = 0; i < count; i++) featureCount[tiles[i] >> 3]++;
            FindIslands();
        }

        public int Count { get { return tiles.Length; } }
        public byte this[int index] { get { return tiles[index]; } }
        public int IndexOf(int x, int z) { return z * Width + x; }
        public bool Contains(int x, int z) { return x >= 0 && z >= 0 && x < Width && z < Height; }
        public byte[] CopyTiles() { return (byte[])tiles.Clone(); }

        // ---- Limits ----

        // How many tiles from the edge must be water, and how many of those must be deep sea.
        public int SeaBorder { get { return Settings.LimitsOn ? 5 : 1; } }
        public int DeepBorder { get { return Settings.LimitsOn ? 3 : 1; } }

        public int EdgeDistance(int x, int z)
        {
            return Math.Min(Math.Min(x, z), Math.Min(Width - 1 - x, Height - 1 - z));
        }

        public int CountOf(Feature feature) { return featureCount[(int)feature]; }

        private int RockyTiles
        {
            get { return CountOf(Feature.Stone) + CountOf(Feature.Iron) + CountOf(Feature.Rock); }
        }

        // Tiles that are placed one by one because the map may only have a few of them.
        public static bool IsCounted(Feature feature)
        {
            return feature == Feature.Stone || feature == Feature.Iron || feature == Feature.WitchHut || feature == Feature.Cave;
        }

        public int LimitOf(Feature feature)
        {
            int extraIslands = Math.Max(0, BigIslands - 1);
            switch (feature)
            {
                case Feature.Stone:
                    return Settings.LimitsOn ? Size.Stone + extraIslands * Size.StonePerExtraIsland : MaxRockyTiles;
                case Feature.Iron:
                    return Settings.LimitsOn ? Size.Iron + extraIslands * Size.IronPerExtraIsland : MaxRockyTiles;
                case Feature.Cave:
                    return Settings.LimitsOn ? Width * Height / 300 : MaxCavesWithoutLimits;
                case Feature.WitchHut:
                    return Settings.LimitsOn ? 1 : MaxHutsWithoutLimits;
                case Feature.Rock:
                    return MaxRockyTiles;
                case Feature.Fish:
                    return MaxFishTiles;
            }
            return int.MaxValue;
        }

        // How many more tiles with this feature fit on the map.
        private int RoomFor(Feature feature)
        {
            int limit = LimitOf(feature);
            if (limit == int.MaxValue) return limit;
            int room = limit - CountOf(feature);
            if (feature == Feature.Stone || feature == Feature.Iron || feature == Feature.Rock)
                room = Math.Min(room, MaxRockyTiles - RockyTiles);
            return Math.Max(0, room);
        }

        // ---- Strokes and undo ----

        // Everything painted between BeginStroke and EndStroke becomes one undo step.
        public void BeginStroke()
        {
            stroke++;
            strokeTiles.Clear();
            Refused = Refusal.None;
        }

        // Puts back what this stroke changed, so a shape can be drawn again while the mouse moves.
        public void RevertStroke()
        {
            foreach (int index in strokeTiles) Write(index, strokeBefore[index]);
            BeginStroke();
        }

        public bool EndStroke()
        {
            Step step = new Step();
            int count = 0;
            foreach (int index in strokeTiles)
            {
                if (tiles[index] != strokeBefore[index]) count++;
            }

            if (count > 0)
            {
                step.Tiles = new int[count];
                step.Before = new byte[count];
                step.After = new byte[count];
                int n = 0;
                foreach (int index in strokeTiles)
                {
                    if (tiles[index] == strokeBefore[index]) continue;
                    step.Tiles[n] = index;
                    step.Before[n] = strokeBefore[index];
                    step.After[n] = tiles[index];
                    n++;
                }

                undo.Add(step);
                undoTiles += count;
                foreach (Step old in redo) undoTiles -= old.Tiles.Length;
                redo.Clear();
                while (undo.Count > 1 && (undo.Count > MaxUndoSteps || undoTiles > MaxUndoTiles))
                {
                    undoTiles -= undo[0].Tiles.Length;
                    undo.RemoveAt(0);
                }
            }

            stroke++;
            strokeTiles.Clear();
            FindIslands();
            return count > 0;
        }

        public bool CanUndo { get { return undo.Count > 0; } }
        public bool CanRedo { get { return redo.Count > 0; } }

        public void Undo()
        {
            if (undo.Count == 0) return;
            Step step = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            redo.Add(step);
            for (int i = 0; i < step.Tiles.Length; i++) Write(step.Tiles[i], step.Before[i]);
            FindIslands();
        }

        public void Redo()
        {
            if (redo.Count == 0) return;
            Step step = redo[redo.Count - 1];
            redo.RemoveAt(redo.Count - 1);
            undo.Add(step);
            for (int i = 0; i < step.Tiles.Length; i++) Write(step.Tiles[i], step.After[i]);
            FindIslands();
        }

        private void Set(int index, byte value)
        {
            if (tiles[index] == value) return;
            if (strokeStamp[index] != stroke)
            {
                strokeStamp[index] = stroke;
                strokeBefore[index] = tiles[index];
                strokeTiles.Add(index);
            }
            Write(index, value);
        }

        private void Write(int index, byte value)
        {
            byte old = tiles[index];
            if (old == value) return;
            featureCount[old >> 3]--;
            featureCount[value >> 3]++;
            tiles[index] = value;
            Revision++;
            if (isChanged[index]) return;
            isChanged[index] = true;
            Changed.Add(index);
        }

        public void ClearChanged()
        {
            foreach (int index in Changed) isChanged[index] = false;
            Changed.Clear();
        }

        // ---- Tools. Call them between BeginStroke and EndStroke. ----

        // A round brush. The size is its width in tiles and should be odd.
        public void PaintBrush(int centerX, int centerZ, Tile tile, int size)
        {
            size = BrushSizeFor(tile, size);
            int radius = size / 2;
            for (int dz = -radius; dz <= radius; dz++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (IsInBrush(dx, dz, size)) PaintSpot(centerX + dx, centerZ + dz, tile);
                }
            }
        }

        public static bool IsInBrush(int dx, int dz, int size)
        {
            float reach = size / 2 + 0.5f;
            return dx * dx + dz * dz <= reach * reach;
        }

        // With limits on there are only a few of these, so a big brush would waste them all at once.
        public int BrushSizeFor(Tile tile, int size)
        {
            return Settings.LimitsOn && IsCounted(Spot.FeatureOf(Spot.Paint(Spot.Sea, tile))) ? 1 : size;
        }

        public void PaintLine(int x0, int z0, int x1, int z1, Tile tile, int size)
        {
            int dx = Math.Abs(x1 - x0);
            int dz = Math.Abs(z1 - z0);
            int stepX = x0 < x1 ? 1 : -1;
            int stepZ = z0 < z1 ? 1 : -1;
            int error = dx - dz;
            while (true)
            {
                PaintBrush(x0, z0, tile, size);
                if (x0 == x1 && z0 == z1) return;
                int doubled = error * 2;
                if (doubled > -dz) { error -= dz; x0 += stepX; }
                if (doubled < dx) { error += dx; z0 += stepZ; }
            }
        }

        // The outline grows inwards from the dragged box and is "size" tiles thick.
        public void PaintRectangle(int x0, int z0, int x1, int z1, Tile tile, int size, bool filled)
        {
            Order(ref x0, ref x1);
            Order(ref z0, ref z1);
            size = BrushSizeFor(tile, size);
            for (int z = Math.Max(z0, 0); z <= Math.Min(z1, Height - 1); z++)
            {
                for (int x = Math.Max(x0, 0); x <= Math.Min(x1, Width - 1); x++)
                {
                    int depth = Math.Min(Math.Min(x - x0, x1 - x), Math.Min(z - z0, z1 - z));
                    if (filled || depth < size) PaintSpot(x, z, tile);
                }
            }
        }

        // The oval that touches all four sides of the dragged box. Its outline also grows inwards.
        public void PaintOval(int x0, int z0, int x1, int z1, Tile tile, int size, bool filled)
        {
            Order(ref x0, ref x1);
            Order(ref z0, ref z1);
            size = BrushSizeFor(tile, size);

            // How far each row starts from the left side of the box. The right side is the same.
            int width = x1 - x0 + 1;
            int height = z1 - z0 + 1;
            int[] indent = new int[height];
            for (int row = 0; row < height; row++)
            {
                int column = 0;
                while (!InOval(column, row, width, height)) column++;
                indent[row] = column;
            }

            for (int row = 0; row < height; row++)
            {
                // Tiles at least "size" steps away from the outside belong to the hollow middle.
                int hollow = 0;
                for (int step = -size; step <= size && !filled; step++)
                {
                    int other = row + step;
                    int needed = other < 0 || other >= height ? width : indent[other] + size - Math.Abs(step);
                    hollow = Math.Max(hollow, needed);
                }

                for (int column = indent[row]; column < width - indent[row]; column++)
                {
                    if (filled || column < hollow || column >= width - hollow) PaintSpot(x0 + column, z0 + row, tile);
                }
            }
        }

        private static bool InOval(int column, int row, int width, int height)
        {
            // Measured from the centre in half tiles, so that everything stays a whole number.
            long dx = 2 * column - (width - 1);
            long dz = 2 * row - (height - 1);
            if (Math.Abs(dx) <= 1 || Math.Abs(dz) <= 1) return true; // The middle always reaches the sides.
            return dx * dx * height * height + dz * dz * width * width <= (long)width * width * height * height;
        }

        // Paints everything that is connected to this tile and exactly like it.
        public void Fill(int x, int z, Tile tile)
        {
            if (!Contains(x, z)) return;
            byte like = tiles[IndexOf(x, z)];
            byte wanted = Spot.Paint(like, tile);
            if (IsCounted(Spot.FeatureOf(wanted)))
            {
                Refuse(Refusal.FillCounted, Spot.FeatureOf(wanted));
                return;
            }
            if (wanted == like) return;

            List<int> area = new List<int>();
            visit++;
            int top = 0;
            Visit(x, z, ref top);
            while (top > 0)
            {
                int index = visitStack[--top];
                area.Add(index);
                int cx = index % Width;
                int cz = index / Width;
                if (cx > 0 && tiles[index - 1] == like) Visit(cx - 1, cz, ref top);
                if (cx < Width - 1 && tiles[index + 1] == like) Visit(cx + 1, cz, ref top);
                if (cz > 0 && tiles[index - Width] == like) Visit(cx, cz - 1, ref top);
                if (cz < Height - 1 && tiles[index + Width] == like) Visit(cx, cz + 1, ref top);
            }

            foreach (int index in area) PaintSpot(index % Width, index / Width, tile);
        }

        // Takes all fish off the map and puts them on these tiles instead. The water below them stays
        // as it is, shallow or deep. This is an undo step of its own.
        public void ReplaceFish(bool[] fish)
        {
            BeginStroke();
            for (int i = 0; i < tiles.Length; i++)
            {
                if (!Spot.IsLand(tiles[i])) Set(i, Spot.Make(Spot.GroundOf(tiles[i]), fish[i] ? Feature.Fish : Feature.None));
            }
            EndStroke();
        }

        private void Visit(int x, int z, ref int top)
        {
            int index = IndexOf(x, z);
            if (visitStamp[index] == visit) return;
            visitStamp[index] = visit;
            visitStack[top++] = index;
        }

        // Paints one tile and its mirror images, as far as the rules allow.
        private void PaintSpot(int x, int z, Tile tile)
        {
            if (!Contains(x, z)) return;

            byte wanted = Spot.Paint(tiles[IndexOf(x, z)], tile);
            int edge = EdgeDistance(x, z);
            if (Spot.IsLand(wanted) && edge < SeaBorder)
            {
                Refuse(Refusal.SeaBorder, Feature.None);
                return;
            }
            if (Spot.GroundOf(wanted) != Ground.DeepSea && edge < DeepBorder)
            {
                Refuse(Refusal.DeepBorder, Feature.None);
                return;
            }

            int count = FindMirrorImages(x, z);
            Feature feature = Spot.FeatureOf(wanted);
            int limit = LimitOf(feature);
            if (limit != int.MaxValue)
            {
                // Both sides or neither, so a mirrored map stays fair.
                int needed = 0;
                for (int i = 0; i < count; i++)
                {
                    if (Spot.FeatureOf(tiles[mirrored[i]]) != feature) needed++;
                }
                if (needed > 0 && needed > RoomFor(feature))
                {
                    Refuse(Refusal.Limit, feature);
                    return;
                }
            }

            for (int i = 0; i < count; i++)
            {
                int index = mirrored[i];
                byte old = tiles[index];
                byte value = Spot.Paint(old, tile);
                if (value == old) continue;
                Set(index, value);
                if (Settings.AutoCoast && Spot.IsLand(value) && !Spot.IsLand(old)) AddCoast(index % Width, index / Width);
            }
        }

        private void Refuse(Refusal reason, Feature feature)
        {
            Refused = reason;
            RefusedFeature = feature;
        }

        private int FindMirrorImages(int x, int z)
        {
            int count = 0;
            mirrored[count++] = IndexOf(x, z);
            bool leftRight = Settings.Mirror == MirrorMode.LeftRight || Settings.Mirror == MirrorMode.Both;
            bool topBottom = Settings.Mirror == MirrorMode.TopBottom || Settings.Mirror == MirrorMode.Both;
            if (leftRight) count = AddMirrored(count, Width - 1 - x, z);
            if (topBottom) count = AddMirrored(count, x, Height - 1 - z);
            if (leftRight && topBottom) count = AddMirrored(count, Width - 1 - x, Height - 1 - z);
            return count;
        }

        private int AddMirrored(int count, int x, int z)
        {
            int index = IndexOf(x, z);
            for (int i = 0; i < count; i++)
            {
                if (mirrored[i] == index) return count;
            }
            mirrored[count] = index;
            return count + 1;
        }

        // Turns deep sea within 2 tiles of new land into shallow water, as the game does.
        private void AddCoast(int x, int z)
        {
            for (int dz = -2; dz <= 2; dz++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    if (dx * dx + dz * dz > 5) continue;
                    int nx = x + dx;
                    int nz = z + dz;
                    if (!Contains(nx, nz) || EdgeDistance(nx, nz) < DeepBorder) continue;
                    int index = IndexOf(nx, nz);
                    if (Spot.GroundOf(tiles[index]) == Ground.DeepSea)
                        Set(index, Spot.Make(Ground.ShallowWater, Spot.FeatureOf(tiles[index])));
                }
            }
        }

        private static void Order(ref int low, ref int high)
        {
            if (low <= high) return;
            int swap = low;
            low = high;
            high = swap;
        }

        // ---- Islands ----

        public void FindIslands()
        {
            List<Island> found = new List<Island>();
            BestIsland = null;
            StartIslands = RivalIslands = BigIslands = 0;

            visit++;
            for (int start = 0; start < tiles.Length; start++)
            {
                if (Spot.GroundOf(tiles[start]) == Ground.DeepSea)
                {
                    islandAt[start] = null;
                    continue;
                }
                if (visitStamp[start] == visit) continue;
                Island island = MeasureIsland(start);
                found.Add(island);
                if (island.CanStart) StartIslands++;
                if (island.RivalCanStart) RivalIslands++;
                if (island.SizeOk) BigIslands++;
                if (BestIsland == null || island.RulesMet > BestIsland.RulesMet
                    || (island.RulesMet == BestIsland.RulesMet && island.Size > BestIsland.Size)) BestIsland = island;
            }
            Islands = found;
        }

        // The island this tile belongs to, or null for deep sea.
        public Island IslandAt(int index) { return islandAt[index]; }

        // The game keeps one suitable island for the player and allows at most 3 rivals.
        public int RivalSlots { get { return Math.Max(0, Math.Min(3, RivalIslands - 1)); } }

        private Island MeasureIsland(int start)
        {
            Island island = new Island();
            int top = 0;
            Visit(start % Width, start / Width, ref top);
            while (top > 0)
            {
                int index = visitStack[--top];
                byte spot = tiles[index];
                islandAt[index] = island;
                island.Size++;
                if (Spot.GroundOf(spot) >= Ground.Fertile) island.Fertile++;
                switch (Spot.FeatureOf(spot))
                {
                    case Feature.Stone: island.Stone++; break;
                    case Feature.Iron: island.Iron++; break;
                    case Feature.Trees: island.Trees++; break;
                }

                int x = index % Width;
                int z = index / Width;
                if (x > 0 && Spot.GroundOf(tiles[index - 1]) != Ground.DeepSea) Visit(x - 1, z, ref top);
                if (x < Width - 1 && Spot.GroundOf(tiles[index + 1]) != Ground.DeepSea) Visit(x + 1, z, ref top);
                if (z > 0 && Spot.GroundOf(tiles[index - Width]) != Ground.DeepSea) Visit(x, z - 1, ref top);
                if (z < Height - 1 && Spot.GroundOf(tiles[index + Width]) != Ground.DeepSea) Visit(x, z + 1, ref top);
            }
            return island;
        }

        // The game turns islands of a single tile into sea, so do it here where the player can see it.
        public int SinkSingleTiles()
        {
            int sunk = 0;
            BeginStroke();
            for (int index = 0; index < tiles.Length; index++)
            {
                if (Spot.GroundOf(tiles[index]) == Ground.DeepSea) continue;
                int x = index % Width;
                int z = index / Width;
                if (x > 0 && Spot.GroundOf(tiles[index - 1]) != Ground.DeepSea) continue;
                if (x < Width - 1 && Spot.GroundOf(tiles[index + 1]) != Ground.DeepSea) continue;
                if (z > 0 && Spot.GroundOf(tiles[index - Width]) != Ground.DeepSea) continue;
                if (z < Height - 1 && Spot.GroundOf(tiles[index + Width]) != Ground.DeepSea) continue;
                Set(index, Spot.Sea);
                sunk++;
            }
            EndStroke();
            return sunk;
        }
    }
}
