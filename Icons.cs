using UnityEngine;

namespace EddsMapPainter
{
    public static class Icons
    {
        private const int Light = 0xF2F6F8;
        private const int Gray = 0x9FB4C2;
        private const int Gold = 0xFFCB52;
        private const int Water = 0x7FD3DC;

        public static readonly Shape[] Brush =
        {
            new Shape(Gold, 8.4f, 9.6f, 9.6f, 8.4f, 5.6f, 3.6f, 4.2f, 5f),
            new Shape(Gray, 4.2f, 5.2f, 5.8f, 3.6f, 5f, 2.8f, 3.4f, 4.4f),
            new Shape(Light, 3.6f, 4.6f, 5.2f, 3f, 4.2f, 1.4f, 2.4f, 0.7f, 0.5f, 0.6f, 1.6f, 1.6f, 1.9f, 3.4f)
        };

        public static readonly Shape[] Fill =
        {
            new Shape(Light, 4.4f, 9f, 8.6f, 5f, 5f, 1.4f, 0.8f, 5.4f),
            new Shape(Gray, 4.4f, 9f, 8.6f, 5f, 7.7f, 4.1f, 3.5f, 8.1f),
            new Shape(Water, 8.9f, 4.6f, 9.7f, 2.4f, 9.3f, 1.2f, 8.5f, 1.2f, 8.1f, 2.4f)
        };

        public static readonly Shape[] Pick =
        {
            new Shape(Light, 0.6f, 0.6f, 0.9f, 2.2f, 5.4f, 6.7f, 6.7f, 5.4f, 2.2f, 0.9f),
            new Shape(Gray, 4.4f, 6.8f, 5.2f, 7.6f, 7.6f, 5.2f, 6.8f, 4.4f),
            new Shape(Gold, 5.6f, 7f, 7.6f, 9.1f, 8.8f, 9.4f, 9.4f, 8.8f, 9.1f, 7.6f, 7f, 5.6f)
        };

        public static readonly Shape[] Line = { new Shape(Light, 0.9f, 2f, 8f, 9.1f, 9.1f, 8f, 2f, 0.9f) };
        public static readonly Shape[] Rectangle = { Shape.Frame(Light, 0.8f, 1.8f, 9.2f, 8.2f, 1.4f) };
        public static readonly Shape[] Oval = { Shape.Ring(Light, 5f, 5f, 4.4f, 3.5f, 1.4f) };

        public static readonly Shape[] Yes = { new Shape(0x8EF060, 0.8f, 5f, 2.3f, 6.5f, 4f, 4.8f, 7.9f, 8.7f, 9.4f, 7.2f, 4f, 1.8f) };

        public static readonly Shape[] No =
        {
            new Shape(0xF2502E, 1f, 2.6f, 2.6f, 1f, 5f, 3.4f, 7.4f, 1f, 9f, 2.6f, 6.6f, 5f, 9f, 7.4f, 7.4f, 9f, 5f, 6.6f, 2.6f, 9f, 1f, 7.4f, 3.4f, 5f)
        };

        public static Texture2D Texture(Shape[] shapes)
        {
            const int size = 64;
            return Ui.NewTexture(size, size, Drawing.Draw(shapes, size), true);
        }

        public static Texture2D Texture(Tile tile)
        {
            const int size = 96;
            Color32[] pixels = new Color32[size * size];
            byte under = tile == Tile.Fish ? Spot.Make(Ground.ShallowWater, Feature.None) : Spot.Make(Ground.Fertile, Feature.None);
            TileArt.DrawTile(pixels, size, Spot.Paint(under, tile), 0, 2);
            return Ui.NewTexture(size, size, pixels, true);
        }
    }
}
