using System.Collections.Generic;
using UnityEngine;

// Draws the tiles, for the canvas as well as for the list on the left. They are made of flat
// coloured shapes, like the game's own low poly look.
namespace EddsMapPainter
{
    public static class TileArt
    {
        // The colours the ground has in the game once it is lit.
        private static readonly Color32[] GroundColors =
        {
            Drawing.Rgb(0x3F84B8), // Deep sea
            Drawing.Rgb(0x7FD3DC), // Shallow water
            Drawing.Rgb(0xDDC552), // Barren land
            Drawing.Rgb(0xABB845), // Fertile land
            Drawing.Rgb(0x758F3B)  // Very fertile land
        };

        private static readonly Color32 Foam = Drawing.Rgb(0xEAF6E4);
        private static readonly Color32 Cliff = Drawing.Rgb(0x8A7634);
        private static readonly Color32 Undergrowth = new Color32(0x2F, 0x62, 0x38, 0x55);

        private static readonly Shape[] Trees =
        {
            new Shape(0x4B3620, 6.6f, 0.6f, 7.4f, 0.6f, 7.4f, 2.4f, 6.6f, 2.4f),
            new Shape(0x2F6B45, 4.6f, 2f, 7f, 9.2f, 7f, 2f),
            new Shape(0x1D4A33, 7f, 2f, 7f, 9.2f, 9.4f, 2f),
            new Shape(0x4B3620, 2.7f, 0.3f, 3.5f, 0.3f, 3.5f, 2f, 2.7f, 2f),
            new Shape(0x3B7F50, 0.6f, 1.6f, 3.1f, 7.6f, 3.1f, 1.6f),
            new Shape(0x25573A, 3.1f, 1.6f, 3.1f, 7.6f, 5.6f, 1.6f)
        };

        private static readonly Shape[] Rock = Boulders(0x4C5560, 0x363D47, 0x232932);
        private static readonly Shape[] Stone = Boulders(0xFFFDF2, 0xD9D6C6, 0xA5A294);
        private static readonly Shape[] Iron = Boulders(0xF0A063, 0xC76F3A, 0x86421F);

        private static readonly Shape[] Cave =
        {
            new Shape(0x9A7650, 0.6f, 1f, 2.4f, 6.4f, 5f, 8.6f, 5f, 1f),
            new Shape(0x6E5237, 5f, 1f, 5f, 8.6f, 7.8f, 6.2f, 9.4f, 1f),
            new Shape(0x17110C, 2.9f, 1f, 3.3f, 4.2f, 5f, 5.6f, 6.7f, 4.2f, 7.1f, 1f)
        };

        private static readonly Shape[] WitchHut =
        {
            new Shape(0x6B4A31, 2f, 0.8f, 8f, 0.8f, 7.6f, 4.8f, 2.4f, 4.8f),
            new Shape(0xFFD75A, 3.9f, 0.8f, 6.1f, 0.8f, 6.1f, 3.8f, 3.9f, 3.8f),
            new Shape(0x9A4FC4, 0.8f, 4.4f, 5f, 4.4f, 5.6f, 9.6f),
            new Shape(0x6C2F92, 5f, 4.4f, 9.2f, 4.4f, 5.6f, 9.6f)
        };

        private static readonly Shape[] Fish =
        {
            new Shape(0xFFFFFF, 2f, 6.6f, 3.6f, 7.8f, 5.6f, 7.6f, 6.8f, 6.7f, 5.6f, 5.7f, 3.6f, 5.5f),
            new Shape(0xFFFFFF, 6.2f, 6.7f, 8f, 8f, 8f, 5.4f),
            new Shape(0xE3F1F5, 2.6f, 2.8f, 4f, 3.8f, 5.6f, 3.6f, 6.6f, 2.9f, 5.6f, 2.1f, 4f, 1.9f),
            new Shape(0xE3F1F5, 2.9f, 2.8f, 1.4f, 3.9f, 1.4f, 1.8f)
        };

        private static Shape[] Boulders(int light, int middle, int dark)
        {
            return new[]
            {
                new Shape(dark, 4.6f, 1f, 9.3f, 1f, 9.5f, 3.6f, 7.9f, 6f, 5.6f, 5.4f),
                new Shape(middle, 5.6f, 5.4f, 7.9f, 6f, 7.4f, 3.2f, 5f, 2.6f),
                new Shape(dark, 0.7f, 1f, 6.2f, 1f, 6.6f, 4.4f, 4.9f, 8.6f, 2.4f, 8f, 0.6f, 4f),
                new Shape(middle, 0.6f, 4f, 2.4f, 8f, 3.3f, 4.6f, 1.6f, 1f, 0.7f, 1f),
                new Shape(light, 2.4f, 8f, 4.9f, 8.6f, 5.3f, 5.6f, 3.3f, 4.6f)
            };
        }

        private static Shape[] ShapesFor(Feature feature)
        {
            switch (feature)
            {
                case Feature.Trees: return Trees;
                case Feature.Stone: return Stone;
                case Feature.Iron: return Iron;
                case Feature.Rock: return Rock;
                case Feature.WitchHut: return WitchHut;
                case Feature.Cave: return Cave;
                case Feature.Fish: return Fish;
            }
            return null;
        }

        // ---- Drawing ----

