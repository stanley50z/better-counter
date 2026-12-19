using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using BetterCounter;
using HarmonyLib;

var game = Assembly.GetExecutingAssembly().GetCustomAttributes<AssemblyMetadataAttribute>()
    .Single(a => a.Key == "GameDir").Value!;
var managed = Path.Combine(game, "Probably Stolen_Data", "Managed");
AssemblyLoadContext.Default.Resolving += (context, name) =>
{
    var path = Path.Combine(managed, name.Name + ".dll");
    return File.Exists(path) ? context.LoadFromAssemblyPath(path) : null;
};
Checks.Run(Path.Combine(game, "Mods", "BetterCounter"), managed);

static class Checks
{
    sealed class Goods(string id) : GameItem(id)
    {
        public override void Destroy() => parentInventory?.Expel(this);
        public override void Validate() { }
    }
    static void Check(bool ok, string test)
    {
        if (!ok) throw new Exception(test);
        Console.WriteLine("PASS " + test);
    }

    public static void Run(string folder, string managed)
    {
        var manifest = ModLoader.ParseManifestForTools(folder, out var issue);
        Check(manifest?.ID == "better_counter" && !ModGameVersion.NeedsWarning(manifest.GameVersions),
            $"Manifest for {ModGameVersion.Current} {issue}");
        var dll = Path.Combine(folder, manifest.Assemblies.Single());
        var refs = System.IO.Directory.EnumerateFiles(managed, "*.dll").Select(Path.GetFileNameWithoutExtension);
        var scan = ModScanner.Scan(new[]{dll}, refs, folder, localFolder: true);
        Console.WriteLine(scan.Error + scan.FormatFindings());
        Check(!scan.Refused && scan.MethodsScanned > 0 && scan.Capabilities.Count == 0 &&
            scan.Pending.Count == 0 && scan.HardFlags.Count == 0, $"Scanner checked {scan.MethodsScanned} methods");
        var testFolder = Path.Combine(Path.GetDirectoryName(folder), "BetterCounterTest");
        if (File.Exists(Path.Combine(testFolder,"BetterCounterTest.dll")))
        {
            var tests = ModScanner.Scan(new[]{Path.Combine(testFolder,"BetterCounterTest.dll")},refs,testFolder,localFolder:true);
            Check(!tests.Refused && tests.Pending.Count==0 && tests.Capabilities.SetEquals(new[]{"files"}),
                "Dev-only fixture needs only files to manage the disposable save");
        }
        var ui = typeof(NegociationUIManager);
        Check(AccessTools.Method(ui, "BuildItemRow", new[]{typeof(GameItem),typeof(string),typeof(string)}) != null &&
            AccessTools.Method(ui, "BuildBuying", new[]{typeof(StoreClient),typeof(bool)}) != null &&
            new[]{"frame","primaryButton","selectedItem","autoSelectedItem","builtSignature"}.All(f => AccessTools.Field(ui,f) != null),
            "Tablet patch targets and private fields exist");
        Planning();
        ExerciseOffer();
    }

    static void Planning()
    {
        Pick Item(string id, int price, int cells, int heat = 0) => new(new Goods(id), price, cells, heat);
        var lamp = Item("lamp", 40, 8);
        var box = Item("toolbox", 45, 3);
        var radio = Item("radio", 60, 3, 25);
        var fan = Item("fan", 60, 3);
        var stock = new[]{radio, box, lamp};
        Check(Plan.Fill(stock, 100, false, false).SequenceEqual(new[]{lamp,radio}), "Bulky first then heated to fill budget");
        Check(Plan.Fill(stock.Append(fan), 100, false, false).Last() == fan, "Clean wins a tie");
        Check(Plan.Fill(stock, 100, false, true).Single() == lamp, "Single item buyer");
        Check(Plan.Fill(stock, long.MaxValue, false, false).OrderBy(p => p.Price).SequenceEqual(new[]{lamp,box,radio}),
            "An unbudgeted buyer takes everything, however many passes it needs");
        var many = Enumerable.Range(0,150).Select(n => Item("box",45,3)).Append(lamp).Append(radio);
        Check(Plan.Fill(many,100,false,false).Sum(x => x.Price)==100,"More than 120 candidates still optimize the offer");
        Check(Plan.Fill(new[]{lamp,Item("lamp",60,1),box},100,true,false).Last()==box, "Variety by identifier");
        Check(Plan.Fill(new[]{lamp,box,Item("a",31,1),Item("b",29,1)},100,false,false).Sum(p=>p.Price)==100,
            "Find a combination instead of taking 45 and stranding 15");
        var crowbar = Item("crowbar", 86, 6);
        var pack = Item("compacted_scrap_metal", 230, 9);
        Check(Plan.Fill(new[]{crowbar,pack},234,false,false).Single()==pack,
            "A bulky cheap item does not shut out a block that fills the budget");
        Check(Plan.Fill(new[]{crowbar,pack},234,false,true).Single()==pack, "Nor for a single-item buyer");
        Check(Plan.Fill(new[]{lamp,Item("gem",42,1)},50,false,false).Single()==lamp,
            "Two credits are not worth seven blocks of storage");
        Check(Plan.Swaps(new[]{fan,box,Item("over",61,1)},60,box.Item).SequenceEqual(new[]{box,fan}),
            "Lower and equal prices at full budget, previous first, over-budget excluded");
    }

