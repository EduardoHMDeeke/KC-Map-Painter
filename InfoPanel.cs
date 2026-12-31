using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace EddsMapPainter
{
    // The right side: the limits, what a start island needs, and the way out.
    public sealed class InfoPanel
    {
        public const float Width = 214f;

        private const float Padding = 10f;
        private const float Inner = Width - Padding * 2f;
        private const float RowHeight = 21f;
        private static readonly Feature[] Counted = { Feature.Stone, Feature.Iron, Feature.Cave, Feature.WitchHut };

        // One of the things an island needs.
        private sealed class Check
        {
            public RawImage Mark;
            public TextMeshProUGUI Amount;
        }

        private readonly RectTransform panel;
        private readonly Toolbox tools;
        private readonly Texture2D yes;
        private readonly Texture2D no;
        private readonly TextMeshProUGUI limitsState;
        private readonly TextMeshProUGUI limitsText;
        private readonly TextMeshProUGUI[] counts = new TextMeshProUGUI[Counted.Length];
        private readonly Check size;
        private readonly Check fertile;
        private readonly Check stone;
        private readonly Check trees;
        private readonly TextMeshProUGUI verdict;
        private readonly TextMeshProUGUI rivals;

        public InfoPanel(RectTransform panel, Toolbox tools, Action changed, UnityEngine.Events.UnityAction use, UnityEngine.Events.UnityAction back)
        {
            this.panel = panel;
            this.tools = tools;
            yes = Icons.Texture(Icons.Yes);
            no = Icons.Texture(Icons.No);

            AddTitle("Limits", 8f);
            Button limits = Ui.NewButton("Limits", panel, "", 12f, delegate
            {
                tools.Rules.LimitsOn = !tools.Rules.LimitsOn;
                changed();
            });
            Ui.Place(limits, Width - Padding - 60f, 6f, 60f, 23f);
            Ui.SetHint(limits, "On: at most what a random map can have. Off: paint as much as you like.");
            limitsState = Ui.LabelOf(limits);

            float top = 34f;
            Tile[] tiles = { Tile.Stone, Tile.Iron, Tile.Cave, Tile.WitchHut };
            string[] names = { "Stone", "Iron", "Caves", "Witch huts" };
            for (int i = 0; i < Counted.Length; i++)
            {
                RawImage picture = Ui.NewPicture("Picture", panel, Icons.Texture(tiles[i]));
                Ui.Place(picture, Padding, top + 2f, 17f, 17f);
                counts[i] = AddRow(names[i], ref top, 24f);
            }
            limitsText = Ui.NewParagraph("Limits text", panel, "", 10.5f, Ui.MutedColor);
            Ui.Place(limitsText, Padding, top + 4f, Inner, 56f);
            top += 70f;

            AddTitle("Start island", top);
            top += 24f;
            size = AddCheck("Size", ref top);
            fertile = AddCheck("Fertile land", ref top);
            stone = AddCheck("Stone", ref top);
            trees = AddCheck("Forest", ref top);
            verdict = Ui.NewParagraph("Verdict", panel, "", 11.5f, Ui.TextColor);
            Ui.Place(verdict, Padding, top + 5f, Inner, 62f);
            top += 74f;

            AddTitle("Rival kingdoms", top);
            top += 24f;
            rivals = Ui.NewParagraph("Rivals", panel, "", 11.5f, Ui.TextColor);
            Ui.Place(rivals, Padding, top, Inner, 76f);

            AddExit("Use this map", yes, 15f, 52f, 42f, "Builds this map in the game. You can still come back and change it.", use);
            AddExit("Back", no, 13f, 12f, 32f, "Back (Esc): leaves the painter without using this map.", back);
        }

        private void AddTitle(string title, float top)
        {
            TextMeshProUGUI text = Ui.NewText(title, panel, title, 14f, Ui.TextColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(text, Padding, top, Inner, 18f);
        }

        private TextMeshProUGUI AddRow(string label, ref float top, float indent)
        {
            TextMeshProUGUI name = Ui.NewText(label, panel, label, 12f, Ui.TextColor, TextAlignmentOptions.MidlineLeft);
            Ui.Place(name, Padding + indent, top, Inner - indent, RowHeight);
            TextMeshProUGUI amount = Ui.NewText(label + " amount", panel, "", 12f, Ui.TextColor, TextAlignmentOptions.MidlineRight);
            Ui.Place(amount, Padding + indent, top, Inner - indent, RowHeight);
            top += RowHeight;
            return amount;
        }

        private Check AddCheck(string label, ref float top)
        {
            Check check = new Check();
            check.Mark = Ui.NewPicture("Mark", panel, no);
            Ui.Place(check.Mark, Padding + 2f, top + 4f, 13f, 13f);
            check.Amount = AddRow(label, ref top, 24f);
            return check;
        }

        private void AddExit(string label, Texture2D icon, float textSize, float bottom, float height, string hint, UnityEngine.Events.UnityAction clicked)
        {
            Button button = Ui.NewButton(label, panel, label, textSize, clicked);
            RectTransform rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(Padding, bottom);
            rect.sizeDelta = new Vector2(Inner, height);
            Ui.SetHint(button, hint);
            RawImage picture = Ui.NewPicture("Icon", rect, icon);
            Ui.Place(picture, 14f, (height - 18f) / 2f - 1f, 16f, 16f);
        }

        // ---- Contents ----

        public void Refresh(PaintMap map, bool creative)
        {
            bool on = tools.Rules.LimitsOn;
            limitsState.text = on ? "On" : "Off";
            limitsState.color = on ? Ui.TextColor : Ui.PickedColor;
            for (int i = 0; i < Counted.Length; i++)
            {
                int count = map.CountOf(Counted[i]);
                int limit = map.LimitOf(Counted[i]);
                counts[i].text = on ? count + " / " + limit : count.ToString();
                counts[i].color = !on || count < limit ? Ui.TextColor : count == limit ? Ui.PickedColor : Ui.BadColor;
            }
            limitsText.text = on
                ? "The most a random map of this size can have. Each extra island over 200 tiles allows " + map.Size.StonePerExtraIsland
                    + " more stone and " + map.Size.IronPerExtraIsland + " more iron."
                : "No limits: paint as much as you like. Only the outermost tile has to stay deep sea.";

            Island best = map.BestIsland ?? new Island();
            Show(size, best.SizeOk, best.Size, Island.MinSize);
            Show(fertile, best.FertileOk, best.Fertile, Island.MinFertile);
            Show(stone, best.StoneOk, best.Stone, Island.MinStone);
            Show(trees, best.TreesOk, best.Trees, Island.MinTrees);
            ShowVerdict(map, best, creative);
            ShowRivals(map);
        }

        private void Show(Check check, bool ok, int amount, int needed)
        {
            check.Mark.texture = ok ? yes : no;
            check.Amount.text = amount + " <size=85%><color=#A6B9C5>min " + needed + "</color></size>";
        }

        private void ShowVerdict(PaintMap map, Island best, bool creative)
        {
            if (map.StartIslands > 0)
            {
                verdict.color = Ui.GoodColor;
                verdict.text = map.StartIslands == 1 ? "You can start here." : "You can start on " + map.StartIslands + " islands.";
                return;
            }
            verdict.color = creative ? Ui.MutedColor : Ui.BadColor;
            verdict.text = "Missing on your best island: " + Missing(best) + "." + (creative ? " Creative mode works without it." : "");
        }

        public static string Missing(Island island)
        {
            List<string> missing = new List<string>();
            if (!island.SizeOk) missing.Add((Island.MinSize - island.Size) + " more tiles");
            if (!island.FertileOk) missing.Add((Island.MinFertile - island.Fertile) + " fertile");
            if (!island.StoneOk) missing.Add((Island.MinStone - island.Stone) + " stone");
            if (!island.TreesOk) missing.Add((Island.MinTrees - island.Trees) + " forest");
            return string.Join(", ", missing.ToArray());
        }

        private void ShowRivals(PaintMap map)
        {
            int slots = map.RivalSlots;
            rivals.color = slots > 0 ? Ui.GoodColor : Ui.MutedColor;
            string room = slots == 0 ? "No room for rivals yet." : slots == 1 ? "Room for 1 rival." : "Room for " + slots + " rivals.";
            rivals.text = room + " <color=#A6B9C5>Every kingdom, yours too, needs its own island like above plus 1 iron. Shallow water joins islands.</color>";
        }
    }
}
