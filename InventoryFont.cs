using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Mineventory;

// Native-size Noto Sans SC masks shared with the AE terminal. Positions here are
// already in backbuffer pixels. Never apply the UI scale a second time.
internal static class InventoryFont {
    readonly record struct Glyph(Rectangle Source,int Left,int Top,float Advance,float Ratio);
    sealed class Strike {
        public readonly Dictionary<char,Glyph> Glyphs=new();
        public Texture2D Atlas;
    }
    static readonly Dictionary<int,Strike> strikes=new();
    static byte[] masks;
    static readonly Dictionary<int,int> offsets=new();

    internal static void Load(Mod mod){
        if(Main.dedServ)return;
        masks=mod.GetFileBytes("InventoryFont.bin");
        using var reader=new BinaryReader(new MemoryStream(masks));
        while(reader.BaseStream.Position<masks.Length){
            int size=reader.ReadByte();
            offsets[size]=(int)reader.BaseStream.Position;
            int n=reader.ReadUInt16();
            for(int i=0;i<n;i++){
                reader.ReadUInt16();
                int w=reader.ReadByte(),h=reader.ReadByte();
                reader.BaseStream.Position+=7+w*h;
            }
        }
    }
    internal static void Unload(){
        foreach(var strike in strikes.Values)strike.Atlas.Dispose();
        strikes.Clear(); offsets.Clear(); masks=null;
    }
    static Strike Get(int size){
        if(strikes.TryGetValue(size,out var cached))return cached;
        using var reader=new BinaryReader(new MemoryStream(masks));
        reader.BaseStream.Position=offsets[size];
        int count=reader.ReadUInt16(),x=1,y=1,row=0;
        const int width=1024;
        var font=new Strike();
        var pixels=new Color[width*512];
        for(int i=0;i<count;i++){
            char ch=(char)reader.ReadUInt16();
            int w=reader.ReadByte(),h=reader.ReadByte(),left=reader.ReadInt16(),top=reader.ReadInt16();
            float advance=reader.ReadUInt16()*size/(64f*24f),ratio=size/(float)reader.ReadByte();
            if(x+w+1>=width){x=1;y+=row+2;row=0;}
            if((y+h+1)*width>pixels.Length)Array.Resize(ref pixels,pixels.Length*2);
            font.Glyphs.Add(ch,new Glyph(new Rectangle(x,y,w,h),left,top,advance,ratio));
            for(int v=0;v<h;v++)for(int u=0;u<w;u++){
                byte a=reader.ReadByte();
                pixels[(y+v)*width+x+u]=new Color(a,a,a,a);
            }
            row=Math.Max(row,h); x+=w+2;
        }
        int height=y+row+1;
        font.Atlas=new Texture2D(Main.instance.GraphicsDevice,width,height);
        font.Atlas.SetData(pixels,0,width*height);
        strikes[size]=font;
        return font;
    }
    internal static bool Draw(string text,Rectangle area,int pixels,Color color,bool centered=false,bool count=false){
        if(string.IsNullOrEmpty(text))return true;
        if(masks==null)return false;
        int size=Math.Clamp((pixels+1)&~1,10,32);
        Strike font;
        float width;
        while(true){
            font=Get(size); width=0;
            foreach(char ch in text){
                if(!font.Glyphs.TryGetValue(ch,out var g))return false;
                width+=g.Advance;
            }
            if(!(centered || count) || width<=area.Width-4)break;
            if(size<=10)return false;
            size-=2;
        }
        int outline=count?Math.Max(1,size/12):0;
        int inset=Math.Max(1,area.Height/18);
        float x=count?area.Right-width-outline-inset:centered?area.Center.X-width/2:area.Left;
        int baseline=count?area.Bottom-outline-inset:(centered?area.Center.Y:area.Top+pixels/2)+(int)Math.Round(size*.36f);
        foreach(char ch in text){
            var glyph=font.Glyphs[ch];
            if(glyph.Source.Width>0 && glyph.Source.Height>0){
                int Snap(float value)=>(int)MathF.Round(value);
                var dest=new Rectangle(Snap(x+glyph.Left*glyph.Ratio),baseline+Snap(glyph.Top*glyph.Ratio),
                    Snap(glyph.Source.Width*glyph.Ratio),Snap(glyph.Source.Height*glyph.Ratio));
                if(count){
                    for(int u=-1;u<=1;u++)for(int v=-1;v<=1;v++){
                        if(u==0 && v==0)continue;
                        var edge=dest;edge.Offset(u*outline,v*outline);
                        Main.spriteBatch.Draw(font.Atlas,edge,glyph.Source,Color.Black);
                    }
                }
                Main.spriteBatch.Draw(font.Atlas,dest,glyph.Source,color);
            }
            x+=glyph.Advance;
        }
        return true;
    }
}

