# Better Counter / 卖货优化

![Workshop cover showing the Fill button and a filled counter.](preview.png)

- **Fill the counter in one click.** Press **Fill** on the buyer's tablet. The mod picks goods the buyer wants, up to their budget, and puts them on your counter. You still press Sell.\
  **一键上架。**点击顾客平板上的 **Fill**，模组会在顾客预算内挑出对方想要的商品，摆上你的柜台。成交仍由你点击出售。

  ![Fill moves goods from storage onto the counter and the tablet total reaches the buyer's budget.](01-fill.png)

- **More than the counter holds.** Fill plans for the buyer's whole budget. If it doesn't all fit, the tablet says how many goods are waiting. Each time you sell, the next batch goes up by itself.\
  **柜台放不下也没关系。**Fill 按顾客的全部预算选货。一次摆不下时，平板会提示还有多少件在等。每卖出一批，下一批自动上架。

  ![A full counter with the note that more goods wait for room.](02-passes.png)

- **Choose what sells first.** Click the type chips on the tablet to number them. Fill sells type 1 first, then type 2, then the rest. Click a numbered chip to clear it. Your order is saved for every buyer who wants those types.\
  **决定先卖哪一类。**点击平板上「感兴趣的商品」里的类别标签，依次标上 1、2。Fill 先卖 1 号类别，再卖 2 号，最后是其余类别。再点一次带数字的标签即可取消。顺序会保存，以后想要这些类别的顾客都按此处理。

  ![Two numbered type chips at the front of the row and one dimmed chip after the bar.](03-types.png)

- **Keeps versatile goods for later.** With no numbers set, items with fewer type tags sell first. A household buyer gets toothpaste before a box cutter, so the cutter is still there for a tool or weapon buyer.\
  **把用途多的留到后面。**没有标数字时，类别标签少的物品先卖。日用品顾客会先买走牙膏，美工刀留给以后想要工具或武器的顾客。

- **Swap one item, or undo.** Click an item on the tablet. **Replace with** lists other goods with the change in credits and the new total. Click one to swap. **Undo** takes back the last swap or the whole Fill and returns everything to where it was.\
  **单件替换与撤销。**点击清单里的物品，**Replace with** 下会列出可替换的商品、差价和替换后的总价，点一下即可交换。**Undo** 撤销上一次替换或整次 Fill，物品回到原位。

  ![The Replace with rows under a selected item, each with a credit change and a new total.](04-replace.png)

- **Looks beyond the storage grid.** Fill takes goods from every storage tab, bags and other containers, machine outputs such as the recycler's, and the storage of Junker packing tools. When a few credits are left, it splits a compacted block and offers part of it.\
  **不止主物品栏。**Fill 会从储藏区的所有分页、背包等容器、回收机等机器的产出格，以及废料客工具的储物格里取货。预算还剩一点时，会从压块里分出一部分来凑满。

  ![Arrows from a bag, a recycler's output and a Scrap Compactor to the counter.](05-sources.png)

## What it leaves alone / 不会动的东西

Pinned items, anything inside a locked container, machine inputs, modules and batteries in use, contraband and goods whose flaws the buyer would spot. A pin protects only the pinned item, so goods inside a pinned bag are still used. Security buyers never get stolen goods. Other buyers can, and the tablet shows each item's heat.\
钉选的物品、上锁容器里的东西、机器的输入格、使用中的模组和电池、违禁品，以及会被顾客挑出瑕疵的物品。钉选只保护被钉选的那一件，钉选的背包里的东西仍会被取用。治安人员不会收到赃物。其他顾客可能会，平板上会显示每件物品的热度。

## Settings / 功能设置

In the main menu, open Mods, select Better Counter and click the gear. **Also fill from the display case** is off by default, because the display case attracts customers. With it on, Fill still uses all other stock first and takes from the display case only for credits nothing else can cover. **Preferred types** holds the order you set with the chips. Clear it to start over. Click Apply to save your choices across all saves.\
在主菜单的模组菜单中选中 Better Counter，点击齿轮。**Also fill from the display case** 默认关闭，因为展示柜会吸引顾客。开启后，Fill 仍会先用其他库存，凑不满预算时才动用展示柜。**Preferred types** 保存你在平板上设定的类别顺序，清空即可重置。点击「应用」后，设置对所有存档生效。

![Better Counter settings for the display case and preferred types.](06-counter-settings.png)

## Compatibility and saves / 兼容性与存档

With [Store QoL Upgrade Suite](https://steamcommunity.com/sharedfiles/filedetails/?id=3832013611), packing tools in the toolbox on the wall hook supply their packs too. It works alongside [Better Junker QoL](https://steamcommunity.com/sharedfiles/filedetails/?id=3856495532).\
使用[店铺便捷升级](https://steamcommunity.com/sharedfiles/filedetails/?id=3832013611)时，挂在墙上的背包里的废料客工具也能供货。可与[废料客工具优化](https://steamcommunity.com/sharedfiles/filedetails/?id=3856495532)一起使用。

The mod never completes a sale for you. Items stay wherever they end up, and the game saves them as usual. Disabling the mod removes the buttons and leaves your goods in place.\
模组不会替你成交。物品停在哪里就留在哪里，由游戏照常保存。停用模组后按钮消失，物品留在原位。

Automated checks passed on Probably Stolen 1.0.1.6. No dependencies, extra permissions or custom save data. The buttons and notes are in English.\
已通过《深空当铺》1.0.1.6 自动化测试，无需前置模组或额外权限，不添加自定义存档数据。按钮和提示使用英文。

[Source code on GitHub / 源代码 (MIT)](https://github.com/stanley50z/better-counter)

## My other mods / 我的其他模组

- [Cross-Tab Hoppers / 跨页料斗](https://steamcommunity.com/sharedfiles/filedetails/?id=3854637658)\
  Move items across all tabs in a container. / 让料斗跨页取放物品。
- [Better Junker QoL / 废料客工具优化](https://steamcommunity.com/sharedfiles/filedetails/?id=3856495532)\
  Pack materials automatically and unload full packs at 20. / 自动打包材料，满 20 自动移出。
- [Better Phonebook / 电话簿优化](https://steamcommunity.com/sharedfiles/filedetails/?id=3856703445)\
  Skip the ringing and set up automatic orders. / 跳过响铃，按需开启自动订货。
- [Drag Batteries from Chargers / 直接从充能器拖出电池](https://steamcommunity.com/sharedfiles/filedetails/?id=3858062919)\
  Take one battery without opening the charger. / 无需打开充能器就能取出一节电池。

---

<details>
<summary>Author notes</summary>

Update [Better Counter on the Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3858717094) using app ID `4348910` and published file ID `3858717094`. It was first published on 2026-12-19 as version 1.0.0.

The [Workshop description](description.bbcode) holds the player text in [Steam BBCode](https://steamcommunity.com/comment/Recommendation/formattinghelp), with the six gallery images embedded under their paragraphs by hosted URL. After replacing an image, read its new URL with `python tools/workshop.py 3858717094`, update the description and check the signed-out page.

### Images

The cover is a separate 1280 × 720 PNG under 1 MB. `preview.png` is `cover-b.png`, picked from the three options the script builds. The numbered images are the gallery order.

| File | Shows |
| --- | --- |
| `01-fill.png` | Storage before and the counter after one Fill, with the tablet total at 197 of 200 |
| `02-passes.png` | A full counter and the tablet note for 16 goods waiting on the next pass |
| `03-types.png` | The type row with tools first, materials second and household goods unranked |
| `04-replace.png` | A selected item with its Replace with rows, and the Undo button |
| `05-sources.png` | A bag, a recycler's output and a Scrap Compactor feeding the counter |
| `06-counter-settings.png` | The mod's settings panel in the Mods menu at its defaults |

Rebuild them with `uv run --with pillow python docs/workshop/make_images.py`. The script crops the captures in [assets](assets) and adds the arrows and captions. Refresh the captures with `python tests/run_e2e.py --demo`, which stages each scene in a throwaway game on the Simplified Chinese interface and saves them under `ModData/better_counter_test/shots`. `assets/06-settings.png` is a capture of the settings panel from the Mods menu. The count badge on the block in `05-sources.png` comes from Better Junker QoL. Game content in the screenshots belongs to its owners and is outside the mod's MIT license.

Suggested tags, if available, are Mod, Quality of Life, Gameplay and Automation.

### Change note

1.0.0 - Fill the counter for a buyer in one click, in passes when it doesn't all fit. Rank item types, swap single items and undo. 一键为顾客上架，放不下时分批上架。可设定类别顺序、替换单件商品并撤销。

### Upload files

Stage only `BetterCounter.dll` and [manifest.xml](../../manifest.xml) in a clean folder outside the repository. Never include the test fixture, which declares file access. Check `mod-scan better_counter` for a matching game version and no flags or capabilities.

From the mods library root, use `python tools/workshop.py 3858717094`. Pass the staged folder to `--content` and the release summary to `--note`. Omit `--visibility` to keep the item public. Review the preview before adding `--submit`. Then run it again with only the ID and `--verify <folder>` to compare the download.

</details>
