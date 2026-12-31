using Microsoft.Xna.Framework;
using Terraria;
using Terraria.UI;

namespace Mineventory;

public sealed partial class InventoryScreen {
    static bool suppliesOpen;
    const int SuppliesWidth=43;
    static void DrawSuppliesButton(){
        var button=R(7,68,18,10);
        bool hover=Over(button);
        var outline=new Color(55,42,34);
        var leather=hover || suppliesOpen ? new Color(185,124,66) : new Color(153,99,55);
        // A small utility pouch with a folded flap and brass clasp.
        Fill(R(11,70,10,7),outline);
        Fill(R(10,71,12,4),outline);
        Fill(R(12,69,8,1),outline);
        Fill(R(12,70,8,2),new Color(215,159,92));
        Fill(R(11,71,10,2),leather);
        Fill(R(12,74,8,2),leather);
        Fill(R(15,72,2,3),new Color(246,205,96));
        Fill(R(15,72,2,1),new Color(255,235,169));
        if(hover)Tip(suppliesOpen ? Ui.Get("HideCoinsAndAmmo") : Ui.Get("CoinsAndAmmo"));
        if(Click(button)){
            suppliesOpen=!suppliesOpen;
            sideOpen=false;
        }
    }

    static void DrawSupplies(){
        const int left=-SuppliesWidth;
        var panel=R(left,64,SuppliesWidth,88);
        Bevel(panel,true);
        if(Over(panel))P.mouseInterface=true;
        Label(Ui.Get("Coins"),left+3,67);
        Label(Ui.Get("Ammo"),left+23,67);
        for(int row=0;row<4;row++){
            var coin=R(left+3,78+18*row,18,18);
            var ammo=R(left+22,78+18*row,18,18);
            Slot(coin,P.inventory,50+row,ItemSlot.Context.InventoryCoin);
            Slot(ammo,P.inventory,54+row,ItemSlot.Context.InventoryAmmo);
            if(Over(coin) && P.inventory[50+row].IsAir)Tip(Ui.Get("Coins"));
            if(Over(ammo) && P.inventory[54+row].IsAir)Tip(Ui.Get("Ammo"));
        }
    }
}
