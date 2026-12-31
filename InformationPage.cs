using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.ModLoader;

namespace Mineventory;

public sealed partial class InventoryScreen {
    static readonly List<InfoDisplay> registeredDisplays=(List<InfoDisplay>)typeof(InfoDisplayLoader)
        .GetField("InfoDisplays",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
    static int vanillaInfoPage,modInfoPage;
    const int infoColumns=8,infoCapacity=16;
    static readonly List<InfoDisplay> vanillaEntries=new(),modEntries=new();
    static List<BuilderToggle> activeTools;
    static void RefreshInformation(){
        vanillaEntries.Clear();
        modEntries.Clear();
        foreach(var display in registeredDisplays){
            if(display.Type>=P.hideInfo.Length || !InfoDisplayLoader.Active(display))continue;
            (display.Type>InfoDisplay.DepthMeter.Type ? modEntries : vanillaEntries).Add(display);
        }
        activeTools=builderList?.Invoke();
    }
    static Rectangle InformationCell(int i,int y){
        var cell=R(8+i%infoColumns*22,y+i/infoColumns*17,18,16);
        if(Over(cell))Fill(cell,well);
        return cell;
    }
    static int InformationPage(int count,int pageIndex,int capacity,int y){
        int pages=Math.Max(1,(count+capacity-1)/capacity);
        pageIndex=Math.Clamp(pageIndex,0,pages-1);
        if(pages>1){
            Label($"{pageIndex+1}/{pages}",145,y);
            Button("›",172,y-1,13,()=>pageIndex=(pageIndex+1)%pages);
        }
        return pageIndex;
    }
    static void DrawInformation(){
        RefreshInformation();
        DrawDisplays(vanillaEntries,false,7,ref vanillaInfoPage);
        int y=62;
        if(modEntries.Count>0){
            DrawDisplays(modEntries,true,y,ref modInfoPage);
            y+=55;
        }
        Label(Ui.Get("BuilderToggles"),8,y);
        if(activeTools?.Count>0)Tools(y);
    }
    static void DrawDisplays(List<InfoDisplay> active,bool modded,int y,ref int index){
        Label(modded?Ui.Get("ModDisplays"):Ui.Get("VanillaDisplays"),8,y);
        if(active.Count==0){Label(Ui.Get("NoDisplaysAvailable"),9,y+18);return;}
        index=InformationPage(active.Count,index,infoCapacity,y);
        for(int i=0;i<infoCapacity && index*infoCapacity+i<active.Count;i++){
            var d=active[index*infoCapacity+i];
            var cell=InformationCell(i,y+14);
            bool hidden=P.hideInfo[d.Type];
            var texture=ModContent.Request<Texture2D>(d.Texture).Value;
            float scale=Px(10)/(float)Math.Max(texture.Width,texture.Height);
            Main.spriteBatch.Draw(texture,cell.Center.ToVector2(),null,hidden?new Color(110,110,110):Color.White,
                0,texture.Size()/2,scale,SpriteEffects.None,0);
            if(!Over(cell))continue;
            var color=Color.White;var shadow=Color.Black;
            string name=d.DisplayName.Value,value=modded?d.DisplayValue(ref color,ref shadow):"";
            InfoDisplayLoader.ModifyDisplayParameters(d,ref value,ref name,ref color,ref shadow);
            Tip(name+(string.IsNullOrEmpty(value)?"":" · "+value)+(hidden?Ui.Get("Hidden"):Ui.Get("Visible")));
            if(Click(cell)){
                P.hideInfo[d.Type]=!hidden;
                SoundEngine.PlaySound(SoundID.MenuTick);
            }
        }
    }
}
