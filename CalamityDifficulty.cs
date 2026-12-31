using System;
using System.Reflection;
using Microsoft.Xna.Framework;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;

namespace Mineventory;

internal static class CalamityDifficulty {
    const string Indicator = "CalamityMod.UI.ModeIndicator.ModeIndicatorUI";
    const BindingFlags Static = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
    static bool loaded;
    static Func<object> current;

    internal static void Setup(){
        if(loaded || !ModLoader.TryGetMod("CalamityMod",out var mod))return;
        loaded=true;
        try{
            var click=mod.Code.GetType(Indicator)?.GetMethod("ManageHexIcons",Static);
            bool hooked=false;
            if(click!=null)MonoModHooks.Modify(click,il=>{
                var cursor=new ILCursor(il);
                // Only the local icon click counts, including reselecting the current difficulty.
                if(!cursor.TryGotoNext(MoveType.Before,i=>i.MatchCall(Indicator,"SwitchToDifficulty")))return;
                cursor.EmitDelegate<Action>(()=>InventoryScreen.DifficultyChosen(false));
                hooked=true;
            });
            if(!hooked)ModContent.GetInstance<Mineventory>().Logger.Warn("Calamity difficulty click unavailable.");
            var getter=mod.Code.GetType("CalamityMod.Systems.DifficultyModeSystem")
                ?.GetProperty("GetCurrentDifficulty",Static)?.GetMethod;
            current=getter?.CreateDelegate<Func<object>>();
            // The UI-scaled layer uses this same center for drawing and hit testing.
            var center=mod.Code.GetType(Indicator)?.GetProperty("DrawCenter",Static)?.GetMethod;
            if(center?.ReturnType==typeof(Vector2))
                MonoModHooks.Add(center,(Func<Func<Vector2>,Vector2>)DrawCenter);
        }catch(Exception ex){
            ModContent.GetInstance<Mineventory>().Logger.Warn("Calamity difficulty integration unavailable.",ex);
        }
    }

    static Vector2 DrawCenter(Func<Vector2> original)=>InventoryScreen.ShouldPositionDifficulty
        ? InventoryScreen.DifficultyPosition(false)/Main.UIScale : original();

    internal static bool Matches(string layer)=>loaded && layer=="Mode Indicator UI";

    internal static bool Selected(){
        // Vanilla world difficulty alone does not imply the player has made a choice.
        try{
            return current?.Invoke()?.GetType().FullName is "CalamityMod.Systems.RevengeanceDifficulty"
                or "CalamityMod.Systems.DeathDifficulty" or "CalamityMod.Systems.MaliceDifficulty";
        }catch(Exception){return false;}
    }

    internal static void Unload(){
        loaded=false;
        current=null;
    }
}
