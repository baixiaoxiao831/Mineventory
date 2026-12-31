using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.Config;
using Terraria.DataStructures;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Reflection;
using Terraria.ModLoader.Config.UI;

namespace Mineventory;

public enum HotbarLayout { Bottom, UpperLeft, Vanilla }

public sealed class InventoryConfig : ModConfig {
    public override ConfigScope Mode => ConfigScope.ClientSide;
    public bool VanillaResourceBars;
    [System.ComponentModel.DefaultValue(HotbarLayout.Bottom)]
    public HotbarLayout Hotbar;
    [Newtonsoft.Json.JsonProperty("VanillaHotbar")]
    private bool LegacyHotbar { set { if(value)Hotbar=HotbarLayout.Vanilla; } }
    [System.ComponentModel.DefaultValue(true)]
    public bool HideImproveTrash=true;
    public bool AlwaysShowDifficultyButtons;
    static bool HasDifficulty=>ModLoader.HasMod("CalamityMod") || ModLoader.HasMod("FargowiltasSouls");
    // Keep saved preferences intact while hiding unavailable controls in the config UI.
    internal static void ConfigureOptionalControls(){
        if(HasDifficulty && ModLoader.HasMod("ImproveGame"))return;
        var method=typeof(ModConfig).Assembly.GetType("Terraria.ModLoader.Config.ConfigManager")
            ?.GetMethod("GetFieldsAndProperties",BindingFlags.Static|BindingFlags.Public|BindingFlags.NonPublic,
                null,new[]{typeof(object)},null);
        if(method?.ReturnType==typeof(IEnumerable<PropertyFieldWrapper>))
            MonoModHooks.Add(method,(Func<Func<object,IEnumerable<PropertyFieldWrapper>>,object,IEnumerable<PropertyFieldWrapper>>)VisibleFields);
    }
    static IEnumerable<PropertyFieldWrapper> VisibleFields(Func<object,IEnumerable<PropertyFieldWrapper>> original,object owner){
        var fields=original(owner);
        return owner is InventoryConfig?fields.Where(field=>
            (field.Name!=nameof(HideImproveTrash) || ModLoader.HasMod("ImproveGame")) &&
            (field.Name!=nameof(AlwaysShowDifficultyButtons) || HasDifficulty)):fields;
    }
}

public sealed class InventoryBossBar : GlobalBossBar {
    static uint lastDraw=uint.MaxValue-10;
    internal static bool AtTop => unchecked(Main.GameUpdateCount-lastDraw)<=2;
    public override bool PreDraw(SpriteBatch spriteBatch,NPC npc,ref BossBarDrawParams drawParams){
        if(ModContent.GetInstance<InventoryConfig>().Hotbar==HotbarLayout.Bottom && !Terraria.GameInput.PlayerInput.UsingGamepad){
            drawParams.BarCenter=new Vector2(Main.screenWidth*.5f,38f);
            lastDraw=Main.GameUpdateCount;
        }
        return true;
    }
}
