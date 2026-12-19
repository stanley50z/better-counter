using System;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BetterCounter;

public sealed class ModEntry : IMod
{
    internal static ModLog Log;
    public void Init(ModManifest manifest) => Log = new ModLog(manifest);
    public void OnEnable()
    {
        Tablet.Enabled = true;
        ModHook.OnGameLoadedInit += Tablet.Reset;
        Log.Log("Better Counter enabled");
    }
    public void OnDisable()
    {
        ModHook.OnGameLoadedInit -= Tablet.Reset;
        Tablet.Enabled = false;
        Tablet.Reset();
    }
}

// Only extend the side of the negotiation where the player is offering goods.
[HarmonyPatch(typeof(NegociationUIManager))]
internal static class Tablet
{
    internal static bool Enabled;
    private static Offer offer;
    private static StoreClient Client => PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
    internal static void Reset() => offer = null;

    private static string Heat(int heat) => heat > 0 ? $"  <color=#932F30>{heat}% heat</color>" : "";

    [HarmonyPrefix, HarmonyPatch("BuildItemRow")]
    private static void ShowHeat(GameItem item, string refusal, ref string right)
    {
        if (Enabled && refusal.Length == 0 && GeneralHelper.IsItemOwned(item) && StolenHelper.IsStolenItem(item))
            right = Heat(Offer.Heat(item)) + "  " + right;
    }

    [HarmonyPostfix, HarmonyPatch("BuildBuying")]
    private static void ShowActions(NegociationUIManager __instance, StoreClient storeClient, bool locked,
        NegotiationTabletFrame ___frame, TabletButton ___primaryButton, GameItem ___selectedItem)
    {
        if (!Enabled || storeClient.clientItemFeatureBuying.Contains("bribeDonation")) return;
        try
        {
            var entry = EmporiumEntry.Instance;
            if (offer?.Buyer != storeClient)
                offer = new Offer(storeClient, entry.backInvinvElement, entry.invElement, i => i.GetNegociatedValue());
            var current = offer;
            var frame = ___frame;
            var ui = __instance;
            var host = frame.buttonHost;
            // Keep the native Sell button, its price checks and the player's confirmation.
            ((RectTransform)___primaryButton.transform).anchoredPosition = new Vector2(271, 0);
            var fill = TabletUI.BigButton(frame, host, 3, 0, "Fill", () =>
                Run(ui, current, () => { current.Fill(); return null; }), 128);
            fill.SetInteractable(!locked && (!storeClient.useClientBudget || ui.GetMultiSellValue() < storeClient.GetBudget()));
            var undo = TabletUI.BigButton(frame, host, 137, 0, "Undo", () => Run(ui, current, current.Undo), 128);
            undo.SetInteractable(!locked && current.CanUndo);
            if (locked || ___selectedItem == null) return;
            var row = frame.content.GetComponentsInChildren<TabletListRow>().FirstOrDefault(r => r.selected);
            if (row != null) Expand(ui, frame, current, row, ___selectedItem);
        }
        catch (Exception e) { ModEntry.Log.Error(e.ToString()); }
    }

    // Insert native clickable rows before the existing condition, market and bargain breakdown.
    private static void Expand(NegociationUIManager ui, NegotiationTabletFrame frame, Offer current,
        TabletListRow row, GameItem selected)
    {
        var swaps = current.Replacements(selected).ToList();
        if (swaps.Count == 0) return;
        var root = (RectTransform)row.transform;
        float extra = 36 + swaps.Count * 30;
        foreach (RectTransform child in root)
            if (child.anchoredPosition.y <= -40) child.anchoredPosition += Vector2.down * extra;
        float height = Math.Max(40, root.sizeDelta.y) + extra;
        root.sizeDelta = new Vector2(502, height);
        var layout = root.GetComponent<LayoutElement>();
        layout.preferredHeight = layout.minHeight = height;
        ((RectTransform)row.hoverVisual.transform).sizeDelta = root.sizeDelta;
        var title = TabletUI.SubHeader(frame, root, "Replace with", 28);
        title.anchoredPosition = new Vector2(0, -40);
        int y = 72;
        long total = ui.GetMultiSellValue();
        foreach (var (pick, after, previous) in swaps)
        {
            var item = pick.Item;
            string label = item.GetDisplayName() + Heat(pick.Heat) + (previous ? "  <i>Previous</i>" : "");
            string value = (after - total).ToString("+0;-0;±0") + " → " + TabletUI.Credits(after);
            var option = TabletUI.ListRow(frame, root, label, value, false, null, () =>
                Run(ui, current, () => current.Swap(selected, item) ? item : selected));
            ((RectTransform)option.transform).anchoredPosition = new Vector2(0, -y);
            y += 30;
        }
    }

    // Inventory callbacks clear the tablet selection, so restore it after the whole exchange.
    private static void Run(NegociationUIManager ui, Offer current, Func<GameItem> action)
    {
        if (!Enabled || current != offer || Client != current.Buyer || current.Buyer.isBusinessComplete ||
            NegociationUIManager.IsTradeLocked()) return;
        try
        {
            var selected = action();
            if (selected != null)
            {
                ui.currentNegociatedItem = selected;
                ModReflect.Set(ui, "selectedItem", selected);
                ModReflect.Set(ui, "autoSelectedItem", null);
            }
        }
        catch (Exception e) { ModEntry.Log.Error(e.ToString()); }
        finally
        {
            ModReflect.Set(ui, "builtSignature", null);
            ui.RefreshUI();
        }
    }
}
