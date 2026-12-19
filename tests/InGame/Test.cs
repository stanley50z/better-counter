using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// A separate, opt-in local test fixture. Inert without a one-shot trigger.
public sealed class Test : IMod
{
    private const string Id = "better_counter_test";
    private ModLog log;
    public void Init(ModManifest manifest) => log = new ModLog(manifest);
    public void OnEnable() => ModHook.OnModAssetsLoaded += Ready;
    public void OnDisable() => ModHook.OnModAssetsLoaded -= Ready;

    private void Ready(LoadedMod mod)
    {
        if (mod.Manifest.ID != Id || !ModHelper.ModDataFileExists(Id, "run.flag")) return;
        if (!ModHelper.DeleteModDataFile(Id, "run.flag")) return;
        ModHelper.StartCoroutine(Id, Run());
    }

    // Start a new slot using the same controls as the main menu. Never load a player's run.
    private IEnumerator Run()
    {
        Application.runInBackground = true;
        while (MainMenuUIController.Instance == null || NewGameData.Instance == null) yield return null;
        if (!ModHelper.IsModRunning("better_counter")) { Finish("FAIL Better Counter inactive"); yield break; }
        var active = SaveFiles.IndexLoad("activeSaveSlotId", new List<int>());
        int generator = SaveFiles.IndexLoad("slotIdGenerator", 0);
        int count = SaveFiles.IndexLoad("totalRunCount", 0);
        float played = SaveFiles.IndexLoad("totalPlayTimeSeconds", 0f);
        var data = NewGameData.Instance;
        data.startType = NewGameData.StartType.SCAV;
        data.startScenarioId = "";
        data.skipIntro = true;
        data.disableTutorialHint = true;
        data.endlessMode = data.hardMode = false;
        data.difficultyId = "normal";
        data.startingPerks.Clear();
        data.saveSlot = -1;
        data.saveFile = null;
        MainMenuUIController.Instance.StartNewGameClick();
        while (SceneManager.GetActiveScene().name != "InventoryScene" || PlayerStore.Instance == null ||
            PlayerStore.Instance.saveSlotId < 0 || EmporiumEntry.Instance?.invElement == null ||
            NegociationUIManager.Instance?.uiObject == null) yield return null;
        int slot = PlayerStore.Instance.saveSlotId;
        if (active.Contains(slot)) { Finish("FAIL unexpected existing slot"); yield break; }
        string result = "PASS Fill, heated swap, full-budget reversal, Undo, native Sell, extra sources, part of a block and type chips";
        var steps = Scenario();
        while (true)
        {
            try
            {
                if (!steps.MoveNext()) break;
            }
            catch (Exception error) { result = "FAIL " + error; break; }
            // The tablet destroys old buttons at the end of the frame.
            yield return steps.Current;
        }
        SaveFiles.DeleteSlot(slot);
        SaveFiles.IndexDeleteKey("history_" + slot);
        SaveFiles.IndexSave("slotIdGenerator", generator);
        SaveFiles.IndexSave("totalRunCount", count);
        SaveFiles.IndexSave("totalPlayTimeSeconds", played);
        Finish(result + "\nRemoved test slot " + slot);
    }

    private void Finish(string result)
    {
        log.Log(result);
        ModHelper.WriteModDataFileText(Id, "results.txt", result);
        Application.Quit();
    }

