using System;
using System.Linq;
using Terraria.Audio;
using Terraria.GameContent;
using System.Collections.Generic;
using Terraria.UI;
using Terraria.ID;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Mineventory.Equipment;

namespace Mineventory;

public sealed partial class InventoryScreen {
    static bool sideOpen;
    static int accessoryPage;
    static int sideWidth=52;
    static int AccessorySpace=>sideOpen && page==0 && !skinMenu && !StorageOpen ? sideWidth+2 : 0;
    static bool vanity,dyeMode;
    static Rectangle SwitchBounds(int x){
        var rect=R(x,2,20,17);
        rect.Width=Px(20);
        rect.Height=Px(17);
        return rect;
    }
    static void DyeButton(int x){
        var rect=SwitchBounds(x);
        bool hover=Over(rect);
        ModContent.GetInstance<EquipmentSwitchArt>().Draw(rect,dyeMode,true);
        if(hover)Tip(dyeMode?(vanity?Ui.Get("BackToVanity"):Ui.Get("BackToEquipment")):Ui.Get("ShowDyes"));
        if(Click(rect)){dyeMode=!dyeMode;SoundEngine.PlaySound(SoundID.MenuTick);}
    }
    static void DyeCell(Rectangle r,Item[] items,int index,int context,string label,bool enabled=true){
        using var scope=new Main.CurrentPlayerOverride(P);
        Slot(r,items,index,context,enabled || Main.mouseItem.IsAir);
        if(items[index].IsAir){
            EmptySlotIcon.Resolve(null,1).Draw(Main.spriteBatch,r.Center.ToVector2(),r.Height/47f);
            if(Over(r))Tip(label+Ui.Get("Dye"));
        }
    }
    static void ModDyeCell(Rectangle r,ModAccessorySlot source){
        var items=Equipment.Slot.ModDyes(P.GetModPlayer<Terraria.ModLoader.Default.ModAccessorySlotPlayer>());
        int i=source.Type;
        if((uint)i>=(uint)items.Length)return;
        const int context=ItemSlot.Context.ModdedDyeSlot;
        int hoverContext=Math.Abs(context);
        var mode=(AccessorySlotType)hoverContext;
        bool hover=Over(r);
        Bevel(r,false);
        if(hover){
            P.mouseInterface=true;
            Main.armorHide=true;
            Fill(r,new Color(255,255,255,70));
            // Match AccessorySlotLoader: signed click context, positive hover context.
            ItemSlot.OverrideHover(items,hoverContext,i);
            if(source.IsEnabled() || Main.mouseItem.IsAir){
                if(Main.mouseRightRelease && Main.mouseRight)ItemSlot.RightClick(items,context,i);
                ItemSlot.LeftClick(items,context,i);
            }
            ItemSlot.MouseHover(items,hoverContext,i);
            source.OnMouseHover(mode);
            if(items[i].IsAir && string.IsNullOrEmpty(Main.hoverItemName))Tip(source.Name+Ui.Get("Dye"));
        }
        var pos=r.Location.ToVector2();
        if(source.PreDraw(mode,items[i],pos,hover)){
            if(items[i].IsAir)EmptySlotIcon.Resolve(source.DyeTexture,1).Draw(Main.spriteBatch,r.Center.ToVector2(),r.Height/47f);
            else DrawSlotItem(items[i],r,context);
        }
        source.PostDraw(mode,items[i],pos,hover);
    }
    // Use native registration order within each group. Do not probe arbitrary mod items
    // or cache player-dependent acceptance rules to decide where to put a slot.
    static readonly Dictionary<Type,bool> restrictedSlots=new();
    static bool IsRestricted(Equipment.Slot slot){
        if(slot.Source==null)return false;
        var type=slot.Source.GetType();
        if(restrictedSlots.TryGetValue(type,out bool found))return found;
        return restrictedSlots[type]=type.GetMethod(nameof(ModAccessorySlot.CanAcceptItem),
            new[]{typeof(Item),typeof(AccessorySlotType)})?.DeclaringType!=typeof(ModAccessorySlot);
    }
    static bool QuickEquipGesture(Item item)=>ItemSlot.ShiftInUse && !ItemSlot.ControlInUse &&
        !Main.keyState.IsKeyDown(Main.FavoriteKey) && Main.mouseItem.IsAir && !item.IsAir &&
        (item.accessory || item.headSlot>=0 || item.bodySlot>=0 || item.legSlot>=0);