    static void ExerciseOffer()
    {
        var radio = new Goods("radio");
        radio.modifiedState.EnableTag("IS_OWNED_TAG").EnableTag("STOLEN_TAG");
        Check(Offer.Allowed(radio,false) && !Offer.Allowed(radio,true), "Security refuses stolen goods");
        radio.modifiedState.EnableTag("CONTRABAND_ITEM_TAG");
        Check(!Offer.Allowed(radio,false), "Contraband excluded");
        CounterFlow();
    }

    // Keep the game's slot validation, geometry and ownership logic, replacing scene callbacks.
    static T Bare<T>() => (T)RuntimeHelpers.GetUninitializedObject(typeof(T));
    sealed class Grid() : GameGridInventory(1, 1)
    {
        static readonly FieldInfo Items = AccessTools.Field(typeof(GameGridInventory), "items");
        public static Grid Make(int w, int h)
        {
            var grid = Bare<Grid>();
            Items.SetValue(grid,new List<GameItem>());
            AccessTools.PropertySetter(typeof(GameGridInventory),"inventoryShape").Invoke(grid,
                new object[]{new GridShapeBuilder(w,h).SetDataFill(0).SetDataOutside(1).Build()});
            return grid;
        }
        public override bool UncheckedAccept(GameItem item)
        {
            if (!item.AddParent(this)) return false;
            ((List<GameItem>)Items.GetValue(this)).Add(item);
            return true;
        }
        public override bool Expel(GameItem item) =>
            item.RemoveParent(this) && ((List<GameItem>)Items.GetValue(this)).Remove(item);
        public Goods Put(string id,int value,int x,int w)
        {
            var item = new Goods(id){ unitValue=value, modifiedShape=new GridShapeBuilder(w,1).SetDataFill(1).SetPosition(x,0) };
            item.modifiedState.EnableTag("IS_OWNED_TAG");
            UncheckedAccept(item);
            return item;
        }
    }

    sealed class Buffer : GameSlotInventory
    {
        static readonly FieldInfo Current = AccessTools.Field(typeof(GameSlotInventory), "currentItem");
        public override bool UncheckedAccept(GameItem item)
        {
            if (!item.AddParent(this)) return false;
            Current.SetValue(this,item);
            return true;
        }
        public override bool Expel(GameItem item)
        {
            Current.SetValue(this,null);
            return item.RemoveParent(this);
        }
    }

    static bool Quote(ref Func<GameItem,long> __result) { __result=i=>i.unitValue; return false; }

    // A real block needs sprites and revalidates its tags through Unity. A part only has to
    // share its block's shape, and the count can go straight into the tags the game reads.
    static bool NewBlock(string id, ref GameItem __result)
    {
        __result = new Goods(id){ modifiedShape=new GridShapeBuilder(3,1).SetDataFill(1) };
        __result.modifiedState.EnableTag("COMPACTED_MATERIAL_TAG").EnableTag("IS_OWNED_TAG");
        return false;
    }
    static bool Units(GameItem block, int count)
    {
        block.modifiedState.GetTag("COMPACTED_MATERIAL_COUNT_INT").Enable().SetInt(count);
        return false;
    }

    // Storage inside an item. Only the upward link exists without a content window, so the
    // checks hand these grids to the offer as sources.
    static Grid Inside(GameItem holder, int w)
    {
        var grid = Grid.Make(w,1);
        grid.AddParent(holder);
        return grid;
    }

