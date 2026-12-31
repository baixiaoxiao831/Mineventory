using System;
using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace Mineventory;

public sealed class StatBuffObserver : GlobalBuff {
    public override void Update(int type,Player player,ref int buffIndex){
        if(player==Main.LocalPlayer && StatSources.Tracking)
            player.GetModPlayer<StatSources>().Observe(Lang.GetBuffName(type));
    }
}

public sealed class StatSources : ModPlayer {
    // Auto Pause can freeze player updates before the stats page is opened.
    internal static bool Tracking => InventoryScreen.StatsVisible || (Main.autoPause && Main.netMode==NetmodeID.SinglePlayer && !Main.gameMenu);
    enum Stage { Add, Rate, Factor, Penalty, Flat }
    readonly Dictionary<(string Label,Stage Stage,string Name),(float Value,int Count)> changes=new();
    static readonly (string Label,Func<Player,float> Read,Stage Stage)[] stats={
        ("MaxLife",p=>p.statLifeMax2,Stage.Add),("MaxMana",p=>p.statManaMax2,Stage.Add),
        ("DamageReduction",p=>100*p.endurance,Stage.Add),("MinionSlots",p=>p.maxMinions,Stage.Add),
        ("MovementSpeed",p=>100*p.moveSpeed,Stage.Rate),
        ("MeleeSpeed",p=>100*p.GetTotalAttackSpeed(DamageClass.Melee),Stage.Rate),
        ("MeleeCrit",p=>p.GetTotalCritChance(DamageClass.Melee),Stage.Add),
        ("RangedCrit",p=>p.GetTotalCritChance(DamageClass.Ranged),Stage.Add),
        ("MagicCrit",p=>p.GetTotalCritChance(DamageClass.Magic),Stage.Add),
        ("Defense",p=>p.statDefense.Positive,Stage.Add),("Defense",p=>-p.statDefense.Negative,Stage.Penalty),
        ("Defense",p=>100*p.statDefense.AdditiveBonus.Value,Stage.Rate),
        ("Defense",p=>p.statDefense.FinalMultiplier.Value,Stage.Factor)
    };
    static readonly string[] damageNames={"MeleeDamage","RangedDamage","MagicDamage","SummonDamage"};
    readonly float[] previous=new float[stats.Length];
    readonly StatModifier[] damageBefore=new StatModifier[4];
    bool started;
    string stone;
    public override void ResetEffects(){changes.Clear();started=false;stone=null;}
    void Record(string label,Stage stage,string name,float value){
        bool factor=stage==Stage.Factor;
        if(Math.Abs(value-(factor?1:0))<.00001f)return;
        var key=(label,stage,name);
        if(changes.TryGetValue(key,out var old))
            changes[key]=(factor?old.Value*value:old.Value+value,old.Count+1);
        else changes[key]=(value,1);
    }
    internal void Observe(string name){
        if(!started)return;
        for(int i=0;i<stats.Length;i++){
            var s=stats[i];float now=s.Read(Player),old=previous[i];previous[i]=now;
            if(name==null || now==old)continue;
            if(s.Stage==Stage.Factor && old==0)continue;
            Record(s.Label,s.Stage,name,s.Stage==Stage.Factor?now/old:now-old);
        }
        for(int i=0;i<4;i++){
            var now=Player.GetTotalDamage(i switch{0=>DamageClass.Melee,1=>DamageClass.Ranged,2=>DamageClass.Magic,_=>DamageClass.Summon});
            var old=damageBefore[i];damageBefore[i]=now;
            if(name==null)continue;
            string label=damageNames[i];
            Record(label,Stage.Add,name,now.Base-old.Base);
            Record(label,Stage.Rate,name,(now.Additive-old.Additive)*100);
            if(old.Multiplicative!=0)Record(label,Stage.Factor,name,now.Multiplicative/old.Multiplicative);
            Record(label,Stage.Flat,name,now.Flat-old.Flat);
        }
    }
    public override void PreUpdateBuffs(){
        if(Player!=Main.LocalPlayer || !Tracking)return;
        started=true;Observe(null);
        Record("MaxLife",Stage.Add,Ui.Get("ModdedBaseLife"),Player.statLifeMax-100-20*Player.ConsumedLifeCrystals-5*Player.ConsumedLifeFruit);
        Record("MaxMana",Stage.Add,Ui.Get("ModdedBaseMana"),Player.statManaMax-20-20*Player.ConsumedManaCrystals);
    }
    public override void PostUpdateBuffs()=>Observe(Ui.Get("BuffEffects"));
    public override void PostUpdateEquips()=>Observe(Ui.Get("EquipmentEffects"));
    public override void Load(){
        On_Player.GrantArmorBenefits+=Armor;
        On_Player.GrantPrefixBenefits+=Prefix;
        On_Player.ApplyEquipFunctional+=Accessory;
        On_Player.UpdateArmorSets+=SetBonus;
        On_Player.UpdatePermanentBoosters+=Permanent;
        On_Player.UpdateEquips+=Equips;
    }
    static StatSources Tracker(Player p)=>p==Main.LocalPlayer && Tracking?p.GetModPlayer<StatSources>():null;
    static void Armor(On_Player.orig_GrantArmorBenefits orig,Player p,Item item){
        var data=Tracker(p);
        if(data==null || item.IsAir){orig(p,item);return;}
        data.Observe(Ui.Get("InventoryEffects"));orig(p,item);data.Observe(item.Name);
    }
    static void Prefix(On_Player.orig_GrantPrefixBenefits orig,Player p,Item item){
        var data=Tracker(p);
        if(data==null || item.prefix==0){orig(p,item);return;}
        data.Observe(Ui.Get("InventoryEffects"));orig(p,item);
        data.Observe(item.prefix<Lang.prefix.Length?Lang.prefix[item.prefix].Value:PrefixLoader.GetPrefix(item.prefix)?.DisplayName.Value ?? item.AffixName());
    }
    static void Accessory(On_Player.orig_ApplyEquipFunctional orig,Player p,Item item,bool hide){
        var data=Tracker(p);
        if(data==null || item.IsAir){orig(p,item,hide);return;}
        data.Observe(Ui.Get("InventoryEffects"));
        bool active=p.skyStoneEffects;
        orig(p,item,hide);
        if(!active && p.skyStoneEffects)data.stone=item.Name;
        data.Observe(item.Name);
    }
    static void Equips(On_Player.orig_UpdateEquips orig,Player p,int who){
        var data=Tracker(p);data?.Observe(Ui.Get("BuffEffects"));orig(p,who);
        if(data==null)return;
        data.Observe(Ui.Get("EquipmentSynergy"));
        // Celestial accessories set one shared flag. Their bonuses are applied once after all slots.
        if(data.stone!=null && p.skyStoneEffects){
            void Split(string label,Stage stage,float amount){
                var key=(label,stage,Ui.Get("EquipmentSynergy"));
                if(!data.changes.TryGetValue(key,out var total))return;
                data.changes.Remove(key);
                data.Record(label,stage,data.stone,amount);
                data.Record(label,stage,Ui.Get("EquipmentSynergy"),total.Value-amount);
            }
            Split("Defense",Stage.Add,4);
            Split("MeleeSpeed",Stage.Rate,10);
            foreach(string label in damageNames)Split(label,Stage.Rate,10);
            foreach(string label in new[]{"MeleeCrit","RangedCrit","MagicCrit"})Split(label,Stage.Add,2);
        }
    }
    static void Permanent(On_Player.orig_UpdatePermanentBoosters orig,Player p){
        var data=Tracker(p);data?.Observe(Ui.Get("EquipmentEffects"));orig(p);
        data?.Observe(Lang.GetItemNameValue(5338)+Ui.Get("Permanent"));
    }
    static void SetBonus(On_Player.orig_UpdateArmorSets orig,Player p,int who){
        var data=Tracker(p);data?.Observe(Ui.Get("EquipmentEffects"));orig(p,who);
        data?.Observe(p.armor[0].IsAir || p.armor[1].IsAir || p.armor[2].IsAir?Ui.Get("SetBonus"):p.armor[0].Name+Ui.Get("SetSuffix"));
    }
    static Func<Player,float> LuckReader(string method)=>typeof(Player).GetMethod(method,
        System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Instance,
        null,Type.EmptyTypes,null)?.CreateDelegate<Func<Player,float>>();
    static readonly Func<Player,float> coin=LuckReader("CalculateCoinLuck"),ladybug=LuckReader("GetLadyBugLuck");
    static string Signed(float v)=>v.ToString("+0.###;-0.###;+0");
    static string Factor(float v)=>"×"+v.ToString("0.#####");
    internal static string Describe(string label,string format,float basic,float value,DamageClass damage,bool showSources){
        var p=Main.LocalPlayer;
        var data=p.GetModPlayer<StatSources>();
        bool defense=label=="Defense", speed=label=="MovementSpeed", rate=speed || label=="MeleeSpeed";
        var d=p.statDefense;
        var m=damage==null?StatModifier.Default:p.GetTotalDamage(damage);
        bool percent=format.Contains('%');
        string unit=percent?"%":"";
        float scale=percent?100:1;
        float factor=defense?d.FinalMultiplier.Value:m.Multiplicative;
        var slows=new List<(string,float)>();
        void Slow(bool active,string name,float amount){
            if(!active)return;
            slows.Add((name,amount));factor*=amount;
        }
        if(speed){
            Slow(p.slowOgreSpit,Ui.Get("OgreSpit"),1f/3);
            Slow(p.dazed,Ui.Get("Dazed"),1f/3);
            Slow(p.slow,Ui.Get("Slow"),.5f);
            Slow(p.chilled,Ui.Get("Chilled"),.75f);
            Slow(p.shieldRaised,Ui.Get("RaisedShield"),1f/3);
        }
        float add=defense?d.Positive:damage!=null?m.Base:rate?0:(value-basic)*scale;
        float bonus=defense?d.AdditiveBonus.Value:rate?value/factor-1:m.Additive-1;
        var lines=new List<string>{Ui.Get(label),Ui.Get("BaseValue")+basic.ToString(format)};
        void Section(Stage stage,string title,float total,string suffix){
            bool multi=stage==Stage.Factor;
            string Show(float n)=>multi?Factor(n):Signed(n)+suffix;
            lines.Add(title+": "+Show(total));
            if(!showSources)return;
            float covered=multi?1:0;
            void Source(float amount,string name,int count=1){
                if(count<=0 || Math.Abs(amount-(multi?1:0))<(multi ? .000005f : .0005f))return;
                covered=multi?covered*amount:covered+amount;
                lines.Add(Show(amount)+" ("+name+(count>1?" ×"+count:"")+")");
            }
            void Permanent(int id,float each,int count=1)=>Source(each*count,Lang.GetItemNameValue(id)+Ui.Get("Permanent"),count);
            if(stage==Stage.Add){
                if(label=="MaxLife"){
                    Permanent(29,20,p.ConsumedLifeCrystals);
                    Permanent(1291,5,p.ConsumedLifeFruit);
                }
                if(label=="MaxMana")Permanent(109,20,p.ConsumedManaCrystals);
                if(defense && p.shieldRaised)Source(20,Ui.Get("RaisedShield"));
                if(label=="Luck"){
                    if(p.usedGalaxyPearl)Permanent(5340,.03f);
                    Source(.2f*p.torchLuck,Ui.Get("TorchLuck"));
                    Source(.1f*p.luckPotion,Ui.Get("LuckPotion"));
                    Source(.2f*(ladybug?.Invoke(p)??0),Ui.Get("Ladybug"));
                    Source(coin?.Invoke(p)??0,Ui.Get("CoinLuck"));
                    if(Terraria.GameContent.Events.LanternNight.LanternsUp)Source(.3f,Ui.Get("LanternNight"));
                    if(p.HasGardenGnomeNearby)Source(.2f,Ui.Get("GardenGnome"));
                    float equip=p.equipmentBasedLuckBonus;
                    if(p.hasLuck_LuckyCoin){Source(.05f,Ui.Get("LuckyCoin"));equip-=.05f;}
                    if(p.hasLuck_LuckyHorseshoe){Source(.05f,Ui.Get("LuckyHorseshoe"));equip-=.05f;}
                    Source(equip,Ui.Get("OtherEquipment"));
                }
            }
            if(multi){
                foreach(var (name,amount) in slows)Source(amount,name);
                if(defense && p.brokenArmor)Source(.5f,Lang.GetBuffName(BuffID.BrokenArmor));
                if(defense && p.witheredArmor)Source(.5f,Lang.GetBuffName(BuffID.WitheredArmor));
                if(damage!=null && p.witheredWeapon)Source(.5f,Lang.GetBuffName(BuffID.WitheredWeapon));
                if(damage==DamageClass.Magic && p.manaSick)Source(1-p.manaSickReduction,Lang.GetBuffName(BuffID.ManaSickness));
            }
            foreach(var (key,entry) in data.changes){
                if(key.Label!=label || key.Stage!=stage)continue;
                Source(entry.Value,key.Name,entry.Count);
            }
            float diff=multi?(covered==0?1:total/covered):total-covered;
            if(Math.Abs(diff-(multi?1:0))>(multi ? .000005f : .0005f))
                Source(diff,Ui.Get("UnknownSource"));
        }
        Section(Stage.Add,Ui.Get("AdditiveBonuses"),add,unit);
        Section(Stage.Rate,Ui.Get("PercentageBonuses"),bonus*100,"%");
        string expr="("+basic.ToString(format)+Signed(add)+unit+")×(1"+Signed(bonus*100)+"%)";
        if(defense && d.Negative!=0){
            Section(Stage.Penalty,Ui.Get("DefensePenalty"),-d.Negative,"");
            expr="("+expr+"-"+d.Negative+")";
        }
        Section(Stage.Factor,Ui.Get("IndependentMultipliers"),factor,"");
        expr+=Factor(factor);
        if(damage!=null && m.Flat!=0){
            Section(Stage.Flat,Ui.Get("FlatBonus"),m.Flat,unit);
            expr+=Signed(m.Flat)+unit;
        }
        if(defense && (d.Negative!=0 || bonus!=0 || factor!=1))expr=Ui.Get("RoundAndClampToZeroOrAbove")+expr+")";
        lines.Add(expr+"="+value.ToString(format));
        if(!showSources)lines.Add(InventoryScreen.StatsHint);
        return string.Join("\n",lines);
    }
}