    // Use real game items with controlled prices and invoke the listeners on the visible tablet.
    private static IEnumerator Scenario()
    {
        var store = PlayerStore.Instance;
        var entry = EmporiumEntry.Instance;
        var ui = NegociationUIManager.Instance;
        var client = new StoreClient { clientIntent = StoreClient.ClientIntent.BUY, displayName = "Test buyer",
            identifier = "counterTest", isIntroduced = true, acceptRetailMarkup = false };
        client.SetBudget(100);
        client.onDealAccepted = () => store.currentClientInstance = null;
        store.currentClientInstance = StoreClientInstance.CreateClientInstance(client);
        var storage = entry.invElement;
        var counter = entry.backInvinvElement;
        var frame = ModReflect.Get<NegotiationTabletFrame>(ui, "frame");
        GameItem Add(string id, int price)
        {
            var item = DirectoryMaster.Item(id);
            item.SetValue(price);
            item.EnableTag("COUNTER_FIXTURE");
            if (GraphUtils.TryAcceptOnce(storage, item) != 0) throw new Exception("Could not place " + id);
            return item;
        }
        client.clientBuyingTagList.Add("COUNTER_FIXTURE");
        void Click(string label)
        {
            var button = frame.buttonHost.GetComponentsInChildren<TabletButton>()
                .Single(b => b.label.text == label);
            if (!button.Interactable) throw new Exception(label + " disabled");
            button.button.onClick.Invoke();
        }
        void Row(GameItem item, string expected = "")
        {
            var row = frame.content.GetComponentsInChildren<TabletListRow>().First(r =>
                r.GetComponentsInChildren<TextMeshProUGUI>().First().text.StartsWith(item.GetDisplayName()));
            if (!row.GetComponentsInChildren<TextMeshProUGUI>().First().text.Contains(expected))
                throw new Exception("Missing row label " + expected);
            row.onClick();
        }
        var first = Add("screwdriver",40);
        var second = Add("wire_cutter",45);
        var start1 = first.modifiedShape.Clone();
        var start2 = second.modifiedShape.Clone();
        string At(GameItem i) => $"{i.identifier} in {i.parentInventory?.identifier} ({i.modifiedShape.minX},{i.modifiedShape.minY})";
        ui.OpenUI();
        yield return null;
        Click("Fill");
        yield return null;
        if (ui.GetMultiSellValue()!=85) throw new Exception("Wrong fill " + ui.GetMultiSellValue());
        var hot = Add("welder",60);
        StolenHelper.SetHeat(hot,25);
        Row(second);
        yield return null;
        Row(hot, "25% heat");
        yield return null;
        if (hot.parentInventory!=counter || ui.GetMultiSellValue()!=100) throw new Exception("Hot swap failed");
        Row(second, "Previous");
        yield return null;
        if (second.parentInventory!=counter || ui.GetMultiSellValue()!=85) throw new Exception("Reverse swap failed");
        Click("Undo");
        yield return null;
        if (ui.GetMultiSellValue()!=100 || hot.parentInventory!=counter) throw new Exception("Undo reverse swap failed");
        Click("Undo");
        yield return null;
        if (ui.GetMultiSellValue()!=85 || second.parentInventory!=counter) throw new Exception("Undo heated swap failed");
        Click("Undo");
        yield return null;
        if (first.parentInventory!=storage || second.parentInventory!=storage || hot.parentInventory!=storage)
            throw new Exception($"Undo did not restore {At(first)}, {At(second)}, {At(hot)}. Welder overlaps originals: {hot.modifiedShape.Intersects(start1)}, {hot.modifiedShape.Intersects(start2)}");
        client.isSecurity=true;
        Click("Fill");
        yield return null;
        if (ui.GetMultiSellValue()!=85 || hot.parentInventory==counter) throw new Exception("Security check failed");
        var cash = store.playerCash;
        ModReflect.Get<TabletButton>(ui,"primaryButton").button.onClick.Invoke();
        if (store.playerCash != cash+85) throw new Exception("Sale failed");
        yield return null;
        var sources = Sources(Click);
        while (sources.MoveNext()) yield return sources.Current;
        var ranks = Ranks(Click);
        while (ranks.MoveNext()) yield return ranks.Current;
        var passes = Passes(Click);
        while (passes.MoveNext()) yield return passes.Current;
    }

