using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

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
        string result = "PASS Fill, heated swap, full-budget reversal, Undo and native Sell";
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
    }
}
