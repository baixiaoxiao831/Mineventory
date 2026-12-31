using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;
using Terraria.UI;

namespace Mineventory;

public sealed class TrashPosition : ModPlayer {
    internal Point Position=new(163,176);
    public override void SaveData(TagCompound tag){
        tag["trashX"]=Position.X;
        tag["trashY"]=Position.Y;
    }
    public override void LoadData(TagCompound tag){
        if(tag.ContainsKey("trashX") && tag.ContainsKey("trashY"))
            Position=new Point(tag.GetInt("trashX"),tag.GetInt("trashY"));
    }
}

public sealed partial class InventoryScreen {
    const int trashWidth=31,trashHeight=25;
    static bool draggingTrash;
    static Point dragOffset;
    static Point MouseOnBag(){
        var origin=R(0,0,1,1);
        return new Point((int)Math.Round((Main.mouseX-origin.X)/Scale),
                         (int)Math.Round((Main.mouseY-origin.Y)/Scale));
    }
    static Point KeepTrashOnScreen(Point point){
        var origin=R(0,0,1,1);
        point.X=Math.Clamp(point.X,(int)Math.Ceiling(-origin.X/Scale),(int)Math.Floor((Main.screenWidth-origin.X)/Scale)-trashWidth);
        point.Y=Math.Clamp(point.Y,(int)Math.Ceiling(-origin.Y/Scale),(int)Math.Floor((Main.screenHeight-origin.Y)/Scale)-trashHeight);
        return point;
    }
    static Point DockTrash(Point p){
        int best=int.MaxValue;
        Point result=p;
        bool overlaps=p.X<194 && p.X+trashWidth>0 && p.Y<179 && p.Y+trashHeight>0;
        void TryEdge(Point candidate){
            int dx=p.X-candidate.X,dy=p.Y-candidate.Y;
            int distance=dx*dx+dy*dy;
            if(distance<best && (overlaps || distance<=12*12)){best=distance;result=candidate;}
        }
        int x=Math.Clamp(p.X,0,194-trashWidth), y=Math.Clamp(p.Y,0,179-trashHeight);
        TryEdge(new Point(x,176));
        TryEdge(new Point(191,y));
        TryEdge(new Point(3-trashWidth,y));
        TryEdge(new Point(Math.Max(98,x),3-trashHeight));
        return result;
    }
    static void MoveTrash(){
        var layout=P.GetModPlayer<TrashPosition>();
        var next=KeepTrashOnScreen(MouseOnBag()-dragOffset);
        layout.Position=KeepTrashOnScreen(DockTrash(next));
        P.mouseInterface=true;
        if(Main.mouseLeft)Main.mouseLeftRelease=false;
        else draggingTrash=false;
    }
    static Point TrashPoint()=>KeepTrashOnScreen(P.GetModPlayer<TrashPosition>().Position);
    // Pixels available from each screen edge to the nearest occupied inventory edge.
    static (int Left,int Right) InventoryMargins(){
        var bag=R(0,0,194,179);
        int left=bag.Left-Px(AccessorySpace),right=bag.Right;
        if(page==0 && !skinMenu && !StorageOpen){
            var pos=TrashPoint();
            var trash=R(pos.X,pos.Y,trashWidth,trashHeight);
            left=Math.Min(left,trash.Left);
            right=Math.Max(right,trash.Right);
        }
        return (Math.Max(0,left),Math.Max(0,Main.screenWidth-right));
    }
    static int TrashSidebarSpace(){
        if(page!=0 || skinMenu)return 0;
        int x=TrashPoint().X;
        return Math.Max(0,Math.Max(-x,x+trashWidth-194));
    }
    static bool IsDocked(Point p)=>
        (p.Y==176 || p.Y==3-trashHeight) && p.X>=0 && p.X<=163 ||
        (p.X==191 || p.X==3-trashWidth) && p.Y>=0 && p.Y<=154;

