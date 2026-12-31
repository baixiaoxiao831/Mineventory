using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Mineventory;

public sealed class EquipmentSwitchArt : ModSystem {
    Texture2D texture;
    int zoom;
    // Both modes share the equipment button bevel and its gray / purple palettes.
    static readonly string[] dyePail={
        "....oo........",
        "...ohhoo......",
        "..ohmmhoo.....",
        ".ohmmllhhooo..",
        "ohmmllllshmmo.",
        "somllllshs.so.",
        ".somllshs..so.",
        "..sosshs...s..",
        "...sohs....oo.",
        "....ss....ohms",
        "...........ss."
    };
    static Color[] ButtonStrip(Color[] source){
        var result=new Color[80*17];
        for(int y=0;y<17;y++){
            Array.Copy(source,y*40,result,y*80,40);
            Array.Copy(source,y*40,result,y*80+40,40);
        }
        for(int frame=0;frame<2;frame++){
            int start=frame*20;
            Color Sample(int x,int y)=>source[y*40+start+x];
            for(int y=3;y<=13;y++)for(int x=3;x<=16;x++){
                char c=dyePail[y-3][x-3];
                result[y*80+40+start+x]=c switch{
                    'o'=>Sample(5,3),'s'=>Sample(7,13),'h'=>Sample(5,4),
                    'm'=>Sample(5,5),'l'=>Sample(5,6),_=>Sample(2,2)
                };
            }
        }
        return result;
    }
    internal void Draw(Rectangle bounds,bool vanity,bool dye=false){
        const int w=20,h=17;
        int scale=Math.Max(1,Math.Min(bounds.Width/w,bounds.Height/h));
        if(texture==null || zoom!=scale){
            var source=Mod.Assets.Request<Texture2D>("Assets/EquipmentSwitch",ReLogic.Content.AssetRequestMode.ImmediateLoad).Value;
            var colors=new Color[source.Width*source.Height];
            source.GetData(colors);
            colors=ButtonStrip(colors);
            int width=80*scale,height=source.Height*scale;
            var expanded=new Color[width*height];
            for(int y=0;y<height;y++)
                for(int x=0;x<width;x++)expanded[y*width+x]=colors[y/scale*80+x/scale];
            texture?.Dispose();
            texture=new Texture2D(Main.instance.GraphicsDevice,width,height);
            texture.SetData(expanded);
            zoom=scale;
        }
        var frame=new Rectangle(((dye?2:0)+(vanity?1:0))*w*zoom,0,w*zoom,h*zoom);
        var pos=new Vector2(bounds.Center.X-frame.Width/2,bounds.Center.Y-frame.Height/2);
        Main.spriteBatch.Draw(texture,pos,frame,Color.White);
    }
    public override void Unload(){
        var old=texture;texture=null;
        if(old!=null)Main.QueueMainThreadAction(old.Dispose);
    }
}



