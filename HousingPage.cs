using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace Mineventory;

public sealed partial class InventoryScreen {
    static bool ownsHousingCursor;
    static int housingListPage;
    static bool AimingHouse=>ownsHousingCursor && Main.instance.mouseNPCType>=0;
    static readonly HashSet<int> headsSeen=new(), typesSeen=new();
    static readonly List<int> residents=new();
    static object homeConfig;
    static FieldInfo homeEnabled,queueReturn;
    static void FindQuickHome(){
        if(!ModLoader.TryGetMod("ImproveGame",out var mod) || ModLoader.HasMod("TownNPCHome"))return;
        var configType=mod.Code.GetType("ImproveGame.Common.Configs.ImproveConfigs");
        homeConfig=configType?.GetProperty("Instance")?.GetValue(null);
        homeEnabled=configType?.GetField("TownNPCHome");
        queueReturn=mod.Code.GetType("ImproveGame.Content.Functions.TownNPCHome")?
            .GetField("_callTeleportAll",BindingFlags.Static|BindingFlags.NonPublic);
    }
    static bool QuickHomeAvailable=>homeConfig!=null && queueReturn!=null && homeEnabled?.GetValue(homeConfig) is true;
    static void EndHousing(){
        if(ownsHousingCursor)Main.instance.SetMouseNPC(-1,-1);
        ownsHousingCursor=false;
    }
    static void HouseTab(Rectangle tab){
        if(!QuickHomeAvailable || !Over(tab) || !Main.mouseItem.IsAir)return;
        if(Main.mouseRight && Main.mouseRightRelease){
            Main.mouseRightRelease=false;
            queueReturn.SetValue(null,true);
            SoundEngine.PlaySound(SoundID.Chat);
        }
    }
    static void HousingIcon(int head,Rectangle cell){
        var tex=TextureAssets.NpcHead[head].Value;
        float scale=(cell.Height*.72f)/Math.Max(tex.Width,tex.Height);
        Main.spriteBatch.Draw(tex,cell.Center.ToVector2(),null,Color.White,0,tex.Size()/2,scale,0,0);
    }
    static void DrawHousing(){


        headsSeen.Clear();typesSeen.Clear();residents.Clear();
        residents.Add(-1);
        foreach(var npc in Main.ActiveNPCs){
            if(!npc.townNPC || npc.ModNPC?.TownNPCStayingHomeless==true)continue;
            int head=TownNPCProfiles.GetHeadIndexSafe(npc);
            if(head<=0 || NPCHeadID.Sets.CannotBeDrawnInHousingUI[head] || typesSeen.Contains(npc.type) || !headsSeen.Add(head))continue;
            typesSeen.Add(npc.type);residents.Add(npc.whoAmI);
        }
        const int capacity=48;
        housingListPage=InformationPage(residents.Count,housingListPage,capacity,7);
        Label(Ui.Get("Housing"),8,7);
        for(int i=0;i<capacity && housingListPage*capacity+i<residents.Count;i++){
            int who=residents[housingListPage*capacity+i];
            var cell=R(8+(i%8)*22,23+(i/8)*22,19,19);
            Bevel(cell,false);
            HousingIcon(who<0?0:TownNPCProfiles.GetHeadIndexSafe(Main.npc[who]),cell);
            if(Over(cell))Tip(who<0?Ui.Get("CheckHousing"):Main.npc[who].FullName);
            if(!Main.mouseItem.IsAir || !Click(cell))continue;
            if(who<0)Main.instance.SetMouseNPC_ToHousingQuery();
            else Main.instance.SetMouseNPC(who,Main.npc[who].type);
            ownsHousingCursor=true;
            SoundEngine.PlaySound(SoundID.MenuTick);
        }
    }
}

