using System;
using System.Reflection;
using Mono.Cecil.Cil;
using MonoMod.Cil;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Mineventory;

internal static class FargoDifficulty {
    const string UI = "FargowiltasSouls.Content.UI.";
    static bool loaded;
    static Func<bool> eternity, masochist;

    internal static void Setup(){
        if(loaded || !ModLoader.TryGetMod("FargowiltasSouls",out var mod))return;
        loaded=true;
        try{
            var mode=mod.Code.GetType("FargowiltasSouls.Core.ModeHandler");
            eternity=mode?.GetProperty("EternityMode")?.GetMethod?.CreateDelegate<Func<bool>>();
            masochist=mode?.GetProperty("MasochistMode")?.GetMethod?.CreateDelegate<Func<bool>>();

            // Fargo processes right clicks during Update even when its layer isn't drawn.
            var update=mod.Code.GetType(UI+"OncomingMutantManager")?.GetMethod("UpdateUI");
            if(update!=null)MonoModHooks.Modify(update,il=>{
                var c=new ILCursor(il);
                if(c.TryGotoNext(MoveType.After,i=>i.MatchLdsfld<Main>("playerInventory")))
                    c.EmitDelegate<Func<bool,bool>>(open=>open && !InventoryScreen.HideFargoButton);
            });
            Watch("VanillaDifficultyOption","DisableEternity");
            Watch("EternityDifficultyOption","EnableEternity");
            Watch("MasoDifficultyOption","EnableMasochist");

            // Reposition Fargo's actual element for both right-click hit testing and drawing.
            // Fargo reloads its configured coordinates at the end of each Update.
            var button=mod.Code.GetType(UI+"Elements.UIOncomingMutant");
            var tick=button?.GetMethod("Update");
            var draw=button?.GetMethod("DrawSelf",BindingFlags.NonPublic|BindingFlags.Instance);
            if(tick!=null && draw!=null){
                MonoModHooks.Modify(tick,il=>{
                    Position(il);
                    var c=new ILCursor(il);
                    if(c.TryGotoNext(MoveType.After,i=>i.MatchLdsfld<Main>("mouseLeft")))
                        c.EmitDelegate<Func<bool,bool>>(pressed=>pressed && !InventoryScreen.ShouldPositionDifficulty);
                });
                MonoModHooks.Modify(draw,Position);
            }

            void Watch(string option,string action){
                var method=mod.Code.GetType(UI+"Elements."+option)?.GetMethod(action,Type.EmptyTypes);
                if(method==null)return;
                MonoModHooks.Modify(method,il=>{
                    var c=new ILCursor(il);
                    // Only count a submitted choice, after Fargo's boss guard.
                    while(c.TryGotoNext(MoveType.After,i=>
                        i.MatchCall("FargowiltasSouls.Core.ModeHandler","HandleModeToggling") ||
                        i.MatchCallvirt("Terraria.ModLoader.ModPacket","Send")))
                        c.EmitDelegate<Action>(()=>InventoryScreen.DifficultyChosen(true));
                });
            }
        }catch(Exception ex){
            ModContent.GetInstance<Mineventory>().Logger.Warn("Fargo difficulty integration unavailable.",ex);
        }
    }

    static void Position(ILContext il){
        var c=new ILCursor(il);
        c.Emit(OpCodes.Ldarg_0);
        c.EmitDelegate<Action<UIElement>>(button=>{
            if(!InventoryScreen.ShouldPositionDifficulty)return;
            var center=InventoryScreen.DifficultyPosition(true)/Main.UIScale;
            float x=center.X-button.Width.Pixels/2f,y=center.Y-button.Height.Pixels/2f;
            if(button.Left.Pixels==x && button.Top.Pixels==y)return;
            button.Left.Set(x,0);
            button.Top.Set(y,0);
            button.Recalculate();
        });
    }

    internal static bool Matches(string layer)=>loaded && layer=="Fargos: Oncoming Mutant Manager";
    internal static bool IsMenu(string layer)=>loaded && layer=="Fargos: Difficulty Selection Menu";
    internal static bool Selected()=>eternity?.Invoke()==true || masochist?.Invoke()==true;

    internal static void Unload(){
        loaded=false;
        eternity=masochist=null;
    }
}
