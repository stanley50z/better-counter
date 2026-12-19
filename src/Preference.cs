using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BetterCounter;

// The player's order of item types, favorite first. One order serves every buyer and every run.
// A buyer shows only the types that buyer wants, numbered in this order.
internal static class Preference
{
    internal static List<string> Order =>
        ModEntry.TypeOrder.Value.Split(',').Select(t => t.Trim()).Where(t => t.Length > 0).Distinct().ToList();

    // Add an unranked type at the end, or take a ranked type out.
    internal static void Toggle(string type)
    {
        var order = Order;
        if (!order.Remove(type)) order.Add(type);
        ModEntry.TypeOrder.Set(string.Join(",", order));
    }

    // The types on the buyer's tablet chips, in the game's order.
    internal static List<string> Types(StoreClient buyer) =>
        buyer.clientBuyingTagList?.Where(TypeHelper.ALL_TYPES_LIST.Contains).ToList() ?? new List<string>();

    internal static List<string> Ranked(StoreClient buyer)
    {
        var types = Types(buyer);
        return Order.Where(types.Contains).ToList();
    }

    // 0 for the favorite type this item belongs to. Items of no ranked type share the last place.
    internal static int Rank(StoreClient buyer, GameItem item)
    {
        var ranked = Ranked(buyer);
        int at = ranked.FindIndex(item.IsTag);
        return at < 0 ? ranked.Count : at;
    }
}

// The tablet lists a buyer's types as chips. Make each chip a button: ranked types move to the
// front in order with their number, and the rest follow a bar, dimmed.
[HarmonyPatch(typeof(TabletUI), nameof(TabletUI.InfoRow))]
internal static class Chips
{
    private static readonly Color Bright = TabletStyle.TAG_INTEREST_TEXT, Dark = TabletStyle.TAG_INTEREST_BG;

    private static Color Faded(Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

    // Reorder before the game lays the row out, so wrapping and the row height stay its own.
    // The state lists the type behind each chip, or null for an arrow or the bar.
    private static void Prefix(string label, ref IList<TabletUI.TagSpec> tags, out List<string> __state)
    {
        __state = null;
        try
        {
            var buyer = Tablet.Client;
            if (!Tablet.Enabled || buyer == null || label != LocHelper.GetLocalizedUI("ui_nego_interests")) return;
            var types = Preference.Types(buyer);
            if (types.Count < 2 || types.Count != tags.Count) return;
            var ranked = Preference.Ranked(buyer);
            var shown = new List<TabletUI.TagSpec>();
            var state = new List<string>();
            void Mark(string text)
            {
                shown.Add(new TabletUI.TagSpec(text, Color.clear, TabletStyle.INK));
                state.Add(null);
            }
            foreach (var type in ranked)
            {
                if (shown.Count > 0) Mark(">");
                var spec = tags[types.IndexOf(type)];
                // Leave room for the number plate at the chip's left edge.
                spec.text = "<space=17>" + spec.text;
                shown.Add(spec);
                state.Add(type);
            }
            var rest = types.Except(ranked).ToList();
            if (ranked.Count > 0 && rest.Count > 0) Mark("|");
            foreach (var type in rest)
            {
                var spec = tags[types.IndexOf(type)];
                if (ranked.Count > 0)
                {
                    spec.background = Faded(spec.background, 0.6f);
                    spec.textColor = Faded(spec.textColor, 0.75f);
                }
                shown.Add(spec);
                state.Add(type);
            }
            tags = shown;
            __state = state;
        }
        catch (Exception e) { ModEntry.Log.Error(e.ToString()); }
    }

    // The row's chips are the last children named Tag that sit directly under the host.
    private static void Postfix(TabletSkin skin, Transform host, List<string> __state)
    {
        if (__state == null) return;
        try
        {
            var chips = host.Cast<Transform>().Where(child => child.name == "Tag").ToList();
            chips = chips.Skip(chips.Count - __state.Count).ToList();
            int number = 0;
            var ranked = Preference.Ranked(Tablet.Client);
            for (int i = 0; i < chips.Count; i++)
            {
                string type = __state[i];
                if (type == null) continue;
                var plate = chips[i].Find("Plate").GetComponent<Image>();
                plate.raycastTarget = true;
                var button = chips[i].gameObject.AddComponent<Button>();
                button.targetGraphic = plate;
                button.onClick.AddListener(() => Tablet.Prefer(type));
                TabletUI.NoKeyboardFocus(button);
                bool isRanked = ranked.Contains(type);
                if (isRanked)
                {
                    var badge = TabletUI.NewFlat(chips[i], "Rank", 3f, 3f, 15f, 17f, Bright);
                    var digits = TabletUI.NewText(skin, badge.transform, "Number", 0f, 0f, 15f, 17f,
                        FontLoader.FontRole.Noto_Sans, 13f, Dark, TextAlignmentOptions.Center);
                    digits.text = (++number).ToString();
                }
                TabletUI.AddTooltip(plate.gameObject, () => isRanked
                    ? "Fill sells this type in this order. Click to clear its place."
                    : "Click to have Fill prefer this type.");
            }
        }
        catch (Exception e) { ModEntry.Log.Error(e.ToString()); }
    }
}