    static StoreClient Buyer(int budget)
    {
        var buyer=new StoreClient {useClientBudget=true};
        buyer.OverrideBudget(budget);
        buyer.clientBuyingTagList.Add("ALL_TYPE");
        return buyer;
    }

    // Containers and machine outputs supply stock. Pins and machine internals keep theirs.
    static void Sources(EmporiumEntry entry)
    {
        var stock=Grid.Make(8,1);
        var counter=Grid.Make(8,1);
        var bag=stock.Put("bag",500,0,2);
        var pocket=Inside(bag,2);
        var loose=pocket.Put("bulb",30,0,1);
        var machine=stock.Put("recycler",500,2,2);
        machine.itemTypes.Add("MACHINE");
        var hopper=Inside(machine,2);
        var input=hopper.Put("junk",30,0,1);
        var offer=new Offer(Buyer(100),counter,stock,i=>i.unitValue,()=>new[]{pocket,hopper});
        offer.Fill();
        Check(loose.parentInventory==counter && input.parentInventory!=counter && bag.parentInventory==stock,
            "Fill takes goods out of a container and leaves machine internals");
        offer.Undo();
        bag.modifiedState.EnableTag("PINNED_TAG");
        offer.Fill();
        Check(loose.parentInventory==counter && bag.parentInventory==stock, "A pin protects the container, not the goods inside");
        offer.Undo();
        bag.modifiedState.DisableTag("PINNED_TAG").EnableTag("LOCKED_TAG");
        offer.Fill();
        Check(counter.childItems.Count==0, "A locked container keeps its contents");
        bag.modifiedState.DisableTag("LOCKED_TAG").EnableTag("IS_OWNED_TAG").EnableTag("LOCKED_CONTAINER_TAG").GetTag("LOCK_STATUS").SetBool(true);
        offer.Fill();
        Check(counter.childItems.Count==0, "So does a security box while its lock is engaged");
        bag.modifiedState.GetTag("LOCK_STATUS").SetBool(false);
        offer.Fill();
        Check(loose.parentInventory==counter, "An opened lock releases the goods");
        offer.Undo();
        bag.modifiedState.DisableTag("LOCKED_CONTAINER_TAG");

        var display=Grid.Make(4,1);
        var shown=display.Put("vase",40,0,1);
        bool allowed=false;
        offer=new Offer(Buyer(100),counter,stock,i=>i.unitValue,()=>allowed ? new[]{display} : new GameGridInventory[0]);
        offer.Fill();
        Check(shown.parentInventory==display, "The display case is left alone while its setting is off");
        allowed=true;
        offer.Fill();
        Check(shown.parentInventory==counter, "The same offer uses the display case once the setting is on");
        offer.Undo();
        var spare=stock.Put("spare",35,5,1);
        offer=new Offer(Buyer(40),counter,stock,i=>i.unitValue,()=>new[]{display},i=>i==shown ? 1 : 0);
        offer.Fill();
        Check(spare.parentInventory==counter && shown.parentInventory==display,
            "Goods on display wait behind other stock, even for a lower total");
        offer.Undo();
        stock.Expel(spare);
        offer=new Offer(Buyer(100),counter,stock,i=>i.unitValue,()=>new[]{display});
        offer.Fill();
        offer.Undo();
        Check(shown.parentInventory==display && shown.modifiedShape.minX==0, "Undo returns goods to the display case");

        // An output grid refuses anything the player puts in, so Undo falls back to main storage.
        var output=Grid.Make(2,1);
        var made=output.Put("spool",20,0,1);
        output.mayInventoryAddItemFunc=(_,_)=>false;
        entry.invElement=stock;
        offer=new Offer(Buyer(100),counter,stock,i=>i.unitValue,()=>new[]{output});
        offer.Fill();
        Check(made.parentInventory==counter, "Fill takes a machine's output");
        offer.Undo();
        Check(made.parentInventory==stock && counter.childItems.Count==0, "Undo puts machine output in main storage");
        entry.invElement=null;
    }