    static int cachedPage=-1;
    static Point? cachedDock;
    static readonly List<(Rectangle area,Color color)> dockBands=new();
    static void DrawBagOutline(Point? dock){
        if(cachedDock!=dock || cachedPage!=page){
            cachedDock=dock;cachedPage=page;
            dockBands.Clear();
            var bag=new Rectangle(0,0,194,179);
            var activeTab=new Rectangle(page*24,-TabHeight,23,TabHeight+3);
            var bounds=Rectangle.Union(bag,activeTab);
            var extension=Rectangle.Empty;
            if(dock is Point pos){
                extension=new Rectangle(pos.X,pos.Y,trashWidth,trashHeight);
                bounds=Rectangle.Union(bounds,extension);
            }
            bool Raw(int x,int y)=>bag.Contains(x,y) || activeTab.Contains(x,y) || extension.Contains(x,y);
            bool Inside(int x,int y)=>Raw(x,y) &&
                (Raw(x-1,y) && Raw(x+1,y) || Raw(x,y-1) && Raw(x,y+1));
            Color Pixel(int x,int y){
                if(!Inside(x,y))return Color.Transparent;
                if(!Inside(x-1,y) || !Inside(x+1,y) || !Inside(x,y-1) || !Inside(x,y+1))return Color.Black;
                if(!Inside(x+2,y) || !Inside(x,y+2) || !Inside(x+3,y) || !Inside(x,y+3))return dark;
                if(!Inside(x-2,y) || !Inside(x,y-2) || !Inside(x-3,y) || !Inside(x,y-3))return Color.White;
                return gray;
            }
            var previous=new Dictionary<(int,int,Color),int>();
            var current=new Dictionary<(int,int,Color),int>();
            for(int y=bounds.Top;y<bounds.Bottom;y++){
                current.Clear();
                for(int x=bounds.Left;x<bounds.Right;){
                    int start=x++;
                    Color color=Pixel(start,y);
                    while(x<bounds.Right && Pixel(x,y)==color)x++;
                    if(color==Color.Transparent)continue;
                    var key=(start,x-start,color);
                    if(previous.TryGetValue(key,out int index)){
                        var area=dockBands[index].area;area.Height++;
                        dockBands[index]=(area,color);
                    }else{
                        index=dockBands.Count;
                        dockBands.Add((new Rectangle(start,y,x-start,1),color));
                    }
                    current[key]=index;
                }
                (current,previous)=(previous,current);
            }
        }
        foreach(var (area,color) in dockBands)Fill(R(area.X,area.Y,area.Width,area.Height),color);
    }
    static void DrawTrash(){
        var layout=P.GetModPlayer<TrashPosition>();
        var position=KeepTrashOnScreen(layout.Position);
        int x=position.X,y=position.Y;
        var tab=R(x,y,trashWidth,trashHeight);
        if(!IsDocked(position)){
            Fill(tab,Color.Black);
            var inner=tab;inner.Inflate(-Math.Max(1,Px(1)),-Math.Max(1,Px(1)));
            Bevel(inner,true);
        }
        var slot=R(x+6,y+3,18,18);
        if(Over(tab))P.mouseInterface=true;
        if(Over(tab) && !Over(slot) && !draggingTrash){
            Tip(Ui.Get("DragTheBorderToMoveTheTrashSlot"));
            if(Main.mouseItem.IsAir && Click(tab)){
                dragOffset=MouseOnBag()-position;
                draggingTrash=true;
            }
        }
        Bevel(slot,false);
        if(Over(slot) && !draggingTrash){
            Fill(slot,new Color(255,255,255,70));
            float previous=Main.inventoryScale;
            try{
                Main.inventoryScale=slot.Width/52f;
                ItemSlot.Handle(ref P.trashItem,ItemSlot.Context.TrashItem);
            }finally{Main.inventoryScale=previous;}
        }
        if(!P.trashItem.IsAir){Icon(P.trashItem,slot,ItemSlot.Context.TrashItem);return;}
        var ink=new Color(42,46,47);
        Fill(R(x+13,y+6,4,1),ink);
        Fill(R(x+10,y+7,10,1),ink);
        Fill(R(x+11,y+9,1,9),ink);
        Fill(R(x+18,y+9,1,9),ink);
        Fill(R(x+12,y+17,6,1),ink);
        Fill(R(x+14,y+9,1,8),ink);
        Fill(R(x+16,y+9,1,8),ink);
    }
}
