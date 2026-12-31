namespace EddsMapPainter
{
    public enum Tool { Brush, Fill, Pick, Line, Rectangle, Oval }

    // Everything that stays the same when the painter is closed and opened again.
    public sealed class Toolbox
    {
        public const int LargestSize = 31;

        public Tool Tool = Tool.Brush;
        public Tile Main = Tile.Fertile; // Left mouse button
        public Tile Second = Tile.DeepSea; // Right mouse button
        public int Size = 3;
        public bool Filled;
        public bool Grid = true;
        public readonly PaintSettings Rules = new PaintSettings();
        public string UsedName; // What the painted map on the New Map screen is saved as, or null.

        // Sizes are odd, so that the brush has a tile in the middle.
        public void ChangeSize(int steps)
        {
            Size += steps * 2;
            if (Size < 1) Size = 1;
            if (Size > LargestSize) Size = LargestSize;
        }

        public void NextMirror() { Rules.Mirror = (MirrorMode)(((int)Rules.Mirror + 1) % 4); }
    }

    // How things are called on the screen.
    public static class Names
    {
        public static string Of(Tile tile)
        {
            switch (tile)
            {
                case Tile.Barren: return "Barren";
                case Tile.Fertile: return "Fertile";
                case Tile.VeryFertile: return "Very fertile";
                case Tile.Forest: return "Forest";
                case Tile.ShallowWater: return "Shallow";
                case Tile.DeepSea: return "Deep sea";
                case Tile.Rock: return "Rock";
                case Tile.Stone: return "Stone";
                case Tile.Iron: return "Iron";
                case Tile.WitchHut: return "Witch hut";
                case Tile.Cave: return "Cave";
            }
            return "Fish";
        }

        public static string Explain(Tile tile)
        {
            switch (tile)
            {
                case Tile.Barren: return "Barren land: farms do not grow here.";
                case Tile.Fertile: return "Fertile land: good for farms.";
                case Tile.VeryFertile: return "Very fertile land: the best for farms.";
                case Tile.Forest: return "Forest: wood for your kingdom.";
                case Tile.ShallowWater: return "Shallow water: joins land into one island.";
                case Tile.DeepSea: return "Deep sea: keeps islands apart.";
                case Tile.Rock: return "Rock: plain rock without any use.";
                case Tile.Stone: return "Stone: for your quarries.";
                case Tile.Iron: return "Iron: for your iron mines.";
                case Tile.WitchHut: return "Witch hut: a witch lives here.";
                case Tile.Cave: return "Cave: can become a wolf den if your keep is not close by.";
            }
            return "Fish: for your fishing huts.";
        }

        public static string Of(Tool tool) { return tool.ToString(); }

        public static string Explain(Tool tool)
        {
            switch (tool)
            {
                case Tool.Brush: return "Brush (B): paint freely.";
                case Tool.Fill: return "Fill (F): paints everything connected that looks the same.";
                case Tool.Pick: return "Pick (K): click a tile on the map to paint with it.";
                case Tool.Line: return "Line (L): drag from one end to the other. Shift keeps it straight.";
                case Tool.Rectangle: return "Rectangle (R): drag from corner to corner. Shift makes it square.";
            }
            return "Oval (O): drag from corner to corner. Shift makes it round.";
        }

        public static string Of(MirrorMode mirror)
        {
            switch (mirror)
            {
                case MirrorMode.LeftRight: return "Left-right";
                case MirrorMode.TopBottom: return "Top-bottom";
                case MirrorMode.Both: return "Both";
            }
            return "Off";
        }

        public static string Describe(byte spot)
        {
            string ground;
            switch (Spot.GroundOf(spot))
            {
                case Ground.DeepSea: ground = "deep sea"; break;
                case Ground.ShallowWater: ground = "shallow water"; break;
                case Ground.Barren: ground = "barren land"; break;
                case Ground.Fertile: ground = "fertile land"; break;
                default: ground = "very fertile land"; break;
            }
            if (Spot.FeatureOf(spot) == Feature.None) return ground;
            return Of(Spot.TileOf(spot)).ToLowerInvariant() + " on " + ground;
        }

        public static string Of(PaintMap map) { return map.Size.Name + ", " + map.Width + " x " + map.Height; }
    }
}