    // A fourth buyer can pay for more goods than the counter holds. Fill puts up one pass and says
    // what waits. The sale leaves the buyer the rest of the budget, and the rest goes up by itself.
    private static IEnumerator Passes(Action<string> click)
    {
        var store = PlayerStore.Instance;
        var entry = EmporiumEntry.Instance;
        var ui = NegociationUIManager.Instance;
        var counter = entry.backInvinvElement;
        var frame = ModReflect.Get<NegotiationTabletFrame>(ui, "frame");
        var client = new StoreClient { clientIntent = StoreClient.ClientIntent.BUY, displayName = "Bulk buyer",
            identifier = "counterPasses", isIntroduced = true, acceptRetailMarkup = false };
        client.SetBudget(1000);
        client.clientBuyingTagList.Add("MODIFIED_SEED");
        store.currentClientInstance = StoreClientInstance.CreateClientInstance(client);
        var goods = new List<GameItem>();
        var area = counter.inventoryShape;
        for (int cells = 0; cells < area.width * area.height * 4 / 3;)
        {
            var item = DirectoryMaster.Item("screwdriver");
            item.SetValue(10);
            item.EnableTag("MODIFIED_SEED");
            if (GraphUtils.TryAcceptOnce(entry.invElement, item) != 0) throw new Exception("Storage is too full for the bulk goods");
            goods.Add(item);
            cells += item.GetModifiedItemSize();
        }
        TextMeshProUGUI Note() => frame.content.GetComponentsInChildren<TextMeshProUGUI>()
            .FirstOrDefault(t => t.text.StartsWith("Waiting for room"));
        ui.OpenUI();
        yield return null;
        click("Fill");
        yield return null;
        int waiting = goods.Count(i => i.parentInventory != counter);
        if (waiting == 0 || waiting == goods.Count) throw new Exception($"Expected two passes, {waiting} of {goods.Count} waited");
        if (Note() == null || !Note().text.Contains(waiting + " more")) throw new Exception("No note for the waiting goods: " + Note()?.text);
        long total = ui.GetMultiSellValue();
        var cash = store.playerCash;
        ModReflect.Get<TabletButton>(ui, "primaryButton").button.onClick.Invoke();
        if (store.playerCash != cash + total) throw new Exception("First pass did not sell");
        yield return null;
        if (store.currentClientInstance == null || client.GetBudget() != 1000 - total)
            throw new Exception("The buyer did not stay with the rest of the budget");
        // The next pass goes up by itself once the sold goods have left the counter.
        for (int wait = 0; wait < 30 && goods.Any(i => GeneralHelper.IsItemOwned(i) && i.parentInventory != counter); wait++)
            yield return null;
        yield return null;
        if (goods.Any(i => GeneralHelper.IsItemOwned(i) && i.parentInventory != counter)) throw new Exception("The second pass left goods behind");
        if (Note() != null) throw new Exception("The note stayed after the last pass");
        if (ui.GetMultiSellValue() != waiting * 10) throw new Exception("Second pass total " + ui.GetMultiSellValue());
    }

