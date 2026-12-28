using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Documents;

namespace MidwayAtlas {
public partial class Atlas {
    static readonly string[] cardLight={"#295434","#3A5170","#59395D","#756139","#8E4F32"};
    static readonly string[] cardDark={"#15281B","#1C2A3D","#301D35","#3B3323","#42241D"};
    static readonly string[] ribbonLight={"#45884E","#628AC9","#9C4C9D","#E1B64A","#EB8136"};
    static readonly string[] toolNames={"升级","复制","提取","净化"};
    static readonly string[] toolImages={"upgrade","duplicate","extract","cleanse"};
    static readonly string[] toolHints={"将一颗强化升至下一档","选一颗强化，再选择空孔复制","选一颗强化，再选择空孔移动，已有强化可交换","清除附带的邪异效果，纯邪异强化会被移除"};
    Augment pendingAugment;
    int overviewColumns=4;
    SimReturnPage overviewReturn;
    int pendingTier,overviewTool=-1,fromItem=-1,fromHole=-1;
    ScrollViewer overviewScroll,overviewTotalsScroll;
    Grid overviewBody;
    TextBlock overviewMessage;
    sealed class SocketDrag {
        public Atlas Owner; public int Pos,Hole,Tool;
    }
    SocketDrag activeSocketDrag;
    long lastDragScroll;
    void ScrollDuringDrag(object sender,DragEventArgs e){
        if(activeSocketDrag==null||overviewScroll==null||overviewScroll.ScrollableHeight==0)return;
        long now=System.Diagnostics.Stopwatch.GetTimestamp();
        if(now-lastDragScroll<System.Diagnostics.Stopwatch.Frequency/36)return;
        double height=overviewScroll.ActualHeight,y=e.GetPosition(overviewScroll).Y;
        double delta=y<37?-17:y>height-37?17:0;
        if(delta==0)return;
        lastDragScroll=now;
        overviewScroll.ScrollToVerticalOffset(overviewScroll.VerticalOffset+delta);
    }
    void ResetInstall(){
        pendingAugment=null;pendingTier=0;overviewTool=fromItem=fromHole=-1;
    }
    void RestoreOverview(SimReturnPage page){
        overviewReturn=page;
        try{OpenOverview();}
        finally{overviewReturn=null;}
    }
    void ShowAllAugments(){
        var view=RememberSimPage(AllAugmentsPage);
        HideSimPopup();DismissSelectorView();simScope=0;RestoreOverview(view);
    }
    void BeginInstallation(Augment a,int tier){
        if(!SimEngine.Available(a,tier)||sim.Gate(plan,a.id)!=null)return;
        var view=RememberSimPage(AllAugmentsPage);
        HideSimPopup();DismissSelectorView();pendingAugment=a;pendingTier=tier;
        RestoreOverview(view);
    }
    void ClearAllAugments(){
        if(simulation.Used==0)return;
        int removed=simulation.Used;
        // One history entry for the six slots, including inactive stones and curses.
        SimEdit(()=>{
            foreach(var slot in plan.bag)Array.Clear(slot.gems,0,slot.gems.Length);
            simHole=0;overviewTool=fromItem=fromHole=-1;
        },"已清空 "+removed+" 个强化孔，可撤销");
        DrawOverview();OverviewNotice(simMessage);
    }
    static void AddInline(TextBlock line,string text,string ink,bool bold=false){
        line.Inlines.Add(new Run(text){Foreground=C(ink),FontWeight=bold?FontWeights.Bold:FontWeights.Normal});
    }
    string GemSource(Augment a){
        return a.pool=="通用装备"||a.pool=="事件 NPC"?a.rows[0].label:GemOwner(a);
    }
    Border AugmentCard(SimStone stone,SimGemResult effect,bool compact=false,bool detailed=false){
        if(stone==null){
            var blank=B(HudText("空",13,"#8D8B91"),"#85080710","#3D3B44");blank.Height=compact?43:53;return blank;
        }
        var a=sim.Gems[stone.id];int grade=stone.tier;
        bool bad=a.pool=="邪异·负面",eventGem=a.pool=="事件 NPC",locked=effect!=null&&effect.Locked!=null;
        int paint=eventGem?4:grade;
        string light=bad?"#5F272E":cardLight[paint],dark=bad?"#30151C":cardDark[paint];
        var stack=Stack();var main=G(null,new[]{-1.0,compact?42:50});main.MinHeight=compact?45:53;
        main.Background=Blend(locked?"#39323A":light,locked?"#29242D":dark,10);
        var lines=Stack();lines.Margin=M(6,2,1,4);
        var name=T(GemSource(a),compact?10:11,locked?SimWarning:"#DCDBE2");
        if(detailed){name.TextWrapping=TextWrapping.Wrap;name.TextTrimming=TextTrimming.None;}
        else name.ToolTip=GemSource(a);
        lines.Children.Add(name);
        string strip=eventGem?GemGrade(stone.id,0):GemGrade(stone.id,stone.tier);
        for(int i=0;i<a.rows.Length;i++){
            var row=a.rows[i];if(TierValue(row,grade)=="—")continue;
            var text=Wrap("",compact?11:12,"#DBDFE7");text.LineHeight=compact?15:16;
            string label=row.label;
            if(eventGem&&label.Contains(" · "))label=label.Substring(label.IndexOf(" · ",StringComparison.Ordinal)+3);
            AddInline(text,label+"  ","#DADEE4");
            string val=effect!=null?SimEngine.Signed(effect.Values[i])+SimEngine.TierUnit(row):TierValue(row,grade);
            if(detailed&&!locked&&effect!=null&&effect.Boost>0)val=TierValue(row,grade)+" → "+val;
            AddInline(text,val,locked?SimWarning:White,true);lines.Children.Add(text);
        }
        if(locked)lines.Children.Add(Wrap(effect.Locked,10.5,SimWarning));
        At(main,lines);
        var gear=CogSlot(stone,effect,compact?38:45);At(main,gear,0,1);
        stack.Children.Add(main);
        string ink=locked?SimWarning:bad?"#FFC0B1":paint>=3?"#271209":gradeColors[paint];
        var ribbon=B(HudText(locked?"已停用":strip,compact?10.5:11.5,ink));
        ribbon.Height=compact?17:19;
        ribbon.Background=new LinearGradientBrush(new GradientStopCollection{
            new GradientStop(C(dark).Color,0),new GradientStop(C(bad?"#802127":ribbonLight[paint]).Color,.5),new GradientStop(C(dark).Color,1)},0);
        ribbon.BorderThickness=M(0,1,0,0);ribbon.BorderBrush=Brushes.Black;stack.Children.Add(ribbon);
        if(stone.curse!=null){
            var neg=sim.Gems[stone.curse].rows[0];var line=G(null,new[]{-1.0,21});
            At(line,T(neg.label+"    "+TierValue(neg,stone.curseTier),11.5,"#FFBCB4",true));
            At(line,HudImage("cog_bad_small",17,17),0,1);
            stack.Children.Add(B(line,"#4C1E29","#79303B",0,M(5,2,2,2)));
        }
        return B(stack,null,locked?"#865344":"#09090B");
    }
    void OpenOverview(){
        simPopup.Children.Clear();simPopup.Visibility=Visibility.Visible;simPopup.Background=C("#CB020106");
        overviewBody=G(new[]{-1.0,simLow?53:64},new[]{-1.0,simTight?150:simSmall?169:196});
        overviewBody.Background=Blend("#08070C","#252442");
        var fabric=G();fabric.Background=HudTexture("texture_fabric");fabric.Opacity=.046;At(overviewBody,fabric);
        var frame=B(overviewBody,null,"#766147",2);frame.BorderThickness=new Thickness(2);
        frame.Margin=M(simSmall?12:34,simLow?12:25,simSmall?14:35,simLow?8:18);
        frame.MaxHeight=795;frame.MaxWidth=1490;
        var surround=G();surround.MaxWidth=1560;surround.MaxHeight=837;
        At(surround,frame);
        var nav=Stack(true);nav.HorizontalAlignment=HorizontalAlignment.Right;nav.VerticalAlignment=VerticalAlignment.Top;
        nav.Margin=M(0,simLow?1:10,simSmall?2:19,0);
        if(PreviousSimPage!=null){
            var back=SimBackButton();back.Margin=M(0,0,7,0);nav.Children.Add(back);
        }
        var close=HudControl("关闭所有强化",B(HudText("×",22,HudGold),"#272334","#C09C6C",20),HideSelector,"回到强化模拟主页面  ·  Esc");
        close.Width=close.Height=34;nav.Children.Add(close);At(surround,nav);
        At(simPopup,surround);Label(overviewBody,"所有强化");DrawOverview();close.Focus();
    }
    void DrawOverview(){
        activeSocketDrag=null; // Cancel a drag if the sockets are rebuilt mid-operation.
        double y=overviewReturn==null?SimOffset(overviewScroll):overviewReturn.Offset;
        double totalsY=overviewReturn==null?SimOffset(overviewTotalsScroll):overviewReturn.Totals;
        while(overviewBody.Children.Count>1)overviewBody.Children.RemoveAt(1);
        var list=new Grid();var active=Enumerable.Range(0,6).Where(i=>plan.bag[i].item!=null).ToArray();
        int max=active.Length>overviewColumns&&active.Length>4?3:overviewColumns;
        int cols=Math.Max(1,Math.Min(max,active.Length));
        for(int i=0;i<cols;i++)list.ColumnDefinitions.Add(new ColumnDefinition{Width=L(-1)});
        for(int i=0;i<Math.Max(1,active.Length);i+=cols)list.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        if(active.Length==0){
            var empty=Stack();empty.HorizontalAlignment=HorizontalAlignment.Center;empty.Margin=M(15,35,15,12);
            empty.Children.Add(HudText("物品栏为空",18,HudGold));
            var help=Wrap(pendingAugment==null?"先选装备开启强化孔，再选择要镶嵌的强化。":"强化已保留，选好装备后点击「继续镶嵌」。",12.5,HudInk);help.Margin=M(0,8,0,14);empty.Children.Add(help);
            var choose=SimBtn("选择装备",()=>OpenPool(false),true);empty.Children.Add(choose);At(list,empty);
        }
        for(int k=0;k<active.Length;k++){
            int pos=active[k];var inv=plan.bag[pos];var col=Stack();col.Margin=M(6,8,6,14);col.MaxWidth=229;
            var head=Stack();head.Children.Add(HudImage(inv.item,simLow?42:55,simLow?31:40,Stretch.UniformToFill));
            bool number=active.Count(u=>plan.bag[u].item==inv.item)>1||pos!=k;
            var title=HudFit(HudText((number?(pos+1)+"  ·  ":"")+index[inv.item].name,12,White,false));title.Margin=M(0,2,0,5);head.Children.Add(title);
            var item=HudControl("查看装备 "+(pos+1)+" "+index[inv.item].name,head,()=>{HideSelector();PickSimItem(pos);});
            ItemHint(item,pos);col.Children.Add(item);
            for(int j=0;j<inv.gems.Length;j++)col.Children.Add(OverviewSlot(pos,j));
            At(list,col,k/cols,k%cols);
        }
        overviewScroll=new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,CanContentScroll=false,Margin=M(7,4,0,0)};
        overviewScroll.AllowDrop=true;overviewScroll.PreviewDragOver+=ScrollDuringDrag;
        At(overviewBody,overviewScroll);if(y>0)overviewScroll.ScrollToVerticalOffset(y);
        At(overviewBody,OverviewTotals(),0,1);
        if(totalsY>0)overviewTotalsScroll.ScrollToVerticalOffset(totalsY);
        At(overviewBody,OverviewTools(),1);
        At(overviewBody,OverviewHistory(),1,1);
    }
    Border OverviewHistory(){
        var row=G(null,new[]{-1.0,-1.0});row.Margin=M(simTight?5:9,6,simTight?5:9,6);
        for(int i=0;i<2;i++){
            bool redo=i==1;
            var button=SimBtn(redo?"重做":"撤销",()=>UndoOverview(redo),false,
                redo?"重做上一步  ·  Ctrl+Y":"撤销上一步  ·  Ctrl+Z",simTight?11:12);
            button.Padding=M(1,2,1,2);button.Margin=M(2,0,2,0);button.MinHeight=29;
            SimState(button,(redo?SimPast.Redo:SimPast.Undo).Count>0);
            At(row,button,0,i);
        }
        return B(row,"#E80C0B13","#493E35");
    }
    void OverviewNotice(string text){
        overviewMessage.Text=text;overviewMessage.ToolTip=text;
    }
    void UndoOverview(bool redo){
        if((redo?SimPast.Redo:SimPast.Undo).Count==0){
            OverviewNotice(redo?"没有可重做的操作":"没有可撤销的操作");return;
        }
        // The selected stone is a tool, not part of the hero's saved loadout.
        // Leave it selected while travelling through history, but clear any
        // move/copy source because the restored inventory can have fewer slots.
        int scope=simScope;
        if(pendingAugment==null)ResetInstall();
        UndoSim(redo);
        if(pendingAugment!=null)simScope=scope;
        DrawOverview();
        string gate=pendingAugment==null?null:sim.Gate(plan,pendingAugment.id);
        string hint=gate??(simulation.Holes==0?"先选装备":pendingAugment==null?"":simScope==0?"可继续点孔":"请选择目标孔");
        OverviewNotice(simMessage+(hint==""?"":"  ·  "+hint));
    }
    void EnableDrag(Button source,SocketDrag token){
        Point origin=new Point();bool down=false;
        source.PreviewMouseLeftButtonDown+=(s,e)=>{origin=e.GetPosition(source);down=true;};
        source.PreviewMouseLeftButtonUp+=(s,e)=>{down=false;};
        source.PreviewMouseMove+=(s,e)=>{
            if(!down||e.LeftButton!=MouseButtonState.Pressed||!ActiveSimControl(source))return;
            var p=e.GetPosition(source);
            if(Math.Abs(p.X-origin.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y-origin.Y)<SystemParameters.MinimumVerticalDragDistance)return;
            down=false;source.ReleaseMouseCapture();e.Handled=true;
            // The token stays in this window. External drops never supply an object or an index.
            activeSocketDrag=token;
            try{DragDrop.DoDragDrop(source,new DataObject("MidwayAtlas.Socket","internal"),DragDropEffects.Move);}
            finally{activeSocketDrag=null;}
        };
    }
    void CancelOverviewSelection(){
        if(pendingAugment==null||overviewBody==null)return;
        ResetInstall();simScope=0;DrawOverview();
    }
    void OverviewRightDown(object sender,MouseButtonEventArgs e){
        if(e.ChangedButton!=MouseButton.Right||overviewBody==null||pendingAugment==null)return;
        // Consume this press before a filled socket can treat it as removal.
        e.Handled=true;
        CancelOverviewSelection();
    }
    FrameworkElement OverviewHint(SimStone stone,SimGemResult effect,string title,string hint,string preview=null){
        var box=Stack();box.MaxWidth=353;
        var heading=T(title,11.5,HudGold,true);heading.Margin=M(0,0,0,5);box.Children.Add(heading);
        var card=AugmentCard(stone,effect,false,true);card.Width=246;card.HorizontalAlignment=HorizontalAlignment.Left;
        box.Children.Add(card);
        if(effect!=null&&effect.Boost>0&&effect.Locked==null){
            var boosted=Wrap("强化增幅  +"+SimEngine.F(effect.Boost)+"%",12,HudInk);
            boosted.Margin=M(0,4,0,0);box.Children.Add(boosted);
        }
        if(!String.IsNullOrEmpty(preview)){
            var values=Wrap(preview,12,HudInk);values.Margin=M(0,4,0,0);box.Children.Add(values);
        }
        var help=Wrap(hint,11.5,"#C5BDCA");help.Margin=M(0,5,0,0);box.Children.Add(help);
        return B(box,TipBack,"#957B53",1,M(9,8,9,8));
    }
    Button OverviewSlot(int pos,int n){
        var stone=plan.bag[pos].gems[n];var fx=simulation.Slots[pos].Stones[n];
        bool held=pos==fromItem&&n==fromHole;
        var card=AugmentCard(stone,fx,simTight);
        bool focused=pendingAugment!=null&&simScope!=2&&pos==simItem&&(simScope==1||n==simHole);
        if(held||focused||stone==null&&pendingAugment!=null){
            card.BorderBrush=C(held||focused?"#FFDB88":"#9A825A");
            card.BorderThickness=new Thickness(held||focused?2:1);
        }
        var btn=HudControl("装备 "+(pos+1)+" 第 "+(n+1)+" 孔",card,()=>OverviewClick(pos,n));
        btn.Margin=M(0,3,0,0);
        if(focused&&n==simHole&&overviewScroll==null&&overviewReturn==null){
            btn.Loaded+=(sender,args)=>{
                if(overviewBody!=null&&pendingAugment!=null&&btn.IsVisible)btn.BringIntoView();
            };
        }
        // Keep the entire socket, including its title and icon, on one tooltip.
        card.IsHitTestVisible=false;
        if(stone!=null){
            if(pendingAugment==null)EnableDrag(btn,new SocketDrag{Owner=this,Pos=pos,Hole=n,Tool=-1});
            string title="已镶嵌  ·  第 "+(pos+1)+" 格  ·  第 "+(n+1)+" 孔";
            if(fx.Locked!=null)title+="  ·  "+GemGrade(stone.id,stone.tier);
            if(stone.curse!=null)title+="  ·  邪异 "+GemGrade(stone.curse,stone.curseTier);
            DynamicHint(btn,()=>OverviewHint(stone,fx,title,
                pendingAugment==null?"点击更换，右击取下，拖动交换":"左键应用当前所选，右键取消选择"));
        }else if(pendingAugment!=null){
            var offer=pendingAugment;int grade=pendingTier;
            DynamicHint(btn,()=>OverviewHint(new SimStone{id=offer.id,tier=grade},null,
                "空孔  ·  当前所选","左键镶嵌，右键取消选择",GemPreviewAt(offer,grade,pos,n)));
        }else btn.ToolTip="第 "+(n+1)+" 孔  ·  点击选择强化";
        btn.AllowDrop=true;
        var edge=card.BorderBrush;
        btn.DragOver+=(s,e)=>{
            e.Effects=activeSocketDrag!=null?DragDropEffects.Move:DragDropEffects.None;
            if(activeSocketDrag!=null)card.BorderBrush=C("#8FF3DD");
            e.Handled=true;
        };
        btn.DragLeave+=(s,e)=>{card.BorderBrush=edge;};
        btn.Drop+=(s,e)=>{
            card.BorderBrush=edge;
            var drag=activeSocketDrag;
            if(drag==null||drag.Owner!=this||!ActiveSimControl(btn))return;
            e.Handled=true;e.Effects=DragDropEffects.Move;
            if(drag.Tool==-2){if(pendingAugment!=null)OverviewClick(pos,n);return;}
            ResetInstall();simScope=0;
            if(drag.Tool>=0){overviewTool=drag.Tool;OverviewClick(pos,n);}
            else MoveSocket(drag.Pos,drag.Hole,pos,n,false);
        };
        btn.PreviewMouseRightButtonDown+=(s,e)=>{
            e.Handled=true;if(pendingAugment!=null||stone==null||!ActiveSimControl(btn))return;
            RemoveFromOverview(pos,n);
        };
        btn.PreviewKeyDown+=(s,e)=>{
            if(e.Key!=Key.Delete||pendingAugment!=null||stone==null||!ActiveSimControl(btn))return;
            e.Handled=true;RemoveFromOverview(pos,n);
        };
        return btn;
    }
    void RemoveFromOverview(int pos,int n){
        simItem=pos;simHole=n;simAuto=false;ClearGem(false);ResetInstall();DrawOverview();
    }
    void MoveSocket(int start,int i,int dest,int j,bool copy){
        if(start<0||start>=6||dest<0||dest>=6||i<0||i>=plan.bag[start].gems.Length||j<0||j>=plan.bag[dest].gems.Length)return;
        var g=plan.bag[start].gems[i];var target=plan.bag[dest].gems[j];
        if(g==null)return;
        if(copy&&target!=null){overviewMessage.Text="请选择空孔复制";return;}
        if(start!=dest||i!=j){
            SimEdit(()=>{
                if(!copy)plan.bag[start].gems[i]=target;
                plan.bag[dest].gems[j]=g.Clone();simItem=dest;simHole=j;simAuto=false;SimFocus(SimItemKey(dest));
            },copy?"已复制强化":"已移动强化");
        }
        ResetInstall();DrawOverview();
    }
    void OverviewClick(int pos,int n){
        var gem=plan.bag[pos].gems[n];
        if(pendingAugment!=null){
            string gate=sim.Gate(plan,pendingAugment.id);
            if(gate!=null){OverviewNotice(gate);return;}
            // PlaceGem resets the scope after a successful edit. Only single-hole
            // placement keeps the selected affix and tier for the following click.
            bool single=simScope==0;
            if(single&&gem!=null&&gem.id==pendingAugment.id&&gem.tier==pendingTier&&pendingAugment.pool!="邪异·负面"){
                OverviewNotice("这个孔已是同一强化和品级，可继续点其他孔");return;
            }
            simItem=pos;simHole=n;simAuto=false;PlaceGem(pendingAugment,pendingTier);
            if(!single)ResetInstall();
            DrawOverview();
            OverviewNotice(simMessage+(single?"  ·  可继续点孔":""));
            return;
        }
        if(fromItem>=0){MoveSocket(fromItem,fromHole,pos,n,overviewTool==1);return;}
        if(overviewTool<0){simItem=pos;simHole=n;simAuto=false;OpenGemPicker(gem==null?null:sim.Gems[gem.id]);return;}
        if(gem==null){overviewMessage.Text="请先选择已镶嵌的强化";return;}
        if(overviewTool==1||overviewTool==2){
            fromItem=pos;fromHole=n;DrawOverview();return;
        }
        if(overviewTool==0){
            int next=gem.tier+1;
            var a=sim.Gems[gem.id];
            while(next<5&&!SimEngine.Available(a,next))next++;
            if(next>=5){overviewMessage.Text="已达最高档或为固定强化";return;}
            SimEdit(()=>{gem.tier=next;},"已升级强化");
        }else{
            bool curse=sim.Gems[gem.id].pool=="邪异·负面";
            if(!curse&&gem.curse==null){overviewMessage.Text="此孔没有邪异效果";return;}
            SimEdit(()=>{if(curse)plan.bag[pos].gems[n]=null;else{gem.curse=null;gem.curseTier=0;}},"已净化强化");
        }
        ResetInstall();DrawOverview();
    }

