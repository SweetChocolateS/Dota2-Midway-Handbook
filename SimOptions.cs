using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace MidwayAtlas {
public partial class Atlas {
    void CloseSimLayer(){
        if(overviewBody!=null)HideSelector();else HideSimPopup();
    }
    void HideSimPopup(){
        activeSocketDrag=null;
        if(simPopup!=null){simPopup.Children.Clear();simPopup.Visibility=Visibility.Collapsed;simPopup.Background=C("#CE10181F");}
        if(overviewBody!=null){overviewBody=null;overviewScroll=overviewTotalsScroll=null;simScope=0;}
        ResetInstall();
    }
    StackPanel SimDialog(string label,double width,UIElement top=null,UIElement bottom=null){
        simPopup.Children.Clear();simPopup.Visibility=Visibility.Visible;
        var card=G(new[]{42.0,top==null?0:42,-1,bottom==null?0:44});
        var head=G(null,new[]{-1.0,35});
        At(head,T(label,16,White,true));
        var exit=SimBtn("×",HideSimPopup,false,"关闭  ·  Esc",17);exit.Padding=M(2,0,2,0);At(head,exit,0,1);
        At(card,head);
        if(top!=null)At(card,top,1);
        StackPanel list;
        var scroll=SimScroll(out list,label);scroll.Margin=M(0,6,0,5);At(card,scroll,2);
        if(bottom!=null)At(card,bottom,3);
        var frame=B(card,"#201F2B","#86704F",3,M(16,6,16,9));
        frame.MaxWidth=width;frame.MaxHeight=635;frame.Margin=M(14,simLow?5:19,14,simLow?5:19);
        At(simPopup,frame);exit.Focus();
        return list;
    }
    void SimChooseHero(){
        TextBox box=null;StackPanel choices=null;Hero match=null;
        Action fill=()=>{
            if(choices==null)return;choices.Children.Clear();string q=box.Text.Trim();
            var heroes=db.heroes.Where(h=>Has(h.name,q)||Has(h.english,q)||h.aliases.Any(alias=>Has(alias,q)))
                .OrderBy(h=>h.id==plan.hero?0:1).ThenBy(h=>h.name,StringComparer.Create(CN,false)).ToArray();
            match=heroes.FirstOrDefault();
            var grid=new UniformGrid{Columns=simTight?4:5};
            foreach(var h in heroes){
                var row=G(null,new[]{simTight?39.0:48,-1});var face=Pic(h.name,simTight?34:42,simTight?24:28);face.HorizontalAlignment=HorizontalAlignment.Left;At(row,face);
                var title=Wrap(h.name,simTight?12:13,h.id==plan.hero?Gold:White);At(row,title,0,1);
                var b=SimRow("选择 "+h.name,row,()=>LoadSimHero(h.id),h.id==plan.hero,h.english);
                b.MinHeight=48;b.Margin=M(0,0,6,6);b.Padding=M(6,5,6,5);
                grid.Children.Add(b);
            }
            choices.Children.Add(grid);
            if(match==null)choices.Children.Add(Wrap("没有找到该英雄，请换个名字或拼音。",13));
        };
        var search=SimSearch("搜索英雄名、别名或拼音",out box,fill);
        choices=SimDialog("选择模拟英雄   ·   "+db.heroes.Length,910,search);fill();
        box.KeyDown+=(s,e)=>{if(e.Key==Key.Enter&&match!=null){e.Handled=true;LoadSimHero(match.id);}};
        box.Focus();
    }
    void SimHelp(){
        var view=SimDialog("强化模拟  ·  使用说明",650);
        string[][] sections={
            new[]{"选择英雄与物品","点击左上角的头像换英雄。点击物品栏空格选择成装、古董或散件，连续选装会依次填入空格。单击已有装备查看详情，双击换装，右击或点「卸下（右键）」卸下。孔数按配方中的基础散件数量计算，卷轴不占孔。"},
            new[]{"选择强化","点「选择强化」，可按技能、被动、先天、神杖或魔晶筛选。选好品级会进入「所有强化」。悬停已装孔查看实际强化，悬停空孔预览当前所选。点击目标孔或把高亮卡片拖入孔内即可镶嵌。单孔模式可连续点孔。点右下角「当前所选」可重选强化。右击页面或点「取消选择」可结束选择，保留已经镶嵌的强化。"},
            new[]{"所有强化","每列是一件装备，右侧统计生效的强化与邪异。右下角可逐步撤销、重做。「清空所有强化」取下六格内全部强化和邪异，一次撤销就能恢复。结束选择后拖动强化可换孔，右击取下。点装备图标回到该装备的详情，可清空或净化本件。底部工具从左到右为升级、复制、提取和净化。点复制或提取后，先点来源孔，再点目标孔。关闭神杖、魔晶或移除纪念品后，相关强化留在孔内，恢复条件后重新生效。"},
            new[]{"返回与关闭","点右上角「返回上一页」回到上一个界面。比如从空孔进入选择强化，返回时仍能看到刚才的孔。点它右边的 × 直接回到强化模拟主页面，已完成的修改会保留。"},
            new[]{"查看详情","悬停技能、物品和纪念品查看属性，点击可固定到右侧。右击技能或纪念品直接打开对应的强化。点击生命条或魔法条查看英雄属性。技能左下角圆标为最大充能数，右上角乘号为已装强化数量。点「更多详情」或按 Alt 展开数值，点「数值对比」查看计算依据。"},
            new[]{"模拟极限配装","在选装列表中可以连续选择同一件装备。「本件」或「全身」会覆盖相应的所有孔，只对下一次镶嵌生效。缺少对应主动或属性的强化仍占孔，换到合适装备后生效。增幅只放大同件适用强化，多个增幅相加，额外充能独立计算。"},
            new[]{"模拟条件","点上方「模拟条件」设置本次命中、层数、击杀数量和特殊开关。相关装备和纪念品会自动加入所需的面板或目标数值。同一次模拟的普攻伤害等输入由各项共用。"},
            new[]{"纪念品与特殊效果","点右下角「选择纪念品」，再点「选择强化」可挑选对应强化。取消后原孔保留，重新选中会恢复。特殊页的邪异效果可放进空孔，也可以附在已有强化上，单孔再点同档可移除。事件强化使用固定值。"},
            new[]{"数值与等级","英雄等级和技能等级分开设置，技能默认按满级显示。基础列取当前所学等级，模拟值计入技能等级强化、装备和纪念品。悬停数值查看来源。「仅变化」可找出受影响的数值。按提示切换装备形态、祈求者元素与手杖开关。"},
            new[]{"模拟范围","这里计算手册版本的面板参数。技能伤害为减免前数值。依赖敌人、命中次数、随机触发、位置或战斗过程的效果以各自的比例、条件和单次数值显示。需额外计入的英雄属性可在等级设置中补入。"},
            new[]{"存档与操作","每位英雄单独保存在本机，不改变收集记录。Ctrl+M 进入或退出，数字 1 至 6 切换物品格，Ctrl+F 搜索强化，Ctrl+Z 撤销，Ctrl+Y 重做。Esc 关闭弹层或返回手册。"}
        };
        foreach(var x in sections){
            var n=T(x[0],14,Gold,true);n.Margin=M(0,9,10,3);view.Children.Add(n);
            var p=Wrap(x[1],13,Muted);p.Margin=M(0,0,12,8);view.Children.Add(p);
        }
    }
    void PickGemFilter(){
        if(simGemTab==1){SimHelp();return;}
        if(simGemTab==2&&plan.relics.Count==0){OpenPool(true);SimNotice("请先选择纪念品");return;}
        var pane=SimDialog("筛选强化",520);
        Action<string> pick=id=>{simSkill=id;HideSimPopup();simIgnore=true;gemFind.Clear();simIgnore=false;RenderSimGems();gemScroll.ScrollToTop();};
        var all=SimBtn("显示全部",()=>pick(""),simSkill=="");all.Margin=M(0,0,6,8);pane.Children.Add(all);
        var cols=new UniformGrid{Columns=2};pane.Children.Add(cols);
        if(simGemTab==3){
            foreach(var k in new[]{"邪异·负面","事件 NPC"}){
                var b=SimBtn(k,()=>pick(k),simSkill==k);b.Margin=M(0,0,5,5);cols.Children.Add(b);
            }
            return;
        }
        if(simGemTab==0){
            foreach(string filter in new[]{"被动","先天","神杖","魔晶"}){
                int total=SimChoices().Count(a=>filter=="被动"?sim.IsPassive(a):filter=="先天"?a.skills.Any(k=>sim.Skills[k].kind=="先天"):a.pool==filter);
                if(total==0)continue;
                var type=SimBtn(filter+"强化  ·  "+total,()=>pick(filter),simSkill==filter);
                type.Margin=M(0,0,6,6);cols.Children.Add(type);
            }
        }
        var keys=simGemTab==0?simulation.Skills.Select(s=>s.Id):plan.relics.AsEnumerable();
        foreach(var id in keys){
            int count=SimChoices().Count(g=>g.skills.Contains(id));if(count==0)continue;
            string name=simGemTab==0?sim.Skills[id].name:sim.Relics[id].name;
            var row=G(null,new[]{34.0,-1,25});var pic=Pic(id,27,25);pic.HorizontalAlignment=HorizontalAlignment.Left;At(row,pic);At(row,T(name,12),0,1);
            At(row,SimRight(count.ToString(),11,SimMint),0,2);
            var b=SimRow(name,row,()=>pick(id),simSkill==id,simGemTab==0?sim.SkillKind(id):name);b.Margin=M(0,0,6,6);cols.Children.Add(b);
        }
    }
    Grid SimCounter(string title,int current,int maximum,int minimum,Action<int> change,string art=null,string note=null){
        var holder=G(null,new[]{art!=null?37.0:0,-1,32,55,32,65});
        if(art!=null){var icon=Pic(art,27,27);icon.HorizontalAlignment=HorizontalAlignment.Left;At(holder,icon);}
        var names=Stack();names.VerticalAlignment=VerticalAlignment.Center;
        names.Children.Add(T(title,13,White,true));if(note!=null)names.Children.Add(T(note,11,Muted));
        At(holder,names,0,1);
        var val=T(current.ToString(),14,Gold,true);val.HorizontalAlignment=HorizontalAlignment.Center;At(holder,val,0,3);
        int n=current;Button down=null,up=null,full=null;
        Action<int> set=i=>{n=SimEngine.Clamp(i,minimum,maximum);val.Text=n.ToString();SimState(down,n>minimum);SimState(up,n<maximum);change(n);};
        down=SimBtn("−",()=>set(n-1),false,title+" 减一级",14);up=SimBtn("+",()=>set(n+1),false,title+" 加一级",14);
        full=SimBtn("满级",()=>set(maximum),false,title+" 设为 "+maximum+" 级");full.Margin=M(7,0,0,0);
        Label(down,title+" 减一级");Label(up,title+" 加一级");Label(full,title+" 满级");
        At(holder,down,0,2);At(holder,up,0,4);At(holder,full,0,5);SimState(down,n>minimum);SimState(up,n<maximum);
        holder.Margin=M(5,5,9,6);return holder;
    }
    void ShowSimConditions(){
        var inputs=sim.Conditions(plan).ToList();
        var meters=new Dictionary<SimCondition,TextBox>();
        var actions=G(null,new[]{-1.0,98,112});
        var notice=T("按当前英雄、物品和纪念品列出可设置的条件",11,Muted);At(actions,notice);
        var panel=SimDialog(SimHero.name+"  ·  模拟条件",637,null,actions);
        var note=Wrap("填入用于本次换算的整数。保留默认值可查看基础面板。叠层和击杀上限会随强化自动调整。",12,Muted);
        note.Margin=M(3,0,9,7);panel.Children.Add(note);
        string previous=null;
        foreach(var x in inputs){
            if(previous!=x.Group){
                var heading=G(null,new[]{34.0,-1});var icon=Pic(x.Icon,26,23);icon.HorizontalAlignment=HorizontalAlignment.Left;
                At(heading,icon);At(heading,T(x.Group,13,Gold,true),0,1);
                var frame=B(heading,"#26333E",null,4,M(7,4,7,4));frame.Margin=M(0,5,8,2);panel.Children.Add(frame);previous=x.Group;
            }
            var row=G(null,new[]{-1.0,77,32,93,32});row.Margin=M(9,4,11,4);At(row,T(x.Title,12.5,White),0,0);
            string unit=x.Max==1?"0 关 / 1 开":x.Max<99999?"0 至 "+x.Max:"";
            At(row,T(unit,11,Soft),0,1);
            var field=new TextBox{Text=SimEngine.Input(plan,x.Id,x.Initial).ToString(),Background=C(SimInset),BorderBrush=C(Line),Foreground=C(SimMint),CaretBrush=C(Gold),Padding=M(4,4,4,4),Margin=M(5,0,5,0),FontSize=13,TextAlignment=TextAlignment.Center};
            Label(field,x.Group+" "+x.Title);At(row,field,0,3);meters[x]=field;
            Action<int> offset=delta=>{int value;if(!Int32.TryParse(field.Text,out value))value=x.Initial;field.Text=SimEngine.Clamp(SimEngine.Clamp(value,0,x.Max)+delta,0,x.Max).ToString();};
            At(row,SimBtn("−",()=>offset(-1),false,x.Title+" 减少"),0,2);
            At(row,SimBtn("+",()=>offset(1),false,x.Title+" 增加"),0,4);panel.Children.Add(row);
        }
        var reset=SimBtn("恢复默认",()=>{foreach(var m in meters)m.Value.Text=m.Key.Initial.ToString();});
        reset.Margin=M(0,0,8,0);At(actions,reset,0,1);
        var ok=SimBtn("应用条件",()=>{
            var next=plan.Clone();string focus="";
            foreach(var pair in meters){
                var x=pair.Key;int v;
                if(!Int32.TryParse(pair.Value.Text,out v)||v<0||v>x.Max){
                    notice.Text="请输入 0 到 "+x.Max+" 的整数";notice.Foreground=C(SimWarning);pair.Value.Focus();pair.Value.SelectAll();pair.Value.BringIntoView();return;
                }
                if(v!=SimEngine.Input(plan,x.Id,x.Initial)&&focus==""){
                    if(x.Id.StartsWith("@"))focus=x.Id.Split('.')[0];
                    else if(sim.Relics.ContainsKey(x.Icon)||sim.Skills.ContainsKey(x.Icon))focus=x.Icon;
                }
                if(v==x.Initial)next.conditions.Remove(x.Id);
                else next.conditions[x.Id]=v;
            }
            if(next.hero=="invoker"&&SimEngine.OrbKeys.Sum(key=>SimEngine.Input(next,key))>3){
                notice.Text="冰、雷、火的环绕元素合计最多 3 个";notice.Foreground=C(SimWarning);
                var invalid=meters.First(m=>SimEngine.Orb(m.Key.Id)>0&&SimEngine.Input(next,m.Key.Id)>0).Value;
                invalid.Focus();invalid.SelectAll();invalid.BringIntoView();return;
            }
            int count=inputs.Count(x=>next.conditions.ContainsKey(x.Id));
            HideSimPopup();SimEdit(()=>{plan=next;SimFocus(focus);},"已应用 "+count+" 项自定义条件");
        },true);At(actions,ok,0,2);
    }
    void ShowSimLevels(){
        var draft=plan.Clone();
        var bottom=G(null,new[]{-1.0,106,108});
        var hint=T("技能默认跟随上限，额外等级由镶嵌自动计算",11,Muted);At(bottom,hint);
        var fields=new TextBox[3];
        Func<bool> capture=()=>{
            for(int i=0;i<3;i++){
                int n;
                if(fields[i]==null)continue;
                if(!Int32.TryParse(fields[i].Text,out n)||n< -9999||n>99999){
                    hint.Text="附加属性填写 -9999 到 99999 的整数";hint.Foreground=C(SimWarning);fields[i].Focus();return false;
                }draft.bonus[i]=n;
            }return true;
        };
        Action fill=null;
        var reset=SimBtn("技能全满",()=>{if(!capture())return;draft.ranks.Clear();fill();});reset.Margin=M(0,0,7,0);
        var ok=SimBtn("应用",()=>{
            if(!capture())return;
            HideSimPopup();SimEdit(()=>{plan=draft;SimFocus("");},"已更新 "+SimHero.name+" 的等级与附加属性");
        },true);At(bottom,reset,0,1);At(bottom,ok,0,2);
        var panel=SimDialog(SimHero.name+"  ·  等级与属性设置",630,null,bottom);
        fill=()=>{
            panel.Children.Clear();
            panel.Children.Add(SimCounter("英雄等级",draft.level,30,1,n=>draft.level=n,null,"影响成长属性与按英雄等级变化的效果"));
            panel.Children.Add(SimCounter("属性加成",draft.attributes,7,0,n=>draft.attributes=n,null,"每级 +2 全属性"));
            var more=G(null,new[]{-1.0,-1,-1});more.Margin=M(5,4,10,8);
            for(int i=0;i<3;i++){
                var cell=G(null,new[]{70.0,-1});At(cell,T("额外"+simStats[i],12,Muted));
                var field=fields[i]=new TextBox{Text=draft.bonus[i].ToString(),Background=C(SimInset),BorderBrush=C(Line),Foreground=C(White),CaretBrush=C(Gold),Padding=M(6,4,6,4),Margin=M(0,0,7,0),FontSize=12};
                Label(field,"额外"+simStats[i]);At(cell,field,0,1);At(more,cell,0,i);
            }panel.Children.Add(more);
            if(draft.hero=="invoker"){
                foreach(bool staff in new[]{true,false}){
                    var row=G(null,new[]{131.0,-1});row.Margin=M(5,4,10,6);At(row,T(staff?"神杖 · 选择元素":"魔晶 · 选择元素",12));
                    var opts=SimTabs(new[]{"冰","雷","火"},(staff?draft.scepterOrb:draft.shardOrb)-1,i=>{
                        if(!capture())return;
                        if(staff){draft.scepter=true;draft.scepterOrb=i+1;}else{draft.shard=true;draft.shardOrb=i+1;}
                        fill();
                    });
                    At(row,opts,0,1);panel.Children.Add(row);
                }
            }
            if(draft.relics.Contains(SimEngine.Relic+"chilling_cane")){
                var mode=SimTabs(new[]{"手杖关闭","手杖开启"},draft.cane?1:0,i=>{if(!capture())return;draft.cane=i==1;fill();});
                mode.Margin=M(5,6,10,7);panel.Children.Add(mode);
            }
            var line=B(null,Line);line.Height=1;line.Margin=M(5,6,10,6);panel.Children.Add(line);
            foreach(var skill in db.augmentPools[draft.hero].skills){
                string id=skill.id;if(!sim.SkillReady(draft,id)||sim.RankKey(id)!=id)continue;
                int cap=sim.Cap(draft,id);if(cap<=1)continue;
                int now=sim.Rank(draft,id);
                var peers=db.augmentPools[draft.hero].skills.Where(x=>sim.RankKey(x.id)==id&&x.id!=id).Select(x=>x.name).ToArray();
                string note=peers.Length==0?null:"联动 "+String.Join("、",peers);
                var adjust=SimCounter(skill.name,now,cap,1,n=>{if(n==cap)draft.ranks.Remove(id);else draft.ranks[id]=n;},id,note);
                panel.Children.Add(adjust);
            }
        };
        fill();
    }
}
}
