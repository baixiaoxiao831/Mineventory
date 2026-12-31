using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameInput;
using Terraria.DataStructures;
using Terraria.ModLoader;

namespace Mineventory;

public sealed class EffectTimers : ModPlayer {
    int[] duration,seen;
    int frame;
    public override void PostUpdateBuffs(){
        if(Player.whoAmI!=Main.myPlayer)return;
        if(duration==null || duration.Length!=BuffLoader.BuffCount){
            duration=new int[BuffLoader.BuffCount];
            seen=new int[duration.Length];
        }
        frame++;
        for(int i=0;i<Player.buffType.Length;i++){
            int id=Player.buffType[i];
            if(id<=0)continue;
            int time=Player.buffTime[i];
            duration[id]=seen[id]==frame-1 ? Math.Max(duration[id],time) : time;
            seen[id]=frame;
        }
    }
    internal float Fraction(int id,int time)=>duration==null || duration[id]<=0 ? 1f :
        Math.Clamp(time/(float)duration[id],0f,1f);
}

public sealed partial class InventoryScreen {
    static Action toggleBuffManager;
    static void FindBuffManager(){
        if(!ModLoader.TryGetMod("ImproveGame",out var mod))return;
        var method=mod.Code.GetType("ImproveGame.Common.ModPlayers.ImprovePlayer")?.GetMethod("PressBuffTrackerKeybind",
            System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public,
            null,Type.EmptyTypes,null);
        if(method?.ReturnType==typeof(void))toggleBuffManager=method.CreateDelegate<Action>();
    }
    static bool DrawEffectTile(int slot,ref int visible){
        int id=P.buffType[slot];
        int columns=Math.Clamp((Main.screenWidth-28)/34,1,11);
        var layout=PlayerInput.UsingGamepad?HotbarLayout.Vanilla:ModContent.GetInstance<InventoryConfig>().Hotbar;
        int topColumns=layout==HotbarLayout.Bottom && InventoryBossBar.AtTop?Math.Clamp((Main.screenWidth/2-276)/34,0,columns):columns;
        int offset=visible-2*topColumns;
        int col=offset<0?visible%topColumns:offset%columns;
        int row=offset<0?visible/topColumns:2+offset/columns;
        int top=layout switch{HotbarLayout.Vanilla=>88,HotbarLayout.UpperLeft=>UpperBuffY(),_=>12};
        int x=16+34*col,y=top+41*row;
        var hit=new Rectangle(x,y,32,38);
        bool over=Over(hit) && !PlayerInput.UsingGamepad;
        var texture=TextureAssets.Buff[id].Value;
        var pos=new Vector2(x+4,y+4);
        var args=new BuffDrawParams(texture,pos,new Vector2(x+4,y+32),texture.Bounds,hit,Color.White);
        bool draw=BuffLoader.PreDraw(Main.spriteBatch,id,slot,ref args);
        if(!draw && args.MouseRectangle.IsEmpty){
            BuffLoader.PostDraw(Main.spriteBatch,id,slot,args);
            return false;
        }
        visible++;
        var rim=over ? Color.Silver : new Color(68,68,70);
        Fill(new Rectangle(x+2,y,28,38),Color.Black);
        Fill(new Rectangle(x,y+2,32,34),Color.Black);
        Fill(new Rectangle(x+2,y+2,28,33),rim);
        Fill(new Rectangle(x+3,y+3,26,30),new Color(22,21,24));
        if(draw){
            var (art,location,_,source,_,color)=args;
            // Vanilla 32-pixel icons include their own blue frame.
            if(id<Terraria.ID.BuffID.Count && source.Width==32 && source.Height==32)source.Inflate(-3,-3);
            float scale=24f/Math.Max(source.Width,source.Height);
            Main.spriteBatch.Draw(art,location+new Vector2(12),source,color,0,source.Size()/2,scale,SpriteEffects.None,0);
        }
        BuffLoader.PostDraw(Main.spriteBatch,id,slot,args);
        Fill(new Rectangle(x+4,y+31,24,3),new Color(47,42,44));
        if(Main.TryGetBuffTime(slot,out int time) && time>0){
            int fill=Math.Clamp((int)Math.Ceiling(24*P.GetModPlayer<EffectTimers>().Fraction(id,time)),1,24);
            Fill(new Rectangle(x+4,y+31,fill,3),new Color(177,61,44));
        }
        if(!over)return false;
        P.mouseInterface=true;
        if(toggleBuffManager!=null && Click(hit))toggleBuffManager();
        if(Main.mouseRight && Main.mouseRightRelease && BuffLoader.RightClick(id,slot)){
            Main.TryRemovingBuff(slot,id);
            return false;
        }
        return true;
    }
}


