using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace EddsMapPainter
{
    // Knows whether the mouse is over a part of the screen that nothing else covers.
    public sealed class PointerArea : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public bool IsOver { get; private set; }

        public void OnPointerEnter(PointerEventData eventData) { IsOver = true; }
        public void OnPointerExit(PointerEventData eventData) { IsOver = false; }
        private void OnDisable() { IsOver = false; }
    }

    // A short explanation that the status line shows while the mouse rests on a button.
    public sealed class Hint : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        private static Hint shown;

        public string Text;

        public static string Current { get { return shown == null ? null : shown.Text; } }

        public void OnPointerEnter(PointerEventData eventData) { shown = this; }
        public void OnPointerExit(PointerEventData eventData) { Hide(); }
        private void OnDisable() { Hide(); }

        private void Hide()
        {
            if (shown == this) shown = null;
        }
    }

    // Tells a right click on a button apart from a left click.
    public sealed class RightClick : MonoBehaviour, IPointerClickHandler
    {
        public UnityAction Clicked;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right && Clicked != null) Clicked();
        }
    }

    // The building blocks of the painter screen, in the style of the game's own menus.
    public static class Ui
    {
        public static readonly Color BackColor = Drawing.Rgb(0x16222C);
        public static readonly Color PanelColor = Drawing.Rgb(0x263640);
        public static readonly Color HeaderColor = Drawing.Rgb(0x0C161E);
        public static readonly Color FieldColor = Drawing.Rgb(0x11212E);
        public static readonly Color ButtonColor = Drawing.Rgb(0x285A7E);
        public static readonly Color PickedColor = Drawing.Rgb(0xFFCB52);
        public static readonly Color TextColor = Drawing.Rgb(0xF2F6F8);
        public static readonly Color MutedColor = Drawing.Rgb(0xA6B9C5);
        public static readonly Color GoodColor = Drawing.Rgb(0x8EF060);
        public static readonly Color BadColor = Drawing.Rgb(0xFF9A70);

        // Everything drawn for the painter, so that closing it can free the memory again.
        private static readonly List<Object> drawn = new List<Object>();
        private static Sprite frameSprite;

        private static Button gameButton;
        private static TextMeshProUGUI gameText;

        // Buttons and texts will look like this button of the game.
        public static void CopyLookOf(Button button)
        {
            gameButton = button;
            gameText = button.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        public static void FreeDrawings()
        {
            foreach (Object item in drawn) Object.Destroy(item);
            drawn.Clear();
            frameSprite = null;
        }

        // ---- Parts ----

        public static RectTransform NewRect(string name, Transform parent)
        {
            GameObject item = new GameObject(name, typeof(RectTransform));
            item.layer = parent.gameObject.layer;
            item.transform.SetParent(parent, false);
            return (RectTransform)item.transform;
        }

        public static Image NewImage(string name, RectTransform parent, Color color)
        {
            Image image = NewRect(name, parent).gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        public static RawImage NewPicture(string name, RectTransform parent, Texture texture)
        {
            RawImage picture = NewRect(name, parent).gameObject.AddComponent<RawImage>();
            picture.texture = texture;
            picture.raycastTarget = false;
            return picture;
        }

        public static TextMeshProUGUI NewText(string name, RectTransform parent, string content, float size, Color color, TextAlignmentOptions alignment)
        {
            TextMeshProUGUI text = NewRect(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (gameText != null)
            {
                text.font = gameText.font;
                text.fontSharedMaterial = gameText.fontSharedMaterial;
            }
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.enableWordWrapping = false;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }

        public static TextMeshProUGUI NewParagraph(string name, RectTransform parent, string content, float size, Color color)
        {
            TextMeshProUGUI text = NewText(name, parent, content, size, color, TextAlignmentOptions.TopLeft);
            text.enableWordWrapping = true;
            return text;
        }

        // A button without anything on it.
        public static Button NewPlainButton(string name, RectTransform parent, UnityAction onClick)
        {
            Image background = NewImage(name, parent, ButtonColor);
            background.raycastTarget = true;
            Button button = background.gameObject.AddComponent<Button>();
            button.targetGraphic = background;
            button.navigation = NoNavigation();
            if (gameButton != null && gameButton.image != null)
            {
                background.sprite = gameButton.image.sprite;
                background.type = gameButton.image.type;
                background.color = gameButton.image.color;
                background.pixelsPerUnitMultiplier = gameButton.image.pixelsPerUnitMultiplier;
                button.transition = gameButton.transition;
                button.colors = gameButton.colors;
                button.spriteState = gameButton.spriteState;
            }

            button.onClick.AddListener(delegate
            {
                SfxSystem.PlayUiSelect();
                onClick();
                ClearSelection();
            });
            return button;
        }

        public static Button NewButton(string name, RectTransform parent, string label, float size, UnityAction onClick)
        {
            Button button = NewPlainButton(name, parent, onClick);
            TextMeshProUGUI text = NewText("Label", (RectTransform)button.transform, label, size, TextColor, TextAlignmentOptions.Center);
            Stretch(text.rectTransform, 2f, 0f, 2f, 2f); // The game's buttons have a dark lower edge.
            return button;
        }

        public static TextMeshProUGUI LabelOf(Button button) { return button.GetComponentInChildren<TextMeshProUGUI>(true); }

        public static void SetHint(Component item, string text)
        {
            Hint hint = item.GetComponent<Hint>();
            if (hint == null) hint = item.gameObject.AddComponent<Hint>();
            hint.Text = text;
        }

        // The bright line around whatever is selected.
        public static Image NewFrame(RectTransform parent, Color color)
        {
            if (frameSprite == null)
            {
                const int size = 12;
                const float border = 4f;
                Color32[] white = new Color32[size * size];
                for (int i = 0; i < white.Length; i++) white[i] = new Color32(255, 255, 255, 255);
                frameSprite = Sprite.Create(NewTexture(size, size, white, false), new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 200f, 0,
                    SpriteMeshType.FullRect, new Vector4(border, border, border, border));
                drawn.Add(frameSprite);
            }
            Image frame = NewImage("Frame", parent, color);
            frame.sprite = frameSprite;
            frame.type = Image.Type.Sliced;
            frame.fillCenter = false;
            return frame;
        }

        public static TMP_InputField NewTextBox(string name, RectTransform parent, string placeholder, int maxLength)
        {
            const float size = 14f;
            Image background = NewImage(name, parent, FieldColor);
            background.raycastTarget = true;
            GameObject box = background.gameObject;
            box.SetActive(false); // The input field needs its parts assigned before it wakes up.

            RectTransform viewport = NewRect("Viewport", background.rectTransform);
            Stretch(viewport, 8f, 1f, 8f, 1f);
            viewport.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI empty = NewText("Placeholder", viewport, placeholder, size, MutedColor, TextAlignmentOptions.MidlineLeft);
            Stretch(empty.rectTransform, 0f, 0f, 0f, 0f);
            TextMeshProUGUI text = NewText("Text", viewport, "", size, TextColor, TextAlignmentOptions.MidlineLeft);
            Stretch(text.rectTransform, 0f, 0f, 0f, 0f);

            TMP_InputField input = box.AddComponent<TMP_InputField>();
            input.targetGraphic = background;
            input.textViewport = viewport;
            input.textComponent = text;
            input.placeholder = empty;
            input.fontAsset = text.font;
            input.pointSize = size;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.characterLimit = maxLength;
            input.richText = false;
            input.customCaretColor = true;
            input.caretColor = TextColor;
            input.selectionColor = new Color(ButtonColor.r, ButtonColor.g, ButtonColor.b, 0.8f);
            input.navigation = NoNavigation();
            box.SetActive(true);
            return input;
        }

        public static Texture2D NewTexture(int width, int height, Color32[] pixels, bool smooth)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, smooth);
            texture.hideFlags = HideFlags.HideAndDontSave; // The game throws away unused textures when it makes a map.
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = smooth ? FilterMode.Trilinear : FilterMode.Point;
            if (pixels != null)
            {
                texture.SetPixels32(pixels);
                texture.Apply(smooth);
            }
            drawn.Add(texture);
            return texture;
        }

        // ---- Layout ----

        // Positions a part by its distance from the parent's top left corner.
        public static void Place(Component item, float left, float top, float width, float height)
        {
            RectTransform rect = (RectTransform)item.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(left, -top);
            rect.sizeDelta = new Vector2(width, height);
        }

        public static void Stretch(Component item, float left, float top, float right, float bottom)
        {
            RectTransform rect = (RectTransform)item.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        // A column along the left (side 0) or right (side 1) edge of the parent.
        public static void PlaceColumn(Component item, float side, float width, float top, float bottom)
        {
            RectTransform rect = (RectTransform)item.transform;
            rect.anchorMin = new Vector2(side, 0f);
            rect.anchorMax = new Vector2(side, 1f);
            rect.pivot = new Vector2(side, 0.5f);
            rect.offsetMin = new Vector2(side == 0f ? 0f : -width, bottom);
            rect.offsetMax = new Vector2(side == 0f ? width : 0f, -top);
        }

        // A bar along the top (edge 1) or bottom (edge 0) of the parent.
        public static void PlaceBar(Component item, float edge, float height, float left, float right)
        {
            RectTransform rect = (RectTransform)item.transform;
            rect.anchorMin = new Vector2(0f, edge);
            rect.anchorMax = new Vector2(1f, edge);
            rect.pivot = new Vector2(0.5f, edge);
            rect.offsetMin = new Vector2(left, edge == 0f ? 0f : -height);
            rect.offsetMax = new Vector2(-right, edge == 0f ? height : 0f);
        }

        // ---- Focus ----

        // Otherwise the last clicked button would react again to Space or Enter.
        public static void ClearSelection()
        {
            EventSystem events = EventSystem.current;
            if (events != null && !events.alreadySelecting) events.SetSelectedGameObject(null);
        }

        private static Navigation NoNavigation()
        {
            Navigation navigation = new Navigation();
            navigation.mode = Navigation.Mode.None;
            return navigation;
        }
    }
}