    // Free squares on both sides of a fixture. Shapes decide what fits, not the square count.
    static void Packing()
    {
        var stock=Grid.Make(12,1);
        var counter=Grid.Make(7,1);
        counter.Put("till",0,3,1).modifiedState.DisableTag("IS_OWNED_TAG");
        var wide=stock.Put("wide",80,0,4);
        var a=stock.Put("a",45,4,3);
        var b=stock.Put("b",45,7,3);
        var c=stock.Put("c",20,10,2);
        var first=Place.Find(a,counter);
        var second=Place.Find(b,counter,reserved:new List<GridShape>{first.Shape});
        Check(first.Shape.minX==0 && second.Shape.minX==4, "A promised spot is not offered twice");
        var buyer=Buyer(200);
        var offer=new Offer(buyer,counter,stock,i=>i.unitValue);
        offer.Fill();
        Check(wide.parentInventory==stock && a.parentInventory==counter && b.parentInventory==counter &&
            c.parentInventory==stock && !a.modifiedShape.Intersects(b.modifiedShape) &&
            offer.Waiting==1 && offer.WaitingCredits==20,
            "The plan covers the whole budget. The first pass holds what fits and the rest waits");
        offer.Fill();
        Check(counter.childItems.Count==3 && c.parentInventory==stock && offer.Waiting==1,
            "Fill again before selling changes nothing");
        // The buyer takes the pass and keeps the rest of the budget.
        foreach (var sold in new[]{a,b})
        {
            counter.Expel(sold);
            sold.modifiedState.DisableTag("IS_OWNED_TAG");
        }
        buyer.OverrideBudget(110);
        offer.Settle();
        Check(!offer.CanUndo, "A sold pass leaves nothing to undo");
        offer.Fill();
        Check(c.parentInventory==counter && wide.parentInventory==stock && offer.Waiting==0,
            "After the sale the next Fill brings the goods that waited");
        offer.Undo();
        Check(counter.childItems.Count==1 && c.modifiedShape.minX==10, "Undo returns the second pass");

        // The favorite type goes first, even for fewer credits. No favorite keeps the usual plan.
        var shelf=Grid.Make(4,1);
        var desk=Grid.Make(6,1);
        var tool=shelf.Put("tool",45,0,2);
        var ore=shelf.Put("ore",40,2,2);
        new Offer(Buyer(50),desk,shelf,i=>i.unitValue).Fill();
        Check(tool.parentInventory==desk && ore.parentInventory==shelf, "With no favorite the higher total wins");
        desk.Expel(tool);
        shelf.UncheckedAccept(tool);
        new Offer(Buyer(50),desk,shelf,i=>i.unitValue,rank:i=>i==ore ? 0 : 1).Fill();
        Check(ore.parentInventory==desk && tool.parentInventory==shelf, "A favorite type is sold first");
        desk.Expel(ore);
        shelf.UncheckedAccept(ore);
        new Offer(Buyer(100),desk,shelf,i=>i.unitValue,rank:i=>i==tool ? 0 : 1).Fill();
        Check(tool.parentInventory==desk && ore.parentInventory==desk && tool.modifiedShape.minX<ore.modifiedShape.minX,
            "The next type gets what the favorite leaves");
    }

    // A household buyer can take all three goods, but the box cutter suits more future buyers.
    static void FewerTags()
    {
        var stock=Grid.Make(8,1);
        var counter=Grid.Make(4,1);
        var cutter=stock.Put("box_cutter",28,0,4);
        var paste=stock.Put("toothpaste",17,4,3);
        cutter.itemTypes.AddRange(new[]{"WEAPON","MELEE_WEAPON","TOOL","HOUSEHOLD_GOOD"});
        paste.itemTypes.Add("HOUSEHOLD_GOOD");
        cutter.modifiedState.EnableTag("HOUSEHOLD_GOOD");
        paste.modifiedState.EnableTag("HOUSEHOLD_GOOD").EnableTag("manufacturer");
        var buyer=Buyer(28);
        buyer.clientBuyingTagList.Clear();
        buyer.clientBuyingTagList.Add("HOUSEHOLD_GOOD");
        var offer=new Offer(buyer,counter,stock,i=>i.unitValue);
        offer.Fill();
        Check(counter.childItems.Single()==paste && offer.Waiting==0,
            "One-tag toothpaste at 17 beats a four-tag box cutter at the full 28");
        offer.Undo();

        var tablet=stock.Put("water_tablet",8,7,1);
        tablet.itemTypes.AddRange(new[]{"HOUSEHOLD_GOOD","WATER_PURIFICATION_SUPPLY"});
        tablet.modifiedState.EnableTag("HOUSEHOLD_GOOD");
        offer.Fill();
        Check(counter.childItems.SequenceEqual(new[]{paste,tablet}) && cutter.parentInventory==stock,
            "Remaining credits go to the two-tag tablet");
        offer.Undo();

        buyer.OverrideBudget(53);
        offer.Fill();
        Check(counter.childItems.SequenceEqual(new[]{paste,tablet}) && offer.WaitingCredits==28,
            "The bulkier four-tag item waits for the next pass");
        offer.Undo();
        buyer.clientBuyingTagList.Add("TOOL");
        cutter.modifiedState.EnableTag("TOOL");
        new Offer(buyer,counter,stock,i=>i.unitValue,rank:i=>i.IsTag("TOOL") ? 0 : 1).Fill();
        Check(counter.childItems.Single()==cutter, "An explicit tool preference overrides tag count");
    }

