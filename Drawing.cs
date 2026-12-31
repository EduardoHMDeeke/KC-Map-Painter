using UnityEngine;

// Draws flat coloured shapes at any size. The tiles and all icons are made of them.
namespace EddsMapPainter
{
    // A flat shape. Its points are in tenths of the picture, starting at the bottom left.
    public struct Shape
    {
        public readonly Color32 Color;
        public readonly float[] Points;

        public Shape(int rgb, params float[] points)
        {
            Color = Drawing.Rgb(rgb);
            Points = points;
        }

        // The outline of an oval. Its inner edge runs backwards, which leaves the middle open.
        public static Shape Ring(int rgb, float centerX, float centerY, float radiusX, float radiusY, float thickness)
        {
            const int steps = 32;
            float[] points = new float[(steps + 1) * 4];
            for (int i = 0; i <= steps; i++)
            {
                float angle = i * 2f * Mathf.PI / steps;
                points[i * 2] = centerX + Mathf.Cos(angle) * radiusX;
                points[i * 2 + 1] = centerY + Mathf.Sin(angle) * radiusY;
                int back = points.Length - 2 - i * 2;
                points[back] = centerX + Mathf.Cos(angle) * (radiusX - thickness);
                points[back + 1] = centerY + Mathf.Sin(angle) * (radiusY - thickness);
            }
            return new Shape(rgb, points);
        }

        public static Shape Frame(int rgb, float left, float bottom, float right, float top, float thickness)
        {
            float l = left + thickness, b = bottom + thickness, r = right - thickness, t = top - thickness;
            return new Shape(rgb, left, bottom, right, bottom, right, top, left, top, left, bottom, l, b, l, t, r, t, r, b, l, b);
        }

        public bool Contains(float x, float y)
        {
            bool inside = false;
            int count = Points.Length / 2;
            for (int i = 0, j = count - 1; i < count; j = i++)
            {
                float xi = Points[i * 2], yi = Points[i * 2 + 1];
                float xj = Points[j * 2], yj = Points[j * 2 + 1];
                if (yi > y != yj > y && x < (xj - xi) * (y - yi) / (yj - yi) + xi) inside = !inside;
            }
            return inside;
        }
    }

    public static class Drawing
    {
        public static Color32 Rgb(int rgb)
        {
            return new Color32((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }

        // Draws the shapes over each other on a clear background, bottom row first. Looks at 25
        // points in every pixel, which gives smooth edges.
        public static Color32[] Draw(Shape[] shapes, int size)
        {
            const int steps = 5;
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    int hits = 0, r = 0, g = 0, b = 0;
                    for (int s = 0; s < steps * steps; s++)
                    {
                        float px = (x + (s % steps + 0.5f) / steps) * 10f / size;
                        float py = (y + (s / steps + 0.5f) / steps) * 10f / size;
                        for (int i = shapes.Length - 1; i >= 0; i--)
                        {
                            if (!shapes[i].Contains(px, py)) continue;
                            hits++;
                            r += shapes[i].Color.r;
                            g += shapes[i].Color.g;
                            b += shapes[i].Color.b;
                            break;
                        }
                    }
                    if (hits == 0) continue;
                    pixels[y * size + x] = new Color32((byte)(r / hits), (byte)(g / hits), (byte)(b / hits), (byte)(hits * 255 / (steps * steps)));
                }
            }
            return pixels;
        }

        public static Color32 Blend(Color32 under, Color32 over)
        {
            int a = over.a;
            return new Color32(
                (byte)((under.r * (255 - a) + over.r * a) / 255),
                (byte)((under.g * (255 - a) + over.g * a) / 255),
                (byte)((under.b * (255 - a) + over.b * a) / 255),
                255);
        }

        public static Color32 Scale(Color32 color, float factor)
        {
            return new Color32(
                (byte)Mathf.Min(255f, color.r * factor),
                (byte)Mathf.Min(255f, color.g * factor),
                (byte)Mathf.Min(255f, color.b * factor),
                255);
        }
    }
}