    // A third buyer wants two real item types and can afford one of the two fixture items. Click
    // the tablet's type chips and check that Fill follows the saved order. The fixture items
    // borrow two types a new shop does not stock, so nothing else competes.
    private static IEnumerator Ranks(Action<string> click)
    {
        var store = PlayerStore.Instance;
        var entry = EmporiumEntry.Instance;
        var ui = NegociationUIManager.Instance;
        var counter = entry.backInvinvElement;
        var frame = ModReflect.Get<NegotiationTabletFrame>(ui, "frame");
        var client = new StoreClient { clientIntent = StoreClient.ClientIntent.BUY, displayName = "Type buyer",
            identifier = "counterRanks", isIntroduced = true, acceptRetailMarkup = false };
        client.SetBudget(50);
        client.clientBuyingTagList.Add("ART");
        client.clientBuyingTagList.Add("ORGAN");
        client.clientBuyingTagList.Add("LOTTERY");
        store.currentClientInstance = StoreClientInstance.CreateClientInstance(client);
        GameItem Add(string id, int price, string type)
        {
            var item = DirectoryMaster.Item(id);
            item.SetValue(price);
            item.EnableTag(type);
            if (GraphUtils.TryAcceptOnce(entry.invElement, item) != 0) throw new Exception("Could not place " + id);
            return item;
        }
        var tool = Add("screwdriver", 45, "ART");
        var ore = Add("wire_cutter", 40, "ORGAN");
        Button Chip(string type) => frame.infoHost.GetComponentsInChildren<Button>().Single(b =>
            b.GetComponentInChildren<TextMeshProUGUI>().text.Contains(TypeHelper.GetTypeDisplayName(type)));

        var setting = (ConfigEntry<string>)ModConfig.Find("better_counter").Get("type_order");
        string before = setting.Value;
        try
        {
            setting.Set("");
            ui.OpenUI();
            yield return null;
            if (frame.infoHost.GetComponentsInChildren<Button>().Length != 3) throw new Exception("Type chips are not buttons");
            Chip("ORGAN").onClick.Invoke();
            yield return null;
            if (setting.Value != "ORGAN") throw new Exception("Chip click saved " + setting.Value);
            if (Chip("ORGAN").transform.Find("Rank") == null || Chip("ART").transform.Find("Rank") != null)
                throw new Exception("Only the favorite type should carry a number");
            if (Chip("ORGAN").transform.position.x >= Chip("ART").transform.position.x)
                throw new Exception("The favorite type did not move to the front");
            click("Fill");
            yield return null;
            if (ore.parentInventory != counter || tool.parentInventory == counter) throw new Exception("Fill ignored the favorite type");
            click("Undo");
            yield return null;
            Chip("ART").onClick.Invoke();
            yield return null;
            // Two favorites and one plain type on screen. Keep a picture of the real chips,
            // without the new-game control hints that cover the shop.
            StoreUIManager.Instance.controlHintOverlay.SetActive(false);
            yield return null;
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.persistentDataPath,
                "ModData", Id, "chips.png"));
            yield return null;
            yield return null;
            Chip("ORGAN").onClick.Invoke();
            yield return null;
            if (setting.Value != "ART") throw new Exception("Clearing a chip saved " + setting.Value);
            click("Fill");
            yield return null;
            if (tool.parentInventory != counter || ore.parentInventory == counter) throw new Exception("Fill ignored the new favorite");
            click("Undo");
            yield return null;
        }
        finally
        {
            setting.Set(before);
        }
    }

    // A second buyer for goods kept outside the open storage grid: a bag, a recycler, the display
    // case and a packing tool in a grid that another mod adds to the shop's owned items.
    private static IEnumerator Sources(Action<string> click)
    {
        var store = PlayerStore.Instance;
        var entry = EmporiumEntry.Instance;
        var ui = NegociationUIManager.Instance;
        var storage = entry.invElement;
        var counter = entry.backInvinvElement;
        var client = new StoreClient { clientIntent = StoreClient.ClientIntent.BUY, displayName = "Source buyer",
            identifier = "counterSources", isIntroduced = true, acceptRetailMarkup = false };
        client.SetBudget(100);
        client.clientBuyingTagList.Add("COUNTER_SOURCES");
        client.clientBuyingIdList.Add(MaterialCompactorHelper.COMPACTED_SCRAP_METAL_ID);
        store.currentClientInstance = StoreClientInstance.CreateClientInstance(client);

        GameItem Put(string id, GameGridInventory grid, int price = 0)
        {
            var item = DirectoryMaster.Item(id);
            if (price > 0)
            {
                item.SetValue(price);
                item.EnableTag("COUNTER_SOURCES");
            }
            // Machine grids only take what the machine allows. Lift the rule for the fixture item.
            var rule = grid.mayInventoryAddItemFunc;
            grid.mayInventoryAddItemFunc = null;
            int left = GraphUtils.TryAcceptOnce(grid, item);
            grid.mayInventoryAddItemFunc = rule;
            if (left != 0) throw new Exception("Could not place " + id);
            return item;
        }
        GameGridInventory Panel(GameItem machine, string role) =>
            (((MachineryPanelRow)machine.contentWindow.childElement).GetPanel(role).content as MachineryIntake)?.content
            as GameGridInventory ?? throw new Exception("No " + role + " grid");

        var bag = Put("backpack_small", storage);
        // A pin keeps the bag itself off the counter. The goods inside stay available.
        bag.EnableTag(ItemPinHelper.PINNED_TAG);
        var pocket = bag.contentWindow.childElement as GameGridInventory ?? throw new Exception("No bag grid");
        var bagged = Put("screwdriver", pocket, 20);
        var recycler = Put("recycler", storage);
        var output = Panel(recycler, "output");
        var made = Put("wire_cutter", output, 15);
        var fed = Put("screwdriver", Panel(recycler, "input"), 10);
        var shown = Put("welder", entry.showcaseElement, 30);
        var window = new PixelWindow();
        Hook.Grid = new GameGridInventory(8, 6);
        window.Attach(Hook.Grid);
        window.Validate();
        var tool = Put(MaterialCompactorHelper.SCRAP_COMPACTOR_ID, Hook.Grid);
        var kind = MaterialCompactorHelper.KindOfToolFor(tool, MaterialCompactorHelper.SCRAP_METAL_ID);
        // Nineteen units. Better Junker QoL moves a full block of twenty out of its tool.
        for (int i = 0; i < 19; i++)
            if (!MaterialCompactorHelper.TryPackUnit(tool, kind, 12)) throw new Exception("Could not pack scrap");
        var tray = MaterialCompactorHelper.GetGrid(tool);
        var block = tray.childItems.Single();
        GameItem Part() => counter.childItems.SingleOrDefault(i => i.identifier == block.identifier);

        var setting = (ConfigEntry<bool>)ModConfig.Find("better_counter").Get("display_case");
        bool before = setting.Value;
        try
        {
            setting.Set(false);
            ui.OpenUI();
            yield return null;
            click("Fill");
            yield return null;
            long total = ui.GetMultiSellValue();
            if (bagged.parentInventory != counter) throw new Exception("Fill skipped the bag");
            if (made.parentInventory != counter) throw new Exception("Fill skipped the recycler output");
            if (fed.parentInventory == counter) throw new Exception("Fill took a recycler input");
            if (shown.parentInventory == counter) throw new Exception("Fill took from the display case while off");
            var part = Part();
            if (part == null || block.parentInventory != tray) throw new Exception("No part of the block was offered");
            int units = MaterialCompactorHelper.GetCount(part), kept = MaterialCompactorHelper.GetCount(block);
            if (units + kept != 19 || part.unitValue + block.unitValue != 228)
                throw new Exception($"Split lost units or value: {units}+{kept}, {part.unitValue}+{block.unitValue}");
            // The two whole items cost 35. One more unit must not have fit the budget of 100.
            if (total > 100 || 100 - total > (total - 35) / units)
                throw new Exception($"Part did not reach the budget: {total} with {units} units");
            click("Undo");
            yield return null;
            if (counter.childItems.Count != 0 || Part() != null) throw new Exception("Undo left goods on the counter");
            if (MaterialCompactorHelper.GetCount(block) != 19 || block.unitValue != 228)
                throw new Exception("Undo did not merge the part back");
            if (bagged.parentInventory != pocket) throw new Exception("Undo did not return the bagged item");
            if (made.parentInventory != storage) throw new Exception("Undo did not put the recycler output in storage");

            // Storage and the block cover the budget, so the display case keeps its goods.
            setting.Set(true);
            click("Fill");
            yield return null;
            if (shown.parentInventory == counter || bagged.parentInventory != counter || Part() == null)
                throw new Exception("Fill took from the display case before other stock");
            click("Undo");
            yield return null;
            // Without the block, other stock leaves credits over. The display case covers them.
            Hook.Grid = null;
            click("Fill");
            yield return null;
            if (shown.parentInventory != counter || bagged.parentInventory != counter)
                throw new Exception("Fill skipped the display case while on");
            click("Undo");
            yield return null;
            if (shown.parentInventory != entry.showcaseElement) throw new Exception("Undo did not refill the display case");
        }
        finally
        {
            setting.Set(before);
            Hook.Grid = null;
        }
    }
}

// Stand in for a mod that keeps a grid of its own, as Store QoL does with its wall hook.
[HarmonyPatch(typeof(EmporiumEntry), nameof(EmporiumEntry.GetAllOwnedItems))]
internal static class Hook
{
    internal static GameGridInventory Grid;

    private static void Postfix(List<GameItem> __result)
    {
        if (Grid != null) __result.AddRange(GraphUtils.FindAllChildrenType<GameItem>(Grid));
    }
}