        // Which neighbours are of the other kind: land around a water tile, or water around a land tile.
        public const int West = 1, East = 2, South = 4, North = 8, SouthWest = 16, SouthEast = 32, NorthWest = 64, NorthEast = 128;

        public static int CoastOf(PaintMap map, int index)
        {
            int x = index % map.Width;
            int z = index / map.Width;
            bool land = Spot.IsLand(map[index]);
            int coast = 0;
            if (IsOther(map, x - 1, z, land)) coast |= West;
            if (IsOther(map, x + 1, z, land)) coast |= East;
            if (IsOther(map, x, z - 1, land)) coast |= South;
            if (IsOther(map, x, z + 1, land)) coast |= North;
            if (land) return coast;
            if (IsOther(map, x - 1, z - 1, land)) coast |= SouthWest;
            if (IsOther(map, x + 1, z - 1, land)) coast |= SouthEast;
            if (IsOther(map, x - 1, z + 1, land)) coast |= NorthWest;
            if (IsOther(map, x + 1, z + 1, land)) coast |= NorthEast;
            return coast;
        }

        private static bool IsOther(PaintMap map, int x, int z, bool land)
        {
            return map.Contains(x, z) && Spot.IsLand(map[map.IndexOf(x, z)]) != land;
        }

        // Always the same for the same tile, but without a visible pattern.
        public static int ShadeOf(int x, int z)
        {
            uint hash = (uint)(x * 374761393 + z * 668265263);
            hash = (hash ^ (hash >> 13)) * 1274126177;
            return (int)((hash ^ (hash >> 16)) & 3);
        }

        // The features, drawn once for every tile size that is used.
        private static readonly Dictionary<int, Color32[]> Drawn = new Dictionary<int, Color32[]>();

        // One tile of size x size pixels, bottom row first. The shade makes neighbouring tiles
        // slightly different and runs from 0 to 3.
        public static void DrawTile(Color32[] pixels, int size, byte spot, int coast, int shade)
        {
            Color32 ground = GroundColors[(int)Spot.GroundOf(spot)];
            bool land = Spot.IsLand(spot);
            float brightness = land ? 0.965f + 0.0225f * shade : 0.99f + 0.006f * shade;
            ground = Drawing.Scale(ground, brightness);
            Feature standing = Spot.FeatureOf(spot);
            if (standing == Feature.Trees) ground = Drawing.Blend(ground, Undergrowth);
            for (int i = 0; i < size * size; i++) pixels[i] = ground;

            if (coast != 0) DrawCoast(pixels, size, land, coast);

            Color32[] feature = FeatureAt(size, standing);
            if (feature == null) return;
            for (int i = 0; i < size * size; i++)
            {
                if (feature[i].a > 0) pixels[i] = Drawing.Blend(pixels[i], feature[i]);
            }
        }

        // A soft line of foam on water that touches land, and a thin dark edge on the land.
        private static void DrawCoast(Color32[] pixels, int size, bool land, int coast)
        {
            float reach = land ? 0.07f : 0.38f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float px = (x + 0.5f) / size;
                    float py = (y + 0.5f) / size;
                    float distance = 1f;
                    if ((coast & West) != 0) distance = Mathf.Min(distance, px);
                    if ((coast & East) != 0) distance = Mathf.Min(distance, 1f - px);
                    if ((coast & South) != 0) distance = Mathf.Min(distance, py);
                    if ((coast & North) != 0) distance = Mathf.Min(distance, 1f - py);
                    if (!land)
                    {
                        if ((coast & SouthWest) != 0) distance = Mathf.Min(distance, Length(px, py));
                        if ((coast & SouthEast) != 0) distance = Mathf.Min(distance, Length(1f - px, py));
                        if ((coast & NorthWest) != 0) distance = Mathf.Min(distance, Length(px, 1f - py));
                        if ((coast & NorthEast) != 0) distance = Mathf.Min(distance, Length(1f - px, 1f - py));
                    }
                    if (distance >= reach) continue;

                    Color32 color = land ? Cliff : Foam;
                    float strength = land ? 0.75f : 0.85f * (1f - distance / reach);
                    color.a = (byte)(strength * 255f);
                    pixels[y * size + x] = Drawing.Blend(pixels[y * size + x], color);
                }
            }
        }

        // A tiny picture of the whole map with one pixel per tile, bottom row first.
        public static Color32[] DrawThumbnail(PaintMap map)
        {
            Color32[] pixels = new Color32[map.Count];
            for (int i = 0; i < pixels.Length; i++)
            {
                Shape[] shapes = ShapesFor(Spot.FeatureOf(map[i]));
                bool showsGround = shapes == null || shapes == Fish;
                pixels[i] = showsGround ? GroundColors[(int)Spot.GroundOf(map[i])] : shapes[shapes.Length - 1].Color;
            }
            return pixels;
        }

        private static float Length(float x, float y) { return Mathf.Sqrt(x * x + y * y); }

        private static Color32[] FeatureAt(int size, Feature feature)
        {
            Shape[] shapes = ShapesFor(feature);
            if (shapes == null) return null;
            int key = size * 8 + (int)feature;
            Color32[] pixels;
            if (!Drawn.TryGetValue(key, out pixels)) Drawn[key] = pixels = Drawing.Draw(shapes, size);
            return pixels;
        }
    }
}
