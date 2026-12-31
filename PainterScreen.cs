using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EddsMapPainter
{
    // The painter itself: the canvas with everything around it, and what mouse and keyboard do.
    // The small windows on top of it are in PainterDialogs.cs.
    public sealed partial class PainterScreen
    {
        private const float TopHeight = 44f;
        private const float StatusHeight = 30f;
        private const float Gap = 6f;
        private const float KeepEvery = 120f; // Seconds. Even a crash should not cost more than this.

        private readonly Toolbox tools;
        private readonly GameObject root;
        private readonly RectTransform screen;
        private readonly MapView view;
        private readonly RectTransform viewport;
        private readonly ToolPanel toolPanel;
        private readonly InfoPanel infoPanel;
        private readonly TextMeshProUGUI mapName;
        private readonly TextMeshProUGUI status;
        private readonly TextMeshProUGUI zoomText;
        private readonly Button undoButton;
        private readonly Button redoButton;
        private readonly Image toast;
        private readonly TextMeshProUGUI toastText;
        private readonly bool cameraWasOn;
        private readonly bool creative;
        private readonly System.Random random = new System.Random();

        private PaintMap map;
        private OriginalMap original; // The game's own map if that is what is being painted on, or null.
        private int shownRevision = -1;
        private string savedName; // The name this map was loaded from or saved under, or null.
        private int savedRevision;
        private int keptRevision;
        private float keepAt;
        private float toastUntil;
        private int buildIn;
        private bool buildFailed;

        private int strokeButton = -1;
        private Tile strokeTile;
        private int startX, startZ, lastX, lastZ;
        private bool lastShift;
        private bool moving;
        private Vector2 lastMouse;
        private Tool toolBeforePick;

        public bool IsOpen { get; private set; }

        public PainterScreen(Toolbox tools)
        {
            this.tools = tools;
            creative = Player.inst.creativeMode;
            toolBeforePick = tools.Tool == Tool.Pick ? Tool.Brush : tools.Tool;

            root = new GameObject("Edd's Map Painter");
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 5000;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>(); // The same scale as the game's menus.
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();

            Image background = Ui.NewImage("Background", (RectTransform)root.transform, Ui.BackColor);
            background.raycastTarget = true; // Nothing behind the painter can be clicked.
            screen = background.rectTransform;
            Ui.Stretch(screen, 0f, 0f, 0f, 0f);

            Image top = Ui.NewImage("Top", screen, Ui.HeaderColor);
            Ui.PlaceBar(top, 1f, TopHeight, 0f, 0f);
            Image left = Ui.NewImage("Left", screen, Ui.PanelColor);
            Ui.PlaceColumn(left, 0f, ToolPanel.Width, TopHeight, 0f);
            Image right = Ui.NewImage("Right", screen, Ui.PanelColor);
            Ui.PlaceColumn(right, 1f, InfoPanel.Width, TopHeight, 0f);

            RectTransform bottom = Ui.NewRect("Status", screen);
            Ui.PlaceBar(bottom, 0f, StatusHeight, ToolPanel.Width + Gap, InfoPanel.Width + Gap);
            Image canvasBack = Ui.NewImage("Canvas", screen, Ui.HeaderColor);
            canvasBack.raycastTarget = true;
            viewport = canvasBack.rectTransform;
            Ui.Stretch(viewport, ToolPanel.Width + Gap, TopHeight + Gap, InfoPanel.Width + Gap, StatusHeight);
            Canvas.ForceUpdateCanvases(); // The sizes have to be known for fitting the map into the view.

            view = new MapView(canvas, viewport);
            toolPanel = new ToolPanel(left.rectTransform, tools, OptionsChanged, PlaceFishes);
            infoPanel = new InfoPanel(right.rectTransform, tools, OptionsChanged, Use, Back);

            TextMeshProUGUI title = Ui.NewText("Title", top.rectTransform, "Edd's Map Painter", 17f, Ui.TextColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(title, 12f, 0f, 160f, TopHeight - 2f);
            mapName = Ui.NewText("Map", top.rectTransform, "", 12f, Ui.MutedColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(mapName, 176f, 1f, 270f, TopHeight - 2f);
            mapName.richText = false; // Names are shown exactly as they were typed.
            mapName.overflowMode = TextOverflowModes.Truncate;

            float edge = 10f;
            redoButton = AddTopButton(top.rectTransform, ref edge, "Redo", 54f, "Redo (Ctrl+Y)", Redo);
            undoButton = AddTopButton(top.rectTransform, ref edge, "Undo", 54f, "Undo (Ctrl+Z)", Undo);
            edge += 12f;
            AddTopButton(top.rectTransform, ref edge, "Paste code", 86f, "Paste code (Ctrl+V): opens a map code that you copied before.", PasteCode);
            AddTopButton(top.rectTransform, ref edge, "Copy code", 86f, "Copy code (Ctrl+C): copies this map as text, to share it with friends.", CopyCode);
            edge += 12f;
            AddTopButton(top.rectTransform, ref edge, "Save", 54f, "Save (Ctrl+S): keeps this map in your list.", ShowSaveDialog);
            AddTopButton(top.rectTransform, ref edge, "Load", 54f, "Load: opens one of your saved maps.", ShowLoadDialog);
            AddTopButton(top.rectTransform, ref edge, "New", 54f, "New: starts with an empty sea in the size you want.", ShowNewDialog);

            status = Ui.NewText("Text", bottom, "", 12f, Ui.MutedColor, TextAlignmentOptions.MidlineLeft);
            Ui.Stretch(status, 4f, 0f, 170f, 0f);
            status.overflowMode = TextOverflowModes.Ellipsis;
            edge = 0f;
            AddZoomButton(bottom, ref edge, "Fit", 42f, "Shows the whole map (Home).", delegate { view.Fit(); });
            AddZoomButton(bottom, ref edge, "+", 26f, "Zooms in. The mouse wheel does this too.", delegate { view.Zoom(1.25f); });
            zoomText = Ui.NewText("Zoom", bottom, "", 12f, Ui.TextColor, TextAlignmentOptions.Center);
            PlaceAtRight(zoomText, ref edge, 48f, 22f);
            AddZoomButton(bottom, ref edge, "-", 26f, "Zooms out. The mouse wheel does this too.", delegate { view.Zoom(0.8f); });

            toast = Ui.NewImage("Message", screen, new Color(0.03f, 0.07f, 0.1f, 0.94f));
            toastText = Ui.NewText("Text", toast.rectTransform, "", 13f, Ui.TextColor, TextAlignmentOptions.Center);
            Ui.Stretch(toastText, 12f, 0f, 12f, 0f);
            toastText.richText = false;
            toast.gameObject.SetActive(false);

            cameraWasOn = Cam.inst.enabled;
            Cam.inst.enabled = false;
            Ui.ClearSelection();
            GameState.inst.AlphaNumericHotkeysEnabled = false;

            original = GameMap.Read();
            string name = World.inst.HasSeed() ? null : tools.UsedName;
            ShowMap(new PaintMap(original.Width, original.Height, tools.Rules, original.Spots), name);
            IsOpen = true;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            KeepLastPainting(); // Also when the game is closed in the middle of painting.
            UnityEngine.Object.Destroy(root);
            Ui.FreeDrawings();
            Cam.inst.enabled = cameraWasOn;
            GameState.inst.AlphaNumericHotkeysEnabled = true;
        }

        private static Button AddTopButton(RectTransform bar, ref float edge, string label, float width, string hint, UnityEngine.Events.UnityAction clicked)
        {
            Button button = Ui.NewButton(label, bar, label, 12f, clicked);
            PlaceAtRight(button, ref edge, width, 27f);
            Ui.SetHint(button, hint);
            return button;
        }

        private static void AddZoomButton(RectTransform bar, ref float edge, string label, float width, string hint, UnityEngine.Events.UnityAction clicked)
        {
            Button button = Ui.NewButton("Zoom " + label, bar, label, 12f, clicked);
            PlaceAtRight(button, ref edge, width, 22f);
            Ui.SetHint(button, hint);
        }

        // Lines things up from the right end of a bar. The edge moves on for the next one.
        private static void PlaceAtRight(Component item, ref float edge, float width, float height)
        {
            RectTransform rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0.5f);
            rect.anchoredPosition = new Vector2(-edge, 0f);
            rect.sizeDelta = new Vector2(width, height);
            edge += width + 5f;
        }

        // ---- The map ----

        private void ShowMap(PaintMap newMap, string name)
        {
            strokeButton = -1;
            map = newMap;
            savedRevision = map.Revision;
            keptRevision = -1;
            keepAt = Time.unscaledTime + KeepEvery;
            shownRevision = -1;
            view.Show(map);
            ShowName(name);
        }

        private void ShowName(string name)
        {
            savedName = name;
            mapName.text = name == null ? Names.Of(map) : name + "  -  " + Names.Of(map);
        }

        // Opens another map instead of the current one, which is kept under "Last painting".
        // The name is null for maps that are not in the player's list.
        private void ReplaceMap(PaintMap newMap, string name, string message)
        {
            KeepLastPainting();
            original = null;
            ShowMap(newMap, name);
            Say(message, false);
        }

        private bool HasChanges { get { return map.Revision != savedRevision; } }

        // Work that is not saved is never lost: it can be opened again as "Last painting".
        private void KeepLastPainting()
        {
            keepAt = Time.unscaledTime + KeepEvery;
            if (!HasChanges || map.Revision == keptRevision) return;
            MapStore.Save(MapStore.LastPainting, map);
            keptRevision = map.Revision;
        }

        private void OptionsChanged()
        {
            CancelStroke();
            view.SetGrid(tools.Grid);
            toolPanel.Refresh();
            shownRevision = -1; // The limits may be different now.
        }

        private void Undo()
        {
            CancelStroke();
            map.Undo();
        }

        private void Redo()
        {
            CancelStroke();
            map.Redo();
        }

        private void PlaceFishes()
        {
            CancelStroke();
            bool[] fish = Fishes.Scatter(map, GameMap.FishRulesFor(map.Size), random);
            if (fish == null)
            {
                Say("Fish live along the coast, so paint some land first.", true);
                return;
            }
            map.ReplaceFish(fish);
            Say("New fish on " + map.CountOf(Feature.Fish) + " tiles. Click again for other places, or Undo to go back.", false);
        }

        private void CopyCode()
        {
            string code = MapCode.Write(map);
            GUIUtility.systemCopyBuffer = code;
            Say("Copied. Paste it into a chat to share this map (" + code.Length + " characters).", false);
        }

        private void PasteCode()
        {
            string problem;
            PaintMap pasted = MapCode.Read(GUIUtility.systemCopyBuffer, tools.Rules, out problem);
            if (pasted == null) Say(problem + " Copy a whole code first, then paste it here.", true);
            else ReplaceMap(pasted, null, "Opened the map from the code.");
        }

        private void Use()
        {
            CancelStroke();
            if (IsAlreadyInTheGame())
            {
                Close(); // Building it again would only lose the seed of a random map.
                return;
            }
            if (!creative && map.StartIslands == 0)
            {
                Island best = map.BestIsland ?? new Island();
                Say("You could not place your keep on this map. Your best island still needs " + InfoPanel.Missing(best) + ".", true);
                return;
            }
            ShowBuildingDialog();
            buildIn = 2; // First let the message appear.
        }

        private bool IsAlreadyInTheGame()
        {
            if (original == null) return false;
            for (int i = 0; i < map.Count; i++)
            {
                if (map[i] != original.Spots[i]) return false;
            }
            return true;
        }

        private void Build()
        {
            map.SinkSingleTiles();
            KeepLastPainting();
            buildFailed = true; // Until it is done. An error goes to the log, and the next Tick tidies up.
            GameMap.Build(map, original);
            buildFailed = false;
            GameState.inst.mainMenuMode.mapEditUI.GetComponent<MapEdit>().dirty = true; // Creative mode asks before throwing it away.
            tools.UsedName = savedName;
            Close();
        }

        private void RecoverFromFailedBuild()
        {
            buildFailed = false;
            original = null;
            CloseDialog();
            Say("The game could not build this map. Nothing is lost, and output.txt in the mod's folder says why.", true);
            World.inst.Generate(0); // A random map instead of a half-built one.
        }

        private void Back()
        {
            CancelStroke();
            if (HasChanges) ShowLeaveDialog();
            else Close();
        }

        // ---- Every frame ----

        public void Tick()
        {
            if (buildFailed) RecoverFromFailedBuild();
            if (buildIn > 0)
            {
                if (--buildIn == 0) Build();
                return;
            }

            if (dialog != null) TickDialog();
            else TickKeyboard();
            if (!IsOpen) return;
            TickMouse();

            view.Redraw();
            if (shownRevision != map.Revision && strokeButton < 0)
            {
                shownRevision = map.Revision;
                infoPanel.Refresh(map, creative);
                undoButton.interactable = map.CanUndo;
                redoButton.interactable = map.CanRedo;
            }
            if (Time.unscaledTime > keepAt && strokeButton < 0) KeepLastPainting();
            zoomText.text = view.ZoomPercent + "%";
            if (toast.gameObject.activeSelf && Time.unscaledTime > toastUntil) toast.gameObject.SetActive(false);
        }

        private static bool Shift { get { return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift); } }
        private static bool Control { get { return Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl); } }

        private void TickKeyboard()
        {
            // The typed characters, because the keys for [ and ] are in other places on many keyboards.
            foreach (char typed in Input.inputString)
            {
                if (typed == '[') ChangeSize(-1);
                else if (typed == ']') ChangeSize(1);
            }

            if (Control)
            {
                if (Input.GetKeyDown(KeyCode.Z))
                {
                    if (Shift) Redo();
                    else Undo();
                }
                else if (Input.GetKeyDown(KeyCode.Y)) Redo();
                else if (Input.GetKeyDown(KeyCode.C)) CopyCode();
                else if (Input.GetKeyDown(KeyCode.V)) PasteCode();
                else if (Input.GetKeyDown(KeyCode.S)) ShowSaveDialog();
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (strokeButton >= 0) CancelStroke();
                else Back();
            }
            else if (Input.GetKeyDown(KeyCode.Home)) view.Fit();
            else if (Input.GetKeyDown(KeyCode.B)) Choose(Tool.Brush);
            else if (Input.GetKeyDown(KeyCode.F)) Choose(Tool.Fill);
            else if (Input.GetKeyDown(KeyCode.K)) Choose(Tool.Pick);
            else if (Input.GetKeyDown(KeyCode.L)) Choose(Tool.Line);
            else if (Input.GetKeyDown(KeyCode.R)) Choose(Tool.Rectangle);
            else if (Input.GetKeyDown(KeyCode.O)) Choose(Tool.Oval);
            else if (Input.GetKeyDown(KeyCode.M))
            {
                tools.NextMirror();
                OptionsChanged();
            }
            else if (Input.GetKeyDown(KeyCode.G))
            {
                tools.Grid = !tools.Grid;
                OptionsChanged();
            }
        }

        private void Choose(Tool tool)
        {
            tools.Tool = tool;
            OptionsChanged();
        }

        private void ChangeSize(int steps)
        {
            tools.ChangeSize(steps);
            toolPanel.Refresh();
        }

        private void TickMouse()
        {
            Vector2 mouse = Input.mousePosition;
            bool over = view.PointerIsOver && dialog == null;
            bool space = Input.GetKey(KeyCode.Space);
            if (tools.Tool != Tool.Pick) toolBeforePick = tools.Tool;

            float wheel = Input.mouseScrollDelta.y;
            if (over && wheel != 0f)
            {
                if (Shift) ChangeSize(wheel > 0f ? 1 : -1);
                else view.ZoomAt(mouse, Mathf.Pow(1.2f, Mathf.Clamp(wheel, -3f, 3f)));
            }

            if (moving)
            {
                moving = Input.GetMouseButton(2) || (space && Input.GetMouseButton(0));
                if (moving) view.Move(lastMouse, mouse);
            }
            else if (over && strokeButton < 0)
            {
                moving = Input.GetMouseButtonDown(2) || (space && Input.GetMouseButtonDown(0));
            }
            lastMouse = mouse;

            int x, z;
            view.TileAt(mouse, out x, out z);
            if (strokeButton >= 0)
            {
                if (dialog != null) CancelStroke();
                else if (Input.GetMouseButton(strokeButton)) ContinueStroke(x, z);
                else FinishStroke();
            }
            else if (over && !moving && !space)
            {
                if (Input.GetMouseButtonDown(0)) StartStroke(0, x, z);
                else if (Input.GetMouseButtonDown(1)) StartStroke(1, x, z);
            }

            bool onMap = over && !moving && map.Contains(x, z);
            if (onMap || strokeButton >= 0) view.ShowCursor(x, z, CursorSize);
            else view.HideCursor();
            ShowStatus(onMap, x, z);
        }

        // The brush size only matters for the tools that use it.
        private int CursorSize
        {
            get
            {
                if (tools.Tool != Tool.Brush && tools.Tool != Tool.Line) return 1;
                return map.BrushSizeFor(strokeButton >= 0 ? strokeTile : tools.Main, tools.Size);
            }
        }

        private int statusTile = -2;
        private byte statusSpot;
        private string statusHint;

        private void ShowStatus(bool onMap, int x, int z)
        {
            string hint = Hint.Current;
            int tile = onMap ? map.IndexOf(x, z) : -1;
            byte spot = onMap ? map[tile] : (byte)0;
            if (hint == statusHint && tile == statusTile && spot == statusSpot) return;
            statusHint = hint;
            statusTile = tile;
            statusSpot = spot;

            if (hint != null) status.text = hint;
            else if (onMap) status.text = "x " + x + "   y " + z + "   " + Names.Describe(spot);
            else status.text = "Mouse wheel: zoom.   Middle button, or Space and drag: move.   Right button: second tile.";
        }

        // ---- Painting ----

        private void StartStroke(int button, int x, int z)
        {
            Tile tile = button == 0 ? tools.Main : tools.Second;
            if (tools.Tool == Tool.Pick)
            {
                if (!map.Contains(x, z)) return;
                Tile picked = Spot.TileOf(map[map.IndexOf(x, z)]);
                if (button == 0) tools.Main = picked;
                else tools.Second = picked;
                tools.Tool = toolBeforePick; // Picking is usually followed by painting.
                OptionsChanged();
                return;
            }

            strokeButton = button;
            strokeTile = tile;
            startX = lastX = x;
            startZ = lastZ = z;
            lastShift = Shift;
            map.BeginStroke();
            if (tools.Tool == Tool.Fill)
            {
                map.Fill(x, z, tile);
                FinishStroke();
                return;
            }
            PaintTo(x, z);
        }

        private void ContinueStroke(int x, int z)
        {
            if (x == lastX && z == lastZ && Shift == lastShift) return;
            PaintTo(x, z);
        }

        private void PaintTo(int x, int z)
        {
            if (tools.Tool == Tool.Brush)
            {
                map.PaintLine(lastX, lastZ, x, z, strokeTile, tools.Size);
            }
            else
            {
                map.RevertStroke(); // Shapes are drawn again from the start while the mouse moves.
                int endX = x, endZ = z;
                if (Shift) Straighten(ref endX, ref endZ);
                if (tools.Tool == Tool.Line) map.PaintLine(startX, startZ, endX, endZ, strokeTile, tools.Size);
                else if (tools.Tool == Tool.Rectangle) map.PaintRectangle(startX, startZ, endX, endZ, strokeTile, tools.Size, tools.Filled);
                else map.PaintOval(startX, startZ, endX, endZ, strokeTile, tools.Size, tools.Filled);
            }
            lastX = x;
            lastZ = z;
            lastShift = Shift;
        }

        // Shift: lines in steps of 45 degrees, and shapes as wide as they are high.
        private void Straighten(ref int x, ref int z)
        {
            int dx = x - startX;
            int dz = z - startZ;
            int longest = Math.Max(Math.Abs(dx), Math.Abs(dz));
            if (tools.Tool == Tool.Line)
            {
                if (Math.Abs(dx) * 2 < Math.Abs(dz)) dx = 0;
                else if (Math.Abs(dz) * 2 < Math.Abs(dx)) dz = 0;
                else
                {
                    dx = Math.Sign(dx) * longest;
                    dz = Math.Sign(dz) * longest;
                }
            }
            else
            {
                dx = (dx < 0 ? -1 : 1) * longest;
                dz = (dz < 0 ? -1 : 1) * longest;
            }
            x = startX + dx;
            z = startZ + dz;
        }

        private void FinishStroke()
        {
            strokeButton = -1;
            Refusal refused = map.Refused;
            Feature feature = map.RefusedFeature;
            map.EndStroke();
            shownRevision = -1;
            if (refused != Refusal.None) Say(Explain(refused, feature), true);
        }

        private void CancelStroke()
        {
            if (strokeButton < 0) return;
            strokeButton = -1;
            map.RevertStroke();
            map.EndStroke();
        }

        private string Explain(Refusal refused, Feature feature)
        {
            bool limits = tools.Rules.LimitsOn;
            string name = feature.ToString().ToLowerInvariant();
            switch (refused)
            {
                case Refusal.SeaBorder:
                    return limits ? "The outer 5 tiles have to stay sea, like on every random map." : "The outermost tile has to stay deep sea.";
                case Refusal.DeepBorder:
                    return limits ? "The outer 3 tiles have to stay deep sea, like on every random map." : "The outermost tile has to stay deep sea.";
                case Refusal.FillCounted:
                    return "Fill is only for land, water, forest, rock and fish. Place these one by one.";
            }

            if (feature == Feature.Fish) return "That is all the fish the game can hold.";
            if (feature == Feature.Rock || !limits) return "The game would get slow with more of these on one map.";
            if (feature == Feature.WitchHut) name = "witch huts";
            else if (feature == Feature.Cave) name = "caves";
            int left = map.LimitOf(feature) - map.CountOf(feature);
            if (left > 0) return "There is not enough " + name + " left for both sides of the mirror.";
            return "That is all the " + name + " a random map like this can have. You can switch the limits off on the right.";
        }

        // ---- Messages ----

        private void Say(string message, bool problem)
        {
            const float height = 34f;
            toastText.text = message;
            toastText.color = problem ? Ui.PickedColor : Ui.TextColor;
            float width = toastText.GetPreferredValues(message).x + 28f;
            RectTransform rect = toast.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2((ToolPanel.Width - InfoPanel.Width) / 2f, -(TopHeight + Gap + 10f));
            float widest = viewport.rect.width - 20f;
            toastText.enableWordWrapping = width > widest;
            rect.sizeDelta = new Vector2(Mathf.Min(width, widest), width > widest ? height * 1.4f : height);
            toast.transform.SetAsLastSibling();
            toast.gameObject.SetActive(true);
            toastUntil = Time.unscaledTime + 3f + message.Length * 0.04f;
        }
    }
}
