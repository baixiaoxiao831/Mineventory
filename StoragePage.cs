using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.UI;
using Terraria.ModLoader;

namespace Mineventory;

public sealed partial class InventoryScreen {
    static bool StorageOpen => P.chest != -1;
    static bool CanShowStorage(){
        if(Main.editChest || P.chest < -5)return false;
        if(!StorageOpen)return true;
        if(P.chest>=0 && (P.chest>=Main.chest.Length || Main.chest[P.chest]==null ||
            !Main.tileContainer[Main.tile[P.chestX,P.chestY].TileType]))return false;
        ChestUI.GetContainerUsageInfo(out _,out var items);
        return items?.Length==40;
    }

    static string StorageName(){
        if(P.chest<0)return P.chest switch{
            -2=>Lang.inter[32].Value,-3=>Lang.inter[33].Value,
            -4=>Lang.GetItemNameValue(3813),_=>Lang.GetItemNameValue(4076)
        };
        var name=Main.chest[P.chest].name;
        if(!string.IsNullOrEmpty(name))return name;
        var tile=Main.tile[P.chestX,P.chestY];
        int style=tile.TileFrameX/36;
        return tile.TileType switch{
            21=>Lang.chestType[style].Value,467 when style==4=>Lang.GetItemNameValue(3988),
            467=>Lang.chestType2[style].Value,88=>Lang.dresserType[tile.TileFrameX/54].Value,
            _=>TileLoader.DefaultContainerName(tile.TileType,tile.TileFrameX,tile.TileFrameY) ?? Ui.Get("Chest")
        };
    }

    static void DrawStorage(){
        ChestUI.GetContainerUsageInfo(out _,out var items);
        int context=P.chest>=0?ItemSlot.Context.ChestItem:P.chest==-5?ItemSlot.Context.VoidItem:ItemSlot.Context.BankItem;
        var panel=R(0,-17,194,213);
        if(Over(panel))P.mouseInterface=true;
        Fill(panel,Color.Black);
        Bevel(R(1,-16,192,211),true);
        var title=StorageName();
        if(title.Length>12){
            if(Over(R(7,-14,132,13)))Tip(title);
            title=System.Globalization.StringInfo.ParseCombiningCharacters(title).Length>12
                ?new System.Globalization.StringInfo(title).SubstringByTextElements(0,12)+"…":title;
        }
        Label(title,7,-13);
        if(P.chest>=0 && BagAction(158,"Rename",Ui.Get("Rename"),-15))ChestUI.RenameChest();
        if(P.chest==-5 && BagAction(158,P.IsVoidVaultEnabled?"VacuumOn":"VacuumOff",
            P.IsVoidVaultEnabled?Ui.Get("DisableAutoPickup"):Ui.Get("EnableAutoPickup"),-15))P.IsVoidVaultEnabled=!P.IsVoidVaultEnabled;
        for(int i=0;i<40;i++)Slot(R(7+i%10*18,i/10*18,18,18),items,i,context);
        Label(Ui.Get("Inventory"),7,76);
        void Transfer(int x,string icon,string tip,Action action,int y=74){
            if(!BagAction(x,icon,tip,y))return;
            action();
            Recipe.FindRecipes();
        }
        Transfer(174,"Loot",Ui.Get("LootAll"),ChestUI.LootAll,-15);
        DrawHotbarLock(110,74);
        Transfer(126,"organize",Ui.Get("SortContainer"),ItemSorting.SortChest);
        Transfer(142,"deposit",Ui.Get("DepositAll"),()=>ChestUI.DepositAll(ContainerTransferContext.FromUnknown(P)));
        Transfer(158,"quick",Ui.Get("QuickStack"),()=>ChestUI.QuickStack(ContainerTransferContext.FromUnknown(P)));
        Transfer(174,"restock",Ui.Get("Restock"),ChestUI.Restock);
        for(int i=10;i<50;i++)Slot(R(7+i%10*18,89+(i/10-1)*18,18,18),P.inventory,i,ItemSlot.Context.InventoryItem);
        for(int i=0;i<10;i++)Slot(R(7+i*18,167,18,18),P.inventory,i,ItemSlot.Context.InventoryItem);
    }
}



