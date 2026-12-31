using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;

namespace Mineventory;

public sealed partial class InventoryScreen {
    // JEI owns filtering, pagination, hit testing and the actual recipe transfer.
    // Swap in a stable partition only while it renders the right inventory grid.
    static class RecipeSidebar {
        const BindingFlags Flags=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
        static FieldInfo catalog, clicked, leftClick, catalogHovered;
        static Func<bool> cheating, storage;
        static Func<int,bool,bool> select;
        static readonly Dictionary<int,int> recipes=new();
        static int[] source, ordered, snapshot=Array.Empty<int>();
        static int count=-1;
        static bool drawing;
        delegate void Side(float x,float width,float height,bool left,int wheel,float top);
        delegate void SideHook(Side orig,float x,float width,float height,bool left,int wheel,float top);

        internal static void Register(Mod jei){
            var ui=jei.Code.GetType("JustEnoughItemsTerraria.BrowserUI");
            var overview=jei.Code.GetType("JustEnoughItemsTerraria.InventoryOverview");
            if(ui==null || overview==null)return;
            var side=ui.GetMethod("DrawSide",Flags,null,new[]{typeof(float),typeof(float),typeof(float),typeof(bool),typeof(int),typeof(float)},null);
            var image=ui.GetMethod("ItemImage",Flags,null,new[]{typeof(int),typeof(Rectangle)},null);
            var transfer=overview.GetMethod("SelectRecipe",Flags,null,new[]{typeof(int),typeof(bool)},null);
            catalog=ui.GetField("catalog",Flags);
            clicked=ui.GetField("clicked",Flags);
            leftClick=ui.GetField("leftClick",Flags);
            catalogHovered=ui.GetField("catalogHovered",Flags);
            cheating=ui.GetProperty("CheatActive",Flags)?.GetMethod?.CreateDelegate<Func<bool>>();
            storage=ui.GetProperty("AtMagicStorage",Flags)?.GetMethod?.CreateDelegate<Func<bool>>();
            if(side?.ReturnType!=typeof(void) || image?.ReturnType!=typeof(void) || transfer?.ReturnType!=typeof(bool)
                || catalog?.FieldType!=typeof(int[]) || clicked?.FieldType!=typeof(Action)
                || leftClick?.FieldType!=typeof(bool) || catalogHovered?.FieldType!=typeof(bool)
                || cheating==null || storage==null || !SidebarInput.CanReadItem){
                jei.Logger.Warn("Mineventory: JEI sidebar layout unsupported. Keeping normal recipe lookup.");
                return;
            }
            select=transfer.CreateDelegate<Func<int,bool,bool>>();
            MonoModHooks.Add(image,(Action<Action<int,Rectangle>,int,Rectangle>)DrawItem);
            MonoModHooks.Add(side,(SideHook)DrawSide);
        }
        internal static void Reset(){
            count=-1;source=ordered=null;recipes.Clear();drawing=false;
        }
        static void Refresh(int[] items){
            var current=Main.availableRecipe.AsSpan(0,Main.numAvailableRecipes);
            if(count!=current.Length || !current.SequenceEqual(snapshot.AsSpan(0,count))){
                count=current.Length;
                if(snapshot.Length<count)Array.Resize(ref snapshot,Math.Max(count,snapshot.Length*2));
                current.CopyTo(snapshot);
                recipes.Clear();
                foreach(int index in current){
                    var item=Main.recipe[index]?.createItem;
                    if(item!=null && !item.IsAir)recipes.TryAdd(item.type,index);
                }
            }else if(source==items)return;
            source=items;
            if(ordered?.Length!=items.Length)ordered=new int[items.Length];
            int first=0,last=items.Length;
            for(int i=0;i<items.Length;i++){
                if(recipes.ContainsKey(items[i]))ordered[first++]=items[i];
                else ordered[--last]=items[i];
            }
            Array.Reverse(ordered,last,items.Length-last);
        }
        static void DrawSide(Side orig,float x,float width,float height,bool left,int wheel,float top){
            if(left || !SidebarActive || StorageOpen || storage() || cheating() || catalog.GetValue(null) is not int[] items){
                orig(x,width,height,left,wheel,top);return;
            }
            Refresh(items);
            catalog.SetValue(null,ordered);
            drawing=true;
            try{
                orig(x,width,height,left,wheel,top);
                if((bool)leftClick.GetValue(null) && (bool)catalogHovered.GetValue(null)
                    && clicked.GetValue(null) is Action && recipes.TryGetValue(SidebarInput.HoveredItem,out int index)){
                    clicked.SetValue(null,(Action)(()=>{
                        if(SidebarActive && !StorageOpen && Main.mouseItem.IsAir && select(index,true))
                            Terraria.Audio.SoundEngine.PlaySound(Terraria.ID.SoundID.MenuTick);
                    }));
                }
            }finally{
                drawing=false;
                if(ReferenceEquals(catalog.GetValue(null),ordered))catalog.SetValue(null,items);
            }
        }
        static void DrawItem(Action<int,Rectangle> orig,int id,Rectangle area){
            orig(id,area);
            if(!drawing || !recipes.ContainsKey(id))return;
            int size=Math.Min(area.Width,area.Height);
            if(size<8)return;
            int stroke=Math.Max(1,(size+8)/16), arm=stroke*2, edge=Math.Max(1,stroke/2);
            int x=area.Right-5*stroke-edge,y=area.Bottom-5*stroke-edge;
            var horizontal=new Rectangle(x,y+arm,stroke*5,stroke);
            var vertical=new Rectangle(x+arm,y,stroke,stroke*5);
            var border=new Color(19,43,27);
            var green=new Color(130,255,104);
            void Border(Rectangle r){
                var outline=r;outline.Inflate(edge,edge);Fill(outline,border);
            }
            Border(horizontal);Border(vertical);Fill(horizontal,green);Fill(vertical,green);
        }
    }
}

