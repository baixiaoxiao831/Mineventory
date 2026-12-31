using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria.ModLoader;

namespace Mineventory;

public sealed partial class InventoryScreen
{
    readonly Dictionary<string,(Color[] pixels,int width)> portraitArt=new();

    static Rectangle PortraitButton(bool right,bool bottom) {
        var portrait=Portrait;
        int size=Px(12);
        return new Rectangle(right ? portrait.Right-size : portrait.Left,
            bottom ? portrait.Bottom-size : portrait.Top,size,size);
    }

    static void DrawPortraitIcon(Rectangle hit,string asset,Rectangle frame,bool hover) {
        int side=Px(8);
        var bounds=new Rectangle(hit.X+(hit.Width-side)/2,hit.Y+(hit.Height-side)/2,side,side);
        var screen=ModContent.GetInstance<InventoryScreen>();
        if(!screen.portraitArt.TryGetValue(asset,out var art)){
            var texture=screen.Mod.Assets.Request<Texture2D>("Assets/"+asset,ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            art=(new Color[texture.Width*texture.Height],texture.Width);
            texture.GetData(art.pixels);
            screen.portraitArt.Add(asset,art);
        }
        // Snap source pixel boundaries to the screen, including at fractional UI scales.
        for(int y=0;y<frame.Height;y++){
            int top=bounds.Y+y*bounds.Height/frame.Height;
            int bottom=bounds.Y+(y+1)*bounds.Height/frame.Height;
            int row=(frame.Y+y)*art.width+frame.X;
            for(int x=0;x<frame.Width;){
                var color=art.pixels[row+x];
                int start=x++;
                while(x<frame.Width && color==art.pixels[row+x]) x++;
                if(color.A==0 || top==bottom)continue;
                int left=bounds.X+start*bounds.Width/frame.Width;
                int right=bounds.X+x*bounds.Width/frame.Width;
                if(right>left) Fill(new Rectangle(left,top,right-left,bottom-top),
                    hover ? Color.Lerp(color,Color.White,.15f) : color);
            }
        }
    }
}
