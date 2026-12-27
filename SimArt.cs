using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MidwayAtlas {
public partial class Atlas {
    const string HudBorder="#57484A",HudGold="#E8C994",HudDim="#A69DB2",HudInk="#E7E1E9";
    readonly Dictionary<string,ImageSource> hudImages=new Dictionary<string,ImageSource>();
    readonly Dictionary<string,ImageSource> gearDrawings=new Dictionary<string,ImageSource>();
    static readonly string[] cogNames={"cog_common","cog_uncommon","cog_rare","cog_legendary","cog_unique_big"};
    void LoadHudArt(){
        if(hudImages.Count!=0)return;
        using(var input=Resource("hud.zip"))
        using(var archive=new ZipArchive(input,ZipArchiveMode.Read)){
            foreach(var entry in archive.Entries){
                using(var blob=entry.Open())using(var stream=new MemoryStream()){
                    blob.CopyTo(stream);stream.Position=0;
                    var image=new BitmapImage();image.BeginInit();image.CacheOption=BitmapCacheOption.OnLoad;if(entry.Name=="loading_screen.png")image.DecodePixelWidth=2060;
                    image.StreamSource=stream;image.EndInit();image.Freeze();
                    hudImages[Path.GetFileNameWithoutExtension(entry.Name)]=image;
                }
            }
        }
        foreach(var pair in sim.Hud.vectors){
            var group=new DrawingGroup();
            using(var dc=group.Open()){
                dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,24,24));
                dc.DrawGeometry(Brushes.White,null,Geometry.Parse("F1 "+pair.Value));
            }
            var pic=new DrawingImage(group);pic.Freeze();hudImages[pair.Key]=pic;
        }
    }
    ImageSource Art(string id){
        ImageSource source;
        return id!=null&&hudImages.TryGetValue(id,out source)?source:Picture(id);
    }
    static Image HudImage(ImageSource source,double w=Double.NaN,double h=Double.NaN,Stretch stretch=Stretch.Uniform){
        var image=new Image{Source=source,Width=w,Height=h,Stretch=stretch,SnapsToDevicePixels=true,IsHitTestVisible=false};
        RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);return image;
    }
    Image HudImage(string id,double w=Double.NaN,double h=Double.NaN,Stretch stretch=Stretch.Uniform){
        return HudImage(Art(id),w,h,stretch);
    }
    ImageBrush HudTexture(string id,Stretch stretch=Stretch.Fill){
        var brush=new ImageBrush(Art(id)){Stretch=stretch};brush.Freeze();return brush;
    }
    static LinearGradientBrush Blend(string a,string b,double angle=90){
        var brush=new LinearGradientBrush(C(a).Color,C(b).Color,angle);brush.Freeze();return brush;
    }
    static Border SimSurface(UIElement content,bool accent=false){
        var card=B(content,null,accent?"#665348":HudBorder,2);
        card.Background=Blend(accent?"#302B38":"#282632",accent?"#1B1924":"#161720");
        return card;
    }
    static Button HudControl(string name,UIElement art,Action action,string tip=null){
        var b=SimBtn(name,action,false,tip);b.Content=art;b.Padding=M();b.MinHeight=0;b.Margin=M();
        b.Background=Brushes.Transparent;b.BorderBrush=Brushes.Transparent;b.BorderThickness=M();
        b.HorizontalContentAlignment=HorizontalAlignment.Stretch;b.VerticalContentAlignment=VerticalAlignment.Stretch;
        b.VerticalAlignment=VerticalAlignment.Stretch;b.HorizontalAlignment=HorizontalAlignment.Stretch;
        ToolTipService.SetInitialShowDelay(b,230);ToolTipService.SetShowDuration(b,30000);
        return b;
    }
    static TextBlock HudText(string text,double size,string ink=White,bool bold=true){
        var label=T(text,size,ink,bold);label.TextAlignment=TextAlignment.Center;
        label.HorizontalAlignment=HorizontalAlignment.Center;label.TextTrimming=TextTrimming.None;
        return label;
    }
    static Viewbox HudFit(UIElement e,double height=Double.NaN){
        return new Viewbox{Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly,Height=height,Child=e,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};
    }
    static Border HudTag(string label,double size,string ink=White,string bg="#E40A0A0D"){
        return B(HudText(label,size,ink),bg,"#795F595F",1,M(3,0,3,1));
    }
    Grid RelicMedal(string id,double size,bool selected=false){
        var g=G();g.Height=g.Width=size;
        At(g,HudImage("souvenir_background",size,size));
        double r=size*.385;
        var ring=B(null,"#231E23",selected?"#FFDB85":"#AD8F61",r);ring.Height=ring.Width=2*r;
        if(id!=null)ring.Background=HudTexture(id,Stretch.UniformToFill);
        else ring.Child=HudText("+",r,Muted);
        At(g,ring);return g;
    }
    string SpecialGemArt(Augment a){
        if(a.pool=="通用装备")return a.id.Substring(5);
        if(a.pool!="事件 NPC")return null;
        var key=a.id.Substring((SimEngine.Affix+"event_npc_").Length);
        if(key.StartsWith("splashy_"))return key.Contains("plunge")?"plunge":"splash";
        switch(key){
            case "tiny_grow":return "grow";
            case "tiny_shrink":return "shrink";
            case "tonko_cooldown_reduction":return "cooldown_reduction";
            case "tonko_aoe_bonus":return "aoe";
            case "glass_cannon":return "glasscannon";
            case "life_broker_shop_discount":return "hexed_bargin";
            case "zappy_spell_amp":return "spell_amp";
            case "zappy_magic_resistance":return "magic_resist";
        }
        return null;
    }
    // Draw the native irregular mask at its actual aspect ratio. Split skills each
    // show the middle of one texture. The same frozen drawing is reused everywhere.
    ImageSource CogArt(Augment a,int grade,bool corrupted=false){
        if(a==null)return Art("cog_empty");
        if(a.pool=="邪异·负面")return Art("cog_bad");
        string special=SpecialGemArt(a);
        string[] names=special==null?a.skills:new[]{special};
        string frame=cogNames[a.pool=="事件 NPC"?4:grade];
        string key=frame+"#"+String.Join("|",names)+(corrupted?"#bad":"");
        ImageSource cache;if(gearDrawings.TryGetValue(key,out cache))return cache;
        var group=new DrawingGroup();
        using(var dc=group.Open()){
            var rect=new Rect(0,0,215,204);
            dc.DrawImage(Art(frame),rect);
            dc.PushOpacityMask(HudTexture("cog_mask"));
            dc.DrawRectangle(Brushes.Transparent,null,rect);
            for(int i=0;i<names.Length;i++){
                string name=names[i];var src=Art(name);if(src==null)continue;
                double w=215.0/names.Length,fraction=sim.Hud.vectors.ContainsKey(name)?.55:.85;
                double d=204*fraction;
                dc.PushClip(new RectangleGeometry(new Rect(i*w,0,w,204)));
                double offset=names.Length==1?0:(i==0?-40:40);
                dc.DrawImage(src,new Rect(107.5-d/2+offset,102-d/2,d,d));
                dc.Pop();
            }
            dc.Pop();
            if(corrupted)dc.DrawImage(Art("cog_bad_small"),new Rect(0,0,79,79));
        }
        var result=new DrawingImage(group);result.Freeze();gearDrawings[key]=result;return result;
    }
    Grid CogSlot(SimStone stone,SimGemResult effect,double size,int emptyIndex=0){
        var g=G();g.Width=size;g.Height=size;
        bool paused=effect!=null&&effect.Locked!=null;
        var img=HudImage(stone==null?CogArt(null,0):CogArt(sim.Gems[stone.id],stone.tier,stone.curse!=null),size,size);
        if(paused)img.Opacity=.32;
        At(g,img);
        if(paused||stone==null&&emptyIndex>0){
            var number=HudText(paused?"!":emptyIndex.ToString(),Math.Max(9,Math.Min(16,size*.37)),paused?SimWarning:"#B9B2BE");
            At(g,number);
        }
        return g;
    }
    void HudHint(Button target,ImageSource icon,string title,string text,string accent=HudGold){
        var row=G(null,new[]{icon==null?0.0:51,-1});row.MaxWidth=362;
        if(icon!=null){
            var img=HudImage(icon,43,43);img.VerticalAlignment=VerticalAlignment.Top;
            img.HorizontalAlignment=HorizontalAlignment.Left;At(row,img);
        }
        var words=Stack();words.Children.Add(Wrap(title,13.5,accent));
        if(!String.IsNullOrEmpty(text))words.Children.Add(Wrap(text,12,HudInk));At(row,words,0,1);
        target.ToolTip=row;SimTip(target);
    }
}
}
