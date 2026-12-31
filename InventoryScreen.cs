using ReLogic.Graphics;
using Microsoft.Xna.Framework.Input;
using System;
using System.Collections.Generic;
using System.Reflection;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.DataStructures;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.GameInput;
using Terraria.ModLoader;
using Terraria.UI;

namespace Mineventory;

public sealed partial class InventoryScreen : ModSystem
{
    static int page, toolPage;
    static bool native;
    ModKeybind switchInventory;
    public override void Load(){
        switchInventory=KeybindLoader.RegisterKeybind(Mod,"SwitchInventory","P");
        On_GameInterfaceLayer.Draw+=DrawLayer;
    }
    // Magic Storage routes local and remote access through the same UserInterface.
    // Read its active state directly so the handoff works even when JEI is absent.
    static FieldInfo storageInterface;
    static bool MagicStorageOpen => Main.playerInventory && storageInterface!=null &&
        storageInterface.GetValue(null) is UserInterface { CurrentState: not null };
    static bool ownsInventory;
    static bool DrawLayer(On_GameInterfaceLayer.orig_Draw original,GameInterfaceLayer layer){
        if(Main.gameMenu || Main.ingameOptionsWindow || Main.mapFullscreen || Main.inFancyUI)return original(layer);
        string name=layer.Name;
        if(P.dead || P.ghost){
            if(name is "Vanilla: Settings Button" or "Vanilla: Inventory" or "Vanilla: Hotbar" or "Vanilla: Resource Bars" or
                "Vanilla: Info Accessories Bar" or "Vanilla: Builder Accessories Bar" or "Vanilla: Radial Hotbars")return true;
        }
        if(!ownsInventory || !Main.playerInventory){
            if(!native && !Main.playerInventory && !name.StartsWith("Vanilla:",StringComparison.Ordinal)){
                var suffix=name.AsSpan(name.IndexOf(':')+1).Trim();
                if(suffix is "Minion Counter" or "Player Stats" or "Popup Panel" or "Item Search")return true;
            }
            return original(layer);
        }
        if(name=="Vanilla: Town NPC House Banners"){
            if(page!=3)return true;
            int saved=Main.EquipPage;
            try{Main.EquipPage=1;return original(layer);}
            finally{Main.EquipPage=saved;}
        }
        if(FargoDifficulty.IsMenu(name))return original(layer);
        if(FargoDifficulty.Matches(name))return HideFargoButton || original(layer);
        if(CalamityDifficulty.Matches(name))return StorageOpen || AimingHouse || (!showCalamity && !AlwaysShow) || original(layer);
        // Housing results arrive in chat after the world click can clear the cursor.
        if(name=="Vanilla: Player Chat")return page!=3 || StorageOpen || original(layer);
        // Allow only the inventory owners, core input and the world targeting overlays.
        bool keep=name is "Vanilla: Inventory" or "Vanilla: Cursor" or "Vanilla: Mouse Text" or
            "Vanilla: Mouse Item / NPC Head" or "Adaptive Recipe Browser: Query" or
            "Vanilla: Ingame Options" or "Vanilla: Fancy UI" or "Vanilla: Hide UI Toggle" or "Vanilla: Capture Manager Check" ||
            name.StartsWith("Vanilla: Interface Logic ",StringComparison.Ordinal) ||

            (!AimingHouse && !ModContent.GetInstance<InventoryConfig>().HideImproveTrash && name.EndsWith(": Inventory Trash",StringComparison.Ordinal));
        return !keep || original(layer);
    }
    static Func<bool> foreignWindow;
    static bool jeiLoaded,hasRecipeTransfer;
    static readonly Func<List<BuilderToggle>> builderList = typeof(BuilderToggleLoader)
        .GetMethod("ActiveBuilderTogglesList", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
        ?.CreateDelegate<Func<List<BuilderToggle>>>();
    static Player P => Main.LocalPlayer;
    static bool Normal => !Main.gameMenu && !Main.mapFullscreen && !Main.ingameOptionsWindow &&
        !P.dead && !P.ghost && !PlayerInput.UsingGamepad && !Main.drawingPlayerChat;
    internal static bool Active => Normal && Main.playerInventory && !native && !MagicStorageOpen &&
        CanShowStorage() && P.talkNPC < 0 && Main.npcShop == 0 && !P.tileEntityAnchor.InUse &&
        !Main.InGuideCraftMenu && !Main.InReforgeMenu && !P.creativeInterface;
    static float Scale => Math.Clamp(Math.Min(Math.Min(Main.screenWidth/440f, Main.screenHeight/252f),
        2.5f * Main.UIScale), .6f, 4f);
    static int Px(float value) => (int)Math.Round(value * Scale);
    static Rectangle R(int x,int y,int w,int h) {
        int left=(Main.screenWidth-Px(194))/2, top=(Main.screenHeight-Px(179))/2;
        return new Rectangle(left+Px(x),top+Px(y),Px(x+w)-Px(x),Px(y+h)-Px(y));
    }
    internal static Rectangle Portrait => R(28,7,46,66);
    internal static string StatsHint=>Ui.Get("HoldShiftForDetails");
    static readonly Color StatsHintColor=new(170,170,170);
    static void DrawStatHint(Action<string,int,Vector2> original,string text,int pixels,Vector2 position){
        if(text!=StatsHint || statTipForJei==null || drawJeiLabel==null){
            original(text,pixels,position);
            return;
        }
        drawJeiLabel(text,new Rectangle((int)position.X,(int)position.Y,0,0),pixels,StatsHintColor,false);
    }
    public override void PostSetupContent() {
        CalamityDifficulty.Setup(); FargoDifficulty.Setup();
        InventoryFont.Load(Mod);InventoryConfig.ConfigureOptionalControls();
        if(ModLoader.TryGetMod("MagicStorage",out var storage)){
            storageInterface=storage.Code.GetType("MagicStorage.Common.Systems.MagicUI")
                ?.GetField("uiInterface",BindingFlags.Public|BindingFlags.Static);
            if(storageInterface==null)Mod.Logger.Warn("Magic Storage interface unavailable. Automatic inventory switching disabled.");
        }
        SidebarInput.FindBindings();
        FindBossBook();
        FindBuffManager();
        FindQuickHome();
        jeiLoaded=ModLoader.TryGetMod("JustEnoughItemsTerraria", out var jei);
        if(jeiLoaded && jei.Version>=new Version(0,1,91))
        {
            if(jei.Version>=new Version(0,1,96)){
                drawJeiLabel=jei.Call("InventoryLabelRenderer") as Action<string,Rectangle,int,Color,bool>;
                useJeiTip=jei.Call("RegisterInventoryStatTip",(Func<string>)(()=>statTipForJei),(Func<Point>)(()=>tipAnchor)) is true;
                // JEI defaults all unlabelled stat lines to green, including instructions.
                var drawLine=jei.Code.GetType("JustEnoughItemsTerraria.BrowserUI")?.GetMethod("DrawStatLine",
                    BindingFlags.Static|BindingFlags.NonPublic,null,new[]{typeof(string),typeof(int),typeof(Vector2)},null);
                if(useJeiTip && drawJeiLabel!=null && drawLine?.ReturnType==typeof(void))
                    MonoModHooks.Add(drawLine,(Action<Action<string,int,Vector2>,string,int,Vector2>)DrawStatHint);
            }
            Func<int> width=()=>Active && !AimingHouse ? Px(194+2*Math.Max(TrashSidebarSpace(),AccessorySpace)) : 0;
            foreignWindow=(jei.Version>=new Version(0,1,94)
                ? jei.Call("RegisterInventorySidebars",width,(Action)(()=>{page=0;teamMenu=false;suppliesOpen=false;skinMenu=false;recipeListOpen=false;selectedRecipe=Focused();ingredientPage=0;bulkRecipe=null;}))
                : jei.Call("RegisterInventorySidebars",width)) as Func<bool>;
            hasRecipeTransfer=jei.Version>=new Version(0,1,94) && foreignWindow!=null;
            if(hasRecipeTransfer && jei.Version>=new Version(0,1,122))
                jei.Call("RegisterInventoryMargins",(Func<(int Left,int Right)>)InventoryMargins);
            if(hasRecipeTransfer)RecipeSidebar.Register(jei);
        }
    }
    public override void OnWorldUnload(){ResetDifficultyOpening();RecipeSidebar.Reset();restrictedSlots.Clear();ownsInventory=false;requestBook=false;}
    public override void Unload(){CalamityDifficulty.Unload();FargoDifficulty.Unload();storageInterface=null;InventoryFont.Unload();restrictedSlots.Clear();toggleBuffManager=null;foreignWindow=null;drawJeiLabel=null;useJeiTip=false;hasRecipeTransfer=jeiLoaded=recipeListOpen=false;}
    public override void UpdateUI(GameTime time) {
        if(!Main.playerInventory)ResetDifficultyOpening();
        if(!Active || StorageOpen || page!=3 || foreignWindow?.Invoke()==true)EndHousing();
        if(ownsHousingCursor && Main.instance.mouseNPCType<0)ownsHousingCursor=false;
        UpdateBook(time);
        if(Active)Main.recBigList=false;
        if(!Active || StorageOpen || page!=0 || skinMenu || foreignWindow?.Invoke()==true){teamMenu=false;draggingTrash=false;}
        if(!Active || StorageOpen || page!=0 || skinMenu || teamMenu || foreignWindow?.Invoke()==true){bulkRecipe=null;recipeListOpen=false;}
        if(bulkRecipe!=null)ContinueBulk();
        if(!Main.playerInventory){ suppliesOpen=false; selectedRecipe=null; ingredientPage=0; native=false; statsPage=0; vanity=false;dyeMode=false; page=0; skinMenu=false;sideOpen=false; }
        else if(Normal && !MagicStorageOpen && !Main.blockInput && switchInventory.JustPressed) native=!native;
    }
    public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers) {
        statTipForJei=null;
        ownsInventory=false;
        if(MagicStorageOpen)return;
        var resources=layers.Find(l=>l.Name=="Vanilla: Resource Bars");
        if(Main.playerInventory && resources!=null)resources.Active=false;
        if(!Main.playerInventory && !Main.gameMenu && !P.dead && !Main.mapFullscreen && resources?.Active==true)
        {
            int index=layers.IndexOf(resources);
            if(ModContent.GetInstance<InventoryConfig>().VanillaResourceBars)
                layers[index]=new LegacyGameInterfaceLayer("Vanilla: Resource Bars",()=>{Main.ResourceSetsManager.Draw();return true;},InterfaceScaleType.UI);
            else Replace(layers,"Vanilla: Resource Bars",DrawResources);
            layers.Insert(index+1,new LegacyGameInterfaceLayer("Mineventory: Buffs",DrawBuffs,InterfaceScaleType.UI));
        }
        if(!Normal || layers.Exists(l=>l.Name=="AEBeyondDimensions: Browser"))return;
        if(!Main.playerInventory) {
            if(ModContent.GetInstance<InventoryConfig>().Hotbar!=HotbarLayout.Vanilla)
                Replace(layers,"Vanilla: Hotbar",DrawHud);
            return;
        }
        if(!Active)return;
        ownsInventory=foreignWindow?.Invoke()!=true && layers.Exists(l=>l.Name=="Vanilla: Inventory" && l.Active);
        if(ownsInventory){OpenDifficultyButtons();MoveDifficultyLayers(layers);}
        Replace(layers,"Vanilla: Inventory",()=>{ if(foreignWindow?.Invoke()!=true) DrawBag(); return true; });
    }
    static void Replace(List<GameInterfaceLayer> layers,string name,GameInterfaceDrawMethod draw) {
        int i=layers.FindIndex(l=>l.Name==name);
        if(i>=0 && layers[i].Active) layers[i]=new LegacyGameInterfaceLayer(name,()=>{
            // This layer already works in screen pixels, so do not scale the coordinates twice.
            var batch=Main.spriteBatch;
            batch.End();
            batch.Begin(SpriteSortMode.Deferred,BlendState.AlphaBlend,SamplerState.PointClamp,
                DepthStencilState.None,RasterizerState.CullNone,null,Matrix.Identity);
            return draw();
        },InterfaceScaleType.None);
    }
    static void Fill(Rectangle r,Color c)=>Main.spriteBatch.Draw(TextureAssets.MagicPixel.Value,r,c);
    static readonly Color gray=new(198,198,198), dark=new(80,80,80), well=new(139,139,139);
    static bool Over(Rectangle r)=>r.Contains(Main.mouseX,Main.mouseY) && !PlayerInput.IgnoreMouseInterface;
    static bool Click(Rectangle r) {
        if(!Over(r))return false;
        P.mouseInterface=true;
        if(!Main.mouseLeft || !Main.mouseLeftRelease)return false;
        Main.mouseLeftRelease=false; return true;
    }
    static void Bevel(Rectangle r,bool raised) {
        int edge=Math.Max(1,Px(1));
        Fill(r,raised?dark:Color.White);
        Fill(new(r.X,r.Y,r.Width-edge,r.Height-edge),raised?Color.White:dark);
        Fill(new(r.X+edge,r.Y+edge,r.Width-2*edge,r.Height-2*edge),raised?gray:well);
    }
    static void Txt(string s,Vector2 pos,float scale,Color color)=>Main.spriteBatch.DrawString(FontAssets.MouseText.Value,s,pos,color,0,Vector2.Zero,scale,SpriteEffects.None,0);
    static Action<string,Rectangle,int,Color,bool> drawJeiLabel;
    static void Label(string s,int x,int y){
        var area=R(x,y,1,1);
        if(drawJeiLabel!=null)drawJeiLabel(s,area,Math.Max(9,Px(8)),new Color(62,62,62),false);
        else if(!InventoryFont.Draw(s,area,Math.Max(9,Px(8)),new Color(52,52,52)))Txt(s,area.Location.ToVector2(),Scale*.46f,new Color(62,62,62));
    }
    static void Tip(string s){ P.mouseInterface=true; Main.instance.MouseText(s); }
    static void Icon(Item item,Rectangle r,int context=0) {
        if(item==null || item.IsAir)return;
        ItemSlot.DrawItemIcon(item,context,Main.spriteBatch,r.Center.ToVector2(),r.Height/40f,32f,Color.White);
        if(item.stack>1) {
            var str=item.stack.ToString();
            if(InventoryFont.Draw(str,r,(int)Math.Round(r.Height/3f),Color.White,count:true))return;
            float sz=r.Height/55f;
            var pos=new Vector2(r.Right-2-FontAssets.MouseText.Value.MeasureString(str).X*sz,r.Bottom-22*sz);
            Utils.DrawBorderStringFourWay(Main.spriteBatch,FontAssets.MouseText.Value,str,pos.X,pos.Y,Color.White,Color.Black,Vector2.Zero,sz);
        }
    }
    static void Slot(Rectangle r,Item[] items,int index,int context,bool handleInput=true) {
        Bevel(r,false);
        if(handleInput && Over(r)){
            Fill(r,new Color(255,255,255,70));P.mouseInterface=true;
            float old=Main.inventoryScale;
            try{
                Main.inventoryScale=r.Width/52f;
                if(!StorageOpen && context==ItemSlot.Context.InventoryItem && QuickEquipGesture(items[index])){
                    ItemSlot.MouseHover(items,context,index);
                    Main.cursorOverride=-1;
                    if(Click(r))QuickEquipFromBag(items,index);
                }else ItemSlot.Handle(items,context,index);
            }
            finally{Main.inventoryScale=old;}
        }
        DrawSlotItem(items[index],r,context);
    }
    static void DrawSlotItem(Item item,Rectangle r,int context){
        bool favorite=!item.IsAir && item.favorited;
        if(favorite){
            var face=r;
            int edge=Math.Max(1,Px(1));
            face.Inflate(-edge,-edge);
            Fill(face,new Color(226,98,98));
        }
        Icon(item,r,context);
        if(favorite){
            var art=ModContent.Request<Texture2D>("Mineventory/Assets/FavoriteLock").Value;
            int pixel=Math.Max(1,(int)Math.Round(r.Width/18f));
            Main.spriteBatch.Draw(art,new Rectangle(r.Right-6*pixel-1,r.Y,6*pixel,7*pixel),Color.White);
        }
    }
    static void Button(string label,int x,int y,int width,Action action) {
        var r=R(x,y,width,12);Bevel(r,true);
        var font=FontAssets.MouseText.Value;float sz=Math.Min(Scale*.44f,(r.Width-4)/Math.Max(1,font.MeasureString(label).X));
        if(drawJeiLabel!=null)drawJeiLabel(label,r,Math.Max(8,Px(7)),new Color(48,48,48),true);
        else if(!InventoryFont.Draw(label,r,Math.Max(8,Px(7)),new Color(48,48,48),centered:true))Txt(label,r.Center.ToVector2()-font.MeasureString(label)*sz*.5f,sz,new Color(48,48,48));
        if(Click(r))action();
    }
    const int TabHeight=25;
    static void DrawBag() => DrawBagPage(Main.netMode==NetmodeID.MultiplayerClient);
    static void DrawBagPage(bool multiplayer) {
        
        if(StorageOpen){DrawStorage();return;}
        if(page==3 && AimingHouse)return;
        if(draggingTrash)MoveTrash();
        for(int n=0;n<4;n++){
            var tab=R(n*24,-TabHeight,23,TabHeight);
            if(n==3)HouseTab(tab);
            if(Over(tab))Tip(n==0?Ui.Get("Inventory"):n==1?Ui.Get("CharacterStats"):n==2?Ui.Get("Information"):QuickHomeAvailable?Ui.Get("HousingRightClickToSendTownNpcsHome"):Ui.Get("Housing"));
            if(Click(tab)){if(n!=3)EndHousing();page=n;teamMenu=false;skinMenu=false;sideOpen=false;accessoryPage=0;}
        }
        for(int n=0;n<4;n++){
            if(n==page)continue;
            int x=n*24;
            Fill(R(x+1,1-TabHeight,21,TabHeight-1),Color.Black);
            Fill(R(x,2-TabHeight,23,TabHeight-2),Color.Black);
            Fill(R(x+1,3-TabHeight,21,TabHeight-3),dark);
            Fill(R(x+2,2-TabHeight,18,TabHeight-2),Color.White);
            Fill(R(x+2,4-TabHeight,19,TabHeight-4),well);
        }
        if(Over(R(0,0,194,179)))P.mouseInterface=true;
        Point? dock=page==0 && !skinMenu && IsDocked(TrashPoint()) ? TrashPoint() : null;
        DrawBagOutline(dock);
        for(int n=0;n<4;n++){
            int type=n==0?36:n==1?757:ItemID.PDA;
            if(n!=3)Main.instance.LoadItem(type);
            var sprite=n==3?TextureAssets.EquipPage[page==3?5:4].Value:TextureAssets.Item[type].Value;
            var area=R(n*24+3,6-TabHeight,17,15);
            float fit=Math.Min(area.Width/(float)sprite.Width,area.Height/(float)sprite.Height);
            Main.spriteBatch.Draw(sprite,area.Center.ToVector2(),null,Color.White,0,sprite.Size()/2,fit,SpriteEffects.None,0);
        }
        if(page==1){DrawStats();return;}
        if(page==2){DrawInformation();return;}
        if(page==3){DrawHousing();return;}
        if(!skinMenu)DrawSuppliesButton();
        Fill(Portrait,Color.Black);ModContent.GetInstance<FigureSystem>().DrawPortrait(Portrait);
        if(skinMenu){ DrawSkinMenu();return; }
        var skinButton=PortraitButton(true,false);
        DrawPortraitIcon(skinButton, "SkinEdit", new Rectangle(0,0,12,12), Over(skinButton));
        if(Over(skinButton))Tip(Ui.Get("ChangeSkin"));if(Click(skinButton)){skinMenu=true;teamMenu=false;sideOpen=false;RefreshSkins();return;}
        var mini=PortraitButton(false,false);
        DrawPortraitIcon(mini,sideOpen || Over(mini) ? "Gold" : "Silver",new Rectangle(2,2,10,10),Over(mini));
        if(Over(mini))Tip(Ui.Get("Accessories"));if(Click(mini)){sideOpen=!sideOpen;suppliesOpen=false;accessoryPage=0;}
        if(sideOpen)DrawAccessories();
        else if(suppliesOpen)DrawSupplies();
        for(int i=0;i<3;i++){
            var r=R(7,12+i*19,18,18);
            if(sideOpen && dyeMode){DyeCell(r,P.dye,i,ItemSlot.Context.EquipDye,i==0?Ui.Get("Helmet"):i==1?Ui.Get("Chestplate"):Ui.Get("Leggings"));continue;}
            Slot(r,P.armor,i,ItemSlot.Context.EquipArmor);
            if(!P.armor[i].IsAir)continue;
            Equipment.EmptySlotIcon.Resolve(null,i*6).Draw(Main.spriteBatch,r.Center.ToVector2(),r.Width/52f);
            if(Over(r))Tip(i==0?Ui.Get("Helmet"):i==1?Ui.Get("Chestplate"):Ui.Get("Leggings"));
        }

        if(multiplayer) DrawTeamButton();
        if(multiplayer && teamMenu) DrawTeamMenu();
        else if(!jeiLoaded || hasRecipeTransfer)DrawCraft();
        var screen=ModContent.GetInstance<InventoryScreen>();
        if(screen.bossSystem!=null)screen.DrawBossBook();
        DrawBagActions();
        for(int i=10;i<50;i++) Slot(R(7+i%10*18,78+(i/10-1)*18,18,18),P.inventory,i,ItemSlot.Context.InventoryItem);
        for(int i=0;i<10;i++) Slot(R(7+i*18,154,18,18),P.inventory,i,ItemSlot.Context.InventoryItem);
        DrawTrash();
    }
    static void DrawHotbarLock(int x,int y){
        if(!BagAction(x,P.hbLocked?"HotbarLocked":"HotbarOpen",P.hbLocked?Ui.Get("UnlockHotbar"):Ui.Get("LockHotbar"),y))return;
        P.hbLocked=!P.hbLocked;
        SoundEngine.PlaySound(SoundID.MenuTick);
    }
    static void DrawBagActions(){
        DrawHotbarLock(142,60);
        if(BagAction(78,"Settings",Ui.Get("GameSettings")))IngameOptions.Open();
        if(BagAction(158,"organize",Ui.Get("SortInventory"))){
            ItemSorting.SortInventory();
            Recipe.FindRecipes();
        }
        if(BagAction(174,"quick",Ui.Get("QuickStackToNearbyChests"))){
            P.QuickStackAllChests();
            Recipe.FindRecipes();
        }
    }
    static bool BagAction(int x,string asset,string tip,int y=60){
        var button=R(x,y,13,13);
        bool hover=Over(button);
        var texture=ModContent.Request<Texture2D>("Mineventory/Assets/BagActions/"+asset).Value;
        // Pixel-align the glyph separately so resizing a frame never stretches its strokes.
        int size=Math.Min(button.Width,button.Height);
        int zoom=Math.Max(1,(int)Math.Round(size/20f));
        int border=Math.Clamp(zoom,1,Math.Max(1,size/5));
        var tint=hover ? Color.White : new Color(235,235,235);
        int ri=texture.Width-1;
        void Part(int x0,int y0,int w,int h,int sx,int sy,int sw=1,int sh=1){
            Main.spriteBatch.Draw(texture,new Rectangle(button.X+x0,button.Y+y0,w,h),new Rectangle(sx,sy,sw,sh),tint);
        }
        int w=button.Width,h=button.Height;
        Part(0,0,w,h,0,0);
        Part(border,border,w-2*border,h-2*border,ri-1,2);
        Part(border,border,w-3*border,h-3*border,2,1);
        Part(2*border,2*border,w-4*border,h-4*border,2,2);
        int glyph=Math.Min(12*zoom,size-4*border);
        Part((w-glyph)/2,(h-glyph)/2,glyph,glyph,texture.Width/2-6,4,12,12);
        if(hover)Tip(tip);
        return Click(button);
    }
    static Recipe selectedRecipe,bulkRecipe;
    static int ingredientPage;
    static Recipe Focused()=>Main.focusRecipe>=0 && Main.focusRecipe<Main.numAvailableRecipes
        ? Main.recipe[Main.availableRecipe[Main.focusRecipe]] : null;
    static bool Available(Recipe r)=>Array.IndexOf(Main.availableRecipe,r.RecipeIndex,0,Main.numAvailableRecipes)>=0;
    static bool HasRoom(Item result){
        long room=0;
        for(int i=0;i<50;i++){
            var item=P.inventory[i];
            if(item.IsAir)room+=result.maxStack;
            else if(item.type==result.type && item.prefix==result.prefix && ItemLoader.CanStack(item,result))
                room+=Math.Max(0,item.maxStack-item.stack);
            if(room>=result.stack)return true;
        }
        return false;
    }
    static void ContinueBulk(){
        // Limit work per frame while keeping the same recipe throughout the operation.
        Recipe.FindRecipes();
        for(int i=0;i<12 && bulkRecipe!=null;i++){
            var r=bulkRecipe;
            if(!Main.mouseItem.IsAir || !Available(r) || !HasRoom(r.createItem)){bulkRecipe=null;break;}
            Main.CraftItem(r);
            if(Main.mouseItem.IsAir){bulkRecipe=null;break;}
            Main.mouseItem=P.GetItem(P.whoAmI,Main.mouseItem,GetItemSettings.InventoryUIToInventorySettingsShowAsNew);
            Recipe.FindRecipes();
            if(!Main.mouseItem.IsAir)bulkRecipe=null;
        }
    }
    static void CraftOutput(Recipe recipe,bool all){
        if(recipe==null || recipe!=selectedRecipe)return;
        Recipe.FindRecipes();
        if(!Available(recipe))return;
        if(all){
            if(Main.mouseItem.IsAir){bulkRecipe=recipe;ContinueBulk();}
        }else{
            var held=Main.mouseItem;var result=recipe.createItem;
            if(held.IsAir || held.type==result.type && held.stack<=held.maxStack-result.stack && ItemLoader.CanStack(held,result)){
                Main.CraftItem(recipe);Recipe.FindRecipes();
            }
        }
    }
    static bool recipeListOpen;
    static int recipePage;
    const int RecipesPerPage=10;
    static void OpenRecipeList(){
        Recipe.FindRecipes();
        bulkRecipe=null;
        recipePage=selectedRecipe==null ? 0 : Math.Max(0,Array.IndexOf(Main.availableRecipe,
            selectedRecipe.RecipeIndex,0,Main.numAvailableRecipes))/RecipesPerPage;
        recipeListOpen=true;
    }
    static void DrawRecipeList(){
        int count=Main.numAvailableRecipes;
        int pages=Math.Max(1,(count+RecipesPerPage-1)/RecipesPerPage);
        recipePage=Math.Clamp(recipePage,0,pages-1);
        if(Over(R(94,3,90,51))){
            P.mouseInterface=true;
            PlayerInput.LockVanillaMouseScroll("Mineventory/Recipes");
            recipePage=Math.Clamp(recipePage-Math.Sign(PlayerInput.ScrollWheelDeltaForUI),0,pages-1);
        }
        Button("<",94,3,12,()=>recipePage=Math.Max(0,recipePage-1));
        Button(">",144,3,12,()=>recipePage=Math.Min(pages-1,recipePage+1));
        Button("X",160,3,12,()=>recipeListOpen=false);
        Label($"{recipePage+1}/{pages}",108,3);
        if(count==0){
            Label(Ui.Get("NoRecipes"),95,26);
            if(Over(R(94,17,90,36)))Tip(Ui.Get("RecipeRequirements"));
            return;
        }
        for(int i=0;i<RecipesPerPage;i++){
            var cell=R(94+i%5*18,17+i/5*18,18,18);
            Bevel(cell,false);
            int index=recipePage*RecipesPerPage+i;
            if(index>=count)continue;
            var recipe=Main.recipe[Main.availableRecipe[index]];
            bool hover=Over(cell);
            if(hover || selectedRecipe==recipe)
                Fill(R(95+i%5*18,18+i/5*18,16,16),hover?gray:new Color(164,183,157));
            Icon(recipe.createItem,cell);
            if(!hover)continue;
            var materials=recipe.requiredItem.ConvertAll(item=>item.Name+" ×"+item.stack);
            Tip(recipe.createItem.Name+" ×"+recipe.createItem.stack+"\n"+string.Join(", ",materials));
            if(Click(cell)){
                selectedRecipe=recipe;
                ingredientPage=0;
                recipeListOpen=false;
                return;
            }
        }
    }
    static void DrawCraft() {
        if(!jeiLoaded){
            if(recipeListOpen){DrawRecipeList();return;}
        // Keep the list inside the existing crafting area, clear of the Boss Log and JEI.
        var toggle=R(159,3,13,12);
        Bevel(toggle,true);
        for(int i=0;i<9;i++)Fill(R(161+i%3*3,5+i/3*3,2,2),dark);
        var area=R(94,3,85,50);
        if(Over(area) && (selectedRecipe==null || !Over(R(155,23,23,23)))){
            if(!Over(R(94,16,36,36)) || selectedRecipe==null)Tip(Ui.Get("BrowseRecipes"));
            if(Main.mouseItem.IsAir && Click(area)){OpenRecipeList();return;}
        }
        }
        Label(Ui.Get("Crafting"),94,3);
        Recipe recipe=selectedRecipe;
        int pages=Math.Max(1,((recipe?.requiredItem.Count??0)+3)/4);
        ingredientPage=Math.Clamp(ingredientPage,0,pages-1);
        if(pages>1){
            Label($"{ingredientPage+1}/{pages}",131,3);
            if(Over(R(94,16,36,36))){
                PlayerInput.LockVanillaMouseScroll("Mineventory/Ingredients");
                ingredientPage=Math.Clamp(ingredientPage-Math.Sign(PlayerInput.ScrollWheelDeltaForUI),0,pages-1);
            }
        }
        for(int i=0;i<4;i++){
            int n=ingredientPage*4+i;
            var r=R(94+18*(i%2),16+18*(i/2),18,18);Bevel(r,false);
            if(recipe!=null && n<recipe.requiredItem.Count){
                var item=recipe.requiredItem[n];Icon(item,r);
                if(Over(r))Tip(item.Name+(pages>1?Ui.Get("ScrollForIngredients"):""));
            }
        }
        Fill(R(136,32,8,3),dark);for(int i=0;i<4;i++)Fill(R(144+i,29+i,1,9-2*i),dark);
        var output=R(155,23,23,23);Bevel(output,false);
        if(recipe==null)return;
        Icon(recipe.createItem,output);
        bool available=Available(recipe);if(!available)Fill(output,new Color(80,80,80,100));
        if(Over(output))Tip(recipe.createItem.Name+(available?Ui.Get("ShiftLeftClickToCraftAllIntoInventory"):"\n"+Ui.Get("RecipeRequirements")));
        if(Click(output)){
            var keys=Keyboard.GetState();
            CraftOutput(recipe,keys.IsKeyDown(Keys.LeftShift)||keys.IsKeyDown(Keys.RightShift));
        }
    }
    static void Tools(int y){
        var tools=activeTools;
        const int perPage=infoCapacity;
        toolPage=InformationPage(tools.Count,toolPage,perPage,y);
        for(int i=0;i<perPage && toolPage*perPage+i<tools.Count;i++){
            var tool=tools[toolPage*perPage+i];var r=InformationCell(i,y+15);
            var tex=ModContent.Request<Texture2D>(tool.Texture).Value;
            var args=new BuilderToggleDrawParams{Texture=tex,Position=r.Center.ToVector2(),Frame=tex.Bounds,
                Color=Color.White,Scale=1,SpriteEffects=SpriteEffects.None};
            if(tool.Draw(Main.spriteBatch,ref args)){
                float k=Px(8)/(float)Math.Max(args.Frame.Width,args.Frame.Height);
                Main.spriteBatch.Draw(args.Texture,args.Position,args.Frame,args.Color,0,args.Frame.Size()/2,k,args.SpriteEffects,0);
            }
            if(!Over(r))continue;
            Tip(tool.DisplayValue());
            if(Click(r)){
                SoundStyle? sound=SoundID.MenuTick;
                if(tool.OnLeftClick(ref sound)){P.builderAccStatus[tool.Type]=(P.builderAccStatus[tool.Type]+1)%Math.Max(1,tool.NumberOfStates);SoundEngine.PlaySound(sound);}
            }
            if(Main.mouseRight && Main.mouseRightRelease){tool.OnRightClick();Main.mouseRightRelease=false;}
        }
    }
    static int HotbarSize => Px(18);
    static void Meter(int x,int y,int width,int value,int maximum,Color color,int icon) {
        int h=Px(7);
        Fill(new(x,y,width,h),new Color(37,34,38));
        int pad=Math.Max(1,Px(1));
        var inside=new Rectangle(x+pad,y+pad,width-2*pad,h-2*pad);
        Fill(inside,new Color(69,66,71));
        inside.Width=(int)Math.Round(inside.Width*Math.Clamp(value/(float)Math.Max(1,maximum),0,1));
        Fill(inside,color);
        Fill(new(inside.X,inside.Y,inside.Width,pad),Color.Lerp(color,Color.White,.4f));
        int iconSize=Px(12);
        Icon(ContentSamples.ItemsByType[icon],new(x,y-iconSize,iconSize,iconSize));
        Utils.DrawBorderStringFourWay(Main.spriteBatch,FontAssets.MouseText.Value,$"{value}/{maximum}",
            x+iconSize,y-iconSize,Color.White,Color.Black,Vector2.Zero,Scale*.42f);
    }
    static bool DrawBuffs(){
        Main.DrawInterface_Resources_ClearBuffs();
        if(Main.playerInventory || Main.ingameOptionsWindow || Main.inFancyUI)return true;
        int hover=-1,visible=0;
        for(int slot=0;slot<P.buffType.Length;slot++){
            if(P.buffType[slot]>0 && DrawEffectTile(slot,ref visible))hover=slot;
        }
        if(hover<0 || P.buffType[hover]<=0)return true;
        int type=P.buffType[hover];
        string name=Lang.GetBuffName(type),text=Main.GetBuffTooltip(P,type);
        if(type==BuffID.MonsterBanner)Main.bannerMouseOver=true;
        int rarity=Main.meleeBuff[type] ? -10 : 0;
        BuffLoader.ModifyBuffText(type,ref name,ref text,ref rarity);
        if(Main.TryGetBuffTime(hover,out int ticks) && ticks>2)
            text+="\n"+Lang.LocalizedDuration(TimeSpan.FromSeconds(ticks/60),true,false);
        Main.instance.MouseTextHackZoom(name,rarity,0,text);
        return true;
    }
    static bool DrawResources(){
        var bar=HotbarBounds();
        int width=bar.Width,left=bar.X;
        int y=ModContent.GetInstance<InventoryConfig>().Hotbar==HotbarLayout.UpperLeft
            ? UpperMeterY(bar) : Main.screenHeight-bar.Height-Px(15);
        Meter(left,y,width/2-Px(4),P.statLife,P.statLifeMax2,new Color(211,58,65),ItemID.Heart);
        Meter(left+width/2+Px(4),y,width/2-Px(4),P.statMana,P.statManaMax2,new Color(55,117,215),ItemID.Star);
        return true;
    }
    static int UpperMeterY(Rectangle bar)=>bar.Bottom+Px(17);
    static int UpperBuffY(){
        var bar=HotbarBounds();
        return ModContent.GetInstance<InventoryConfig>().VanillaResourceBars
            ? bar.Bottom+16 : UpperMeterY(bar)+Px(7)+12;
    }
    static Rectangle HotbarBounds(){
        int size=HotbarSize;
        return ModContent.GetInstance<InventoryConfig>().Hotbar==HotbarLayout.UpperLeft
            ? new Rectangle(16,12,10*size,size)
            : new Rectangle((Main.screenWidth-10*size)/2,Main.screenHeight-size-Px(4),10*size,size);
    }
    static bool DrawHud(){
        var bar=HotbarBounds();
        int size=bar.Height,x=bar.X,y=bar.Y;
        for(int i=0;i<10;i++)Bevel(new Rectangle(x+i*size,y,size,size),false);
        if((uint)P.selectedItem<10){
            int edge=Math.Max(1,Px(1));
            var frame=new Rectangle(x+P.selectedItem*size,y,size,size);
            frame.Inflate(2*edge,2*edge);
            Fill(frame,new Color(38,38,38));
            frame.Inflate(-edge,-edge);
            Fill(frame,Color.White);
            frame.Inflate(-edge,-edge);
            Fill(frame,new Color(196,196,196));
            frame.Inflate(-edge,-edge);
            Fill(frame,new Color(65,65,65));
            frame.Inflate(-edge,-edge);
            Fill(frame,well);
        }
        for(int i=0;i<10;i++){
            var r=new Rectangle(x+i*size,y,size,size);
            DrawSlotItem(P.inventory[i],r,ItemSlot.Context.InventoryItem);
            if(!P.hbLocked && !P.channel && Over(r)){
                Tip(P.inventory[i].Name);
                if(!Main.blockMouse && Click(r))P.changeItem=i;
            }
        }
        return true;
    }
}
