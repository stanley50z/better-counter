using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace BetterCounter;

public sealed class ModEntry : IMod
{
    internal static ModLog Log;
    internal static string Id;
    internal static ConfigEntry<bool> DisplayCase;
    internal static ConfigEntry<string> TypeOrder;

    // The Mods menu saves both settings across runs. Fill reads them on every press.
    public void Init(ModManifest manifest)
    {
        Log = new ModLog(manifest);
        Id = manifest.ID;
        var config = ModHelper.GetConfig(Id);
        DisplayCase = config.Define("display_case", false, "Fill", () => "Also fill from the display case",
            () => "Let Fill and Replace with take goods out of the display case. The display case attracts customers, so this is off by default.");
        TypeOrder = config.Define("type_order", "", "Fill", () => "Preferred types",
            tooltip: () => "Item types Fill sells first, favorite first. Click the type chips on the tablet to change the order. Clear this field to forget it.");
    }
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
    internal static StoreClient Client => PlayerStore.Instance?.currentClientInstance?.GetClientBlueprint();
    internal static void Reset() => offer = null;

    // A chip click changes the saved order. Rebuild the tablet to show it.
    internal static void Prefer(string type)
    {
        Preference.Toggle(type);
        var ui = NegociationUIManager.Instance;
        ModReflect.Set(ui, "builtSignature", null);
        ui.RefreshUI();
    }

    // The buyer keeps the rest of the budget after a sale. Sold goods leave nothing to undo. If
    // the last Fill left planned goods waiting, put up the next pass once the counter has cleared.
    // The player still presses Sell for every pass.
    [HarmonyPostfix, HarmonyPatch(nameof(NegociationUIManager.SellMultiple))]
    private static void AfterSale(NegociationUIManager __instance)
    {
        if (!Enabled || offer == null) return;
        var current = offer;
        current.Settle();
        if (current.Waiting == 0) return;
        ModHelper.Delay(ModEntry.Id, 0f, () =>
        {
            if (!current.Loaded) Run(__instance, current, () => { current.Fill(); return null; });
        });
    }

    // The order Fill spends in: the player's favorite types first. Goods on display come after
    // everything else, type by type, so the display case empties only for credits that other
    // stock cannot cover.
    private static int Order(StoreClient buyer, GameItem item)
    {
        int type = Preference.Rank(buyer, item);
        bool shown = GraphUtils.FindParentEquals(item, EmporiumEntry.Instance.showcaseElement);
        return shown ? type + TypeHelper.ALL_TYPES_LIST.Count + 1 : type;
    }

    // Sources besides main storage: the display case when the player allows it, and packing tools
    // that another mod keeps outside the shop's own grids, such as a toolbox on Store QoL's wall
    // hook. Such mods add their grids to the shop's owned items. Only the tools' own storage is
    // used, so the rest of a scavenging kit stays put.
    private static IEnumerable<GameGridInventory> Extra()
    {
        var shop = EmporiumEntry.Instance;
        if (ModEntry.DisplayCase.Value) yield return shop.showcaseElement;
        var own = new GraphNodeStorage[] { shop.invElement, shop.backInvinvElement, shop.backInvinvElementCounter,
            shop.frontInvinvElement, shop.docInvElement, shop.showcaseElement, shop.trashInvElement,
            shop.vendingFountainElement, shop.vendingMachineElement, shop.hiddenElement };
        foreach (var tool in shop.GetAllOwnedItems(includeAfterhour: false))
        {
            if (MaterialCompactorHelper.KindOfTool(tool) == null ||
                own.Any(grid => grid != null && GraphUtils.FindParentEquals(tool, grid))) continue;
            var storage = MaterialCompactorHelper.GetGrid(tool);
            if (storage != null) yield return storage;
        }
    }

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
                offer = new Offer(storeClient, entry.backInvinvElement, entry.invElement, i => i.GetNegociatedValue(), Extra,
                    item => Order(storeClient, item));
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
            if (current.Waiting > 0)
                TabletUI.TextRow(frame, frame.content, $"Waiting for room: {current.Waiting} more, about " +
                    $"{TabletUI.Credits(current.WaitingCredits)}. They go up after you sell this pass.", 14f, TabletStyle.INK);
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
