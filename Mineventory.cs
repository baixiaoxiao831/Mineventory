using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace Mineventory;

public sealed class Mineventory : Mod {
    const string Old="WhiteDragonWardrobe",Current="Mineventory";
    readonly string migrationError;
    // Settings are discovered before Load. Never overwrite newer files.
    public Mineventory(){
        if(Main.dedServ)return;
        try{
            var configs=Path.Combine(Main.SavePath,"ModConfigs");
            var root=Path.Combine(Main.SavePath,Current);
            var prior=Path.Combine(Main.SavePath,Old);
            var marker=Path.Combine(root,".migrated-043");
            var config=Path.Combine(configs,Old+"_WardrobeConfig.json");
            if(File.Exists(marker) || (!File.Exists(config) && !Directory.Exists(prior)))return;
            Directory.CreateDirectory(root);
            CopyMissing(config,Path.Combine(configs,Current+"_InventoryConfig.json"));
            CopyMissing(Path.Combine(prior,"active.png"),Path.Combine(root,"active.png"));
            var skins=Path.Combine(prior,"Skins");
            if(Directory.Exists(skins)){
                Directory.CreateDirectory(Path.Combine(root,"Skins"));
                foreach(string file in Directory.EnumerateFiles(skins,"*.png"))
                    CopyMissing(file,Path.Combine(root,"Skins",Path.GetFileName(file)));
            }
            File.WriteAllText(marker,"0.4.43");
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException){migrationError=e.Message;}
    }
    static void CopyMissing(string source,string target){
        if(File.Exists(source) && !File.Exists(target))File.Copy(source,target);
    }
    public override void Load(){
        if(ModLoader.HasMod(Old))throw new InvalidOperationException(Ui.Get("DisableWhitedragonwardrobeBeforeEnablingMineventory"));
        if(migrationError!=null)Logger.Warn(Ui.Get("SettingsOrSkinMigrationIncomplete")+migrationError);
        var load=typeof(TagIO).Assembly.GetType("Terraria.ModLoader.IO.PlayerIO")?.GetMethod("LoadModData",
            BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public,null,new[]{typeof(Player),typeof(IList<TagCompound>)},null);
        if(load!=null)MonoModHooks.Add(load,(Action<Action<Player,IList<TagCompound>>,Player,IList<TagCompound>>)ReadPosition);
    }
    static void ReadPosition(Action<Player,IList<TagCompound>> original,Player player,IList<TagCompound> entries){
        TagCompound previous=null;
        foreach(var entry in entries){
            if(entry.GetString("name")!=nameof(TrashPosition))continue;
            string mod=entry.GetString("mod");
            if(mod==Current){previous=null;break;}
            if(mod==Old)previous=entry;
        }
        if(previous!=null)previous["mod"]=Current;
        original(player,entries);
    }
}
