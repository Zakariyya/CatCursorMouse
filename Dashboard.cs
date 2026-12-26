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
    app=owner;Text="Cat Cursor   ·   桌面猫咪   v1.8.2";Icon=app.CreateTrayIcon(true);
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
   void ButtonAt(string name,int x,int y,int w,Action action,bool selected=false,bool enabled=true,bool nav=false){
    var b=new Tile{Text=name,Bounds=R(x,y,w,38),Tint=selected?(nav?ink:honey):nav?paper:Color.White,
     Font=nav?bold:normal,ForeColor=selected&&nav?Color.White:ink,Cursor=Cursors.Hand,Enabled=enabled,FlatStyle=FlatStyle.Flat};
    b.Click+=(s,e)=>{action();if(!IsDisposed&&Visible)RefreshPage();};Controls.Add(b);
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
    TextRenderer.DrawText(g,"Cat Cursor    /    v1.8.2",normal,R(31,72,320,30),muted,TextFormatFlags.Left|TextFormatFlags.VerticalCenter);
    using(var pen=new Pen(Color.FromArgb(232,229,221))){
     for(int i=0;i<5;i++)if(page!=2||i==0||i==4)g.DrawLine(pen,Px(32),Px(192+i*78),Px(712),Px(192+i*78));
    }
   }
   public void RefreshPage(){
    SuspendLayout();while(Controls.Count>0)Controls[0].Dispose();
    badge=new Tile{Bounds=R(214,70,115,34),Font=normal,Tint=honey,ForeColor=ink,Cursor=Cursors.Hand};
    badge.Click+=(s,e)=>ShowUpdates();Controls.Add(badge);UpdateBadge();
    string[] nav={"外观与跟随","玩耍与音效","互动动作","系统设置","自由活动"};
    for(int i=0;i<nav.Length;i++){int j=i;ButtonAt(nav[i],32+138*i,142,130,()=>page=j,i==page,true,true);}
    if(page==0){
     Row(0,"猫咪花色","切换后立即生效");Options(0,new[]{"黑猫","橘条纹"},app._coat=="black"?0:1,i=>app.SwitchCoat(i==0?"black":"orange"));
     Row(1,"显示大小","按屏幕空间调整猫咪尺寸");var sizes=new[]{.7,.9,1.15,1.45};
     Options(1,new[]{"70%","90%","115%","145%"},Array.IndexOf(sizes,app._scale),i=>app.SetScale(sizes[i]));
     Row(2,"跟随模式",app.roam?"选择跟随方式将退出自由活动":new[]{"前爪紧贴光标，适合精细操作","落后一定距离再追上光标","随移动速度加速、转向和收步"}[(int)app._follow]);
     Options(2,new[]{"紧贴","散步","自然"},app.roam?-1:(int)app._follow,i=>app.SetFollowMode((Follow)i));
     Row(3,"打字避让","输入文字时减少遮挡");var modes=new[]{"fade","hide","off"};
     Options(3,new[]{"半透明","隐藏","不避让"},Array.IndexOf(modes,app._textAvoidMode),i=>app.SetTextAvoid(modes[i]));
    }else if(page==1){
     Row(0,"自动玩耍","全屏或播放媒体时暂停，默认等待 300 秒");
     LabelAt("鼠标静默",352,213,74,normal,ink);
     var delay=new NumericUpDown{Minimum=1,Maximum=int.MaxValue,Value=app.idleSeconds,
      Bounds=R(430,216,120,28),TextAlign=HorizontalAlignment.Center,AccessibleName="自动玩球等待秒数"};
     Action<int> saveDelay=seconds=>{
      if(seconds<1||seconds==app.idleSeconds)return;
      app.idleSeconds=seconds;
      app.activity=app.clock.ElapsedMilliseconds;
      app.SaveSettings();
     };
     delay.TextChanged+=(s,e)=>{int seconds;if(int.TryParse(delay.Text,out seconds))saveDelay(seconds);};
     delay.ValueChanged+=(s,e)=>saveDelay((int)delay.Value);
     Controls.Add(delay);
     LabelAt("秒后",554,213,52,normal,ink);
     Toggle(0,app.automatic,()=>{app.automatic=!app.automatic;app.EndPlay();app.SaveSettings();});
     Row(1,"毛线球与散步","轻拍毛球、沿窗散步。移动鼠标结束自动玩耍");
     bool ready=!app.roam&&app._catVisible&&app._web!=null&&app._web.Started;
     ButtonAt(app.play==1?"收起毛线球":"手动玩球",360,287,172,()=>app.NewPlay(app.play==1?0:1),app.play==1,ready);
     ButtonAt("试玩自动玩耍",540,287,172,()=>app.NewPlay(2),false,ready);
     Row(2,"动作音效","自动玩耍音效也受总开关和音量控制");
     ButtonAt(app.soundOn?"总开关 · 开":"总开关 · 关",360,365,136,()=>{app.soundOn=!app.soundOn;app.SetVolume();app.SaveSettings();},app.soundOn);
     ButtonAt(app.playSound?"自动玩耍音效 · 开":"自动玩耍音效 · 关",504,365,208,()=>{app.playSound=!app.playSound;app.SetVolume();app.SaveSettings();},app.playSound);
     Row(3,"音量","仅调整猫咪的声音");
     var value=new Label{Text=app.volume+"%",ForeColor=ink,Bounds=R(555,444,62,38),TextAlign=ContentAlignment.MiddleCenter};
     var slider=new TrackBar{Maximum=100,TickStyle=TickStyle.None,Value=app.volume,AutoSize=false,Bounds=R(352,449,208,34),AccessibleName="音效音量"};
     slider.ValueChanged+=(s,e)=>{app.volume=slider.Value;value.Text=app.volume+"%";app.SetVolume();app.SaveSettings();};
     Controls.Add(value);Controls.Add(slider);
     ButtonAt("试听",624,443,88,()=>app.audio.Preview(),false,app.soundOn);
    }else if(page==2){
     LabelAt("点选动作，让猫咪表演一次",32,214,520,bold,ink);
     string[] names={"喵叫","滚动","伸懒腰","加载转圈","呼噜转圈","眩晕倒地","睡觉","睡醒伸展"};
     string[] actions={"meow","roll","stretch","loading","purr360","spinFall","sleep","wake"};
     for(int i=0;i<8;i++){int j=i;ButtonAt(names[i],32+i%4*172,260+i/4*54,164,()=>app.MenuAction(actions[j]),false,app._catVisible);}
     LabelAt("鼠标与键盘",32,380,320,bold,ink);
     LabelAt("左键、右键、中键分别拍出左爪、右爪和双爪。滚轮翻滚，按住左键拖动可伸展。",32,415,680,normal,muted);
     LabelAt("轻晃鼠标会呼噜转圈，用力晃动会眩晕倒地。按音量键会喵叫。",32,446,680,normal,muted);
    }else if(page==4){
     Row(0,"自由活动模式",app._web==null?"动画引擎不可用，请使用独立版":"保留系统指针，全屏或播放媒体时也会活动");
     ButtonAt(app.roam?"已开启":"已关闭",612,209,100,app.ToggleRoam,app.roam,app.roam||app._web!=null);
     Row(1,"偶尔喵叫","仅自由活动时随机叫，共用玩耍与音效页的音量");
     ButtonAt(app.roam&&app.chatter?"已开启":"已关闭",612,287,100,()=>{app.chatter=!app.chatter;app.SaveSettings();},app.roam&&app.chatter,app.roam);
     Row(2,"收起毛线球","超过这段时间没碰球，小猫会把球推出屏幕");
     var timeout=new NumericUpDown{Minimum=1,Maximum=86400,Value=app.unusedSeconds,Bounds=R(494,371,126,30),AccessibleName="毛球闲置秒数"};
     timeout.ValueChanged+=(s,e)=>{app.unusedSeconds=(int)timeout.Value;app.SaveSettings();};
     Controls.Add(timeout);LabelAt("秒",633,369,68,normal,ink);
     Row(3,"逗逗它","大幅晃动召唤，拖住猫或毛球可甩出");
     LabelAt("甩猫 5～10 次会躲你，甩球出屏偶尔会捡回",390,443,325,normal,ink);
     LabelAt("横线识别仅在本机采样，不保存屏幕图像",390,468,325,small,muted);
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
    if(disposing){foreach(var image in art)if(image!=null)image.Dispose();normal.Dispose();small.Dispose();bold.Dispose();title.Dispose();if(Icon!=null)Icon.Dispose();}
    base.Dispose(disposing);
   }
  }
 }
}
