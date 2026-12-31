using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.GameContent;
using Terraria.ModLoader;
using Terraria.UI;

namespace Mineventory;

public sealed partial class FigureSystem : ModSystem
{
    const int Width=224, Height=320;
    static readonly Vector3 Neck=new(0,1.5f,0);
    VertexBuffer[] pieces;
    AlphaTestEffect effect;
    VertexBuffer[] classic;
    Texture2D custom;
    bool wide;
    RenderTarget2D target;
    Asset<Texture2D> atlas;
    Vector2 gaze;
    bool ready;
    bool painted;
    Vector2 previousGaze;

    public override void Load() => Main.OnPreDraw += Prepare;
    public override void Unload()
    {
        Main.OnPreDraw -= Prepare;
        var oldTarget=target;
        var oldEffect=effect;
        var oldPieces=pieces; var oldClassic=classic; var oldCustom=custom;
        Main.QueueMainThreadAction(() => {
            oldCustom?.Dispose();
            if(oldClassic!=null) foreach(var buffer in oldClassic) buffer?.Dispose();
            oldTarget?.Dispose();
            oldEffect?.Dispose();
            if(oldPieces!=null) foreach(var buffer in oldPieces) buffer?.Dispose();
        });
        target=null; effect=null; pieces=null; ready=false;
    }

    bool Show => InventoryScreen.Active;
    Rectangle Frame() => InventoryScreen.Portrait;

    void Prepare(GameTime time)
    {
        if(!Show) {painted=false;return;}
        var frame=Frame();
        Vector2 aim=new(MathHelper.Clamp((Main.mouseX-frame.Center.X)/(float)Math.Max(1,frame.Width),-1f,1f),
                        MathHelper.Clamp((Main.mouseY-(frame.Y+frame.Height*.25f))/(float)Math.Max(1,frame.Height),-1f,1f));
        gaze=Vector2.Lerp(gaze,aim,1f-(float)Math.Exp(-10*Math.Clamp(time.ElapsedGameTime.TotalSeconds,0,.12)));
        if(!painted || Vector2.DistanceSquared(previousGaze,gaze)>.00001f || target==null || target.IsContentLost)
            RenderFigure(gaze);
    }

    void Initialize(GraphicsDevice gd)
    {
        if(ready)return;
        atlas=ModContent.Request<Texture2D>(Mod.Name+"/Assets/Figure",AssetRequestMode.ImmediateLoad);
        pieces=LoadMesh(gd,"Assets/Figure.bin");
        classic=LoadMesh(gd,"Assets/Classic.bin");
        effect=new AlphaTestEffect(gd){ReferenceAlpha=1,AlphaFunction=CompareFunction.GreaterEqual,VertexColorEnabled=true,Texture=atlas.Value,
            View=Matrix.CreateLookAt(new Vector3(0,1.12f,4),new Vector3(0,1.0f,0),Vector3.Up),
            Projection=Matrix.CreateOrthographic(1.68f,2.40f,.1f,10f)};
        target=new RenderTarget2D(gd,Width,Height,false,SurfaceFormat.Color,DepthFormat.Depth24,0,RenderTargetUsage.PreserveContents);
        ready=true;
        LoadSavedSkin();
    }

    VertexBuffer[] LoadMesh(GraphicsDevice gd,string asset)
    {
        var buffers=new VertexBuffer[2];
        using var stream=Mod.GetFileStream(asset);
        using var data=new BinaryReader(stream);
        for(int group=0;group<buffers.Length;group++)
        {
            int count=data.ReadInt32();
            var verts=new VertexPositionColorTexture[count];
            for(int i=0;i<count;i++)
            {
                var pos=new Vector3(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());
                var norm=new Vector3(data.ReadSingle(),data.ReadSingle(),data.ReadSingle());
                var uv=new Vector2(data.ReadSingle(),data.ReadSingle());
                float brightness=.79f+.19f*Math.Max(0,Vector3.Dot(norm,Vector3.Normalize(new Vector3(-.32f,.52f,.8f))))+.04f*Math.Max(0,norm.Z);
                verts[i]=new VertexPositionColorTexture(pos,new Color(brightness,brightness,brightness),uv);
            }
            buffers[group]=new VertexBuffer(gd,VertexPositionColorTexture.VertexDeclaration,count,BufferUsage.WriteOnly);
            buffers[group].SetData(verts);
        }
        return buffers;
    }

    internal void RenderFigure(Vector2 look)
    {
        var gd=Main.instance.GraphicsDevice;
        Initialize(gd);
        var oldTargets=gd.GetRenderTargets(); var oldViewport=gd.Viewport;
        var oldBlend=gd.BlendState; var oldDepth=gd.DepthStencilState; var oldRaster=gd.RasterizerState;
        var oldSampler=gd.SamplerStates[0]; var oldTexture=gd.Textures[0]; var oldIndices=gd.Indices;
        var oldVertices=gd.GetVertexBuffers();
        try {
            gd.SetRenderTarget(target);
            gd.Clear(ClearOptions.Target|ClearOptions.DepthBuffer,Color.Transparent,1f,0);
            gd.BlendState=BlendState.Opaque; gd.DepthStencilState=DepthStencilState.Default;
            gd.RasterizerState=RasterizerState.CullNone; gd.SamplerStates[0]=SamplerState.PointClamp;
            var body=Matrix.CreateRotationY(-.06f+look.X*.15f);
            var head=Matrix.CreateTranslation(-Neck)*Matrix.CreateRotationX(look.Y*.32f)
                *Matrix.CreateRotationY(look.X*.61f)*Matrix.CreateTranslation(Neck)*body;
            for(int group=0;group<pieces.Length;group++) {
                effect.World=group==0?body:head;
                var buffer=(wide?classic:pieces)[group];
                gd.SetVertexBuffer(buffer);
                foreach(var pass in effect.CurrentTechnique.Passes) {
                    pass.Apply();gd.DrawPrimitives(PrimitiveType.TriangleList,0,buffer.VertexCount/3);
                }
            }
            previousGaze=look;painted=true;
        } finally {
            gd.SetRenderTargets(oldTargets);gd.Viewport=oldViewport;
            gd.SetVertexBuffers(oldVertices);gd.Indices=oldIndices;gd.BlendState=oldBlend;
            gd.DepthStencilState=oldDepth;gd.RasterizerState=oldRaster;
            gd.SamplerStates[0]=oldSampler;gd.Textures[0]=oldTexture;
        }
    }

    internal void DrawPortrait(Rectangle frame)
    {
        if (painted && target != null) Main.spriteBatch.Draw(target,frame,Color.White);
    }
}


