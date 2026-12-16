using System;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace MidwayAtlas {
public partial class Atlas {
    // Exercise the real matcher without storing a player's progress screenshots.
    // The last row can be shorter than the others. Preserve its empty tail.
    BitmapSource TestGrid(string[] keys,int cols,int w,int h,int dx,int dy,int colored){
        int rows=(keys.Length+cols-1)/cols;
        int width=(cols-1)*dx+w,height=(rows-1)*dy+h;
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(C("#191E21"),null,new System.Windows.Rect(0,0,width,height));
            for(int i=0;i<keys.Length;i++){
                BitmapSource icon=Picture(keys[i]);
                if(i>=colored)icon=new FormatConvertedBitmap(icon,PixelFormats.Gray8,null,0);
                dc.DrawImage(icon,new System.Windows.Rect((i%cols)*dx,(i/cols)*dy,w,h));
            }
        }
        var shot=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
        shot.Render(visual);shot.Freeze();
        return shot;
    }
    static void CheckScan(ShotScanner.Result r,int kind,string[] keys,string label){
        Check(r.Kind==kind && r.Colored==keys.Length && r.Found.SetEquals(keys) && r.Unresolved==0,label);
    }
    static void CheckCropRejected(ShotScanner engine,BitmapSource shot,int cutX,int cutY,string label){
        var crop=new System.Windows.Int32Rect(0,0,shot.PixelWidth-cutX,shot.PixelHeight-cutY);
        try{engine.Scan(new CroppedBitmap(shot,crop));}
        catch(InvalidDataException){return;}
        Check(false,label);
    }
    void VerifyBorderlessGrid(ShotScanner engine,int kind,string[] keys,int cols,int w,int h,int dx,int dy){
        string label=(kind==ShotScanner.Antiques?"古董":"英雄")+" "+cols+" 列";
        var shot=TestGrid(keys,cols,w,h,dx,dy,keys.Length);
        CheckScan(engine.Scan(shot),kind,keys,label+" 无边框识别");
        CheckCropRejected(engine,shot,0,dy,label+" 缺少末行时拒绝导入");
        CheckCropRejected(engine,shot,dx,0,label+" 缺少末列时拒绝导入");
        if(kind!=ShotScanner.Antiques || cols!=14)return;
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(C("#151123"),null,new System.Windows.Rect(0,0,1920,1080));
            dc.DrawRectangle(C("#30373E"),null,new System.Windows.Rect(402,528,696,54));
            dc.DrawRectangle(C("#191E21"),null,new System.Windows.Rect(402,583,696,88));
            dc.DrawImage(shot,new System.Windows.Rect(416,593,shot.PixelWidth,shot.PixelHeight));
        }
        var screen=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);
        screen.Render(visual);screen.Freeze();
        CheckScan(engine.Scan(screen),kind,keys,label+" 整屏浮窗识别");
    }
    void VerifyTinyHeroes(ShotScanner engine,string[] heroes){
        // A wrong hero can replace another without changing the total.
        var mixed=TestGrid(heroes,15,32,32,37,37,12);
        var tiny=new TransformedBitmap(mixed,new ScaleTransform(.42,.42));
        ShotScanner.Result result;
        try{result=engine.Scan(tiny);}
        catch(InvalidDataException){return;}
        CheckScan(result,ShotScanner.Heroes,heroes.Take(12).ToArray(),"缩小的英雄图必须拒绝或逐项匹配");
    }
    void VerifyGrayPattern(ShotScanner engine){
        // Repeating gray UI badges must never offer to clear the collection.
        var visual=new DrawingVisual();
        using(var dc=visual.RenderOpen()){
            dc.DrawRectangle(C("#191E21"),null,new System.Windows.Rect(0,0,668,68));
            for(int i=0;i<26;i++)
                dc.DrawEllipse(Brushes.Gray,null,new System.Windows.Point(22+(i%14)*48,16+(i/14)*36),12,12);
        }
        var image=new RenderTargetBitmap(668,68,96,96,PixelFormats.Pbgra32);
        image.Render(visual);image.Freeze();
        try{engine.Scan(image);}
        catch(InvalidDataException){return;}
        Check(false,"重复灰色圆形不能识别为空进度");
    }
    void VerifyIconGrids(){
        var engine=new ShotScanner(db,Picture);
        var antiques=db.achievementAntiques;
        Check(antiques.Length==26,"古董成就候选数量");
        VerifyBorderlessGrid(engine,ShotScanner.Antiques,antiques,13,37,27,41,31);
        foreach(int cols in new[]{12,14,15})VerifyBorderlessGrid(engine,ShotScanner.Antiques,antiques,cols,44,32,48,36);
        var heroes=db.heroes.Select(h=>"map."+h.id).ToArray();
        VerifyBorderlessGrid(engine,ShotScanner.Heroes,heroes,15,32,32,37,37);
        VerifyTinyHeroes(engine,heroes);
        VerifyGrayPattern(engine);
        Passed("12 至 15 列古董、整屏古董浮窗和英雄图标已核对，裁缺末行或末列时拒绝导入，过小英雄图未误勾。");
        Passed("重复的灰色圆形不会被识别为空白古董进度。");
    }
    void VerifyScanWarning(string dir,ShotScanner.Result demo){
        var before=collected.ToArray();
        Check(!ScanWarningOpen&&scanPane.IsEnabled,"打开识别页不弹出错误提示");
        ShowResult(demo,Picture("水晶室女"));
        Check(pending==demo&&!ScanWarningOpen,"识别成功不弹出失败提示");
        PasteData(new System.Windows.DataObject());
        Check(ScanWarningOpen&&scanWarningText.Text.Contains("剪贴板")&&scanWarningOK.IsEnabled,
              "无法粘贴时显示确认提示");
        Check(!headerBar.IsEnabled&&!scanPane.IsEnabled&&!scanAccept.IsEnabled&&pending==null&&checkedScan.Count==0,
              "错误提示阻止导入旧预览");
        Snap(dir,"scan-warning-small.png",790,470);
        Press(scanWarningOK);
        Check(scanning&&!ScanWarningOpen&&headerBar.IsEnabled&&scanPaste.IsEnabled&&scanFile.IsEnabled,
              "确认后仍在识别页并允许重试");
        string message=null;
        try{
            var clean=BitmapSource.Create(800,610,96,96,PixelFormats.Bgr32,null,new byte[800*610*4],3200);
            new ShotScanner(db,Picture).Scan(clean);
        }catch(InvalidDataException e){message=e.Message;}
        Check(!string.IsNullOrEmpty(message),"无关图片不能作为空进度导入");
        RejectScan(message);
        Check(ScanWarningOpen&&scanWarningText.Text==message,"展示识别器的实际拒绝原因");
        Snap(dir,"scan-warning.png",1240,760);
        Press(scanWarningOK);
        Check(!ScanWarningOpen&&collected.SetEquals(before)&&new CollectionStore(storePath).Load().SetEquals(before),
              "关闭识别失败提示不改变内存和存档");
        Passed("截图识别失败需确认，确认后可以重试，旧预览已清空，已保存进度不变。");
    }
    void VerifyScanUI(string dir){
        VerifyIconGrids();
        var old=collected.ToArray();
        Switch(Page.Hero,"水晶室女");
        if(!collecting)ToggleCollection();ResetFilters();Mode(false);
        ChangeMarks(collectionIndex.Keys.Concat(victories.Keys),false);
        const string elven="item_dc_elven_tunic";
        Press(filterKinds[2]);Press(focusButtons[elven]);
        var chip=(System.Windows.Controls.StackPanel)focusReset.Content;
        Check(chip.Children.Count==3&&rankButtons.Count==collectionIndex[elven].Owners.Count&&rankButtons.Values.All(b=>((System.Windows.Controls.Grid)b.Content).Children.Count==2),"筛选标签图标与简洁英雄行");
        Snap(dir,"elven.png",1240,760);
        Press(focusReset);Press(filterKinds[1]);
        Check(visibleMarks.Count==184,"全部纪念品");
        Press(relicKinds[1]);Check(visibleMarks.Count==59&&visibleMarks.All(c=>c.Owners.Count>1),"通用至少两名英雄");
        Press(relicKinds[2]);Check(visibleMarks.Count==125&&visibleMarks.All(c=>c.Owners.Count==1),"仅一位英雄的专属");
        Press(filterKinds[3]);Check(visibleMarks.Count==31,"英雄目录");
        Press(markButtons["map.axe"]);Press(filterStates[1]);
        Check(visibleMarks.Count==30&&visibleMarks.All(c=>c.Character.id!="axe"),"手动英雄通关");
        var before=collected.ToArray();Press(scanButton);Snap(dir,"scan.png",1240,760);
        Snap(dir,"scan-small.png",790,470);
        var demo=new ShotScanner.Result{Kind=ShotScanner.Heroes,Candidates=victories.Keys.ToArray(),Found=new System.Collections.Generic.HashSet<string>(new[]{"map.lina"}),Colored=1,W=20,H=20};
        VerifyScanWarning(dir,demo);
        ShowResult(demo,Picture("水晶室女"));Press(scanCancel);
        Check(collected.SetEquals(before)&&!scanning,"取消识别不改进度");
        Press(scanButton);ShowResult(demo,Picture("水晶室女"));Press(scanAccept);
        Check(heroPage&&filterState==1&&visibleMarks.Count==29&&collected.Contains("map.axe")&&collected.Contains("map.lina"),"合并只增加新英雄");
        Press(undoButton);Check(collected.SetEquals(before),"一次撤销整张截图");
        Press(scanButton);ShowResult(demo,Picture("水晶室女"));Press(scanReplace);Press(scanAccept);
        Check(heroPage&&visibleMarks.Count==30&&!collected.Contains("map.axe")&&collected.Contains("map.lina"),"仅同步英雄");
        var relicKey=db.souvenirs.First().id;ChangeMarks(new[]{relicKey,"item_dc_enchanted_quiver"},true);
        Press(scanButton);demo.Kind=ShotScanner.Antiques;demo.Candidates=db.achievementAntiques;
        demo.Found.Clear();demo.Found.Add(elven);ShowResult(demo,Picture("水晶室女"));Press(scanReplace);Press(scanAccept);
        Check(filterKind==2&&filterState==1&&visibleMarks.Count==25&&collected.Contains(elven)&&collected.Contains(relicKey)
            &&collected.Contains("map.lina")&&collected.Contains("item_dc_enchanted_quiver"),"成就同步保护其他类型和中间件");
        Check(new CollectionStore(storePath).Load().SetEquals(collected),"通关和物品进度重开保存");
        Passed("精灵外衣图标与英雄列、59 件通用和 125 件专属纪念品、31 位英雄通关记录的勾选及筛选均通过。");
        Passed("截图预览、取消、只补勾、按类别同步、保护其他进度、持久化和一次撤销均通过。");
        StoreMarks(new System.Collections.Generic.HashSet<string>(old),false);
        ToggleCollection();
    }
    void ScanTests(string[] args){
        var engine=new ShotScanner(db,Picture);
        Directory.CreateDirectory(args[1]);
        var log=new System.Collections.Generic.List<string>();
        var serializer=new JavaScriptSerializer();
        foreach(string file in args.Skip(2)){
            var input=System.Threading.Tasks.Task.Run(()=>ShotScanner.Read(file)).Result;
            foreach(var zoom in new[]{1.0,.75,1.45,.62,2.0,0.0}){
                BitmapSource shot=input;
                if(zoom!=1&&zoom>0)shot=new TransformedBitmap(input,new ScaleTransform(zoom,zoom));
                if(zoom==0){
                    using(var stream=new MemoryStream()){
                        var codec=new JpegBitmapEncoder{QualityLevel=88};codec.Frames.Add(BitmapFrame.Create(input));codec.Save(stream);stream.Position=0;
                        shot=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    }
                }
                if(!shot.IsFrozen)shot.Freeze();
                try{
                    var clock=System.Diagnostics.Stopwatch.StartNew();
                    var r=System.Threading.Tasks.Task.Run(()=>engine.Scan(shot)).GetAwaiter().GetResult();
                    var elapsed=clock.ElapsedMilliseconds;
                    if(zoom==1){
                        OpenScan();ShowResult(r,shot);
                        Snap(args[1],"review-"+r.Kind+".png",1240,760);
                        if(r.Review.Count>0){Press(scanFilters[2]);Snap(args[1],"confirm.png",1060,693);}
                        Press(scanMerge);Press(scanAccept);
                        Snap(args[1],"after-"+r.Kind+".png",1240,760);
                        if(r.Kind==1){Press(relicKinds[2]);Snap(args[1],"exclusive-items.png",1240,760);}
                    }
                    log.Add(string.Format("{0}  {1}  {2} / {3}  mean {4:F3} min {5:F3}  review {6}  unresolved {7}  {8} ms",
                        r.Kind,zoom,r.Found.Count,r.Candidates.Length,r.Average,r.Weakest,r.Review.Count,r.Unresolved,elapsed));
                    File.WriteAllText(System.IO.Path.Combine(args[1],r.Kind+"-"+zoom+".json"),serializer.Serialize(r));
                }catch(Exception err){log.Add(input.PixelWidth+" x "+zoom+"  "+err.Message);}
            }
            File.WriteAllLines(System.IO.Path.Combine(args[1],"scan-log.txt"),log,new System.Text.UTF8Encoding(true));
        }
    }
}
}
