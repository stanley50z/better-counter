# Better Counter

Better Counter adds **Fill** and **Undo** to the buyer's negotiation tablet in [Probably Stolen](https://store.steampowered.com/app/4348910/). The regular **Sell** button still completes the deal. Built against game 1.0.1.6.

## Using the tablet

1. Place anything you want to sell by hand, then press **Fill**. The mod keeps your placements and uses the remaining space and budget.
2. Click an item to see **Replace with** above its normal details. Each row shows the change in credits and the resulting total. Click a row to exchange those two items. The last item appears first as *Previous* when it still fits. Equal and cheaper swaps stay available at full budget.
3. **Undo** reverses the last swap or the entire last Fill. Repeat to step back through the current buyer's offer. Undoing Fill returns each item to its original spot or another free spot on the same tab. Moving or pinning items yourself can prevent Undo. If a tab has no room, make space and try Undo again.
4. Review the actual tablet total and heat before pressing **Sell**. Selling stolen goods can add evidence even when the buyer accepts them.

## How Fill chooses

The first pick costs the fewest credits per occupied storage block. For the remaining blocks, Fill looks for the highest affordable combined price. Ties favor freeing more blocks, then less heat. The game checks the actual shapes and rotations during placement. Fill retries with the remaining stock if the chosen items do not all fit. This can leave a gap on a crowded counter. Estimates include market and buyer adjustments. A move that pushes the actual total over budget is reversed.

Fill and swaps draw whole items and stacks from the main storage grid and nested storage grids, including storage tabs. They skip pins, locked sources, machine internals, occupied storage containers, contraband and items the buyer would expose. Existing manual placements remain your responsibility. Security buyers never get stolen stock from this mod. Other buyers can get heated goods when they improve the offer. Heat appears next to the item.

The mod adds no save fields and requests no capabilities. The game saves actual item positions as usual. Undo history lasts only for the current buyer in memory. Disabling the mod leaves the goods where they are.

## Build and check

Set `PROBABLY_STOLEN_DIR` to the folder containing the game executable, or define the MSBuild property `GameDir` in an untracked `local.props` file. Run these commands from this folder with the .NET 8 SDK.

```
dotnet build -c Release
dotnet run --project tests -c Release
```

The build installs the DLL and manifest to `Mods/BetterCounter`. Enable **Better Counter** in Mods and restart. The checks use the installed scanner, inventory and slot code. They replace scene callbacks and prices with controlled test values.

For a disposable in-game test, build `dotnet build tests/InGame -c Release`. Activate **Better Counter Tests (dev only)** alongside Better Counter and quit. The fixture requires file access to remove its own new slot and restore save-index counters. Run `python tests/run_e2e.py` on Windows. The one-shot test exercises Fill, heated replacement, reversal at full budget, Undo, security and Sell. It quits and compares every pre-existing save and the index. Leave the fixture disabled for ordinary play. Only the main mod belongs in a release.

## Diagnostics

Windows logs live under `%USERPROFILE%/AppData/LocalLow/Questing Goose Studio/Probably Stolen/`. Look for `[Better Counter]` and exception stacks in `Player.log` and `Player-prev.log`, session events in `GameLog_*.txt` and scan results in `mod-audit.log`. The test fixture writes `ModData/better_counter_test/results.txt` and keeps pre-launch logs in its `before-*` folders. If save verification fails, that folder keeps the original save copies too. Unity may also write native crash reports under `%TEMP%/Questing Goose Studio/Probably Stolen/Crashes/`. No native dump folder was present when checked.