    // Part of a block covers the budget a whole block would exceed. Undo merges it back.
    static void Parts(Harmony hooks)
    {
        hooks.Patch(AccessTools.Method(typeof(Block),"Create"),prefix:new HarmonyMethod(typeof(Checks),nameof(NewBlock)));
        hooks.Patch(AccessTools.Method(typeof(Block),"SetCount"),prefix:new HarmonyMethod(typeof(Checks),nameof(Units)));
        var stock=Grid.Make(6,1);
        var counter=Grid.Make(8,1);
        var tool=Grid.Make(6,1);
        Goods Pack(Grid grid,int x,int units,int value)
        {
            var block=grid.Put("compacted_scrap_metal",value,x,3);
            block.modifiedState.EnableTag("COMPACTED_MATERIAL_TAG").GetTag("COMPACTED_MATERIAL_COUNT_INT").Enable().SetInt(units);
            return block;
        }
        var block=Pack(tool,0,20,240);
        var lamp=stock.Put("lamp",40,0,2);
        var buyer=Buyer(100);
        var offer=new Offer(buyer,counter,stock,i=>i.unitValue,()=>new[]{tool});
        offer.Fill();
        var part=counter.childItems.Single(i=>i!=lamp);
        Check(lamp.parentInventory==counter && Block.Count(part)==5 && part.unitValue==60 &&
            block.parentInventory==tool && Block.Count(block)==15 && block.unitValue==180,
            "Whole items first, then five of twenty units reach the budget exactly");
        offer.Fill();
        Check(counter.childItems.Count==2 && Block.Count(block)==15, "A full offer takes nothing more");
        offer.Undo();
        Check(counter.childItems.Count==0 && Block.Count(block)==20 && block.unitValue==240 && lamp.parentInventory==stock,
            "Undo merges the part back into its block");

        // The quote is one credit high for the part, so the first try lands over budget.
        offer=new Offer(buyer,counter,stock,i=>i.unitValue+(i==block||i==lamp ? 0 : 1),()=>new[]{tool});
        offer.Fill();
        part=counter.childItems.Single(i=>i!=lamp);
        Check(Block.Count(part)==4 && Block.Count(block)==16 && part.unitValue+block.unitValue==240,
            "An over-budget part goes back and one unit fewer is offered");
        offer.Undo();

        // Another full block arrived while the part was out. The part returns as its own block.
        offer=new Offer(buyer,counter,stock,i=>i.unitValue,()=>new[]{tool});
        offer.Fill();
        part=counter.childItems.Single(i=>i!=lamp);
        block.unitValue=240;
        block.modifiedState.GetTag("COMPACTED_MATERIAL_COUNT_INT").SetInt(20);
        offer.Undo();
        Check(part.parentInventory==tool && Block.Count(part)==5 && Block.Count(block)==20 && counter.childItems.Count==0,
            "A part that no longer fits its block returns beside it");
        tool.Expel(part);

        block.modifiedState.EnableTag("STOLEN_TAG");
        offer=new Offer(buyer,counter,stock,i=>i.unitValue,()=>new[]{tool});
        offer.Fill();
        Check(counter.childItems.Single()==lamp && Block.Count(block)==20, "A stolen block stays whole");
        offer.Undo();
        block.modifiedState.DisableTag("STOLEN_TAG");

        buyer.isMultiBuyDisabled=true;
        offer=new Offer(buyer,counter,stock,i=>i.unitValue,()=>new[]{tool});
        offer.Fill();
        Check(counter.childItems.Single()==lamp, "A single-item buyer gets no part on top");
        offer.Undo();
        buyer.isMultiBuyDisabled=false;
    }

