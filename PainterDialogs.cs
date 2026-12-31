using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EddsMapPainter
{
    // The small windows over the painter: new, save, load, and leaving with changes.
    public sealed partial class PainterScreen
    {
        private const float DialogPadding = 16f;
        private const float DialogTitleHeight = 40f;

        private GameObject dialog;
        private TMP_InputField nameBox;
        private TextMeshProUGUI nameNote;

        // Opens an empty window and returns the area below its title.
        private RectTransform OpenDialog(string title, float width, float height)
        {
            CloseDialog();
            CancelStroke();
            Image shade = Ui.NewImage("Dialog", screen, new Color(0.03f, 0.06f, 0.08f, 0.72f));
            shade.raycastTarget = true;
            Ui.Stretch(shade, 0f, 0f, 0f, 0f);
            dialog = shade.gameObject;

            Image window = Ui.NewImage("Window", shade.rectTransform, Ui.PanelColor);
            window.rectTransform.sizeDelta = new Vector2(width, height + DialogTitleHeight);
            Image header = Ui.NewImage("Header", window.rectTransform, Ui.HeaderColor);
            Ui.PlaceBar(header, 1f, DialogTitleHeight, 0f, 0f);
            TextMeshProUGUI text = Ui.NewText("Title", header.rectTransform, title, 16f, Ui.TextColor, TextAlignmentOptions.MidlineLeft);
            Ui.Stretch(text, DialogPadding, 0f, DialogPadding, 0f);

            RectTransform body = Ui.NewRect("Body", window.rectTransform);
            Ui.Stretch(body, 0f, DialogTitleHeight, 0f, 0f);
            return body;
        }

        private void CloseDialog()
        {
            if (dialog != null) Object.Destroy(dialog);
            dialog = null;
            nameBox = null;
        }

        private void TickDialog()
        {
            if (Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
            else if (nameBox != null) ShowNameNote();
        }

        private static void AddBodyText(RectTransform body, string text, float top, float width, float height)
        {
            TextMeshProUGUI paragraph = Ui.NewParagraph("Text", body, text, 12.5f, Ui.MutedColor);
            Ui.Place(paragraph, DialogPadding, top, width - DialogPadding * 2f, height);
        }

        private static Button AddDialogButton(RectTransform body, string label, float left, float top, float width, UnityEngine.Events.UnityAction clicked)
        {
            Button button = Ui.NewButton(label, body, label, 13f, clicked);
            Ui.Place(button, left, top, width, 32f);
            return button;
        }

        // ---- New ----

        private void ShowNewDialog()
        {
            const float width = 372f;
            const float buttonWidth = 164f;
            RectTransform body = OpenDialog("New map", width, 204f);
            AddBodyText(body, "Starts with nothing but sea. What you painted so far is kept as \"" + MapStore.LastPainting + "\".", 12f, width, 36f);
            for (int i = 0; i < MapSize.All.Length; i++)
            {
                MapSize size = MapSize.All[i];
                Button button = Ui.NewButton(size.Name, body, size.Name + "\n<size=80%><color=#A6B9C5>" + size.Side + " x " + size.Side + " tiles</color></size>", 13f, delegate
                {
                    CloseDialog();
                    ReplaceMap(new PaintMap(size.Side, size.Side, tools.Rules), null, "Empty sea. Pick a land tile on the left and start painting.");
                });
                Ui.Place(button, DialogPadding + i % 2 * (buttonWidth + 12f), 54f + i / 2 * 50f, buttonWidth, 44f);
            }
            AddDialogButton(body, "Cancel", width - DialogPadding - 90f, 160f, 90f, CloseDialog);
        }

        // ---- Save ----

        private void ShowSaveDialog()
        {
            const float width = 380f;
            RectTransform body = OpenDialog("Save map", width, 138f);
            nameBox = Ui.NewTextBox("Name", body, "Name of this map", MapStore.LongestName);
            Ui.Place(nameBox, DialogPadding, 16f, width - DialogPadding * 2f, 34f);
            nameBox.onSubmit.AddListener(delegate { SaveMap(); });
            nameBox.text = savedName ?? "";
            nameNote = Ui.NewText("Note", body, "", 12f, Ui.PickedColor, TextAlignmentOptions.MidlineLeft);
            nameNote.richText = false;
            Ui.Place(nameNote, DialogPadding, 56f, width - DialogPadding * 2f, 20f);
            AddDialogButton(body, "Save", width - DialogPadding - 188f, 92f, 90f, SaveMap);
            AddDialogButton(body, "Cancel", width - DialogPadding - 90f, 92f, 90f, CloseDialog);
            nameBox.Select();
            nameBox.ActivateInputField();
        }

        private void ShowNameNote()
        {
            string name = MapStore.CleanName(nameBox.text);
            string old = name == null ? null : MapStore.Find(name);
            nameNote.text = old == null ? "" : "This replaces your saved map \"" + old + "\".";
        }

        private void SaveMap()
        {
            string name = MapStore.CleanName(nameBox.text);
            if (name == null)
            {
                Say("Type a name for the map first.", true);
                return;
            }
            MapStore.Save(name, map);
            savedRevision = map.Revision;
            ShowName(name);
            CloseDialog();
            Say("Saved as \"" + name + "\".", false);
        }

        // ---- Load ----

        private void ShowLoadDialog()
        {
            const float width = 440f;
            const float listHeight = 330f;
            const float rowHeight = 58f;
            RectTransform body = OpenDialog("Load map", width, listHeight + 74f);
            AddDialogButton(body, "Cancel", width - DialogPadding - 90f, listHeight + 28f, 90f, CloseDialog);

            List<string> names = MapStore.SavedNames();
            if (MapStore.Has(MapStore.LastPainting)) names.Insert(0, MapStore.LastPainting);
            if (names.Count == 0)
            {
                AddBodyText(body, "You have not saved any maps yet. Press Save to keep the one you are painting.", 16f, width, 60f);
                return;
            }

            RectTransform list = AddList(body, width, listHeight, names.Count * rowHeight);
            for (int i = 0; i < names.Count; i++) AddMapRow(list, names[i], i, rowHeight, width - DialogPadding * 2f - 12f);
        }

        private static RectTransform AddList(RectTransform body, float width, float height, float contentHeight)
        {
            Image back = Ui.NewImage("List", body, Ui.FieldColor);
            back.raycastTarget = true; // So that the wheel works between the rows too.
            Ui.Place(back, DialogPadding, 14f, width - DialogPadding * 2f, height);
            back.gameObject.AddComponent<RectMask2D>();
            RectTransform content = Ui.NewRect("Content", back.rectTransform);
            Ui.Place(content, 0f, 0f, width - DialogPadding * 2f, contentHeight);

            Image track = Ui.NewImage("Scrollbar", back.rectTransform, new Color(0f, 0f, 0f, 0.35f));
            track.raycastTarget = true;
            Ui.PlaceColumn(track, 1f, 9f, 0f, 0f);
            Image handle = Ui.NewImage("Handle", track.rectTransform, Ui.MutedColor);
            handle.raycastTarget = true;
            Ui.Stretch(handle, 1f, 0f, 1f, 0f);
            Scrollbar bar = track.gameObject.AddComponent<Scrollbar>();
            bar.handleRect = handle.rectTransform;
            bar.targetGraphic = handle;
            bar.direction = Scrollbar.Direction.BottomToTop;

            ScrollRect scroll = back.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = back.rectTransform;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 30f;
            scroll.verticalScrollbar = bar;
            scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
            return content;
        }

        private void AddMapRow(RectTransform list, string name, int number, float height, float width)
        {
            Image row = Ui.NewImage(name, list, number % 2 == 0 ? new Color(1f, 1f, 1f, 0.05f) : Color.clear);
            Ui.Place(row, 0f, number * height, width, height);

            string problem;
            PaintMap saved = MapCode.Read(MapStore.Load(name), tools.Rules, out problem);
            if (saved != null)
            {
                RawImage picture = Ui.NewPicture("Picture", row.rectTransform, Ui.NewTexture(saved.Width, saved.Height, TileArt.DrawThumbnail(saved), true));
                Ui.Place(picture, 5f, 5f, height - 10f, height - 10f);
            }
            TextMeshProUGUI title = Ui.NewText("Name", row.rectTransform, "", 13.5f, Ui.TextColor, TextAlignmentOptions.MidlineLeft);
            title.richText = false; // Names are shown exactly as they were typed.
            title.text = name;
            title.overflowMode = TextOverflowModes.Ellipsis;
            Ui.Place(title, height + 6f, 9f, width - height - 154f, 20f);
            TextMeshProUGUI info = Ui.NewText("Info", row.rectTransform, saved == null ? problem : Names.Of(saved), 11f, Ui.MutedColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(info, height + 6f, 29f, width - height - 154f, 18f);

            if (saved != null)
            {
                Button load = Ui.NewButton("Load", row.rectTransform, "Load", 12f, delegate
                {
                    CloseDialog();
                    bool isSaved = name != MapStore.LastPainting;
                    ReplaceMap(saved, isSaved ? name : null, "Opened \"" + name + "\".");
                    if (!isSaved) savedRevision = -1; // It still has no name, so it has to be kept again.
                });
                Ui.Place(load, width - 140f, 16f, 62f, 27f);
            }

            // The first click only asks.
            bool sure = false;
            Button delete = null;
            delete = Ui.NewButton("Delete", row.rectTransform, "Delete", 12f, delegate
            {
                if (!sure)
                {
                    sure = true;
                    TextMeshProUGUI label = Ui.LabelOf(delete);
                    label.text = "Sure?";
                    label.color = Ui.BadColor;
                    return;
                }
                MapStore.Delete(name);
                ShowLoadDialog();
            });
            Ui.Place(delete, width - 72f, 16f, 62f, 27f);
        }

        // ---- Leaving and building ----

        private void ShowLeaveDialog()
        {
            const float width = 400f;
            RectTransform body = OpenDialog("Leave without using this map?", width, 116f);
            AddBodyText(body, "Your painting is kept. You find it under Load as \"" + MapStore.LastPainting + "\".", 14f, width, 40f);
            AddDialogButton(body, "Leave", DialogPadding, 68f, 120f, Close);
            AddDialogButton(body, "Keep painting", width - DialogPadding - 150f, 68f, 150f, CloseDialog);
        }

        private void ShowBuildingDialog()
        {
            RectTransform body = OpenDialog("Building your map", 300f, 56f);
            AddBodyText(body, "This only takes a moment.", 18f, 300f, 24f);
        }
    }
}
