using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace EddsMapPainter
{
    // The left side: all tiles, the tools and their options.
    public sealed class ToolPanel
    {
        public const float Width = 214f;

        private const float Padding = 10f;
        private const float Gap = 4f;
        private const int Columns = 3;
        private const float CellWidth = (Width - Padding * 2f - Gap * (Columns - 1)) / Columns;
        private static readonly Color SecondColor = Drawing.Rgb(0xBFE3F2);

        private readonly RectTransform panel;
        private readonly Toolbox tools;
        private readonly Action changed;

        private readonly Image[] mainFrames = new Image[12];
        private readonly Image[] secondFrames = new Image[12];
        private readonly Texture2D[] tilePictures = new Texture2D[12];
        private readonly Image[] toolFrames = new Image[6];
        private readonly RawImage mainPicture;
        private readonly RawImage secondPicture;
        private readonly TextMeshProUGUI mainName;
        private readonly TextMeshProUGUI secondName;
        private readonly TextMeshProUGUI size;
        private readonly TextMeshProUGUI shapes;
        private readonly TextMeshProUGUI mirror;
        private readonly TextMeshProUGUI coast;
        private readonly TextMeshProUGUI grid;

        public ToolPanel(RectTransform panel, Toolbox tools, Action changed, UnityAction placeFishes)
        {
            this.panel = panel;
            this.tools = tools;
            this.changed = changed;

            float top = AddTitle("Tiles", 8f);
            const float tileHeight = 56f;
            foreach (Tile tile in Enum.GetValues(typeof(Tile))) AddTile(tile, top, tileHeight);
            top += 4f * (tileHeight + Gap) + 4f;

            AddMouseButton("Left mouse", Padding, top, out mainPicture, out mainName);
            AddMouseButton("Right mouse", Width / 2f + 2f, top, out secondPicture, out secondName);
            top += 42f;

            top = AddTitle("Tools", top);
            const float toolHeight = 46f;
            foreach (Tool tool in Enum.GetValues(typeof(Tool))) AddTool(tool, top, toolHeight);
            top += 2f * (toolHeight + Gap) + 6f;

            size = AddSizeRow(top);
            shapes = AddOption("Shapes", ref top, "Rectangles and ovals: only the outline, or filled.", delegate { tools.Filled = !tools.Filled; });
            mirror = AddOption("Mirror", ref top, "Mirror (M): repeats everything you paint on the other side of the map.", tools.NextMirror);
            coast = AddOption("Shallow coast", ref top, "Puts 2 tiles of shallow water around new land, like the game does.", delegate { tools.Rules.AutoCoast = !tools.Rules.AutoCoast; });
            grid = AddOption("Grid", ref top, "Grid (G): shows the lines between the tiles when you zoom in.", delegate { tools.Grid = !tools.Grid; });

            Button fishes = Ui.NewButton("Place Fishes", panel, "Place Fishes", 12f, placeFishes);
            Ui.Place(fishes, Padding, top + OptionHeight + 9f, Width - Padding * 2f, 28f);
            Ui.SetHint(fishes, "Place Fishes: replaces all fish with new ones, placed like on a random map.");
            Refresh();
        }

        public void Refresh()
        {
            for (int i = 0; i < mainFrames.Length; i++)
            {
                mainFrames[i].enabled = i == (int)tools.Main;
                secondFrames[i].enabled = i == (int)tools.Second && tools.Second != tools.Main;
            }
            for (int i = 0; i < toolFrames.Length; i++) toolFrames[i].enabled = i == (int)tools.Tool;

            mainPicture.texture = tilePictures[(int)tools.Main];
            secondPicture.texture = tilePictures[(int)tools.Second];
            mainName.text = Names.Of(tools.Main);
            secondName.text = Names.Of(tools.Second);
            size.text = tools.Size.ToString();
            shapes.text = tools.Filled ? "Filled" : "Outline";
            mirror.text = Names.Of(tools.Rules.Mirror);
            mirror.color = tools.Rules.Mirror == MirrorMode.Off ? Ui.TextColor : Ui.PickedColor;
            coast.text = tools.Rules.AutoCoast ? "On" : "Off";
            grid.text = tools.Grid ? "On" : "Off";
        }

        private float AddTitle(string title, float top)
        {
            TextMeshProUGUI text = Ui.NewText(title, panel, title, 14f, Ui.TextColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(text, Padding, top, Width - Padding * 2f, 18f);
            return top + 22f;
        }

        private static void PlaceCell(Component cell, int number, float top, float height)
        {
            Ui.Place(cell, Padding + number % Columns * (CellWidth + Gap), top + number / Columns * (height + Gap), CellWidth, height);
        }

        private void AddTile(Tile tile, float top, float height)
        {
            int number = (int)tile;
            Button button = Ui.NewPlainButton(Names.Of(tile), panel, delegate
            {
                tools.Main = tile;
                if (tools.Tool == Tool.Pick) tools.Tool = Tool.Brush;
                changed();
            });
            PlaceCell(button, number, top, height);
            RectTransform cell = (RectTransform)button.transform;
            button.gameObject.AddComponent<RightClick>().Clicked = delegate
            {
                tools.Second = tile;
                changed();
            };
            Ui.SetHint(button, Names.Explain(tile) + " Right click: second tile.");

            tilePictures[number] = Icons.Texture(tile);
            const float pictureSize = 32f;
            RawImage picture = Ui.NewPicture("Picture", cell, tilePictures[number]);
            Ui.Place(picture, (CellWidth - pictureSize) / 2f, 5f, pictureSize, pictureSize);
            TextMeshProUGUI label = Ui.NewText("Label", cell, Names.Of(tile), 10f, Ui.TextColor, TextAlignmentOptions.Center);
            Ui.Place(label, 0f, height - 18f, CellWidth, 13f);

            secondFrames[number] = Ui.NewFrame(cell, SecondColor);
            Ui.Stretch(secondFrames[number], 0f, 0f, 0f, 0f);
            mainFrames[number] = Ui.NewFrame(cell, Ui.PickedColor);
            Ui.Stretch(mainFrames[number], 0f, 0f, 0f, 0f);
        }

        // Shows which tile a mouse button paints.
        private void AddMouseButton(string label, float left, float top, out RawImage picture, out TextMeshProUGUI name)
        {
            const float width = (Width - Padding * 2f - Gap) / 2f;
            Image box = Ui.NewImage(label, panel, Ui.FieldColor);
            Ui.Place(box, left, top, width, 34f);
            picture = Ui.NewPicture("Picture", box.rectTransform, null);
            Ui.Place(picture, 5f, 5f, 24f, 24f);
            TextMeshProUGUI title = Ui.NewText("Title", box.rectTransform, label, 9f, Ui.MutedColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(title, 34f, 4f, width - 36f, 12f);
            name = Ui.NewText("Name", box.rectTransform, "", 11f, Ui.TextColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(name, 34f, 16f, width - 36f, 14f);
        }

        private void AddTool(Tool tool, float top, float height)
        {
            Button button = Ui.NewPlainButton(Names.Of(tool), panel, delegate
            {
                tools.Tool = tool;
                changed();
            });
            PlaceCell(button, (int)tool, top, height);
            Ui.SetHint(button, Names.Explain(tool));

            RectTransform cell = (RectTransform)button.transform;
            Shape[][] icons = { Icons.Brush, Icons.Fill, Icons.Pick, Icons.Line, Icons.Rectangle, Icons.Oval };
            const float iconSize = 20f;
            RawImage icon = Ui.NewPicture("Icon", cell, Icons.Texture(icons[(int)tool]));
            Ui.Place(icon, (CellWidth - iconSize) / 2f, 6f, iconSize, iconSize);
            TextMeshProUGUI label = Ui.NewText("Label", cell, Names.Of(tool), 10f, Ui.TextColor, TextAlignmentOptions.Center);
            Ui.Place(label, 0f, height - 17f, CellWidth, 12f);
            toolFrames[(int)tool] = Ui.NewFrame(cell, Ui.PickedColor);
            Ui.Stretch(toolFrames[(int)tool], 0f, 0f, 0f, 0f);
        }

        private const float OptionHeight = 24f;
        private const float OptionWidth = 96f;

        private void AddOptionLabel(string label, float top)
        {
            TextMeshProUGUI text = Ui.NewText(label, panel, label, 12f, Ui.TextColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(text, Padding, top, 100f, OptionHeight);
        }

        private TextMeshProUGUI AddOption(string label, ref float top, string hint, Action clicked)
        {
            top += OptionHeight + 5f;
            AddOptionLabel(label, top);
            Button button = Ui.NewButton(label + " button", panel, "", 12f, delegate
            {
                clicked();
                changed();
            });
            Ui.Place(button, Width - Padding - OptionWidth, top, OptionWidth, OptionHeight);
            Ui.SetHint(button, hint);
            return Ui.LabelOf(button);
        }

        private TextMeshProUGUI AddSizeRow(float top)
        {
            const string hint = "Brush size: also with the keys [ and ], or Shift and the mouse wheel.";
            const float buttonWidth = 30f;
            float left = Width - Padding - OptionWidth;
            AddOptionLabel("Brush size", top);
            Button smaller = Ui.NewButton("Smaller", panel, "-", 14f, delegate { tools.ChangeSize(-1); changed(); });
            Ui.Place(smaller, left, top, buttonWidth, OptionHeight);
            Ui.SetHint(smaller, hint);
            Button larger = Ui.NewButton("Larger", panel, "+", 14f, delegate { tools.ChangeSize(1); changed(); });
            Ui.Place(larger, left + OptionWidth - buttonWidth, top, buttonWidth, OptionHeight);
            Ui.SetHint(larger, hint);
            TextMeshProUGUI value = Ui.NewText("Size", panel, "", 13f, Ui.TextColor, TextAlignmentOptions.Center);
            Ui.Place(value, left + buttonWidth, top, OptionWidth - buttonWidth * 2f, OptionHeight);
            return value;
        }
    }
}
