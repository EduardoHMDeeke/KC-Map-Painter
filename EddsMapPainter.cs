using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Edd's Map Painter: paint your own map before starting a new game.
namespace EddsMapPainter
{
    // The entry point. The game creates this object and calls SceneLoaded once it has started.
    public class PainterMod : MonoBehaviour
    {
        // Shown in the seed box for painted maps. The game ignores it, because it is not a seed.
        private const string PaintedMap = "Painted map";

        private readonly HashSet<string> knownErrors = new HashSet<string>();
        private readonly Toolbox tools = new Toolbox();
        private KCModHelper helper;
        private PainterScreen painter;
        private Button paintButton;

        public void SceneLoaded(KCModHelper modHelper)
        {
            helper = modHelper;
            helper.Log("Edd's Map Painter is ready.");
        }

        private void Update()
        {
            try
            {
                Tick();
            }
            catch (Exception error)
            {
                LogOnce(error);
            }
        }

        private void OnDisable()
        {
            if (painter != null) painter.Close();
            painter = null;
        }

        private void Tick()
        {
            bool onNewMapScreen = IsOnNewMapScreen();
            if (painter != null)
            {
                if (onNewMapScreen) painter.Tick();
                else painter.Close();
                if (!painter.IsOpen) painter = null;
                return;
            }

            if (!onNewMapScreen) tools.UsedName = null;
            if (!onNewMapScreen || SeedButtonUI.inst == null) return;
            if (paintButton == null) AddPaintButton(SeedButtonUI.inst.nextSeed);
            ShowThatMapIsPainted();
        }

        private static bool IsOnNewMapScreen()
        {
            GameState state = GameState.inst;
            return state != null && state.mainMenuMode != null && state.CurrMode == state.mainMenuMode
                && state.mainMenuMode.GetState() == MainMenuMode.State.NewMap;
        }

        private void OpenPainter()
        {
            if (painter != null) return;
            try
            {
                Ui.CopyLookOf(SeedButtonUI.inst.nextSeed);
                painter = new PainterScreen(tools);
            }
            catch (Exception error)
            {
                LogOnce(error);
            }
        }

        // Puts "Paint a Map" below the game's "New Map" button and makes the window taller for it.
        private void AddPaintButton(Button newMap)
        {
            const float extraHeight = 34f;
            RectTransform buttons = (RectTransform)newMap.transform.parent;
            RectTransform settings = (RectTransform)buttons.parent;
            RectTransform window = (RectTransform)settings.parent;

            Ui.CopyLookOf(newMap);
            TextMeshProUGUI newMapText = newMap.GetComponentInChildren<TextMeshProUGUI>(true);
            paintButton = Ui.NewButton("Paint a Map", buttons, "Paint a Map", newMapText.fontSize, OpenPainter);
            RectTransform original = (RectTransform)newMap.transform;
            RectTransform rect = (RectTransform)paintButton.transform;
            rect.anchorMin = original.anchorMin;
            rect.anchorMax = original.anchorMax;
            rect.pivot = original.pivot;
            rect.sizeDelta = new Vector2(Mathf.Max(original.rect.width, 104f), original.rect.height);
            rect.anchoredPosition = original.anchoredPosition - new Vector2(0f, extraHeight);

            // The window is placed by its middle, so it also has to move up by half of that.
            window.sizeDelta += new Vector2(0f, extraHeight);
            window.anchoredPosition += new Vector2(0f, extraHeight / 2f);
            settings.anchoredPosition += new Vector2(0f, extraHeight / 2f);
            Transform title = window.Find("ChooseYourMap");
            if (title != null) ((RectTransform)title).anchoredPosition += new Vector2(0f, extraHeight);
        }

        // Only painted maps have the seed 0. Without this the box would show a seed like "LMN0".
        private static void ShowThatMapIsPainted()
        {
            if (World.inst.HasSeed()) return;
            TMP_InputField box = SeedButtonUI.inst.inputField;
            if (!box.isFocused && box.text != PaintedMap) box.text = PaintedMap;
        }

        // The same problem would otherwise fill the log 60 times a second.
        private void LogOnce(Exception error)
        {
            string text = error.ToString();
            if (knownErrors.Add(text) && helper != null) helper.Log(text);
        }
    }
}