    // Run a complete counter session against the installed game without launching the Unity player.
    static void CounterFlow()
    {
        var hooks = new Harmony("counter.sceneless");
        hooks.Patch(AccessTools.Method(typeof(Offer),"Prices"),prefix:new HarmonyMethod(typeof(Checks),nameof(Quote)));
        UISettings.current=Bare<UISettings>();
        var entry=Bare<EmporiumEntry>();
        AccessTools.PropertySetter(typeof(EmporiumEntry),"Instance").Invoke(null,new object[]{entry});
        AccessTools.PropertySetter(typeof(EmporiumEntry),"swapBufferElement").Invoke(entry,new object[]{Bare<Buffer>()});
        var stock=Grid.Make(12,2);
        var counter=Grid.Make(6,1);
        var lamp=stock.Put("lamp",40,0,4);
        var box=stock.Put("box",45,4,2);
        var buyer=new StoreClient {useClientBudget=true};
        buyer.OverrideBudget(100);
        buyer.clientBuyingTagList.Add("ALL_TYPE");
        var offer=new Offer(buyer,counter,stock,i=>i.unitValue);
        offer.Fill();
        Check(counter.childItems.SequenceEqual(new[]{lamp,box}),"Fill physically stages both items");
        var radio=stock.Put("radio",60,7,1);
        radio.modifiedState.EnableTag("STOLEN_TAG").GetTag("STOLEN_VALUE_INT").SetInt(25);
        var fan=stock.Put("fan",60,8,2);
        Check(offer.Swap(box,radio) && radio.parentInventory==counter && box.parentInventory==stock,"Swap to heated item at 100");
        var choices=offer.Replacements(radio).ToList();
        Check(choices.First().previous && choices.First().pick.Item==box && choices.First().total==85 &&
            choices.Any(c=>c.pick.Item==fan && c.total==100),"Full offer shows previous and same-price alternatives");
        Check(offer.Swap(radio,box) && box.parentInventory==counter && radio.parentInventory==stock,"Swap back without Undo");
        Check(offer.Undo()==radio && offer.Undo()==box && offer.CanUndo,"Undo both swaps separately");
        offer.Undo();
        Check(counter.childItems.Count==0 && stock.childItems.Count==4 && box.modifiedShape.minX==4 &&
            radio.modifiedShape.minX==7 && entry.swapBufferElement.childItem==null,"Undo Fill restores exact positions without losses");
        buyer.isSecurity=true;
        fan.modifiedState.EnableTag("PINNED_TAG");
        offer.Fill();
        Check(counter.childItems.Contains(box) && radio.parentInventory==stock && fan.parentInventory==stock &&
            !offer.Replacements(box).Any(), "Security and pin rules apply both to Fill and to replacements");
        buyer.isSecurity=false;
        var over=new Offer(buyer,counter,stock,i=>i==radio ? 61 : i.unitValue);
        Check(!over.Swap(box,radio) && radio.parentInventory==stock && box.parentInventory==counter &&
            entry.swapBufferElement.childItem==null,"Actual price over budget rolls back both halves of a swap");
        var tall=stock.Put("tall",50,10,2);
        var vertical=Grid.Make(1,2);
        var target=Place.Find(tall,vertical);
        Check(target!=null && target.Shape.globalHeight==2 && target.Shape.globalWidth==1,"Rotate into narrow gaps");
        var blocked = Grid.Make(2,2);
        blocked.Put("blocker",1,0,1);
        blocked.Put("diagonal",1,1,1).modifiedShape=new GridShapeBuilder(1,1).SetDataFill(1).SetPosition(1,1);
        Check(Place.Find(tall,blocked)==null,"Two isolated squares do not fit a two-block item");
        var pinned = counter.childItems.First();
        pinned.modifiedState.EnableTag("PINNED_TAG");
        Check(!offer.Replacements(pinned).Any() && !offer.CanUndo,"A new pin protects against both swaps and Undo");
        pinned.modifiedState.DisableTag("PINNED_TAG");
        var blocker = stock.Put("new stock", 10, 0, 1);
        offer.Undo();
        Check(counter.childItems.Count==0 && lamp.parentInventory==stock && blocker.modifiedShape.minX==0 &&
            !lamp.modifiedShape.Intersects(blocker.modifiedShape), "Undo uses a free spot on the same tab when the original is occupied");
        Sources(entry);
        Packing();
        FewerTags();
        Parts(hooks);
    }
}
