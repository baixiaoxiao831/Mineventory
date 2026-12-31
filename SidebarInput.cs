using System;
using System.Reflection;
using Microsoft.Xna.Framework.Input;
using Terraria;
using Terraria.GameInput;
using Terraria.ModLoader;

namespace Mineventory;

public sealed partial class InventoryScreen {
    internal static bool SidebarActive => ownsInventory && Active && !AimingHouse && foreignWindow?.Invoke()!=true;
}

public sealed class SidebarInput : ModPlayer {
    static ModKeybind[] bindings;
    static FieldInfo hovered;
    static PropertyInfo id;
    internal static bool CanReadItem=>id?.PropertyType==typeof(int);
    internal static int HoveredItem=>(int)id.GetValue(hovered.GetValue(null));
    string captured;

    internal static void FindBindings(){
        if(!ModLoader.TryGetMod("JustEnoughItemsTerraria",out var jei))return;
        const BindingFlags flags=BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic;
        var owner=jei.GetType();
        ModKeybind Key(string name)=>owner.GetField(name,flags)?.GetValue(null) as ModKeybind;
        bindings=[Key("Bookmark"),Key("Sources"),Key("Uses")];
        hovered=jei.Code.GetType("JustEnoughItemsTerraria.BrowserUI")?.GetField("hovered",flags);
        id=hovered?.FieldType.GetProperty("Id");
    }
    public override void Unload(){bindings=null;hovered=null;id=null;}

    public override void SetControls(){
        if(bindings==null || !InventoryScreen.SidebarActive || PlayerInput.WritingText || Main.blockInput){
            captured=null;
            return;
        }
        // Keep ownership until key-up even if removing a bookmark moves the hovered row.
        if(captured!=null && !Held(captured))captured=null;
        foreach(var binding in bindings){
            if(binding?.JustPressed!=true)continue;
            if(Main.HoverItem is not {IsAir:false} && id?.GetValue(hovered.GetValue(null)) is not (>0))continue;
            captured=binding.GetAssignedKeys().Find(Held);
            break;
        }
        if(captured==null)return;
        var keys=PlayerInput.CurrentProfile.InputModes[InputMode.Keyboard].KeyStatus;
        bool Matches(string action)=>keys.TryGetValue(action,out var list) && list.Contains(captured);
        if(Matches("Left"))Player.controlLeft=false;
        if(Matches("Right"))Player.controlRight=false;
        if(Matches("Up"))Player.controlUp=false;
        if(Matches("Down"))Player.controlDown=false;
        if(Matches("Jump"))Player.controlJump=false;
    }
    static bool Held(string name)=>Enum.TryParse<Keys>(name,out var key) && Main.keyState.IsKeyDown(key);
}