    static void QuickEquipFromBag(Item[] bag,int index){
        Item incoming=bag[index];
        var candidates=incoming.accessory
            ? AccessoryProbe.Read(P).Where(s=>s.Functional?.IsAir==true).OrderByDescending(IsRestricted).AsEnumerable()
            : AccessoryProbe.ReadArmor(P);
        foreach(var candidate in candidates){
            if(candidate.TryEquipEmpty(incoming))return;
        }
        Tip(Ui.Get("NoEquipmentSlotsAvailable"));
    }
    static bool AccessoryPageButton(int x,int step,int lastPage){
        var r=R(x,5,10,11);
        bool enabled=step<0 ? accessoryPage>0 : accessoryPage<lastPage;
        bool hover=Over(r);
        Fill(r,Color.Black);
        var inner=R(x+1,6,8,9);
        if(enabled){
            Bevel(inner,true);
            if(hover)Fill(inner,new Color(255,255,255,75));
        }else Fill(inner,new Color(44,44,44));
        for(int i=0;i<3;i++)
            Fill(R(x+(step<0?5-i:3+i),8+i,1,5-2*i),enabled?dark:well);
        if(hover)Tip($"{accessoryPage+1} / {lastPage+1}");
        if(!enabled || !Click(r))return false;
        SoundEngine.PlaySound(SoundID.MenuTick);
        return true;
    }
    static void DrawAccessories(){
        using var current=new Main.CurrentPlayerOverride(P);
        // All three views share the same grid, even for slots with only one cell.
        var slots=AccessoryProbe.Read(P).OrderBy(IsRestricted).ToList();
        const int pitch=18,rows=8;
        int room=(int)(R(0,0,1,1).Left/Scale)-36;
        int reserve=jeiLoaded ? 48 : 2;
        // Two columns leave space for both page buttons beside the equipment toggle.
        int maxColumns=Math.Clamp((room-reserve)/pitch,2,6);
        int columns=Math.Clamp((slots.Count+6)/7,1,maxColumns);
        sideWidth=columns*pitch+34;
        int left=-sideWidth-2;
        int accessoryLeft=left+22;
        int visibleRows=Math.Clamp((slots.Count+columns-1)/columns,1,rows);
        var panel=R(left,0,sideWidth,25+Math.Max(5,visibleRows)*pitch);
        Bevel(panel,true);
        if(Over(panel))P.mouseInterface=true;
        DyeButton(left+4);
        DrawMiscEquipment(left+5);
        var toggle=SwitchBounds(accessoryLeft+5);
        ModContent.GetInstance<EquipmentSwitchArt>().Draw(toggle,vanity);
        if(Over(toggle))Tip(dyeMode?(vanity?Ui.Get("BackToVanity"):Ui.Get("BackToEquipment")):vanity?Ui.Get("ShowEquipment"):Ui.Get("ShowVanity"));
        if(Click(toggle)){
            if(dyeMode)dyeMode=false;else vanity=!vanity;
            SoundEngine.PlaySound(SoundID.MenuTick);
            return;
        }
        int capacity=rows*columns;
        int lastPage=Math.Max(0,slots.Count-1)/capacity;
        accessoryPage=Math.Clamp(accessoryPage,0,lastPage);
        if(lastPage>0){
            bool back=AccessoryPageButton(-25,-1,lastPage);
            bool next=AccessoryPageButton(-15,1,lastPage);
            accessoryPage+=back ? -1 : next ? 1 : 0;
        }
        int start=accessoryPage*capacity;
        for(int i=start;i<slots.Count && i<start+capacity;i++){
            var slot=slots[i];
            int visible=i-start;
            var rect=R(accessoryLeft+5+visible%columns*pitch,20+visible/columns*pitch,pitch,pitch);
            if(dyeMode ? slot.Source?.DrawDyeSlot==false : (vanity?slot.Vanity:slot.Functional)==null)continue;
            if(dyeMode){
                if(slot.Source==null)
                    DyeCell(rect,P.dye,slot.VanillaIndex,ItemSlot.Context.EquipDye,Ui.Get("Accessory")+(slot.VanillaIndex-2)+" ",P.IsItemSlotUnlockedAndUsable(slot.VanillaIndex));
                else{
                    float previous=Main.inventoryScale;
                    try{
                        Main.inventoryScale=rect.Width/52f;
                        ModDyeCell(rect,slot.Source);
                    }finally{Main.inventoryScale=previous;}
                }
                continue;
            }
            Bevel(rect,false);
            var eye=R(accessoryLeft+5+visible%columns*pitch+12,20+visible/columns*pitch,6,6);
            bool eyeHover=!vanity && Over(eye);
            bool hover=!eyeHover && Over(rect);
            if(hover){
                Fill(rect,new Color(255,255,255,60));
                slot.HandleInput(vanity);
                if((vanity?slot.Vanity:slot.Functional)?.IsAir==true && string.IsNullOrEmpty(Main.hoverItemName))
                    Tip(slot.Source?.Name ?? (vanity?Ui.Get("VanitySlot"):Ui.Get("EquipmentSlot")));
            }
            slot.DrawContents(Main.spriteBatch,vanity,rect.Center.ToVector2(),rect.Height/47f,hover);
            if(!vanity){
                if(eyeHover)slot.HandleVisibility();
                var icon=slot.Visible ? TextureAssets.InventoryTickOn.Value : TextureAssets.InventoryTickOff.Value;
                Main.spriteBatch.Draw(icon,eye,Color.White*(eyeHover?1f:.75f));
            }
        }
    }
    static readonly (int Context,int Frame,string Name)[] miscSlots={
        (ItemSlot.Context.EquipPet,10,"Pet"),(ItemSlot.Context.EquipLight,17,"LightPet"),
        (ItemSlot.Context.EquipMinecart,7,"Minecart"),(ItemSlot.Context.EquipMount,13,"Mount"),
        (ItemSlot.Context.EquipGrapple,4,"Hook")
    };
    static void DrawMiscEquipment(int x){
        for(int i=0;i<miscSlots.Length;i++){
            var rect=R(x,20+18*i,18,18);
            var slot=miscSlots[i];
            if(dyeMode){DyeCell(rect,P.miscDyes,i,ItemSlot.Context.EquipMiscDye,Ui.Get(slot.Name));continue;}
            bool hasToggle=i<2 || (i==2 && P.unlockedSuperCart);
            var button=R(x+12,20+18*i,6,6);
            bool hoverToggle=hasToggle && Over(button);
            Slot(rect,P.miscEquips,i,slot.Context,!hoverToggle);
            if(P.miscEquips[i].IsAir){
                EmptySlotIcon.Resolve(null,slot.Frame).Draw(Main.spriteBatch,rect.Center.ToVector2(),rect.Height/47f);
                if(!hoverToggle && Over(rect))Tip(Ui.Get(slot.Name));
            }
            if(!hasToggle)continue;
            if(Click(button)){
                if(i==0)P.TogglePet();
                else if(i==1)P.ToggleLight();
                else P.enabledSuperCart=!P.enabledSuperCart;
                SoundEngine.PlaySound(SoundID.MenuTick);
                if(Main.netMode==NetmodeID.MultiplayerClient)
                    NetMessage.SendData(MessageID.SyncPlayer,number:P.whoAmI);
            }
            bool enabled=i==2 ? P.enabledSuperCart : !P.hideMisc[i];
            var icon=i==2 ? TextureAssets.Extra[enabled?255:256] :
                (enabled?TextureAssets.InventoryTickOn:TextureAssets.InventoryTickOff);
            Main.spriteBatch.Draw(icon.Value,button,Color.White*(hoverToggle || i==2 ? 1f : .75f));
            if(hoverToggle)Tip(i==2 ? (enabled?Ui.Get("DisableMinecartUpgrade"):Ui.Get("EnableMinecartUpgrade")) :
                (enabled?Ui.Get("Hide"):Ui.Get("Show"))+Ui.Get(slot.Name));
        }
    }
    internal static bool StatsVisible => Active && page==1;
    static int statsPage;
    static bool useJeiTip;
    static string statTipForJei;
    static Point tipAnchor;
    static void DrawPermanent(){
        int index=0;
        void Entry(bool used,int id,string bonus){
            if(!used)return;
            if(index==0)Label(Ui.Get("PermanentUpgrades"),8,92);
            var r=R(8+index%8*21,106+index/8*21,18,18);
            index++;
            Bevel(r,false);
            Icon(ContentSamples.ItemsByType[id],r);
            if(Over(r))Tip(Lang.GetItemNameValue(id)+" · "+bonus);
        }
        Entry(P.ConsumedLifeCrystals>0,29,Ui.Get("LifeBonus")+P.ConsumedLifeCrystals*20);
        Entry(P.ConsumedLifeFruit>0,1291,Ui.Get("LifeBonus")+P.ConsumedLifeFruit*5);
        Entry(P.ConsumedManaCrystals>0,109,Ui.Get("ManaBonus")+P.ConsumedManaCrystals*20);
        Entry(P.usedAegisCrystal,5337,Ui.Get("FasterLifeRegeneration"));
        Entry(P.usedAegisFruit,5338,Ui.Get("Defense4"));
        Entry(P.usedArcaneCrystal,5339,Ui.Get("FasterManaRegeneration"));
        Entry(P.usedGalaxyPearl,5340,Ui.Get("Luck003"));
        Entry(P.usedGummyWorm,5341,Ui.Get("FishingPower3"));
        Entry(P.usedAmbrosia,5342,Ui.Get("MiningTime5"));
        Entry(P.ateArtisanBread,5326,Ui.Get("ExtendedCraftingRange"));
        Entry(P.extraAccessory,3335,Ui.Get("ExtraAccessory"));
        Entry(P.unlockedBiomeTorches,5043,Ui.Get("BiomeTorchesUnlocked"));
        Entry(P.unlockedSuperCart,5289,Ui.Get("MinecartUpgradeUnlocked"));
    }
    static void DrawStats(){
        bool combat=statsPage==1;
        var arrow=R(174,4,15,13);
        Button(combat?"<":">",174,4,15,()=>statsPage=1-statsPage);
        if(Over(arrow))Tip(combat?Ui.Get("PreviousPageCharacterStats"):Ui.Get("NextPageCombatStats"));
        int row=0;
        string hoveredDetail=null;
        void Changed(float value,float basic,string label,string format,DamageClass damage=null){
            string shown=value.ToString(format);
            if(shown==basic.ToString(format))return;
            var rect=R(8,5+row*11,158,11);
            Label(shown+"  "+Ui.Get(label),8,5+row++*11);
            if(Over(rect)){
                var keys=Main.keyState;
                bool expanded=keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift) || keys.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightShift);
                tipAnchor=new Point(Main.mouseX,Main.mouseY);
                hoveredDetail=StatSources.Describe(label,format,basic,value,damage,expanded);
            }
        }
        if(!combat){
            Changed(P.statLifeMax2,100,"MaxLife","0");
            Changed(P.statManaMax2,20,"MaxMana","0");
            Changed(P.statDefense,0,"Defense","0");
            Changed(P.endurance,0,"DamageReduction","0.#%");
            Changed(P.moveSpeed,1,"MovementSpeed","0.#%");
            Changed(P.maxMinions,1,"MinionSlots","0");
            Changed(P.luck,0,"Luck","0.##");
            DrawPermanent();
        }else{
            Changed(P.GetTotalAttackSpeed(DamageClass.Melee),1,"MeleeSpeed","0.#%");
            foreach(var entry in new[]{(DamageClass.Melee,"Melee"),(DamageClass.Ranged,"Ranged"),
                (DamageClass.Magic,"Magic"),(DamageClass.Summon,"Summon")}){
                Changed(P.GetTotalDamage(entry.Item1).ApplyTo(100)/100f,1,entry.Item2+"Damage","0.#%",entry.Item1);
                if(entry.Item1!=DamageClass.Summon)
                    Changed(P.GetTotalCritChance(entry.Item1)/100f,.04f,entry.Item2+"Crit","0.#%");
            }
        }
        if(row==0)Label(combat?Ui.Get("NoChangesToCombatStats"):Ui.Get("NoChangesToCharacterStats"),8,5);
        if(useJeiTip)statTipForJei=hoveredDetail;
        else if(hoveredDetail!=null)DrawStatTooltip(hoveredDetail);
    }
    static readonly System.Text.RegularExpressions.Regex negativeNumbers=new(@"-\d+(?:[.,]\d+)?%?");
    static void DrawStatTooltip(string detail){
        var lines=detail.Split('\n');
        var font=Terraria.GameContent.FontAssets.MouseText.Value;
        float size=Math.Min(1.1f,Scale*.45f);
        float unit=Math.Min(Main.screenWidth/640f,Main.screenHeight/320f)*Math.Clamp(Main.UIScale,.8f,1.3f);
        int edge=Math.Max(1,(int)MathF.Round(unit)),shadow=2*edge;
        int padX=Math.Max(4,(int)MathF.Round(5*unit)),padY=Math.Max(3,(int)MathF.Round(2.5f*unit));
        float widest=Math.Max(1,lines.Max(line=>font.MeasureString(line).X));
        size=Math.Min(size,(Main.screenWidth-2*padX-shadow-4)/widest);
        int dy=(int)Math.Ceiling(font.MeasureString(Ui.Get("Speed")).Y*size*.87f);
        int maxLines=Math.Max(2,(Main.screenHeight-shadow-4-2*padY)/Math.Max(1,dy));
        if(lines.Length>maxLines){Array.Resize(ref lines,maxLines);lines[^1]="…";}
        int width=(int)Math.Ceiling(widest*size)+padX*2,height=dy*lines.Length+padY*2;
        int xBox=Math.Clamp(Main.mouseX+14,2,Math.Max(2,Main.screenWidth-width-shadow-2));
        int yBox=Main.mouseY+height+shadow+20>=Main.screenHeight?Math.Max(2,Main.mouseY-height-shadow-8):Main.mouseY+18;
        var box=new Rectangle(xBox,yBox,width,height);
        Fill(new Rectangle(xBox+shadow,yBox+shadow,width,height),Color.Black*.55f);
        Fill(box,new Color(166,159,180));
        Fill(new Rectangle(xBox+edge,yBox+edge,width-2*edge,height-2*edge),new Color(24,21,32,250));
        for(int i=0;i<lines.Length;i++){
            string line=lines[i];
            float x=box.X+padX, y=box.Y+padY+i*dy;
            if(i==0){
                Txt(line,new Vector2(box.Center.X-font.MeasureString(line).X*size/2,y),size,Color.Gold);
                continue;
            }
            int split=line.IndexOf(": ",StringComparison.Ordinal);
            bool label=split>=0;
            if(!label)split=line.IndexOf(" (",StringComparison.Ordinal);
            string part=split<0?line:line.Substring(0,split+(label?2:0));
            var color=label?new Color(119,130,255):line==StatsHint?StatsHintColor:Color.LightGreen;
            void Values(string text,float start,Color normal){
                int offset=0;
                foreach(System.Text.RegularExpressions.Match m in negativeNumbers.Matches(text)){
                    var prefix=text.Substring(offset,m.Index-offset);
                    Txt(prefix,new Vector2(start,y),size,normal);
                    start+=font.MeasureString(prefix).X*size;
                    Txt(m.Value,new Vector2(start,y),size,new Color(255,88,88));
                    start+=font.MeasureString(m.Value).X*size;
                    offset=m.Index+m.Length;
                }
                Txt(text.Substring(offset),new Vector2(start,y),size,normal);
            }
            Values(part,x,color);
            if(split>=0){
                float start=x+font.MeasureString(part).X*size;
                if(label)Values(line.Substring(part.Length),start,Color.LightGreen);
                else Txt(line.Substring(part.Length),new Vector2(start,y),size,new Color(153,153,153));
            }
        }
    }
}
