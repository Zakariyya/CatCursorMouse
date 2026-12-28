using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
namespace CatCursorDesktop {
 partial class CatAppContext {
  // A native title-bar drag runs its own modal message loop. LocationChanged
  // covers movement, WM_TIMER continues animation while the mouse is held still.
  internal static void AnimateDuringMove(Form form,Action frame){
   var timer=new System.Windows.Forms.Timer{Interval=8};
   timer.Tick+=(s,e)=>frame();
   form.ResizeBegin+=(s,e)=>{timer.Start();frame();};
   form.LocationChanged+=(s,e)=>{if(timer.Enabled)frame();};
   form.ResizeEnd+=(s,e)=>{timer.Stop();frame();};
   form.Disposed+=(s,e)=>timer.Dispose();
  }
  sealed class Dashboard:Form {
   readonly CatAppContext app;
   readonly Color ink=Color.FromArgb(43,39,34),muted=Color.FromArgb(102,97,88),paper=Color.FromArgb(250,249,245),
    honey=Color.FromArgb(255,201,81),cream=Color.FromArgb(255,237,192);
   readonly Font normal,small,bold,title;
   readonly Image[] art=new Image[2];
   readonly float zoom;
   int page;
   // Each entry owns its label, preview and trigger details.
   sealed class Act {
    public readonly string Name,Key,Fallback;
    public readonly string[] Lines;
    public Act(string name,string key,params string[] lines){Name=name;var parts=key.Split('/');Key=parts[0];Fallback=parts.Length>1?parts[1]:key=="shadow"?"pawBoth":key;Lines=lines;}
   }
   static readonly string[] sections={"日常表演","光标互动","毛球游戏","桌面探索","消息互动"};
   int group;
   static readonly Act[][] acts={
    new[]{
     new Act("喵叫","meow","跟随时按音量键，或直接点此表演。","自由活动可开启偶尔喵叫。播放媒体时静音。"),
     new Act("滚动","roll","跟随模式下滚动鼠标滚轮。","持续滚动会延长翻滚，停下后收尾。"),
     new Act("伸懒腰","stretch","自由活动时偶尔自己伸展。","跟随时按住左键拖动也会伸展。"),
     new Act("加载转圈","loading","点击这个动作主动表演。","适合观察猫咪原地转圈的姿势。"),
     new Act("呼噜转圈","purr360","跟随时轻轻来回晃动鼠标。","自由活动时，越亲近越常主动转圈。"),
     new Act("眩晕倒地","spinFall","跟随时用力来回晃动鼠标。","自由活动时咬住指针后停下也会触发。"),
     new Act("睡觉","sleep","空闲时可能趴下睡觉。","自由活动时通常睡 45～120 秒，互动可打断。"),
     new Act("睡醒伸展","wake","自由活动自然醒来时伸展约 2.8 秒。","也可以单独点选，观察醒来时的动作。"),
     new Act("左爪轻拍","pawLeft","跟随时按鼠标左键。","自由活动时也会偶尔主动抬左爪。"),
     new Act("右爪轻拍","pawRight","跟随时按鼠标右键。","自由活动时也会偶尔主动抬右爪。"),
     new Act("双爪扑拍","pawBoth","跟随时按鼠标中键。","拍毛球、探索窗沿或收到提醒时也会用双爪。"),
     new Act("抓影子","shadow","自由活动时随机出现，性格活泼更常见。","先抬起前身低头看，再用双爪扑向地面。")
    },
    new[]{
     new Act("目光跟随","look/idle","自由活动时慢慢把鼠标靠近休息或走路的猫。","视线先动，头随后左右转动、抬起或低下。"),
     new Act("追咬光标","catch/pawBoth","自由活动时在同一区域快速往返晃动。","约半秒内反复折返，别按键、拖动或滚动。","猫会跑过来咬住指针，停下后松嘴。"),
     new Act("主动追猎","hunt/pawLeft","自由活动时偶尔把指针当成玩具。","没有处于躲避期时，靠近后会伸爪拍一下。"),
     new Act("拖起小猫","lift/roll","自由活动时用左键按住猫咪拖动。","拖动越远，身体翻滚越明显。"),
     new Act("甩出翻滚","throw/roll","拖动小猫后快速松开左键。","按最近一段轨迹计算速度，越快滚得越远。"),
     new Act("碰壁反弹","bounce/roll","朝屏幕边缘甩出小猫。","撞到边缘后弹回，逐渐慢下来再起身。"),
     new Act("小跑避让","dodge/walk","自由活动时 45 秒内有效甩猫 5～10 次。","接下来约 22～42 秒，慢慢靠近会让它跑开。"),
     new Act("受惊飞奔","flee/run","躲避期间快速向小猫移动鼠标。","甩得越频繁，跑得越快，也越容易突然飞奔。"),
     new Act("回头张望","glance/purr360","逃开后边走边回头看光标。","确认安全后转回前方，放慢脚步再转向。"),
     new Act("边跑边叫","runningCall/meow","开启偶尔喵叫，反复甩猫后用光标追近。","每次触发躲避有 18% 机会跑着叫一声。","两次随机叫声至少间隔 8 秒，媒体播放时静音。"),
     new Act("停步喵叫","stoppedCall/meow","开启偶尔喵叫，光标靠近触发躲避。","有 12% 机会在回头、减速、停稳后叫一声。","同一次逃跑不会叫两次，继续追赶会打断。"),
     new Act("再次逃跑","again/run","刚跑开时继续追近，可能再冲刺一段。","即使没有继续追，受惊的小猫也可能再跑。")
    },
    new[]{
     new Act("翻找毛球","search/pawLeft","自由活动时没有毛球，偶尔会去屏幕边寻找。","有时会先找错几个地方，停下或伸爪试探。"),
     new Act("双爪拖回","pull/pawBoth","找到球后，前爪先伸出屏幕。","小猫倒退，把毛球夹在两只前爪之间带回来。"),
     new Act("追球轻拍","bat/pawLeft","场上有毛球时，小猫会跑近再伸爪。","拍中后可能继续追球，接触时恢复完全可见。"),
     new Act("拖球投掷","toss/pawRight","自由活动时按住毛球拖动，松手时轻甩。","用力朝边缘甩可以丢出屏幕，不计入甩猫次数。"),
     new Act("一爪拍出屏","strike/pawBoth","每次小猫决定拍球时，有 12% 机会尝试。","爪子碰到球后，向较近的左右边缘打出去。"),
     new Act("出屏捡回","fetch/pawBoth","你把毛球丢出屏幕时，约 58% 的机会触发。","它跑到球离开的那一侧，伸爪捡回。"),
     new Act("丢球后洗脸","lost/stretch","球出屏且没有去捡时，可能会触发。","先望向球离开的方向，再看你一眼，低头理爪。"),
     new Act("毛球渐隐","fade/pawLeft","猫咪或你最后一次碰球后开始倒计时。","靠近时逐渐变清晰，走远后继续淡出。","靠近不重置计时，到期消失，触球才重新计时。"),
     new Act("图标找球","icon/pawLeft","在跟随模式下开启「空闲后自行玩耍」。","空闲且找到合适的桌面图标时，可能从图标后拖出毛球。")
    },
    new[]{
     new Act("悠闲散步","walk/walk","自由活动或跟随模式空闲玩耍时自行选择路线。","沿屏幕内的空地散步，偶尔换方向。"),
     new Act("短途快跑","run/run","自由活动时随机选中远处目标。","也可能在散步途中小跑，收步后休息。"),
     new Act("坐下休息","sit/sit","跟随时停止移动，或自动散步后休息。","停留一会儿后，身体从站立慢慢转为坐姿。"),
     new Act("趴下入睡","lieDown/lieDown","自由活动随机选中睡眠时先趴下。","接着进入睡眠，待自然醒来再伸展。"),
     new Act("睡中动耳","twitch/sleep","自由活动时，在睡着的小猫旁轻移光标。","它可能动一下耳朵，微微睁眼后继续睡。"),
     new Act("沿窗漫步","ledge/walk","保留一段可见的窗口上边缘。","上方空间充足、没有被遮挡时可能沿边散步。"),
     new Act("横线探路","probe/walk","自由活动时可能沿软件里的长横线走。","仅在本机识别，纹理复杂或移动时可能看不清。"),
     new Act("弹窗惊逃","alarm/run","非全屏窗口新弹出或切到前台时盖住了小猫。","有 10% 机会向随机方向跑开。移动、缩放或最大化不触发。"),
     new Act("停步探路","halt/walk","沿窗口或界面横线行走时，脚下的支撑突然消失。","先停下来，放弃原路线，再继续自由活动。"),
     new Act("跨窗跳跃","jump/pawBoth","把两个有上方余量的窗口并排放置。","高度相近、距离合适时，有机会蹬地跳过去。"),
     new Act("探索新窗口","explore/stretch","自由活动时出现新窗或可见上沿大幅变化。","温和 55%、活泼 85%、高冷 30%，冷却 24 秒。","上方需留够空间，移动或关闭窗口会中断探索。")
    },
    new[]{
     new Act("竖耳听声","listen/stretch","发现值得探索的新窗口或任务栏提醒时。","耳朵先动，接着抬头转向目标。"),
     new Act("拍消息图标","tap/pawBoth","开启新消息提醒后，首次响应会拍两下图标。","只观察可见任务栏的闪烁或橙色变化，不点击。","各图标独立计时，闪烁优先，持续亮起每 5 分钟提醒一次。"),
     new Act("图标打盹","nap/sleep","新消息提醒时，偶尔会趴在图标上打个短盹。","包含趴下与醒来共约 5.5～8 秒，鼠标靠近会让开。"),
     new Act("扑闪光","pounce/pawBoth","新消息提醒时，可能把闪烁的图标当作影子。","抬起前身看准图标，双爪扑下，然后离开。"),
     new Act("低头嗅探","sniff/stretch","新消息提醒时，可能凑近图标闻两下。","鼻尖轻轻起伏，尾巴抬起，随后走开。"),
     new Act("走开又偷看","peek/purr360","新消息提醒时，可能先低头观察图标。","走开两步，转头偷看一眼，再继续离开。")
    }
   };

