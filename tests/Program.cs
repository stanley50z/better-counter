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
        public override void Destroy() { }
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
        Check(Plan.Fill(stock, 100, 12, false, false).SequenceEqual(new[]{lamp,radio}), "Bulky first then heated to fill budget");
        Check(Plan.Fill(stock.Append(fan), 100, 12, false, false).Last() == fan, "Clean wins a tie");
        Check(Plan.Fill(stock, 100, 8, false, false).Single() == lamp, "Space matters");
        Check(Plan.Fill(stock, 100, 12, false, true).Single() == lamp, "Single item buyer");
        Check(Plan.Fill(stock, long.MaxValue, 12, false, false).SequenceEqual(new[]{lamp,radio}),
            "Unbudgeted buyer still uses available counter space");
        var many = Enumerable.Range(0,150).Select(n => Item("box",45,3)).Append(lamp).Append(radio);
        Check(Plan.Fill(many,100,12,false,false).Sum(x => x.Price)==100,"More than 120 candidates still optimize the offer");
        Check(Plan.Fill(new[]{lamp,Item("lamp",60,1),box},100,12,true,false).Last()==box, "Variety by identifier");
        Check(Plan.Fill(new[]{lamp,box,Item("a",31,1),Item("b",29,1)},100,12,false,false).Sum(p=>p.Price)==100,
            "Find a combination instead of taking 45 and stranding 15");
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
    }
}
