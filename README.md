# Better Counter

Better Counter adds **Fill** and **Undo** to the buyer's negotiation tablet in [Probably Stolen](https://store.steampowered.com/app/4348910/). The regular **Sell** button still completes the deal. Built against game 1.0.1.6.

[Subscribe on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3858717094), enable **Better Counter** in the Mods menu and restart the game.

The mod's source code is available under the [MIT License](LICENSE). Game code and assets belong to their respective owners.

## Using the tablet

1. Place anything you want to sell by hand, then press **Fill**. The mod keeps your placements and uses the remaining space and budget. Fill plans for the buyer's whole budget. When the plan needs more room than the counter has, the tablet says how many goods wait. Each time you sell a pass, the next one goes up by itself. You press **Sell** for every pass.
2. To sell one type of goods first, click its chip in the tablet's list of wanted types. The first chip you click becomes 1, the next 2, and numbered chips move to the front. Click a numbered chip to clear it. Fill spends on type 1 first, then type 2, then the rest. The order is saved for every buyer who wants those types. With no numbers, Fill starts with the fewest type tags.
3. Click an item to see **Replace with** above its normal details. Each row shows the change in credits and the resulting total. Click a row to exchange those two items. The last item appears first as *Previous* when it still fits. Equal and cheaper swaps stay available at full budget.
4. **Undo** reverses the last swap or the entire last Fill. Repeat to step back through the current buyer's offer. Undoing Fill returns each item to its original spot or another free spot on the same tab. A machine's output never takes goods back, so those return to main storage. Part of a block merges back into its block. Moving or pinning items yourself can prevent Undo. If a tab has no room, make space and try Undo again. A pass the buyer has bought cannot be undone.
5. Review the actual tablet total and heat before pressing **Sell**. Selling stolen goods can add evidence even when the buyer accepts them.

## How Fill chooses

Within each numbered preference and among the remaining goods, Fill sells items with fewer type tags first, even when that earns less. It counts the types on the item's tooltip. A household buyer gets toothpaste or toilet paper (one tag) before water purification tablets (two) and a box cutter (four). That leaves the cutter available for a future tool or weapon buyer.

For goods with the same preference and tag count, Fill weighs two plans. The storage-first plan starts with the item that costs the fewest credits per occupied storage block and fills the rest for the highest total. The open plan is the highest total with no forced start. Storage-first wins unless it gives up more credits than the extra blocks it clears are worth, pricing a block at what that first item earns per block. Ties favor freeing more blocks, then less heat. Estimates include market and buyer adjustments. A move that pushes the actual total over budget is reversed.

Fill reserves counter space in the same order, trying bulky goods first within each group and checking each rotation. Goods with no spot wait for the next pass. An item that could not fit even after the sale is left out of the plan. Items already on the counter stay where they are.

When credits remain after the whole items in a group, Fill offers part of a compacted block in that group before moving to the next. A block of 20 scrap worth 240 becomes a block of 10 on the counter for a buyer with 123 left, and the other 10 stay where they were. Each block gives one part per Fill and keeps at least one unit. Stolen blocks stay whole. Replacements offer whole blocks only.

## Where goods come from

Fill and swaps draw from:

- the main storage grid, all its tabs and the containers inside it
- the output of machines in storage, such as a recycler's output grid
- the storage of packing tools (Scrap Compactor, Parts Organizer, Wire Spooler), including tools another mod keeps in its own grid, such as a toolbox on the wall hook from [Store QoL Upgrade Suite](https://steamcommunity.com/sharedfiles/filedetails/?id=3832013611)
- the display case, when you turn that on, and only after everything else

They skip pinned items, everything inside a locked container such as a security box or a locked part of a ruined machine, machine inputs, modules and power sources, occupied storage containers, contraband and items the buyer would expose. A pin protects only the pinned item. Goods inside a pinned bag or tool are still used. Existing manual placements remain your responsibility. Security buyers never get stolen stock from this mod. Other buyers can get heated goods when they improve the offer. Heat appears next to the item.

## Settings

Open **Mods → Better Counter → gear** in the main menu. **Also fill from the display case** starts off, because the display case attracts customers. Turn it on and press **Apply** to let Fill and Replace with take goods from it. Fill still spends on all other stock first, favorite types included, and takes from the display case only for credits that stock cannot cover. **Preferred types** holds the order you set with the tablet chips. Clear the field to forget it. The game stores both in `ModConfigs/better_counter.json` under the diagnostics folder below.

The mod adds no save fields and requests no capabilities. The game saves actual item positions and block counts as usual. Undo history lasts only for the current buyer in memory. Disabling the mod leaves the goods where they are.

## Build and check

Set `PROBABLY_STOLEN_DIR` to the folder containing the game executable, or define the MSBuild property `GameDir` in an untracked `local.props` file. Run these commands from this folder with the .NET 8 SDK.

```
dotnet build -c Release
dotnet run --project tests -c Release
```

The build installs the DLL and manifest to `Mods/BetterCounter`. Enable **Better Counter** in Mods and restart. The checks use the installed scanner, inventory and slot code. They replace scene callbacks and prices with controlled test values.

For a disposable in-game test, build `dotnet build tests/InGame -c Release`. Activate **Better Counter Tests (dev only)** alongside Better Counter and quit. The fixture requires file access to remove its own new slot and restore save-index counters. Run `python tests/run_e2e.py` on Windows. The one-shot test exercises Fill, heated replacement, reversal at full budget, Undo, security and Sell. A second buyer then checks a bag, a recycler's output and input, the display case switch and part of a block from a packing tool in a grid outside storage. A third buyer clicks the type chips, and a fourth buys more than the counter holds in two passes, the second going up by itself. The run leaves a picture of the chips in `ModData/better_counter_test/chips.png`. It quits and compares every pre-existing save and the index. `python tests/run_e2e.py --demo` stages scenes for the [Workshop pictures](docs/workshop/page.md) instead and saves full-screen captures under `ModData/better_counter_test/shots`. Leave the fixture disabled for ordinary play. Only the main mod belongs in a release.

## Diagnostics

Windows logs live under `%USERPROFILE%/AppData/LocalLow/Questing Goose Studio/Probably Stolen/`. Look for `[Better Counter]` and exception stacks in `Player.log` and `Player-prev.log`, session events in `GameLog_*.txt` and scan results in `mod-audit.log`. The test fixture writes `ModData/better_counter_test/results.txt` and keeps pre-launch logs in its `before-*` folders. If save verification fails, that folder keeps the original save copies too. Unity may also write native crash reports under `%TEMP%/Questing Goose Studio/Probably Stolen/Crashes/`. No native dump folder was present when checked.