   readonly System.Windows.Forms.Timer hoverDelay=new System.Windows.Forms.Timer{Interval=5000};
   Tile hovered;
   Act hoveredAct;
   Control bubble;
   void Dismiss(){
    hoverDelay.Stop();hovered=null;hoveredAct=null;
    if(bubble!=null){bubble.Dispose();bubble=null;}
   }
   sealed class Hint:Control {
    internal Hint(){DoubleBuffered=true;TabStop=false;}
   }
   void ShowHint(Tile tile,Act act){
    Dismiss();
    hovered=tile;hoveredAct=act;
    int w=Px(436),pad=Px(19),line=Px(24),h=Px(62)+act.Lines.Length*line;
    foreach(string row in act.Lines)w=Math.Max(w,TextRenderer.MeasureText(row,small).Width+Px(60));
    int x=Math.Max(Px(14),Math.Min(ClientSize.Width-w-Px(14),tile.Left+(tile.Width-w)/2));
    bool above=tile.Top>h+Px(12);
    int y=above?tile.Top-h-Px(3):tile.Bottom+Px(3);
    int center=tile.Left+tile.Width/2-x;
    var hint=new Hint{Bounds=new Rectangle(x,y,w,h),BackColor=Color.FromArgb(255,251,240),AccessibleName=act.Name,AccessibleDescription=string.Join(" ",act.Lines)};
    int radius=Px(15),d=2*radius,tip=Px(9),top=above?0:tip,bottom=above?h-tip:h;
    using(var shape=new GraphicsPath()){
     shape.AddArc(0,top,d,d,180,90);
     if(!above)shape.AddLines(new[]{new Point(center-tip,top),new Point(center,0),new Point(center+tip,top)});
     shape.AddArc(w-d,top,d,d,270,90);shape.AddArc(w-d,bottom-d,d,d,0,90);
     if(above)shape.AddLines(new[]{new Point(center+tip,bottom),new Point(center,h),new Point(center-tip,bottom)});
     shape.AddArc(0,bottom-d,d,d,90,90);shape.CloseFigure();
     hint.Region=new Region(shape);
    }
    hint.Paint+=(s,e)=>{
     var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
     using(var path=new GraphicsPath()){
      path.AddArc(1,top+1,d,d,180,90);
      if(!above)path.AddLines(new[]{new Point(center-tip,top+1),new Point(center,1),new Point(center+tip,top+1)});
      path.AddArc(w-d-2,top+1,d,d,270,90);path.AddArc(w-d-2,bottom-d-2,d,d,0,90);
      if(above)path.AddLines(new[]{new Point(center+tip,bottom-2),new Point(center,h-2),new Point(center-tip,bottom-2)});
      path.AddArc(1,bottom-d-2,d,d,90,90);path.CloseFigure();
      using(var pen=new Pen(Color.FromArgb(227,177,89),Math.Max(1,zoom)))g.DrawPath(pen,path);
     }
     var flags=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
     TextRenderer.DrawText(g,act.Name,bold,new Rectangle(pad,top+Px(9),w-2*pad,line),ink,flags);
     string kind="可表演";
     Fill(g,cream,new Rectangle(w-Px(98),top+Px(9),Px(79),line),Px(11));
     TextRenderer.DrawText(g,kind,small,new Rectangle(w-Px(98),top+Px(9),Px(79),line),ink,flags|TextFormatFlags.HorizontalCenter);
     for(int i=0;i<act.Lines.Length;i++){
      int row=top+Px(37)+i*line;
      using(var brush=new SolidBrush(Color.FromArgb(200,132,34)))g.FillEllipse(brush,pad,row+line/2-Px(3),Px(6),Px(6));
      TextRenderer.DrawText(g,act.Lines[i],small,new Rectangle(pad+Px(14),row,w-2*pad-Px(14),line),muted,flags);
     }
    };
    bubble=hint;Controls.Add(hint);hint.BringToFront();
   }
   Color ActionTint(Act act){return act.Key==act.Fallback||act.Key=="shadow"?cream:Color.White;}
   void ActionPage(){
    int total=0;foreach(var list in acts)total+=list.Length;
    LabelAt("共 "+total+" 项",32,206,92,bold,ink);
    for(int i=0;i<sections.Length;i++){
     int j=i;ButtonAt(sections[i]+"  "+acts[i].Length,122+i*119,202,114,()=>group=j,i==group);
    }
    for(int i=0;i<acts[group].Length;i++){
     var act=acts[group][i];
     var tile=new Tile{Tag=act,Text=act.Name,Font=normal,Bounds=R(32+i%4*172,257+i/4*54,164,38),
      Tint=ActionTint(act),ForeColor=ink,FlatStyle=FlatStyle.Flat,Cursor=Cursors.Hand,
      AccessibleDescription=string.Join(" ",act.Lines)};
     tile.MouseEnter+=(s,e)=>{Dismiss();hovered=tile;hoveredAct=act;hoverDelay.Start();};
     tile.MouseLeave+=(s,e)=>{if(hovered==tile)Dismiss();};
     tile.Click+=(s,e)=>{
      Dismiss();
      if(!app._catVisible){app.ToggleVisible();RefreshPage();}
      if(app._web!=null&&app._web.Started){
       if(app.play==2||app.search!=null)app.EndPlay();
       if(app.roam&&app.play!=3)app.NewPlay(3,true);
       app.activity=app.clock.ElapsedMilliseconds;
       app.WebAction("demo:"+act.Key);
      }else app.MenuAction(act.Fallback);
      if(!tile.IsDisposed){
       if(lastTile!=null){lastTile.Tint=ActionTint((Act)lastTile.Tag);lastTile.Invalidate();}
       lastTile=tile;tile.Tint=honey;tile.Invalidate();
      }
     };
     Controls.Add(tile);
    }
   }
   Tile lastTile;
   Tile badge;
   public void UpdateBadge(){
    if(badge==null||badge.IsDisposed)return;
    badge.Visible=app.release!=null;
    string text=app.progress>=0?"下载 "+app.progress+"%":app.release!=null&&app.release.PathName!=null?"立即更新":"更新";
    if(badge.Text!=text)badge.Text=text;
   }
   void ShowUpdates(){
    if(app.updateDialog)return;
    app.updateDialog=true;
    using(var panel=new Form{Text="桌面猫咪 · 软件更新",Font=normal,BackColor=paper,
     StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,
     MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,ClientSize=new Size(Px(516),Px(366))})
    using(var timer=new Timer{Interval=15}){
     try{
      var head=new Label{Bounds=R(22,16,472,30),Font=bold,ForeColor=ink};
      var status=new Label{Bounds=R(22,48,472,42),ForeColor=muted};
      var notes=new TextBox{Multiline=true,TabStop=false,ReadOnly=true,ScrollBars=ScrollBars.Vertical,
       Bounds=R(22,94,472,126),BackColor=Color.White,ForeColor=ink};
      var full=new CheckBox{Bounds=R(22,306,240,40),Text="始终下载独立版",Checked=app.standalone,TabIndex=0};
      full.CheckedChanged+=(s,e)=>{
       app.standalone=full.Checked;Handoff.Save("Standalone",full.Checked?"1":"0");
       app.release=null;app.CheckUpdates();
      };
      var hint=new Label{Bounds=R(22,232,472,64),Font=small,ForeColor=muted,
       Text="自动检查并下载正式版，默认优先轻量版。\r\n关闭主界面并空闲 10 秒后安装，全屏时暂缓。\r\n发行源  "+Release.Repo};
      var apply=new Tile{Bounds=R(315,306,179,40),Tint=honey,TabIndex=1};
      apply.Click+=(s,e)=>{
       if(app.busy||app.release==null)return;
       if(app.release.PathName==null)app.DownloadUpdate();
       else {app.InstallUpdate();if(!app.Running)panel.Close();}
      };
      panel.Controls.AddRange(new Control[]{head,status,notes,full,hint,apply});
      Action refresh=()=>{
       Release r=app.release;
       head.Text="当前 v"+Release.Current+(r==null?"":"    →    "+r.Tag+"   ·   "+(r.Flavor=="System"?"轻量版":"独立版")+"   "+(r.FileInfo.size/1024.0/1024).ToString("0.00")+" MB");
       status.Text=app.updateText+(app.progress<0?"":"  "+app.progress+"%");
       string body=r==null?"发布说明将在发现新版本后显示。":r.Notes.Replace("\r\n","\n").Replace("\n","\r\n");
       if(notes.Text!=body)notes.Text=body;
       full.Enabled=!app.busy;
       apply.Enabled=r!=null&&!app.busy;
       apply.Text=r!=null&&r.PathName!=null?"立即更新并重启":app.chooseFolder?"选择保存位置":"下载新版";
      };
      long next=0;
      timer.Tick+=(s,e)=>{
       if(!app.Running){panel.Close();return;}
       app.Animate();
       if(app.clock.ElapsedMilliseconds>=next){next=app.clock.ElapsedMilliseconds+200;refresh();}
      };
      if(app.release==null)app.CheckUpdates();
      refresh();timer.Start();panel.ShowDialog(this);
     }finally{app.updateDialog=false;}
    }
   }
   public Dashboard(CatAppContext owner){
    hoverDelay.Tick+=(s,e)=>{
     hoverDelay.Stop();
     if(hovered!=null&&!hovered.IsDisposed&&Visible&&hovered.ClientRectangle.Contains(hovered.PointToClient(Cursor.Position)))ShowHint(hovered,hoveredAct);
    };
    VisibleChanged+=(s,e)=>{if(!Visible)Dismiss();};
    Deactivate+=(s,e)=>Dismiss();
    app=owner;Text="Cat Cursor   ·   桌面猫咪   v1.10.5";Icon=app.CreateTrayIcon(true);
    AutoScaleMode=AutoScaleMode.None;StartPosition=FormStartPosition.CenterScreen;
    FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;DoubleBuffered=true;
    BackColor=paper;
    var area=Screen.FromPoint(Cursor.Position).WorkingArea;
    using(var g=CreateGraphics())zoom=Math.Max(.65f,Math.Min(g.DpiX/96f,Math.Min((area.Height-58)/560f,(area.Width-26)/744f)));
    normal=new Font("Microsoft YaHei UI",14*zoom,FontStyle.Regular,GraphicsUnit.Pixel);
    small=new Font("Microsoft YaHei UI",13*zoom,FontStyle.Regular,GraphicsUnit.Pixel);
    bold=new Font("Microsoft YaHei UI",15*zoom,FontStyle.Bold,GraphicsUnit.Pixel);
    title=new Font("Microsoft YaHei UI",29*zoom,FontStyle.Bold,GraphicsUnit.Pixel);
    Font=normal;ClientSize=new Size(Px(744),Px(560));
    for(int i=0;i<2;i++){
     string path=Path.Combine(app._baseDir,"web",i==0?"black-play.png":"orange-play.png");
     if(File.Exists(path))art[i]=Image.FromFile(path);
    }
    AnimateDuringMove(this,()=>app.Animate());
    FormClosing+=(s,e)=>{if(e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
    KeyPreview=true;KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Escape)Hide();};
   }
   int Px(int n){return (int)Math.Round(n*zoom);}
   Rectangle R(int x,int y,int w,int h){return new Rectangle(Px(x),Px(y),Px(w),Px(h));}
   static void Fill(Graphics g,Color color,Rectangle r,int radius){
    using(var b=new SolidBrush(color))using(var p=new GraphicsPath()){
     int d=radius*2;p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
     p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();g.FillPath(b,p);
    }
   }
   class Tile:Button {
    public Color Tint;
    protected override void OnPaint(PaintEventArgs e){
     var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
     bool hover=ClientRectangle.Contains(PointToClient(Cursor.Position));
     Fill(g,hover&&Enabled?ControlPaint.Dark(Tint,.06f):Tint,ClientRectangle,Height/3);
     TextRenderer.DrawText(g,Text,Font,ClientRectangle,Enabled?ForeColor:Color.Gray,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
     if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(g,Rectangle.Inflate(ClientRectangle,-6,-5));
    }
   }
   void ButtonAt(string name,int x,int y,int w,Action action,bool selected=false,bool enabled=true,bool nav=false,bool localToggle=false){
    var b=new Tile{Text=name,Bounds=R(x,y,w,38),Tint=selected?(nav?ink:honey):nav?paper:Color.White,
     Font=nav?bold:normal,ForeColor=selected&&nav?Color.White:ink,Cursor=Cursors.Hand,Enabled=enabled,FlatStyle=FlatStyle.Flat};
    b.Click+=(s,e)=>{
     action();
     if(IsDisposed||!Visible)return;
     if(!localToggle){RefreshPage();return;}
     selected=!selected;b.Text=selected?"已开启":"已关闭";b.Tint=selected?honey:Color.White;b.Invalidate();
    };
    Controls.Add(b);
   }
   void LabelAt(string text,int x,int y,int w,Font font,Color color){
    Controls.Add(new Label{Text=text,Font=font,ForeColor=color,TextAlign=ContentAlignment.MiddleLeft,Bounds=R(x,y,w,30),BackColor=Color.Transparent});
   }
   void Row(int index,string name,string hint){
    int y=201+index*78;
    LabelAt(name,32,y,304,bold,ink);LabelAt(hint,32,y+26,340,small,muted);
   }
   void Options(int row,string[] labels,int active,Action<int> change){
    int step=360/labels.Length;
    for(int i=0;i<labels.Length;i++){int j=i;ButtonAt(labels[i],360+i*step,209+row*78,step-8,()=>change(j),active==i);}
   }
   void Toggle(int row,bool value,Action change){
    ButtonAt(value?"已开启":"已关闭",612,209+row*78,100,change,value);
   }
   protected override void OnPaint(PaintEventArgs e){
    base.OnPaint(e);Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
    using(var b=new SolidBrush(cream))g.FillRectangle(b,R(0,0,744,130));
    Image cat=art[app._coat=="orange"?1:0];
    if(cat!=null)g.DrawImage(cat,R(460,0,260,130));
    TextRenderer.DrawText(g,"桌面猫咪",title,R(28,22,300,49),ink,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
    TextRenderer.DrawText(g,"Cat Cursor    /    v1.10.5",normal,R(31,72,320,30),muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
    using(var pen=new Pen(Color.FromArgb(232,229,221))){
     for(int i=0;i<5;i++)if(page!=2||i==0||i==4)g.DrawLine(pen,Px(32),Px(192+i*78),Px(712),Px(192+i*78));
    }
   }
   public void RefreshPage(){
    Dismiss();lastTile=null;SuspendLayout();while(Controls.Count>0)Controls[0].Dispose();
    badge=new Tile{Bounds=R(214,70,115,34),Font=normal,Tint=honey,ForeColor=ink,Cursor=Cursors.Hand};
    badge.Click+=(s,e)=>ShowUpdates();Controls.Add(badge);UpdateBadge();
    string[] nav={"外观与模式","声音与玩耍","互动动作","系统设置","自由活动"};
    for(int i=0;i<nav.Length;i++){int j=i;ButtonAt(nav[i],32+138*i,142,130,()=>page=j,i==page,true,true);}
    if(page==0){
     Row(0,"猫咪花色","切换后立即生效");Options(0,new[]{"黑猫","橘条纹"},app._coat=="black"?0:1,i=>app.SwitchCoat(i==0?"black":"orange"));
     Row(1,"显示大小","按屏幕空间调整猫咪尺寸");var sizes=new[]{.7,.9,1.15,1.45};
     Options(1,new[]{"70%","90%","115%","145%"},Array.IndexOf(sizes,app._scale),i=>app.SetScale(sizes[i]));
     Row(2,"活动模式",app.roam?"自由活动与跟随只能选一种":new[]{"跟随光标，前爪紧贴指针","跟随光标，落后几步再追上","跟随光标，自然加速、转向和收步"}[(int)app._follow]);
     ButtonAt("自由活动",356,365,100,()=>{if(!app.roam)app.ToggleRoam();},app.roam,app.roam||app._web!=null);
     for(int i=0;i<3;i++){int j=i;ButtonAt(new[]{"紧贴跟随","散步跟随","自然跟随"}[i],462+i*86,365,81,()=>app.SetFollowMode((Follow)j),!app.roam&&(int)app._follow==i);}
     Row(3,"打字避让","输入文字时减少遮挡");var modes=new[]{"fade","hide","off"};
     Options(3,new[]{"半透明","隐藏","不避让"},Array.IndexOf(modes,app._textAvoidMode),i=>app.SetTextAvoid(modes[i]));
    }else if(page==1){
     Row(0,"所有猫咪音效","控制全部模式，其他应用播放声音时自动静音");
     Toggle(0,app.soundOn,()=>{app.soundOn=!app.soundOn;app.SetVolume();app.SaveSettings();});
     Row(1,"猫咪音量","只调整猫咪，不影响系统音量");
     var value=new Label{Text=app.volume+"%",ForeColor=ink,Bounds=R(555,287,62,38),TextAlign=ContentAlignment.MiddleCenter};
     var slider=new TrackBar{Maximum=100,TickStyle=TickStyle.None,Value=app.volume,AutoSize=false,Bounds=R(352,292,208,34),AccessibleName="猫咪音量",Enabled=app.soundOn};
     slider.ValueChanged+=(s,e)=>{app.volume=slider.Value;value.Text=app.volume+"%";app.SetVolume();app.SaveSettings();};
     Controls.Add(value);Controls.Add(slider);
     ButtonAt("试听",624,287,88,()=>app.audio.Preview(),false,app.soundOn);
     Row(2,"跟随模式 · 空闲后自行玩耍",app.roam?"当前为自由活动，切换到跟随模式后生效":"鼠标停下后玩球或散步，移动鼠标就回来");
     LabelAt("等待",372,369,54,normal,ink);
     var delay=new NumericUpDown{Minimum=1,Maximum=int.MaxValue,Value=app.idleSeconds,
      Bounds=R(430,372,106,28),TextAlign=HorizontalAlignment.Center,AccessibleName="跟随模式空闲等待秒数"};
     Action<int> saveDelay=seconds=>{
      if(seconds<1||seconds==app.idleSeconds)return;
      app.idleSeconds=seconds;app.activity=app.clock.ElapsedMilliseconds;app.SaveSettings();
     };
     delay.TextChanged+=(s,e)=>{int seconds;if(int.TryParse(delay.Text,out seconds))saveDelay(seconds);};
     delay.ValueChanged+=(s,e)=>saveDelay((int)delay.Value);
     Controls.Add(delay);LabelAt("秒",546,369,48,normal,ink);
     Toggle(2,app.automatic,()=>{app.automatic=!app.automatic;if(!app.roam)app.EndPlay();app.SaveSettings();});
     Row(3,"跟随模式 · 空闲玩耍音效","只控制空闲玩耍时的声音，不影响自由活动");
     bool ready=!app.roam&&app._catVisible&&app._web!=null&&app._web.Started;
     ButtonAt(app.play==1?"收起毛球":"手动玩球",360,443,112,()=>app.NewPlay(app.play==1?0:1),app.play==1,ready);
     ButtonAt("试玩一次",480,443,112,()=>app.NewPlay(2),false,ready);
     ButtonAt(app.playSound?"已开启":"已关闭",612,443,100,()=>{app.playSound=!app.playSound;app.SetVolume();app.SaveSettings();},app.playSound,app.soundOn);
    }else if(page==2){
     ActionPage();
    }else if(page==4){
     Row(0,"偶尔喵叫",app.roam?"自由活动时偶尔出声，也可能在逃跑时叫":"在「外观与模式」选择自由活动后生效");
     ButtonAt(app.chatter?"已开启":"已关闭",612,209,100,()=>{app.chatter=!app.chatter;app.SaveSettings();},app.chatter,app.soundOn,localToggle:true);
     Row(1,"新消息提醒","识别可见图标闪烁或变橙，只拍不点击");
     ButtonAt(app.notifyFlash?"已开启":"已关闭",612,287,100,app.ToggleFlash,app.notifyFlash,app.roam,localToggle:true);
     Row(2,"毛球渐隐时间","靠近时变清晰，碰球重计时，到时消失");
     var timeout=new NumericUpDown{Minimum=1,Maximum=86400,Value=app.unusedSeconds,Bounds=R(494,371,126,30),AccessibleName="毛球闲置秒数"};
     timeout.ValueChanged+=(s,e)=>{app.unusedSeconds=(int)timeout.Value;app.SaveSettings();};
     Controls.Add(timeout);LabelAt("秒",633,369,68,normal,ink);
     Row(3,"性格与记忆   ·   亲近度 "+app.bond,"抛球 +1，甩猫 −1，保存在本机");
     string[] traits={"温和","活泼","高冷"};
     for(int i=0;i<traits.Length;i++){int j=i;ButtonAt(traits[j],360+76*i,443,69,()=>{app.personality=j;app.SaveSettings();},app.personality==j);}
     ButtonAt("重置亲近度",588,443,124,()=>{if(MessageBox.Show(this,"把亲近度恢复到 0？性格和其他设置不会改变。","重置亲近度",MessageBoxButtons.OKCancel)==DialogResult.OK){app.bond=0;app.SaveSettings();}});
    }else{
     Row(0,"隐藏系统光标","关闭后同时显示系统指针和猫咪");Toggle(0,app._hideSystemCursor,app.ToggleHideSystemCursor);
     Row(1,"调试黄点","标出系统光标实际点击的位置");Toggle(1,app._showHotspotDot,app.ToggleHotspotDot);
     Row(2,"开机自动启动","登录 Windows 后在托盘运行");Toggle(2,app.IsStartupEnabled(),app.ToggleStartup);
     Row(3,"软件更新与光标修复","检查正式版，或恢复 Windows 默认指针");
     ButtonAt("软件更新",360,443,172,ShowUpdates);
     ButtonAt("恢复默认指针",540,443,172,()=>{if(MessageBox.Show(this,"确定重置 Windows 指针方案？","恢复默认指针",MessageBoxButtons.OKCancel)==DialogResult.OK)app.RestoreWindowsDefaultScheme();});
    }
    LabelAt(app._engineStatus+"    ·    设置自动保存",32,516,500,small,muted);
    ButtonAt(app._catVisible?"隐藏猫咪":"显示猫咪",580,512,132,app.ToggleVisible,!app._catVisible);
    ResumeLayout();Invalidate();
   }
   protected override void Dispose(bool disposing){
    if(disposing){Dismiss();hoverDelay.Dispose();foreach(var image in art)if(image!=null)image.Dispose();normal.Dispose();small.Dispose();bold.Dispose();title.Dispose();if(Icon!=null)Icon.Dispose();}
    base.Dispose(disposing);
   }
  }
 }
}