    Button CurrentAugmentButton(Augment a,int tier){
        var row=G(null,new[]{simLow?37.0:46,-1,16});
        double size=simLow?32:40;
        At(row,HudImage(CogArt(a,tier),size,size));
        var details=G(new[]{-1.0,-1});details.Margin=M(3,1,1,1);
        var top=G(null,new[]{simTight?51.0:57,-1});
        var badge=B(HudText("当前所选",simTight?10.5:11.5,"#321E0C"),"#F6CE7B",null,2,M(1,0,1,1));
        badge.VerticalAlignment=VerticalAlignment.Center;At(top,badge);
        var stat=a.rows.First(r=>TierValue(r,tier)!="—");
        string from=GemSource(a),label=stat.label;
        int split=label.IndexOf(" · ",StringComparison.Ordinal);
        if(split>=0){
            if(from==label)from=label.Substring(0,split);
            label=label.Substring(split+3);
        }
        var name=T(from,simTight?11:12,White,true);name.Margin=M(5,0,0,0);
        At(top,name,0,1);At(details,top);
        // Keep the tier and numeric value readable even when the effect label is long.
        string grade=GemGrade(a.id,tier),value=TierValue(stat,tier),color=GemInk(a.id,tier);
        string detail=from==label?"":label;
        double font=simTight?11:12;
        var amount=new DockPanel{HorizontalAlignment=HorizontalAlignment.Left};
        var gradeText=T(grade,font,color,true);gradeText.Margin=M(0,0,7,0);
        var valueText=T(value,font,color,true);valueText.Margin=M(detail==""?0:5,0,0,0);
        DockPanel.SetDock(valueText,Dock.Right);
        amount.Children.Add(gradeText);amount.Children.Add(valueText);amount.Children.Add(T(detail,font,color));
        At(details,amount,1);
        At(row,details,0,1);At(row,HudText("›",18,HudGold),0,2);
        var source=HudControl("当前所选",row,()=>OpenGemPicker(a));
        source.Background=Blend("#52391E","#231D21");source.BorderBrush=C("#F2C273");source.BorderThickness=M(1,1,1,1);
        source.Padding=M(2,1,1,1);
        System.Windows.Automation.AutomationProperties.SetHelpText(source,from+"  "+grade+"  "+detail+" "+value+"。点击更换强化，拖入孔位镶嵌，右击取消选择。");
        DynamicHint(source,()=>OverviewHint(new SimStone{id=a.id,tier=tier},null,
            "当前所选","点击更换强化，拖入孔位镶嵌，右击取消选择"));
        EnableDrag(source,new SocketDrag{Owner=this,Tool=-2});
        return source;
    }
    Border OverviewTools(){
        bool staged=pendingAugment!=null;
        var belt=G(null,new[]{simTight?105.0:125,-1,staged?simTight?276:simSmall?302:326:simTight?134:186});
        belt.Margin=M(10,4,10,5);
        var choose=SimBtn(staged?"重选强化":"选择强化",()=>OpenGemPicker(pendingAugment),true,"打开强化候选");
        choose.Margin=M(0,0,9,0);choose.MinHeight=31;
        At(belt,choose);
        var copy=Stack();copy.VerticalAlignment=VerticalAlignment.Center;
        string lead=staged?(simScope==0?"单孔  ·  连续镶嵌":"待镶嵌  ·  "+scopeNames[simScope]):overviewTool<0?"强化与工具":"强化"+toolNames[overviewTool]+"工具";
        string info=staged?simScope==2?"点击任一孔，覆盖全身 "+simulation.Holes+" 孔":simScope==1?"点击目标装备的任一孔，覆盖整件":"左键镶嵌，右键取消选择":
            overviewTool<0?"点击孔位选择强化，拖动交换，右击取下":fromItem<0?toolHints[overviewTool]:"已选第 "+(fromItem+1)+" 格第 "+(fromHole+1)+" 孔，请点目标孔";
        copy.Children.Add(T(lead,12.5,staged?HudGold:White,true));
        overviewMessage=T(info,simTight?10.5:11.5,staged&&simScope!=0?SimWarning:"#CFC0D0");
        overviewMessage.ToolTip=info;copy.Children.Add(overviewMessage);At(belt,copy,0,1);
        if(staged){
            if(simulation.Holes==0)OverviewNotice("强化已选，添加装备后继续");
            var row=G(null,new[]{-1.0,simTight?66:76});
            At(row,CurrentAugmentButton(pendingAugment,pendingTier));
            var cancel=SimBtn("取消选择",CancelOverviewSelection,false,"右键也可取消选择，已镶嵌的强化会保留",simTight?11:12);
            cancel.Padding=M(1,2,1,2);cancel.Margin=M(6,0,0,0);cancel.MinHeight=simLow?28:32;
            At(row,cancel,0,1);At(belt,row,0,2);
        }else{
            var tools=G(null,new[]{-1.0,-1,-1,-1});
            for(int i=0;i<4;i++){
                int k=i;string id="dark_carnival_socket_tool_"+toolImages[k];
                var art=HudImage(id,simTight?30:41,simTight?29:41);
                var b=HudControl("强化"+toolNames[k]+"工具",art,()=>{
                    overviewTool=overviewTool==k?-1:k;fromItem=fromHole=-1;DrawOverview();
                });
                if(overviewTool==k){b.Background=C("#634934");b.BorderThickness=new Thickness(1);b.BorderBrush=C(HudGold);}
                EnableDrag(b,new SocketDrag{Owner=this,Tool=k});HudHint(b,Art(id),"强化"+toolNames[k]+"工具",toolHints[k]+"\n点击工具或拖到目标强化。");
                At(tools,b,0,i);
            }
            At(belt,tools,0,2);
        }
        var box=B(belt,null,"#4D3D3E");box.Background=HudTexture("ability_bg");return box;
    }
    sealed class BonusGroup {
        public string Name,Icon;
        public Dictionary<string,double> Values=new Dictionary<string,double>();
        public Dictionary<string,string> Units=new Dictionary<string,string>();
        public void Add(Augment a,double[] values){
            for(int i=0;i<a.rows.Length;i++){
                var row=a.rows[i];if(values[i]==0)continue;
                string unit=SimEngine.TierUnit(row),key=row.label+"|"+unit;
                if(!Values.ContainsKey(key))Values[key]=0;
                Values[key]+=values[i];Units[key]=unit;
            }
        }
    }
    Border OverviewTotals(){
        StackPanel side;var scroll=SimScroll(out side,"强化总计");
        var groups=new Dictionary<string,BonusGroup>();var bad=new BonusGroup{Name="邪异"};
        for(int i=0;i<6;i++){
            for(int n=0;n<plan.bag[i].gems.Length;n++){
                var g=plan.bag[i].gems[n];if(g==null)continue;var fx=simulation.Slots[i].Stones[n];var a=sim.Gems[g.id];
                if(g.curse!=null)bad.Add(sim.Gems[g.curse],sim.Effective(g.curse,g.curseTier,0));
                if(fx.Locked!=null)continue;
                if(a.pool=="邪异·负面"){bad.Add(a,fx.Values);continue;}
                bool local=a.pool=="通用装备"||a.id==SimEngine.Acorn;
                string title=local?(i+1)+"  "+index[plan.bag[i].item].name:GemOwner(a);
                BonusGroup group;
                if(!groups.TryGetValue(title,out group)){
                    group=groups[title]=new BonusGroup{Name=title,Icon=local?plan.bag[i].item:GemArt(a)};
                }
                group.Add(a,fx.Values);
            }
        }
        var titleText=T("所有强化",14,HudGold,true);titleText.Margin=M(0,0,0,2);side.Children.Add(titleText);
        var usage=T("已镶嵌   "+simulation.Used+" / "+simulation.Holes,11.5,Muted);usage.Margin=M(0,0,0,4);side.Children.Add(usage);
        if(simulation.Locked!=0){
            var locked=Wrap("已停用   "+simulation.Locked+" 孔",11,SimWarning);
            locked.ToolTip=String.Join("\n",simulation.Alerts);side.Children.Add(locked);
        }
        if(bad.Values.Count>0)AppendBonus(side,bad,true);
        var summary=T("强化总计",13,HudGold,true);summary.Margin=M(0,8,0,3);side.Children.Add(summary);
        if(groups.Count==0)side.Children.Add(T("暂无生效的正面强化",11,HudDim));
        foreach(var group in groups.Values)AppendBonus(side,group,false);
        overviewTotalsScroll=scroll;
        var box=G(new[]{-1.0,simLow?34:39});
        scroll.Margin=M(simTight?7:13,PreviousSimPage==null?17:simLow?29:24,7,3);At(box,scroll);
        var clear=SimBtn("清空所有强化",ClearAllAugments,false,
            "取下六格装备的全部强化和邪异，保留装备、纪念品及模拟条件。可一次撤销。",simTight?11:12);
        clear.Margin=M(simTight?6:11,2,simTight?6:11,4);clear.Padding=M(2,1,2,1);clear.MinHeight=24;
        clear.Foreground=C("#F5B59F");clear.BorderBrush=C("#78534C");clear.Background=C("#33212A");
        SimState(clear,simulation.Used>0);At(box,clear,1);
        return B(box,"#D608090E","#493E35");
    }
    void AppendBonus(StackPanel side,BonusGroup group,bool negative){
        var line=G(null,new[]{group.Icon!=null?26.0:0,-1});line.Margin=M(0,7,0,3);
        if(group.Icon!=null)At(line,HudImage(group.Icon,21,20,Stretch.UniformToFill));
        At(line,Wrap(group.Name,11.5,negative?"#FF5B56":White),0,1);side.Children.Add(line);
        foreach(var pair in group.Values){
            var desc=Wrap("",11,HudInk);desc.LineHeight=16;
            AddInline(desc,pair.Key.Split('|')[0]+"  ","#D0CBD6");
            AddInline(desc,SimEngine.Signed(pair.Value)+group.Units[pair.Key],negative?"#FF5953":"#E4F0FF",true);
            side.Children.Add(desc);
        }
    }

}
}
