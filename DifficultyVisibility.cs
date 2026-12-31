using System;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Mineventory;

public sealed class DifficultyHistory : ModPlayer {
    TagCompound worlds = new();
    public override void Initialize()=>worlds=new();
    public override void SaveData(TagCompound tag){
        if(worlds.Count>0)tag["difficulty"]=worlds;
    }
    public override void LoadData(TagCompound tag)=>worlds=tag.GetCompound("difficulty");
    string Key(bool fargo)=>Main.ActiveWorldFileData.UniqueId.ToString("N")+(fargo?"F":"C");
    internal void Chosen(bool fargo)=>worlds[Key(fargo)]=2;
    internal bool Open(bool fargo){
        string key=Key(fargo);
        if(!worlds.ContainsKey(key)){
            if(!(fargo?FargoDifficulty.Selected():CalamityDifficulty.Selected()))return true;
            worlds[key]=2;
        }
        int left=worlds.GetInt(key);
        if(left<=0)return false;
        worlds[key]=left-1;
        return true;
    }
}

public sealed partial class InventoryScreen {
    internal static bool ShouldPositionDifficulty=>ownsInventory && Active && !AimingHouse && !StorageOpen;
    internal static Microsoft.Xna.Framework.Vector2 DifficultyPosition(bool fargo){
        var v=Main.instance.GraphicsDevice.Viewport;
        float scale=Math.Min(Math.Min(v.Width/440f,v.Height/252f),2.5f*Main.UIScale);
        return new(v.Width*.5f+(fargo?24:73)*scale,v.Height*.5f-107*scale);
    }
    static void MoveDifficultyLayers(System.Collections.Generic.List<Terraria.UI.GameInterfaceLayer> layers){
        void AfterBag(Predicate<string> matches){
            int i=layers.FindIndex(l=>matches(l.Name));
            if(i<0)return;
            var layer=layers[i];
            layers.RemoveAt(i);
            layers.Insert(layers.FindIndex(l=>l.Name=="Vanilla: Inventory")+1,layer);
        }
        if(ModLoader.HasMod("FargowiltasSouls")){
            AfterBag(FargoDifficulty.IsMenu);
            AfterBag(FargoDifficulty.Matches);
        }
        if(ModLoader.HasMod("CalamityMod"))AfterBag(CalamityDifficulty.Matches);
    }
    static bool counted,showCalamity,showFargo;
    static bool AlwaysShow=>ModContent.GetInstance<InventoryConfig>().AlwaysShowDifficultyButtons;
    static void ResetDifficultyOpening(){counted=false;showCalamity=showFargo=true;}
    static void OpenDifficultyButtons(){
        if(counted || StorageOpen || AimingHouse)return;
        counted=true;
        var history=P.GetModPlayer<DifficultyHistory>();
        showCalamity=ModLoader.HasMod("CalamityMod") && history.Open(false);
        showFargo=ModLoader.HasMod("FargowiltasSouls") && history.Open(true);
    }
    internal static void DifficultyChosen(bool fargo){
        if(Main.gameMenu)return;
        P.GetModPlayer<DifficultyHistory>().Chosen(fargo);
        if(fargo)showFargo=true;else showCalamity=true;
    }
    internal static bool HideFargoButton=>Main.playerInventory && ownsInventory && Active &&
        (StorageOpen || AimingHouse || (counted && !showFargo && !AlwaysShow));
}

