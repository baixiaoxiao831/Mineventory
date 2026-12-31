using System;
using System.Buffers.Binary;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;

namespace Mineventory;

public sealed partial class FigureSystem {
    internal static string SkinRoot => Path.Combine(Main.SavePath,"Mineventory");
    internal static string Imports => Path.Combine(SkinRoot,"Skins");
    static string Selected => Path.Combine(SkinRoot,"active.png");

    void LoadSavedSkin() {
        if(!File.Exists(Selected))return;
        try { ApplySkin(Selected,false); }
        catch(Exception e){Mod.Logger.Warn("Could not load saved skin: "+e.Message);}
    }
    internal void ApplySkin(string file,bool save=true) {
        using var input=File.OpenRead(file);
        if(input.Length<33 || input.Length>1048576)throw new InvalidDataException(Ui.Get("PngRequired"));
        var data=new byte[(int)input.Length];input.ReadExactly(data);
        if(!data.AsSpan(0,8).SequenceEqual(new byte[]{137,80,78,71,13,10,26,10}) ||
            !data.AsSpan(12,4).SequenceEqual("IHDR"u8) ||
            BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16))!=64 || BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20))!=64)
            throw new InvalidDataException(Ui.Get("SelectA6464PngSkin"));
        using var stream=new MemoryStream(data);
        Texture2D next=Texture2D.FromStream(Main.instance.GraphicsDevice,stream);
        try {
            var colors=new Color[4096];next.GetData(colors);
            if(!colors.Any(c=>c.A!=0))throw new InvalidDataException(Ui.Get("TheSkinIsFullyTransparent"));
            bool regular=false;
            for(int y=20;y<32;y++) for(int x=54;x<56;x++) regular |= colors[y*64+x].A!=0;
            if(save){
                Directory.CreateDirectory(SkinRoot);
                string temp=Path.Combine(SkinRoot,Guid.NewGuid()+".tmp");
                try{File.WriteAllBytes(temp,data);File.Move(temp,Selected,true);}
                finally{if(File.Exists(temp))File.Delete(temp);}
            }
            var old=custom;custom=next;next=null;effect.Texture=custom;wide=regular;painted=false;old?.Dispose();
        } finally {next?.Dispose();}
    }
    internal void ResetSkin(){
        if(File.Exists(Selected))File.Delete(Selected);
        effect.Texture=atlas.Value;custom?.Dispose();custom=null;wide=false;painted=false;
    }
}

public sealed partial class InventoryScreen {
    static bool skinMenu;
    static string[] files=Array.Empty<string>();
    static int first;
    static string status="";
    static void TrySkin(Action action){
        try{action();}
        catch(Exception e){status=e is InvalidDataException ? e.Message : Ui.Get("CheckThePngAndFolderPermissions"); }
    }
    static void RefreshSkins(){
        TrySkin(()=>{
            Directory.CreateDirectory(FigureSystem.Imports);
            files=Directory.EnumerateFiles(FigureSystem.Imports).Where(f=>Path.GetExtension(f).Equals(".png",StringComparison.OrdinalIgnoreCase)).OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).ToArray();
            first=0;status=files.Length==0?Ui.Get("AddPngFilesToTheFolderAndRefresh"): Ui.Get("SelectAFileToApplyIt");
        });
    }
    static void DrawSkinMenu(){
        var figure=ModContent.GetInstance<FigureSystem>();
        Label(Ui.Get("LocalSkins"),79,10);
        Label("64×64 PNG",79,26);
        Button(Ui.Get("Folder"),79,42,46,()=>TrySkin(()=>{Directory.CreateDirectory(FigureSystem.Imports);Utils.OpenFolder(FigureSystem.Imports);}));
        Button(Ui.Get("Refresh"),128,42,32,RefreshSkins);
        Label(status,7,77);
        for(int i=0;i<4 && first+i<files.Length;i++){
            var path=files[first+i];
            Button(Path.GetFileName(path),7,92+i*14,180,()=>TrySkin(()=>{figure.ApplySkin(path);status=Ui.Get("SkinApplied");}));
        }
        if(first>0)Button("<",7,150,17,()=>first-=4);
        if(first+4<files.Length)Button(">",25,150,17,()=>first+=4);
        Button(Ui.Get("Reset"),7,164,55,()=>TrySkin(()=>{figure.ResetSkin();status=Ui.Get("DefaultSkinRestored");}));
        Button(Ui.Get("Back"),133,164,54,()=>skinMenu=false);
    }
}

