using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace EddsMapPainter
{
    // The canvas: shows the map and lets the player zoom and move around.
    public sealed class MapView
    {
        // The map is drawn into several pictures, so that a brush stroke only has to update a few.
        private const int ChunkTiles = 25;
        private const float MaxZoom = 56f;
        private const float GridFromPixels = 7f;

        private readonly Canvas canvas;
        private readonly RectTransform viewport;
        private readonly PointerArea pointer;
        private readonly RectTransform content; // One unit in here is one tile.
        private readonly RawImage grid;
        private readonly Image[] landBorder = new Image[4];
        private readonly Image[] mirrorLines = new Image[2];
        private readonly RawImage[] cursors = new RawImage[4];

        private PaintMap map;
        private byte[] shown; // What the pictures currently show.
        private int tilePixels;
        private Color32[] tileBuffer;
        private Texture2D[] chunks;
        private bool[] chunkChanged;
        private int chunksWide;
        private readonly List<RawImage> pictures = new List<RawImage>();
        private readonly List<int> toDraw = new List<int>();
        private bool[] isToDraw;

        private float zoom; // Canvas units per tile.
        private float fitZoom;
        private Vector2 corner; // Where the map's bottom left corner is, seen from the middle of the view.
        private bool pointFilter;
        private int cursorSize;
        private bool gridWanted = true;

        public MapView(Canvas canvas, RectTransform viewport)
        {
            this.canvas = canvas;
            this.viewport = viewport;
            viewport.pivot = new Vector2(0.5f, 0.5f);
            viewport.gameObject.AddComponent<RectMask2D>();
            pointer = viewport.gameObject.AddComponent<PointerArea>();

            content = Ui.NewRect("Map", viewport);
            content.anchorMin = content.anchorMax = new Vector2(0.5f, 0.5f);
            content.pivot = Vector2.zero;

            RectTransform picturesParent = Ui.NewRect("Pictures", content);
            Cover(picturesParent);
            grid = Ui.NewPicture("Grid", content, NewGridTexture());
            Cover(grid.rectTransform);
            for (int i = 0; i < landBorder.Length; i++) landBorder[i] = Ui.NewImage("Land border", content, new Color(1f, 1f, 1f, 0.55f));
            for (int i = 0; i < mirrorLines.Length; i++) mirrorLines[i] = Ui.NewImage("Mirror line", content, Ui.PickedColor);
            for (int i = 0; i < cursors.Length; i++) cursors[i] = Ui.NewPicture("Cursor", content, null);
            HideCursor();
        }

        public bool PointerIsOver { get { return pointer.IsOver; } }
        public int ZoomPercent { get { return Mathf.RoundToInt(zoom / fitZoom * 100f); } }

        // ---- Showing a map ----

        public void Show(PaintMap newMap)
        {
            map = newMap;
            map.ClearChanged();
            shown = map.CopyTiles();
            isToDraw = new bool[map.Count];
            toDraw.Clear();

            foreach (RawImage picture in pictures) Object.Destroy(picture.gameObject);
            pictures.Clear();
            if (chunks != null)
            {
                foreach (Texture2D chunk in chunks) Object.Destroy(chunk);
            }

            // Extra Large maps get slightly smaller pictures to save memory.
            tilePixels = Mathf.Max(map.Width, map.Height) > 150 ? 12 : 16;
            tileBuffer = new Color32[tilePixels * tilePixels];
            chunksWide = (map.Width + ChunkTiles - 1) / ChunkTiles;
            int chunksHigh = (map.Height + ChunkTiles - 1) / ChunkTiles;
            chunks = new Texture2D[chunksWide * chunksHigh];
            chunkChanged = new bool[chunks.Length];
            for (int i = 0; i < chunks.Length; i++) AddChunk(i);

            grid.uvRect = new Rect(0f, 0f, map.Width, map.Height);
            content.sizeDelta = new Vector2(map.Width, map.Height);
            for (int i = 0; i < map.Count; i++) MarkForDrawing(i);
            DrawMarked();
            Fit();
        }

        private void AddChunk(int number)
        {
            int left = number % chunksWide * ChunkTiles;
            int bottom = number / chunksWide * ChunkTiles;
            int width = Mathf.Min(ChunkTiles, map.Width - left);
            int height = Mathf.Min(ChunkTiles, map.Height - bottom);
            chunks[number] = Ui.NewTexture(width * tilePixels, height * tilePixels, null, true);
            chunks[number].filterMode = FilterMode.Bilinear;
            pointFilter = false;

            RawImage picture = Ui.NewPicture("Part " + number, (RectTransform)content.GetChild(0), chunks[number]);
            RectTransform rect = picture.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(left, bottom);
            rect.sizeDelta = new Vector2(width, height);
            pictures.Add(picture);
        }

        // Draws the tiles that look different from what is on the screen.
        public void Redraw()
        {
            if (map.Changed.Count == 0) return;
            foreach (int index in map.Changed)
            {
                byte spot = map[index];
                if (spot == shown[index]) continue;
                bool coastMoved = Spot.IsLand(spot) != Spot.IsLand(shown[index]);
                shown[index] = spot;
                if (coastMoved) MarkWithNeighbours(index);
                else MarkForDrawing(index);
            }
            map.ClearChanged();
            DrawMarked();
        }

        private void MarkWithNeighbours(int index)
        {
            int x = index % map.Width;
            int z = index / map.Width;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (map.Contains(x + dx, z + dz)) MarkForDrawing(map.IndexOf(x + dx, z + dz));
                }
            }
        }

        private void MarkForDrawing(int index)
        {
            if (isToDraw[index]) return;
            isToDraw[index] = true;
            toDraw.Add(index);
        }

        private void DrawMarked()
        {
            foreach (int index in toDraw)
            {
                isToDraw[index] = false;
                int x = index % map.Width;
                int z = index / map.Width;
                int chunk = z / ChunkTiles * chunksWide + x / ChunkTiles;
                chunkChanged[chunk] = true;
                TileArt.DrawTile(tileBuffer, tilePixels, map[index], TileArt.CoastOf(map, index), TileArt.ShadeOf(x, z));
                chunks[chunk].SetPixels32(x % ChunkTiles * tilePixels, z % ChunkTiles * tilePixels, tilePixels, tilePixels, tileBuffer);
            }
            toDraw.Clear();
            for (int i = 0; i < chunks.Length; i++)
            {
                if (chunkChanged[i]) chunks[i].Apply(true);
                chunkChanged[i] = false;
            }
        }

        // ---- Zooming and moving ----

        // Zooms so that the whole map is visible.
        public void Fit()
        {
            Vector2 space = viewport.rect.size;
            fitZoom = Mathf.Max(0.5f, Mathf.Min(space.x / map.Width, space.y / map.Height) * 0.97f);
            zoom = fitZoom;
            corner = new Vector2(map.Width, map.Height) * (-0.5f * zoom);
            ApplyView();
        }

        public void Zoom(float factor) { ZoomAround(Vector2.zero, factor); }

        // The tile under the mouse stays where it is.
        public void ZoomAt(Vector2 mouse, float factor) { ZoomAround(ToView(mouse), factor); }

        private void ZoomAround(Vector2 point, float factor)
        {
            float next = Mathf.Clamp(zoom * factor, fitZoom * 0.5f, Mathf.Max(MaxZoom, fitZoom));
            corner = point - (point - corner) * (next / zoom);
            zoom = next;
            ApplyView();
        }

        public void Move(Vector2 fromMouse, Vector2 toMouse)
        {
            corner += ToView(toMouse) - ToView(fromMouse);
            ApplyView();
        }

        // Also works outside the map, so that a stroke can leave it and come back.
        public void TileAt(Vector2 mouse, out int x, out int z)
        {
            Vector2 tile = (ToView(mouse) - corner) / zoom;
            x = Mathf.FloorToInt(tile.x);
            z = Mathf.FloorToInt(tile.y);
        }

        private Vector2 ToView(Vector2 mouse)
        {
            Vector2 point;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(viewport, mouse, null, out point);
            return point;
        }

        private void ApplyView()
        {
            // The middle of the view always stays on the map, so it cannot get lost.
            corner.x = Mathf.Clamp(corner.x, -map.Width * zoom, 0f);
            corner.y = Mathf.Clamp(corner.y, -map.Height * zoom, 0f);
            content.anchoredPosition = corner;
            content.localScale = new Vector3(zoom, zoom, 1f);

            float screenPixels = zoom * canvas.scaleFactor;
            bool wantsPoint = screenPixels > tilePixels * 2f; // Sharp edges when zoomed in, smooth when zoomed out.
            if (wantsPoint != pointFilter)
            {
                pointFilter = wantsPoint;
                foreach (Texture2D chunk in chunks) chunk.filterMode = wantsPoint ? FilterMode.Point : FilterMode.Bilinear;
            }
            ShowLines();
        }

        // ---- Lines over the map ----

        public void SetGrid(bool on)
        {
            gridWanted = on;
            ShowLines();
        }

        // The grid, the border that land may not cross, and the lines of the mirror.
        public void ShowLines()
        {
            grid.enabled = gridWanted && zoom * canvas.scaleFactor >= GridFromPixels;

            float thickness = 1.2f / zoom;
            float edge = map.SeaBorder;
            float right = map.Width - edge;
            float top = map.Height - edge;
            PlaceLine(landBorder[0], edge, edge, right - edge, thickness);
            PlaceLine(landBorder[1], edge, top - thickness, right - edge, thickness);
            PlaceLine(landBorder[2], edge, edge, thickness, top - edge);
            PlaceLine(landBorder[3], right - thickness, edge, thickness, top - edge);

            MirrorMode mirror = map.Settings.Mirror;
            mirrorLines[0].enabled = mirror == MirrorMode.LeftRight || mirror == MirrorMode.Both;
            mirrorLines[1].enabled = mirror == MirrorMode.TopBottom || mirror == MirrorMode.Both;
            PlaceLine(mirrorLines[0], (map.Width - thickness) / 2f, 0f, thickness, map.Height);
            PlaceLine(mirrorLines[1], 0f, (map.Height - thickness) / 2f, map.Width, thickness);
        }

        private static void PlaceLine(Image line, float x, float z, float width, float height)
        {
            RectTransform rect = line.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, z);
            rect.sizeDelta = new Vector2(width, height);
        }

        // ---- Cursor ----

        // Outlines the tiles the brush would paint, and paler where the mirror repeats them.
        public void ShowCursor(int x, int z, int size)
        {
            if (cursorSize != size) DrawCursor(size);
            MirrorMode mirror = map.Settings.Mirror;
            int otherX = map.Width - 1 - x;
            int otherZ = map.Height - 1 - z;
            bool leftRight = mirror == MirrorMode.LeftRight || mirror == MirrorMode.Both;
            bool topBottom = mirror == MirrorMode.TopBottom || mirror == MirrorMode.Both;
            PlaceCursor(0, x, z, true);
            PlaceCursor(1, otherX, z, leftRight);
            PlaceCursor(2, x, otherZ, topBottom);
            PlaceCursor(3, otherX, otherZ, leftRight && topBottom);
        }

        public void HideCursor()
        {
            foreach (RawImage cursor in cursors) cursor.enabled = false;
        }

        private void PlaceCursor(int number, int x, int z, bool visible)
        {
            RawImage cursor = cursors[number];
            cursor.enabled = visible;
            if (!visible) return;
            RectTransform rect = cursor.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x - cursorSize / 2, z - cursorSize / 2);
            rect.sizeDelta = new Vector2(cursorSize, cursorSize);
            cursor.color = new Color(1f, 1f, 1f, number == 0 ? 1f : 0.55f);
        }

        private void DrawCursor(int size)
        {
            const int pixels = 10; // Per tile.
            cursorSize = size;
            int side = size * pixels;
            Color32[] image = new Color32[side * side];
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    if (!IsInCursor(x, y, pixels, size)) continue;
                    int depth = 0;
                    while (depth < 2 && IsInCursor(x - depth - 1, y, pixels, size) && IsInCursor(x + depth + 1, y, pixels, size)
                        && IsInCursor(x, y - depth - 1, pixels, size) && IsInCursor(x, y + depth + 1, pixels, size)
                        && IsInCursor(x - depth - 1, y - depth - 1, pixels, size) && IsInCursor(x + depth + 1, y + depth + 1, pixels, size)
                        && IsInCursor(x - depth - 1, y + depth + 1, pixels, size) && IsInCursor(x + depth + 1, y - depth - 1, pixels, size)) depth++;
                    // Dark outside and light inside is visible on every tile.
                    image[y * side + x] = depth == 0 ? new Color32(12, 22, 30, 230) : depth == 1 ? new Color32(255, 255, 255, 255) : new Color32(255, 255, 255, 40);
                }
            }
            if (cursors[0].texture != null) Object.Destroy(cursors[0].texture);
            Texture2D texture = Ui.NewTexture(side, side, image, true);
            foreach (RawImage cursor in cursors) cursor.texture = texture;
        }

        private static bool IsInCursor(int x, int y, int pixels, int size)
        {
            if (x < 0 || y < 0) return false;
            int dx = x / pixels - size / 2;
            int dz = y / pixels - size / 2;
            return x < size * pixels && y < size * pixels && PaintMap.IsInBrush(dx, dz, size);
        }

        // ---- Helpers ----

        private static Texture2D NewGridTexture()
        {
            const int size = 32;
            Color32[] pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; i++)
            {
                if (i % size == 0 || i / size == 0) pixels[i] = new Color32(0, 0, 0, 105);
            }
            Texture2D texture = Ui.NewTexture(size, size, pixels, true);
            texture.wrapMode = TextureWrapMode.Repeat;
            return texture;
        }

        private static void Cover(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.zero;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
