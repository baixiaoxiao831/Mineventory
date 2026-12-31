using System;
using System.Linq;
using System.Reflection;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework;
using ReLogic.Content;
using Terraria;
using Terraria.ModLoader;
using Terraria.UI;

namespace Mineventory;

public sealed partial class InventoryScreen {
    object bossSystem, boundLog;
    FieldInfo logField,buttonField,bookTextureField;
    FieldInfo pendingLog;
    MethodInfo toggleLog;
    Action<bool> openLog;
    Asset<Texture2D> bookArt;
    UIElement nativeBook;
    void FindBossBook(){
        if(!ModLoader.TryGetMod("BossChecklist",out var mod))return;
        bossSystem=mod.GetContent<ModSystem>().FirstOrDefault(s=>s.Name=="BossLogSystem");
        const BindingFlags fields=BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic;
        logField=bossSystem?.GetType().GetField("BossLog",fields);
        buttonField=logField?.FieldType.GetField("OpenBossLogButton",fields);
        bookTextureField=buttonField?.FieldType.GetField("texture",fields);
        pendingLog=logField?.FieldType.GetField("PendingToggleBossLogUI",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public);
        toggleLog=logField?.FieldType.GetMethod("ToggleBossLog",new[]{typeof(bool)});
    }
    bool requestBook;
    void UpdateBook(GameTime time){
        if(toggleLog==null || bookTextureField==null)return;
        var log=logField.GetValue(bossSystem);
        if(log==null)return;
        if(log!=boundLog || nativeBook==null){
            nativeBook=buttonField.GetValue(log) as UIElement;
            if(nativeBook==null)return;
            bookArt=bookTextureField.GetValue(nativeBook) as Asset<Texture2D>;
            openLog=toggleLog.CreateDelegate<Action<bool>>(log);
            boundLog=log;
        }
        if(requestBook){
            requestBook=false;
            if(Active && boundLog is UIElement ui){
                // Even when a hidden interface skipped its normal update, initialize the
                // book and its progress bars in UI coordinates before the first draw.
                if(pendingLog?.GetValue(null) is true)ui.Update(time);
                else if(pendingLog==null){openLog(true);ui.Update(time);}
                ui.Recalculate();
            }
        }
        // Boss Checklist restores its own button on each UI update.
        if(bookArt!=null && Active && page==0 && !skinMenu && foreignWindow?.Invoke()!=true)
            nativeBook.Remove();
    }
    void DrawBossBook(){
        if(bookArt==null || nativeBook==null || openLog==null || boundLog==null)return;
        var button=R(175,3,14,14);
        bool hover=Over(button);
        var art=bookArt.Value;
        float scale=Math.Min(button.Width/(float)art.Width,button.Height/(float)art.Height);
        Main.spriteBatch.Draw(art,button.Center.ToVector2(),null,hover?Color.White:new Color(235,235,235),
            0,art.Size()/2,scale,SpriteEffects.None,0);
        if(hover)Tip(Ui.Get("BossLog"));
        if(Click(button)){
            // Queue the same update as the Boss Checklist hotkey, before drawing progress bars.
            if(pendingLog?.FieldType==typeof(bool))pendingLog.SetValue(null,true);
            requestBook=true;
        }
    }
}


