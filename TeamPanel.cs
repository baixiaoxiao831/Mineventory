using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;

namespace Mineventory;

public sealed partial class InventoryScreen
{
    static bool teamMenu;
    static readonly string[] teamNames = { "NoTeam", "RedTeam", "GreenTeam", "BlueTeam", "YellowTeam", "PinkTeam" };

    static void Flag(int x,int y,int team,Color pole) {
        Fill(R(x,y,1,8),pole);
        var cloth=team==0 ? pole : Main.teamColor[team];
        Fill(R(x+1,y,5,1),cloth);
        Fill(R(x+1,y+1,team==0 ? 1 : 4,1),cloth);
        Fill(R(x+1,y+2,3,1),cloth);
    }

    static void DrawTeamButton() {
        var hit=PortraitButton(true,true);
        bool hover=Over(hit);
        var frame=new Rectangle(P.team*12+1,P.hostile ? 12 : 0,10,11);
        DrawPortraitIcon(hit,"TeamPennant",frame,hover);
        if(hover) Tip(Ui.Get("TeamPvp01", Ui.Get(teamNames[P.team]), Ui.Get(P.hostile ? "PvpEnabled" : "PvpDisabled")));
        if(Click(hit)) teamMenu=!teamMenu;
    }

    static void DrawTeamMenu() {
        Label(Ui.Get("Team"),94,7);
        for(int team=0;team<teamNames.Length;team++){
            int x=93+13*team;
            var cell=R(x,20,12,14);
            bool selected=P.team==team;
            Flag(x+3,22,team,dark);
            if(selected || Over(cell)) Fill(R(x+2,32,8,1),selected ? dark : well);
            if(Over(cell)) Tip(Ui.Get(teamNames[team]));
            if(Click(cell) && !selected && Main.teamCooldown==0){
                if(!P.TeamChangeAllowed()) Main.NewText(Lang.misc[84].Value,255,240,20);
                else{
                    P.team=team;
                    Main.teamCooldown=Main.teamCooldownLen;
                    SoundEngine.PlaySound(SoundID.MenuTick);
                    NetMessage.SendData(MessageID.PlayerTeam,number:Main.myPlayer);
                }
            }
        }
        var toggle=R(93,38,35,13);
        Label(P.hostile ? Ui.Get("PvpEnabled") : Ui.Get("PvpDisabled"),94,39);
        if(Over(toggle)){
            Fill(R(94,49,25,1),well);
            Tip(P.hostile ? Ui.Get("DisablePvp") : Ui.Get("EnablePvp"));
        }
        if(Click(toggle) && Main.teamCooldown==0){
            P.hostile=!P.hostile;
            Main.teamCooldown=Main.teamCooldownLen;
            SoundEngine.PlaySound(SoundID.MenuTick);
            NetMessage.SendData(MessageID.TogglePVP,number:Main.myPlayer);
        }
        if(Main.teamCooldown>0) Label(Ui.Get("Cooldown0S",(int)Math.Ceiling(Main.teamCooldown/60.0)),132,39);
    }
}
