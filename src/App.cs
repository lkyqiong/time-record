using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace Weeknote {
    public static class UI {
        public static Brush Ink=B("#253833"), Muted=B("#75827B"), Accent=B("#2C7665"), Paper=B("#F6F7F3"), Line=B("#E3E8E1");
        public static Brush B(string color) { return (Brush)new BrushConverter().ConvertFromString(color); }
        public static string Color(string c) {
            switch(c) {
                case "工作": return "#CFE7DF";
                case "睡觉": return "#DADFF0";
                case "娱乐": return "#F6E4B9";
                case "生活": return "#E6DECF";
                case "科研": return "#CEE3EF";
                case "学习/上课": return "#E4D9F0";
                default: return "#E3E6E3";
            }
        }
        public static TextBlock Text(string s,double size,Brush color) { return new TextBlock { Text=s,FontSize=size,Foreground=color,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap }; }
        public static Button Button(string text,Action action,bool primary=false) {
            var b=new Button { Content=text,Padding=new Thickness(10,6,10,6),Margin=new Thickness(3),MinHeight=30,Background=primary?Accent:Brushes.White,Foreground=primary?Brushes.White:Ink,Cursor=Cursors.Hand };
            b.Click+=(s,e)=>action(); return b;
        }
        public static Border Card(UIElement child,Brush bg) { return new Border { Background=bg,CornerRadius=new CornerRadius(7),Padding=new Thickness(10),Child=child }; }
        public static void Place(Canvas c,UIElement e,double x,double y) { Canvas.SetLeft(e,x); Canvas.SetTop(e,y); c.Children.Add(e); }
        public static void Rule(Canvas c,double x1,double y1,double x2,double y2,Brush brush,double thickness=1) { c.Children.Add(new Line { X1=x1,Y1=y1,X2=x2,Y2=y2,Stroke=brush,StrokeThickness=thickness,IsHitTestVisible=false }); }
        public static void Message(Window owner,string text) { MessageBox.Show(owner,text,"拾周",MessageBoxButton.OK,MessageBoxImage.Information); }
        public static void Styles(Application app) {
            app.Resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Parse(@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
<Style TargetType='{x:Type Window}'><Setter Property='FontFamily' Value='Microsoft YaHei UI'/><Setter Property='FontSize' Value='12'/><Setter Property='Background' Value='#F6F7F3'/></Style>
<Style TargetType='{x:Type Button}'><Setter Property='BorderThickness' Value='0'/><Setter Property='HorizontalContentAlignment' Value='Center'/><Setter Property='Template'><Setter.Value><ControlTemplate TargetType='{x:Type Button}'><Border x:Name='bd' Background='{TemplateBinding Background}' CornerRadius='5' Padding='{TemplateBinding Padding}'><ContentPresenter HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='bd' Property='Opacity' Value='0.8'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='bd' Property='Opacity' Value='0.45'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='bd' Property='BorderBrush' Value='#2C7665'/><Setter TargetName='bd' Property='BorderThickness' Value='1'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='{x:Type TextBox}'><Setter Property='Padding' Value='8,6'/><Setter Property='BorderBrush' Value='#CCD7CF'/><Setter Property='VerticalContentAlignment' Value='Center'/></Style>
<Style TargetType='{x:Type ComboBox}'><Setter Property='Padding' Value='6,4'/><Setter Property='MinHeight' Value='30'/></Style>
<Style TargetType='{x:Type DatePicker}'><Setter Property='MinHeight' Value='30'/><Setter Property='VerticalContentAlignment' Value='Center'/></Style>
</ResourceDictionary>");
        }
    }

    public class MainWindow : Window {
        readonly Store store;
        readonly bool preview;
        DateTime selected=DateTime.Today;
        string view;
        int step;
        Grid layout,body;
        StackPanel summary;
        TextBlock periodLabel,status;
        DatePicker picker;
        ScrollViewer timelineScroll;
        Forms.NotifyIcon tray;
        FloatingWindow floating;
        DispatcherTimer clock,resizeTimer;
        HwndSource hwnd;
        readonly Dictionary<string,Button> viewButtons=new Dictionary<string,Button>();
        readonly HashSet<string> notified=new HashSet<string>();
        bool rendering,quitting,hotkey;
        Button pinButton;
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hWnd,int id,uint modifiers,uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hWnd,int id);

        public MainWindow(Store source,bool isPreview) {
            store=source; preview=isPreview; view=store.Data.Settings.View; step=store.Data.Settings.Step;
            Title="拾周 · 周记与 DDL"; MinWidth=620; MinHeight=480; Width=store.Data.Settings.Width; Height=store.Data.Settings.Height;
            WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.CanResizeWithGrip; Topmost=store.Data.Settings.Pinned;
            WindowChrome.SetWindowChrome(this,new WindowChrome { CaptionHeight=0,ResizeBorderThickness=new Thickness(7),GlassFrameThickness=new Thickness(0),CornerRadius=new CornerRadius(8) });
            Rect area=SystemParameters.WorkArea;
            Width=Math.Min(Math.Max(Width,MinWidth),area.Width); Height=Math.Min(Math.Max(Height,MinHeight),area.Height);
            Left=store.Data.Settings.Left < -90000?area.Right-Width-18:store.Data.Settings.Left;
            Top=store.Data.Settings.Top < -90000?area.Top+18:store.Data.Settings.Top;
            if(!Forms.Screen.AllScreens.Any(s=> new Rect(s.WorkingArea.X,s.WorkingArea.Y,s.WorkingArea.Width,s.WorkingArea.Height).IntersectsWith(new Rect(Left,Top,Width,Height)))) { Left=area.Right-Width; Top=area.Top+18; }
            Build();
            resizeTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(160) };
            resizeTimer.Tick+=(s,e)=>{ resizeTimer.Stop(); Render(); };
            SizeChanged+=(s,e)=>{ if(resizeTimer!=null) { resizeTimer.Stop(); resizeTimer.Start(); } };
            Loaded+=(s,e)=> { InitTray(); Render(); ScrollToHour(7); if(store.Recovered) UI.Message(this,"上次的数据文件损坏，已从自动备份恢复。损坏的原文件已另行保留。"); };
            SourceInitialized+=(s,e)=> { hwnd=HwndSource.FromHwnd(new WindowInteropHelper(this).Handle); hwnd.AddHook(Hook); hotkey=RegisterHotKey(hwnd.Handle,0x6A11,0x4003,0x57); };
            StateChanged+=(s,e)=> { if(WindowState==WindowState.Minimized) { WindowState=WindowState.Normal; CollapseToFloat(); } };
            Closing+=(s,e)=> { if(!quitting) { e.Cancel=true; CollapseToFloat(); } };
            Closed+=(s,e)=> { if(clock!=null) clock.Stop(); if(tray!=null) tray.Dispose(); if(hwnd!=null&&hotkey) UnregisterHotKey(hwnd.Handle,0x6A11); if(floating!=null) floating.Close(); };
            clock=new DispatcherTimer { Interval=TimeSpan.FromSeconds(30) }; clock.Tick+=(s,e)=>Tick(); clock.Start();
        }
        IntPtr Hook(IntPtr h,int msg,IntPtr wp,IntPtr lp,ref bool handled) { if(msg==0x312&&wp.ToInt32()==0x6A11) { if(IsVisible) CollapseToFloat(); else Restore(); handled=true; } return IntPtr.Zero; }
        void Build() {
            var outer=new Border { BorderBrush=UI.B("#CDD8CF"),BorderThickness=new Thickness(1),Background=UI.Paper,CornerRadius=new CornerRadius(8),Padding=new Thickness(9) }; Content=outer;
            layout=new Grid(); outer.Child=layout;
            foreach(var h in new[]{GridLength.Auto,GridLength.Auto,GridLength.Auto,new GridLength(1,GridUnitType.Star),GridLength.Auto,GridLength.Auto}) layout.RowDefinitions.Add(new RowDefinition { Height=h });
            var title=new DockPanel { Margin=new Thickness(3,0,0,8),Background=Brushes.Transparent };
            title.MouseLeftButtonDown+=(s,e)=> { if(e.OriginalSource is TextBlock || e.OriginalSource==title) { if(e.ClickCount==2) ToggleMax(); else DragMove(); } };
            var controls=new StackPanel { Orientation=Orientation.Horizontal }; DockPanel.SetDock(controls,Dock.Right);
            pinButton=UI.Button(Topmost?"已置顶":"置顶",()=> { Topmost=!Topmost; pinButton.Content=Topmost?"已置顶":"置顶"; }); controls.Children.Add(pinButton);
            controls.Children.Add(UI.Button("—",CollapseToFloat)); controls.Children.Add(UI.Button("□",ToggleMax)); controls.Children.Add(UI.Button("×",CollapseToFloat)); title.Children.Add(controls);
            var brand=new StackPanel { Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center };
            brand.Children.Add(UI.Text("拾周",21,UI.Accent)); brand.Children.Add(new TextBlock { Text=preview?"  示例预览 · 独立数据":"  时间有迹，生活有序",Foreground=UI.Muted,Margin=new Thickness(8,6,0,0),FontSize=11 }); title.Children.Add(brand); layout.Children.Add(title);
            var nav=new DockPanel { Margin=new Thickness(0,0,0,7) }; Grid.SetRow(nav,1); layout.Children.Add(nav);
            var modes=new StackPanel { Orientation=Orientation.Horizontal }; DockPanel.SetDock(modes,Dock.Right);
            foreach(string v in new[]{"日","周","月","年"}) { string vv=v; var b=UI.Button(v,()=> { view=vv; Render(); ScrollToHour(7); }); b.MinWidth=35; modes.Children.Add(b); viewButtons.Add(v,b); } nav.Children.Add(modes);
            var dates=new StackPanel { Orientation=Orientation.Horizontal };
            dates.Children.Add(UI.Button("‹",()=>Navigate(-1))); dates.Children.Add(UI.Button("今天",()=>SetDate(DateTime.Today))); dates.Children.Add(UI.Button("›",()=>Navigate(1)));
            picker=new DatePicker { SelectedDate=selected,Width=128,Margin=new Thickness(6,3,3,3),DisplayDateStart=new DateTime(1900,1,1),DisplayDateEnd=new DateTime(2200,12,31) };
            picker.SelectedDateChanged+=(s,e)=> { if(!rendering&&picker.SelectedDate.HasValue) { selected=picker.SelectedDate.Value.Date; Render(); } }; dates.Children.Add(picker); nav.Children.Add(dates);
            var tools=new DockPanel { Margin=new Thickness(3,0,0,8) }; Grid.SetRow(tools,2); layout.Children.Add(tools);
            var actions=new StackPanel { Orientation=Orientation.Horizontal }; DockPanel.SetDock(actions,Dock.Right);
            var granularity=new ComboBox { Width=89,Margin=new Thickness(3),ToolTip="时间轴刻度；记录本身可精确到分钟" };
            foreach(int n in new[]{15,30,60}) granularity.Items.Add(n+" 分钟"); granularity.SelectedIndex=step==15?0:step==30?1:2;
            granularity.SelectionChanged+=(s,e)=> { step=new[]{15,30,60}[granularity.SelectedIndex]; Render(); }; actions.Children.Add(granularity);
            actions.Children.Add(UI.Button("＋记录",()=>EditActivity(null,selected.AddHours(9),selected.AddHours(10)),true)); actions.Children.Add(UI.Button("＋DDL",()=>EditDeadline(null,selected),true));
            var more=UI.Button("···",()=>{}); more.ToolTip="导出、备份与退出"; more.ContextMenu=new ContextMenu();
            AddMenu(more.ContextMenu,"导出本周周记图片（PNG）",ExportWeek); AddMenu(more.ContextMenu,"导出数据备份（JSON）",ExportBackup); AddMenu(more.ContextMenu,"导入备份（合并，不覆盖已有 ID）",ImportBackup);
            AddMenu(more.ContextMenu,"打开数据文件夹",()=>System.Diagnostics.Process.Start("explorer.exe",System.IO.Path.GetDirectoryName(store.FilePath)));
            AddMenu(more.ContextMenu,"使用说明",Help); AddMenu(more.ContextMenu,"退出程序",Quit);
            more.Click+=(s,e)=> { more.ContextMenu.PlacementTarget=more; more.ContextMenu.IsOpen=true; }; actions.Children.Add(more); tools.Children.Add(actions);
            periodLabel=UI.Text("",12,UI.Ink); tools.Children.Add(periodLabel);
            body=new Grid(); Grid.SetRow(body,3); layout.Children.Add(body);
            summary=new StackPanel { Margin=new Thickness(3,9,3,5) }; Grid.SetRow(summary,4); layout.Children.Add(summary);
            status=UI.Text("",10,UI.Muted); status.Margin=new Thickness(4,3,4,2); Grid.SetRow(status,5); layout.Children.Add(status);
        }
        static void AddMenu(ContextMenu menu,string label,Action action) { var item=new MenuItem { Header=label }; item.Click+=(s,e)=>action(); menu.Items.Add(item); }
        void ToggleMax() { WindowState=WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized; }
        void SetDate(DateTime d) { selected=d; Render(); ScrollToHour(7); }
        void Navigate(int n) { try { SetDate(view=="日"?selected.AddDays(n):view=="周"?selected.AddDays(n*7):view=="月"?selected.AddMonths(n):selected.AddYears(n)); } catch(ArgumentOutOfRangeException) {} }
        void Period(out DateTime from,out DateTime to) {
            from=view=="日"?selected.Date:view=="周"?Dates.Monday(selected):view=="月"?new DateTime(selected.Year,selected.Month,1):new DateTime(selected.Year,1,1);
            to=view=="日"?from.AddDays(1):view=="周"?from.AddDays(7):view=="月"?from.AddMonths(1):from.AddYears(1);
        }
        void Render() {
            if(body==null) return; rendering=true;
            try {
                picker.SelectedDate=selected; foreach(var kv in viewButtons) { kv.Value.Background=kv.Key==view?UI.Accent:Brushes.White; kv.Value.Foreground=kv.Key==view?Brushes.White:UI.Ink; }
                DateTime from,to; Period(out from,out to); periodLabel.Text=view=="年"?from.ToString("yyyy 年"):view=="月"?from.ToString("yyyy 年 M 月"):view=="日"?from.ToString("M 月 d 日"):from.ToString("M.d")+" — "+to.AddDays(-1).ToString("M.d");
                double offset=timelineScroll==null?0:timelineScroll.VerticalOffset;
                body.Children.Clear(); timelineScroll=null;
                if(view=="日"||view=="周") {
                    body.Children.Add(BuildTimelineView(from,view=="日"?1:7));
                    timelineScroll.ScrollToVerticalOffset(offset);
                } else if(view=="月") body.Children.Add(BuildMonth(from)); else body.Children.Add(BuildYear(from));
                summary.Children.Clear(); summary.Children.Add(BuildSummary(from,to));
                int overdue=store.Data.Deadlines.Count(d=>!d.Done&&d.Cutoff<DateTime.Now);
                status.Text="拖空白时间段记录 · 点色块/DDL 编辑 · "+(overdue>0?overdue+" 项已逾期 · ":"")+"本机自动保存";
            } finally { rendering=false; }
        }
        void ScrollToHour(int hour) { if(timelineScroll!=null) timelineScroll.ScrollToVerticalOffset(hour*60*22.0/step); }
        UIElement BuildSummary(DateTime from,DateTime to) {
            var totals=store.Totals(from,to); var grid=new Grid();
            int count=Store.Categories.Length, columns=4, rows=(count+1+columns-1)/columns;
            for(int i=0;i<columns;i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
            for(int i=0;i<rows;i++) grid.RowDefinitions.Add(new RowDefinition { Height=GridLength.Auto });
            for(int i=0;i<=count;i++) {
                string category=i<count?Store.Categories[i]:"合计";
                double minutes=i<count?totals[category]:totals.Values.Sum();
                var sp=new StackPanel(); sp.Children.Add(UI.Text(category,10,UI.Muted)); var value=UI.Text(Dates.Hours(minutes),17,UI.Ink); value.Margin=new Thickness(0,3,0,0); sp.Children.Add(value);
                var card=UI.Card(sp,i<count?UI.B(UI.Color(category)):UI.B("#DDE9E0")); card.Margin=new Thickness(0,0,i%columns==columns-1?0:5,i/columns==rows-1?0:5); Grid.SetColumn(card,i%columns); Grid.SetRow(card,i/columns); grid.Children.Add(card);
            } return grid;
        }

        UIElement BuildTimelineView(DateTime from,int days) {
            var host=new Grid(); host.ColumnDefinitions.Add(new ColumnDefinition());
            if(days==7) host.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(174) });
            double requested=Math.Max(ActualWidth-62-(days==7?174:0),450);
            var chart=BuildTimeline(from,days,requested,false,true);
            var inner=new Grid { Width=chart.Width+18 }; inner.RowDefinitions.Add(new RowDefinition { Height=new GridLength(82) }); inner.RowDefinitions.Add(new RowDefinition());
            inner.Children.Add(BuildTimelineHeader(from,days,chart.Width));
            timelineScroll=new ScrollViewer { Content=chart,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Brushes.White }; Grid.SetRow(timelineScroll,1); inner.Children.Add(timelineScroll);
            var horizontal=new ScrollViewer { Content=inner,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled,Background=Brushes.White }; host.Children.Add(horizontal);
            if(days==7) {
                var rail=new DockPanel { Background=UI.B("#FAF8F3"),Margin=new Thickness(5,0,0,0) }; Grid.SetColumn(rail,1);
                var label=UI.Text("本周 DDL",12,UI.Accent); label.Margin=new Thickness(10,14,0,16); DockPanel.SetDock(label,Dock.Top); rail.Children.Add(label);
                var list=new StackPanel { Margin=new Thickness(7,0,7,5) }; var ds=store.Data.Deadlines.Where(d=>d.When.Date>=from&&d.When.Date<from.AddDays(7)).OrderBy(d=>d.When).ToList();
                foreach(var d in ds) { var b=DeadlineButton(d,150,false); b.Margin=new Thickness(0,0,0,7); list.Children.Add(b); }
                if(ds.Count==0) list.Children.Add(UI.Text("暂无截止事项\n用「＋DDL」添加",10,UI.Muted));
                rail.Children.Add(new ScrollViewer { Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled }); host.Children.Add(rail);
            }
            return host;
        }
        Canvas BuildTimelineHeader(DateTime from,int days,double width) {
            double rail=days==1?190:0,gutter=49,col=(width-gutter-rail)/days;
            var c=new Canvas { Width=width,Height=82,Background=Brushes.White,ClipToBounds=true }; UI.Place(c,UI.Text("时间",10,UI.Muted),8,14);
            for(int i=0;i<days;i++) {
                DateTime date=from.AddDays(i); double x=gutter+i*col;
                var head=UI.Button(date.ToString("M/d ")+new[]{"日","一","二","三","四","五","六"}[(int)date.DayOfWeek],()=> { selected=date; view="日"; Render(); ScrollToHour(7); }); head.Width=col-4; head.FontSize=11; head.Margin=new Thickness(0); head.Background=date==DateTime.Today?UI.B("#DCECE4"):UI.Paper; UI.Place(c,head,x+2,5);
                var ds=store.Data.Deadlines.Where(d=>d.AllDay&&d.When.Date==date).ToList();
                if(ds.Count>0) { var all=UI.Button(days==1?"◇ "+ds[0].Title:"全天 "+ds.Count+" 项",()=>PickDeadlines(ds)); all.Width=col-6; all.Height=30; all.FontSize=10; all.Margin=new Thickness(0); all.Background=UI.B("#FAE9D8"); all.ToolTip=String.Join("\n",ds.Select(d=>d.Title)); UI.Place(c,all,x+3,42); } else UI.Place(c,UI.Text("全天",9,UI.Muted),x+8,50);
            }
            if(days==1) {
                double rx=width-rail; UI.Place(c,new Rectangle { Width=rail,Height=82,Fill=UI.B("#FAF8F3") },rx,0); UI.Place(c,UI.Text("DDL · 时间插针",12,UI.Accent),rx+12,14);
                var all=store.Data.Deadlines.Where(d=>d.AllDay&&d.When.Date==from).ToList();
                if(all.Count>0) { var button=UI.Button("◇ 全天 "+all.Count+" 项 · 查看",()=>PickDeadlines(all)); button.Width=rail-20; button.Height=30; button.Margin=new Thickness(0); button.Background=UI.B("#F3E9DA"); UI.Place(c,button,rx+10,42); }
            }
            UI.Rule(c,0,81,width,81,UI.Line); return c;
        }
        Canvas BuildTimeline(DateTime from,int days,double requested,bool exporting,bool bodyOnly=false) {
            double rail=days==1?190:bodyOnly?0:174, gutter=49, col=Math.Max(days==1?280:96,(requested-gutter-rail)/days), width=gutter+days*col+rail;
            double scale=22.0/step, top=bodyOnly?0:82, height=top+1440*scale+8;
            var c=new Canvas { Width=width,Height=height,Background=Brushes.White,ClipToBounds=true };
            if(!bodyOnly) UI.Place(c,UI.Text("时间",10,UI.Muted),8,14);
            for(int i=0;i<days;i++) {
                DateTime date=from.AddDays(i); double x=gutter+i*col;
                if(date==DateTime.Today) UI.Place(c,new Rectangle { Width=col,Height=height,Fill=UI.B("#F6FAF6"),IsHitTestVisible=false },x,0);
                if(!bodyOnly) {
                var head=UI.Button(date.ToString("M/d ")+new[]{"日","一","二","三","四","五","六"}[(int)date.DayOfWeek],()=> { selected=date; view="日"; Render(); ScrollToHour(7); });
                head.Width=col-4; head.FontSize=11; head.Background=date==DateTime.Today?UI.B("#DCECE4"):UI.Paper; head.Margin=new Thickness(0); UI.Place(c,head,x+2,5);
                var dateOnly=store.Data.Deadlines.Where(d=>d.AllDay&&d.When.Date==date).OrderBy(d=>d.Done).ToList();
                if(dateOnly.Count>0) {
                    var all=UI.Button("◇ "+(days==1?dateOnly[0].Title:"全天 "+dateOnly.Count+" 项"),()=>PickDeadlines(dateOnly)); all.Width=col-6; all.Height=30; all.Margin=new Thickness(0); all.FontSize=10; all.Background=UI.B("#FAE9D8"); all.ToolTip=String.Join("\n",dateOnly.Select(d=>(d.Done?"✓ ":"")+d.Title)); UI.Place(c,all,x+3,42);
                } else UI.Place(c,UI.Text("全天",9,UI.Muted),x+8,50);
                }
                UI.Rule(c,x,top,x,height,UI.Line);
                var hit=new Rectangle { Width=col-2,Height=1440*scale,Fill=Brushes.Transparent,Cursor=Cursors.Cross };
                UI.Place(c,hit,x+1,top);
                double down=0; Border selection=null;
                hit.MouseLeftButtonDown+=(s,e)=> {
                    down=Math.Max(0,Math.Min(1439,e.GetPosition(hit).Y/scale)); hit.CaptureMouse();
                    selection=new Border { Width=col-6,Background=UI.B("#B5DACE"),Opacity=.55,IsHitTestVisible=false }; UI.Place(c,selection,x+3,top+Math.Floor(down/step)*step*scale); selection.Height=step*scale;
                };
                hit.MouseMove+=(s,e)=> { if(hit.IsMouseCaptured&&selection!=null) { double now=Math.Max(0,Math.Min(1439,e.GetPosition(hit).Y/scale)); double start=Math.Floor(Math.Min(down,now)/step)*step; double end=Math.Min(1440,(Math.Floor(Math.Max(down,now)/step)+1)*step); Canvas.SetTop(selection,top+start*scale); selection.Height=(end-start)*scale; } };
                hit.MouseLeftButtonUp+=(s,e)=> {
                    if(!hit.IsMouseCaptured) return; double up=Math.Max(0,Math.Min(1439,e.GetPosition(hit).Y/scale)); hit.ReleaseMouseCapture(); if(selection!=null) c.Children.Remove(selection);
                    double start=Math.Floor(Math.Min(down,up)/step)*step, end=Math.Min(1440,(Math.Floor(Math.Max(down,up)/step)+1)*step);
                    EditActivity(null,date.AddMinutes(start),date.AddMinutes(end)); e.Handled=true;
                };
                foreach(var activity in store.Data.Activities.Where(a=>a.From<date.AddDays(1)&&a.To>date)) {
                    Activity a=activity; double start=Math.Max(0,(a.From-date).TotalMinutes), end=Math.Min(1440,(a.To-date).TotalMinutes);
                    var text=new StackPanel(); text.Children.Add(UI.Text(a.Title,days==1?12:10,UI.Ink));
                    if((end-start)*scale>=38) text.Children.Add(UI.Text(date.AddMinutes(start).ToString("HH:mm")+"–"+(end==1440?"24:00":date.AddMinutes(end).ToString("HH:mm")),9,UI.Muted));
                    var block=new Button { Content=text,Width=col-6,Height=Math.Max(6,(end-start)*scale-2),Background=UI.B(UI.Color(a.Category)),Padding=new Thickness(5,2,4,2),HorizontalContentAlignment=HorizontalAlignment.Left,ClipToBounds=true,Cursor=Cursors.Hand,ToolTip=a.Title+" · "+a.Category+"\n"+a.From.ToString("M/d HH:mm")+" — "+a.To.ToString("M/d HH:mm")+(String.IsNullOrWhiteSpace(a.Notes)?"":"\n"+a.Notes) };
                    block.Click+=(s,e)=>EditActivity(a,a.From,a.To); UI.Place(c,block,x+3,top+start*scale+1);
                }
                if(days==7) {
                    var timed=store.Data.Deadlines.Where(d=>!d.AllDay&&d.When.Date==date).GroupBy(d=>(int)(d.When.TimeOfDay.TotalMinutes/step));
                    foreach(var group in timed) {
                        var list=group.ToList(); double y=top+list[0].When.TimeOfDay.TotalMinutes*scale;
                        var marker=UI.Button("◆"+(list.Count>1?list.Count.ToString():""),()=>PickDeadlines(list)); marker.Padding=new Thickness(1); marker.MinHeight=16; marker.Height=18; marker.Width=27; marker.FontSize=10; marker.Margin=new Thickness(0); marker.Background=UI.B("#F7D5C1"); marker.ToolTip=String.Join("\n",list.Select(d=>d.When.ToString("HH:mm ")+d.Title)); UI.Place(c,marker,x+col-30,Math.Min(y,height-20));
                    }
                }
            }
            for(int minute=0;minute<=1440;minute+=step) {
                double y=top+minute*scale; bool hour=minute%60==0;
                UI.Rule(c,gutter,y,gutter+days*col,y,hour?UI.B("#DFE5DE"):UI.B("#F0F3EE"),hour?1:.6);
                if(hour||step>=30) UI.Place(c,UI.Text(minute==1440?"24:00":String.Format("{0:00}:{1:00}",minute/60,minute%60),9,UI.Muted),5,y-6);
            }
            double rx=gutter+days*col;
            if(rail>0) { UI.Place(c,new Rectangle { Width=rail,Height=height,Fill=UI.B("#FAF8F3"),IsHitTestVisible=false },rx,0); UI.Rule(c,rx,0,rx,height,UI.Line); }
            if(!bodyOnly) UI.Place(c,UI.Text(days==1?"DDL · 时间插针":"本周 DDL",12,UI.Accent),rx+12,14);
            var deadlines=store.Data.Deadlines.Where(d=>d.When.Date>=from&&d.When.Date<from.AddDays(days)).OrderBy(d=>d.When).ToList();
            if(days==1) {
                var all=deadlines.Where(d=>d.AllDay).ToList();
                if(all.Count>0&&!bodyOnly) { var ab=UI.Button("◇ 全天 "+all.Count+" 项 · 点击查看",()=>PickDeadlines(all)); ab.Width=rail-20; ab.Height=30; ab.Margin=new Thickness(0); ab.Background=UI.B("#F3E9DA"); UI.Place(c,ab,rx+10,42); }
                double last=-100;
                foreach(var group in deadlines.Where(d=>!d.AllDay).GroupBy(d=>(int)(d.When.TimeOfDay.TotalMinutes/step))) {
                    var list=group.ToList(); var d=list[0]; double ideal=top+d.When.TimeOfDay.TotalMinutes*scale; double y=Math.Max(ideal,last+34); y=Math.Min(y,height-34); last=y;
                    UI.Rule(c,rx+4,ideal,rx+14,y+12,UI.B("#C97F58"),1.5); UI.Place(c,new Ellipse { Width=6,Height=6,Fill=UI.B("#C97F58") },rx+1,ideal-3);
                    var pin=UI.Button(d.When.ToString("HH:mm ")+d.Title+(list.Count>1?" ＋"+(list.Count-1):""),()=>PickDeadlines(list)); pin.Width=rail-24; pin.Height=30; pin.MinHeight=24; pin.Padding=new Thickness(5,3,3,3); pin.HorizontalContentAlignment=HorizontalAlignment.Left; pin.Margin=new Thickness(0); pin.Background=UI.B(d.Done?"#E4E8E1":"#F6E3D2"); pin.Content=new TextBlock { Text=(d.Done?"✓ ":"")+d.When.ToString("HH:mm ")+d.Title+(list.Count>1?" ＋"+(list.Count-1):""),TextTrimming=TextTrimming.CharacterEllipsis,FontSize=10 }; pin.ToolTip=String.Join("\n",list.Select(t=>t.When.ToString("HH:mm ")+t.Title)); UI.Place(c,pin,rx+14,y);
                }
            } else if(!bodyOnly) {
                double y=48;
                foreach(var d in deadlines) { UI.Place(c,DeadlineButton(d,rail-20,false),rx+10,y); y+=57; }
                c.Height=Math.Max(c.Height,y+12);
            }
            if(deadlines.Count==0&&rail>0) UI.Place(c,UI.Text("暂无截止事项\n用「＋DDL」添加",10,UI.Muted),rx+12,bodyOnly?12:52);
            if(from<=DateTime.Today&&from.AddDays(days)>DateTime.Today) { double x=gutter+(DateTime.Today-from).Days*col, y=top+DateTime.Now.TimeOfDay.TotalMinutes*scale; UI.Rule(c,x,y,x+col,y,UI.B("#CB7A62"),1.5); }
            return c;
        }
        Button DeadlineButton(Deadline d,double width,bool compact) {
            var s=new StackPanel(); s.Children.Add(new TextBlock { Text=(d.Done?"✓ ":d.Cutoff<DateTime.Now?"! ":"")+d.Title,FontSize=11,Foreground=d.Done?UI.Muted:UI.Ink,TextTrimming=TextTrimming.CharacterEllipsis });
            if(!compact) s.Children.Add(UI.Text(d.When.ToString("M/d ")+(d.AllDay?"全天":d.When.ToString("HH:mm")),10,UI.Muted));
            var b=UI.Button("",()=>EditDeadline(d,d.When)); b.Content=s; b.Width=width; b.Height=compact?30:50; b.Margin=new Thickness(0); b.HorizontalContentAlignment=HorizontalAlignment.Left; b.Background=d.Done?UI.B("#EBEDE7"):d.Cutoff<DateTime.Now?UI.B("#F6DFD6"):UI.B("#F3E9DA"); b.ToolTip=(d.Done?"已完成\n":"")+d.Title+"\n"+(d.Notes??""); return b;
        }
        void PickDeadlines(List<Deadline> items) {
            if(items.Count==1) { EditDeadline(items[0],items[0].When); return; }
            var w=Dialog("查看 DDL",390); var stack=DialogPanel(w);
            foreach(var d in items) { Deadline item=d; var b=UI.Button((d.Done?"✓ ":"")+(d.AllDay?"全天 ":d.When.ToString("HH:mm "))+d.Title,()=> { w.Close(); EditDeadline(item,item.When); }); b.Margin=new Thickness(0,0,0,7); b.HorizontalContentAlignment=HorizontalAlignment.Left; stack.Children.Add(b); }
            stack.Children.Add(UI.Button("关闭",()=>w.Close())); w.ShowDialog();
        }

        UIElement BuildMonth(DateTime month) {
            var root=new Grid(); for(int i=0;i<7;i++) root.ColumnDefinitions.Add(new ColumnDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height=new GridLength(28) }); for(int i=0;i<6;i++) root.RowDefinitions.Add(new RowDefinition());
            string[] weekdays={"一","二","三","四","五","六","日"}; for(int i=0;i<7;i++) { var t=UI.Text("周"+weekdays[i],11,UI.Muted); t.HorizontalAlignment=HorizontalAlignment.Center; Grid.SetColumn(t,i); root.Children.Add(t); }
            DateTime first=Dates.Monday(month);
            for(int i=0;i<42;i++) {
                DateTime d=first.AddDays(i); var sp=new StackPanel();
                sp.Children.Add(UI.Text(d.Day.ToString()+(d==DateTime.Today?" 今天":""),12,d.Month!=month.Month?UI.B("#ABB3AA"):d==DateTime.Today?UI.Accent:UI.Ink));
                var list=store.Data.Deadlines.Where(t=>t.When.Date==d).OrderBy(t=>t.Done).ThenBy(t=>t.When).ToList();
                foreach(var ddl in list.Take(2)) sp.Children.Add(new TextBlock { Text=(ddl.Done?"✓ ":"• ")+ddl.Title,FontSize=10,Foreground=ddl.Done?UI.Muted:UI.B("#A56B47"),TextTrimming=TextTrimming.CharacterEllipsis,Margin=new Thickness(0,4,0,0) });
                if(list.Count>2) sp.Children.Add(UI.Text("＋"+(list.Count-2)+" 项",9,UI.Muted));
                double minutes=store.Data.Activities.Sum(a=>Dates.Minutes(a,d,d.AddDays(1))); if(minutes>0) sp.Children.Add(UI.Text(Dates.Hours(minutes),9,UI.Muted));
                var button=UI.Button("",()=> { selected=d; view="日"; Render(); ScrollToHour(7); }); button.Content=sp; button.Padding=new Thickness(7); button.Margin=new Thickness(2); button.VerticalContentAlignment=VerticalAlignment.Top; button.HorizontalContentAlignment=HorizontalAlignment.Stretch; button.Background=d==DateTime.Today?UI.B("#E8F0E6"):Brushes.White; button.ClipToBounds=true; button.ToolTip=d.ToString("yyyy/M/d")+"\n"+(list.Count==0?"点击进入日视图，记录时间或 DDL":String.Join("\n",list.Select(t=>(t.Done?"✓ ":"")+(t.AllDay?"全天 ":t.When.ToString("HH:mm "))+t.Title)));
                Grid.SetColumn(button,i%7); Grid.SetRow(button,i/7+1); root.Children.Add(button);
            } return root;
        }
        UIElement BuildYear(DateTime year) {
            var scroll=new ScrollViewer { VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
            var grid=new Grid(); for(int i=0;i<3;i++) grid.ColumnDefinitions.Add(new ColumnDefinition()); for(int i=0;i<4;i++) grid.RowDefinitions.Add(new RowDefinition { Height=new GridLength(177) });
            for(int m=1;m<=12;m++) {
                DateTime month=new DateTime(year.Year,m,1); var stack=new StackPanel();
                var dates=store.Data.Deadlines.Where(d=>d.When.Year==year.Year&&d.When.Month==month.Month).ToList();
                stack.Children.Add(UI.Text(m+" 月"+(dates.Count>0?"   "+dates.Count+" 项":""),13,UI.Accent));
                var mini=new Grid { Margin=new Thickness(0,7,0,0) }; for(int x=0;x<7;x++) mini.ColumnDefinitions.Add(new ColumnDefinition()); for(int y=0;y<7;y++) mini.RowDefinitions.Add(new RowDefinition { Height=new GridLength(17) });
                for(int x=0;x<7;x++) { var t=UI.Text("一二三四五六日"[x].ToString(),9,UI.Muted); t.HorizontalAlignment=HorizontalAlignment.Center; Grid.SetColumn(t,x); mini.Children.Add(t); }
                int offset=((int)month.DayOfWeek+6)%7;
                for(int n=1;n<=DateTime.DaysInMonth(year.Year,m);n++) { DateTime date=month.AddDays(n-1); int slot=offset+n-1; bool has=dates.Any(d=>d.When.Date==date); var b=UI.Button(n.ToString(),()=> { selected=date; view="日"; Render(); ScrollToHour(7); }); b.FontSize=9; b.MinHeight=0; b.Padding=new Thickness(0); b.Margin=new Thickness(0); b.Background=has?UI.B("#F5DCC3"):date==DateTime.Today?UI.B("#D4E7DB"):Brushes.Transparent; b.ToolTip=date.ToString("M/d")+(has?" · 有 DDL":""); Grid.SetColumn(b,slot%7); Grid.SetRow(b,slot/7+1); mini.Children.Add(b); }
                stack.Children.Add(mini); var card=UI.Card(stack,Brushes.White); card.Margin=new Thickness(3); Grid.SetColumn(card,(m-1)%3); Grid.SetRow(card,(m-1)/3); grid.Children.Add(card);
            } scroll.Content=grid; return scroll;
        }

        Window Dialog(string title,double width) { return new Window { Title=title,Owner=this,Width=width,SizeToContent=SizeToContent.Height,WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,Topmost=Topmost,MaxHeight=Math.Max(400,SystemParameters.WorkArea.Height-40) }; }
        StackPanel DialogPanel(Window w) { var p=new StackPanel { Margin=new Thickness(22) }; w.Content=new ScrollViewer { Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto }; return p; }
        static void Field(StackPanel p,string label,UIElement input) { var t=UI.Text(label,11,UI.Muted); t.Margin=new Thickness(0,10,0,5); p.Children.Add(t); p.Children.Add(input); }
        static TextBox Input(string value) { return new TextBox { Text=value??"",MinHeight=32 }; }
        static bool TimeValue(string text,out TimeSpan value) {
            return TimeSpan.TryParseExact(text.Trim(),new[]{@"h\:mm",@"hh\:mm"},CultureInfo.InvariantCulture,out value)&&value.TotalHours<24&&value.TotalHours>=0;
        }
        bool Commit(Action<State> update) { try { store.Commit(update); Render(); return true; } catch(Exception e) { UI.Message(this,e.Message); return false; } }
        void EditActivity(Activity a,DateTime start,DateTime end) {
            var w=Dialog(a==null?"记录这段时间":"编辑时间记录",428); var p=DialogPanel(w);
            p.Children.Add(UI.Text(a==null?"这段时间，在做什么？":"编辑这段时间",19,UI.Ink));
            var title=Input(a==null?"":a.Title); title.MaxLength=120; Field(p,"事情名称",title);
            var category=new ComboBox { ItemsSource=Store.Categories,SelectedItem=a==null?"工作":a.Category }; Field(p,"分类",category);
            var sd=new DatePicker { SelectedDate=start.Date }; var st=Input(start.ToString("HH:mm")); var ed=new DatePicker { SelectedDate=end.Date }; var et=Input(end.ToString("HH:mm"));
            var startRow=new Grid(); startRow.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) }); startRow.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(95) }); startRow.Children.Add(sd); Grid.SetColumn(st,1); st.Margin=new Thickness(8,0,0,0); startRow.Children.Add(st); Field(p,"开始日期 / 时间（24 小时制）",startRow);
            var endRow=new Grid(); endRow.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(1,GridUnitType.Star) }); endRow.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(95) }); endRow.Children.Add(ed); Grid.SetColumn(et,1); et.Margin=new Thickness(8,0,0,0); endRow.Children.Add(et); Field(p,"结束日期 / 时间（跨夜请选择次日）",endRow);
            var notes=Input(a==null?"":a.Notes); notes.AcceptsReturn=true; notes.TextWrapping=TextWrapping.Wrap; notes.Height=68; notes.MaxLength=5000; notes.VerticalScrollBarVisibility=ScrollBarVisibility.Auto; Field(p,"详细信息（选填）",notes);
            var hint=UI.Text("不重复计算重叠时段；跨夜记录自动分配到每天。",10,UI.Muted); hint.Margin=new Thickness(0,10,0,0); p.Children.Add(hint);
            var buttons=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,15,0,0) };
            if(a!=null) buttons.Children.Add(UI.Button("删除",()=> { if(MessageBox.Show(w,"删除这条时间记录？","确认删除",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes&&Commit(s=>s.Activities.RemoveAll(x=>x.Id==a.Id))) w.Close(); }));
            buttons.Children.Add(UI.Button("取消",()=>w.Close()));
            var save=UI.Button("保存记录",()=> {
                TimeSpan ts,te; if(String.IsNullOrWhiteSpace(title.Text)||!sd.SelectedDate.HasValue||!ed.SelectedDate.HasValue||!TimeValue(st.Text,out ts)||!TimeValue(et.Text,out te)) { UI.Message(w,"请填写名称、有效日期，以及 HH:mm 格式的时间，例如 09:30。"); return; }
                var item=new Activity { Id=a==null?Guid.NewGuid().ToString():a.Id,Title=title.Text.Trim(),Category=(string)category.SelectedItem,Start=Dates.Stamp(sd.SelectedDate.Value.Date+ts),End=Dates.Stamp(ed.SelectedDate.Value.Date+te),Notes=notes.Text.Trim() };
                if(Commit(s=> { s.Activities.RemoveAll(x=>x.Id==item.Id); s.Activities.Add(item); })) w.Close();
            },true); save.IsDefault=true; buttons.Children.Add(save); p.Children.Add(buttons); w.Loaded+=(s,e)=>title.Focus(); w.ShowDialog();
        }
        void EditDeadline(Deadline ddl,DateTime date) {
            var w=Dialog(ddl==null?"添加 DDL / 重要时间点":"DDL 详情",428); var p=DialogPanel(w);
            p.Children.Add(UI.Text(ddl==null?"记下一个重要时间点":"DDL 详情",19,UI.Ink));
            var title=Input(ddl==null?"":ddl.Title); title.MaxLength=120; Field(p,"事情名称",title);
            var dp=new DatePicker { SelectedDate=date.Date }; Field(p,"日期",dp);
            var allDay=new CheckBox { Content="仅指定日期（全天）",IsChecked=ddl==null||ddl.AllDay,Margin=new Thickness(0,12,0,0),Foreground=UI.Ink }; p.Children.Add(allDay);
            var time=Input(ddl==null?"18:00":ddl.When.ToString("HH:mm")); time.IsEnabled=allDay.IsChecked!=true; Field(p,"具体时间（24 小时制，HH:mm）",time); allDay.Checked+=(s,e)=>time.IsEnabled=false; allDay.Unchecked+=(s,e)=>time.IsEnabled=true;
            var notes=Input(ddl==null?"":ddl.Notes); notes.AcceptsReturn=true; notes.TextWrapping=TextWrapping.Wrap; notes.Height=90; notes.MaxLength=10000; notes.VerticalScrollBarVisibility=ScrollBarVisibility.Auto; Field(p,"详细信息（选填）",notes);
            var done=new CheckBox { Content="已完成",IsChecked=ddl!=null&&ddl.Done,Margin=new Thickness(0,14,0,0),Foreground=UI.Ink }; p.Children.Add(done);
            p.Children.Add(new TextBlock { Text="全天事项显示在全天栏；具体时间显示在日视图右侧的插针上。",FontSize=10,Foreground=UI.Muted,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0) });
            var buttons=new StackPanel { Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,15,0,0) };
            if(ddl!=null) buttons.Children.Add(UI.Button("删除",()=> { if(MessageBox.Show(w,"删除这条 DDL？","确认删除",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes&&Commit(s=>s.Deadlines.RemoveAll(x=>x.Id==ddl.Id))) w.Close(); }));
            buttons.Children.Add(UI.Button("取消",()=>w.Close()));
            var save=UI.Button("保存 DDL",()=> {
                TimeSpan ts=TimeSpan.Zero; bool ad=allDay.IsChecked==true;
                if(String.IsNullOrWhiteSpace(title.Text)||!dp.SelectedDate.HasValue||(!ad&&!TimeValue(time.Text,out ts))) { UI.Message(w,"请填写名称、有效日期，以及 HH:mm 格式的时间。"); return; }
                var item=new Deadline { Id=ddl==null?Guid.NewGuid().ToString():ddl.Id,Title=title.Text.Trim(),Due=Dates.Stamp(dp.SelectedDate.Value.Date+(ad?TimeSpan.Zero:ts)),AllDay=ad,Done=done.IsChecked==true,Notes=notes.Text.Trim() };
                if(Commit(s=> { s.Deadlines.RemoveAll(x=>x.Id==item.Id); s.Deadlines.Add(item); })) { notified.Remove(item.Id); w.Close(); }
            },true); save.IsDefault=true; buttons.Children.Add(save); p.Children.Add(buttons); w.Loaded+=(s,e)=>title.Focus(); w.ShowDialog();
        }

        void InitTray() {
            tray=new Forms.NotifyIcon { Icon=System.Drawing.SystemIcons.Application,Text="拾周 · 点击打开周记",Visible=true };
            var menu=new Forms.ContextMenuStrip(); menu.Items.Add("打开拾周",null,(s,e)=>Dispatcher.Invoke(new Action(Restore))); menu.Items.Add("收起为悬浮条",null,(s,e)=>Dispatcher.Invoke(new Action(CollapseToFloat))); menu.Items.Add("退出",null,(s,e)=>Dispatcher.Invoke(new Action(Quit))); tray.ContextMenuStrip=menu;
            tray.MouseClick+=(s,e)=> { if(e.Button==Forms.MouseButtons.Left) Dispatcher.Invoke(new Action(Restore)); };
            tray.BalloonTipClicked+=(s,e)=>Dispatcher.Invoke(new Action(Restore));
            Tick();
        }
        void Tick() {
            DateTime now=DateTime.Now;
            if(tray!=null) {
                var due=store.Data.Deadlines.Where(d=>!d.Done&&!notified.Contains(d.Id)&&((!d.AllDay&&d.When<=now.AddMinutes(30)&&d.When>=now.AddMinutes(-5))||(d.AllDay&&d.When.Date==now.Date&&now.Hour>=9))).OrderBy(d=>d.When).ToList();
                if(due.Count>0) { foreach(var d in due) notified.Add(d.Id); tray.ShowBalloonTip(7000,"拾周 · DDL 提醒",String.Join("\n",due.Take(4).Select(d=>(d.AllDay?"今天 ":d.When.ToString("HH:mm "))+d.Title)),Forms.ToolTipIcon.Info); }
            }
            if(floating!=null) floating.UpdateText(); if(IsVisible&&OwnedWindows.Count==0&&Mouse.LeftButton!=MouseButtonState.Pressed) Render();
        }
        void Remember() {
            Rect b=WindowState==WindowState.Maximized?RestoreBounds:new Rect(Left,Top,ActualWidth,ActualHeight);
            try { store.Commit(s=> { s.Settings.Left=b.Left; s.Settings.Top=b.Top; s.Settings.Width=b.Width; s.Settings.Height=b.Height; s.Settings.Pinned=Topmost; s.Settings.Step=step; s.Settings.View=view; }); }
            catch(Exception e) { UI.Message(this,"窗口设置保存失败："+e.Message); }
        }
        public void CollapseToFloat() {
            if(!IsVisible) return; Remember();
            if(floating==null) floating=new FloatingWindow(this,store);
            floating.Left=Math.Max(SystemParameters.WorkArea.Left,Math.Min(Left+ActualWidth-205,SystemParameters.WorkArea.Right-205)); floating.Top=Math.Max(SystemParameters.WorkArea.Top,Math.Min(Top,SystemParameters.WorkArea.Bottom-44));
            floating.UpdateText(); floating.Show(); Hide();
        }
        public void Restore() { if(floating!=null) floating.Hide(); Show(); WindowState=WindowState.Normal; Activate(); Render(); }
        public void Quit() { Remember(); quitting=true; Close(); }
        void ExportBackup() {
            var dialog=new SaveFileDialog { Filter="拾周数据备份 (*.json)|*.json",FileName="拾周备份-"+DateTime.Now.ToString("yyyyMMdd-HHmm")+".json" };
            if(dialog.ShowDialog(this)==true) try { File.WriteAllText(dialog.FileName,Store.Json().Serialize(store.Data),new System.Text.UTF8Encoding(false)); UI.Message(this,"备份已保存。内含全部时间记录和 DDL。"); } catch(Exception e) { UI.Message(this,"备份失败："+e.Message); }
        }
        void ImportBackup() {
            var dialog=new OpenFileDialog { Filter="拾周数据备份 (*.json)|*.json" };
            if(dialog.ShowDialog(this)==true) try { State incoming=Store.Read(dialog.FileName); store.Merge(incoming); Render(); UI.Message(this,"备份已合并。同 ID 的已有记录保留原样；时间重叠会拒绝整次导入。"); } catch(Exception e) { UI.Message(this,"导入未完成，原数据保留。\n"+e.Message); }
        }
        void ExportWeek() {
            DateTime monday=Dates.Monday(selected); var dialog=new SaveFileDialog { Filter="周记图片 (*.png)|*.png",FileName="拾周-"+monday.ToString("yyyyMMdd")+".png" };
            if(dialog.ShowDialog(this)!=true) return;
            try { SaveWeekImage(dialog.FileName,monday); UI.Message(this,"本周完整时间轴、DDL 和分类统计已导出。"); } catch(Exception e) { UI.Message(this,"导出失败："+e.Message); }
        }
        public void SaveWeekImage(string path,DateTime monday) {
            var page=new StackPanel { Width=1130,Background=Brushes.White,Margin=new Thickness(0) };
            var title=UI.Text("拾周 / WEEKLY JOURNAL",24,UI.Accent); title.Margin=new Thickness(24,22,24,5); page.Children.Add(title);
            var subtitle=UI.Text(monday.ToString("yyyy.MM.dd")+" — "+monday.AddDays(6).ToString("yyyy.MM.dd"),14,UI.Muted); subtitle.Margin=new Thickness(24,0,24,20); page.Children.Add(subtitle);
            var chart=BuildTimeline(monday,7,1082,true); chart.Margin=new Thickness(24,0,24,0); page.Children.Add(chart);
            var sums=BuildSummary(monday,monday.AddDays(7)); ((FrameworkElement)sums).Margin=new Thickness(24,20,24,24); page.Children.Add(sums);
            page.Measure(new Size(1130,Double.PositiveInfinity)); page.Arrange(new Rect(new Point(0,0),page.DesiredSize)); page.UpdateLayout();
            var image=new RenderTargetBitmap(1130,(int)Math.Ceiling(page.ActualHeight),96,96,PixelFormats.Pbgra32); image.Render(page); var enc=new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(image)); using(var stream=File.Create(path)) enc.Save(stream);
        }
        void Help() { UI.Message(this,"拾周 1.1\n\n• 拖动标题栏移动窗口，双击标题栏放大。边框和四角均可缩放。\n• 日/周视图：在空白时间轴上拖动，记录一段时间；点击色块编辑。\n• "+String.Join("、",Store.Categories)+"自动按当前日/周/月/年统计；重叠时段不允许保存。\n• ＋DDL：支持全天、具体时间、详情、完成状态。点击日视图右侧插针或日历查看。\n• — 或 × 收起成悬浮条，单击悬浮条展开，拖动小把手移动。\n• "+(hotkey?"Ctrl+Alt+W 可展开/收起。":"Ctrl+Alt+W 被其他程序占用，请使用悬浮条或托盘打开。")+"\n• 托盘右键或 ··· 菜单可彻底退出。\n• 程序运行时，具体时间 DDL 提前 30 分钟尝试托盘提醒；全天事项在当天 9 点后提醒。系统通知设置可能影响显示；关机、退出或休眠期间不提醒。\n• ··· 菜单可导出本周图片、备份/导入数据。\n\n数据位置："+store.FilePath); }
    }

    public class FloatingWindow : Window {
        readonly MainWindow main; readonly Store store; TextBlock info;
        public FloatingWindow(MainWindow owner,Store source) {
            main=owner; store=source; Title="拾周悬浮条"; Width=205; Height=44; WindowStyle=WindowStyle.None; ResizeMode=ResizeMode.NoResize; ShowInTaskbar=false; Topmost=true; Background=UI.Accent;
            var p=new DockPanel { Margin=new Thickness(6) }; Content=p;
            var grip=UI.Text("⠿",21,Brushes.White); grip.Width=23; grip.Cursor=Cursors.SizeAll; grip.ToolTip="拖动这里移动悬浮条"; grip.MouseLeftButtonDown+=(s,e)=>DragMove(); p.Children.Add(grip);
            var open=UI.Button("",()=>main.Restore()); open.Padding=new Thickness(3); open.Margin=new Thickness(0); open.MinHeight=30; open.Background=UI.Accent; info=UI.Text("拾周 · 点击展开",11,Brushes.White); open.Content=info; p.Children.Add(open);
            var cm=new ContextMenu(); var restore=new MenuItem { Header="打开拾周" }; restore.Click+=(s,e)=>main.Restore(); cm.Items.Add(restore); var exit=new MenuItem { Header="退出" }; exit.Click+=(s,e)=>main.Quit(); cm.Items.Add(exit); ContextMenu=cm;
        }
        public void UpdateText() { int n=store.Data.Deadlines.Count(d=>!d.Done&&d.When.Date==DateTime.Today); info.Text="拾周 · "+(n>0?"今天 "+n+" 项 DDL":"点击展开"); }
    }
    public static class Program {
        static Mutex mutex;
        static EventWaitHandle wake;
        static RegisteredWaitHandle wakeRegistration;
        [STAThread] public static void Main(string[] args) {
            try {
                bool preview=args.Contains("--preview"), render=args.Contains("--render-preview");
                string root=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Weeknote");
                if(preview||render) root=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"preview-data");
                int dataArg=Array.IndexOf(args,"--data-dir"); if(dataArg>=0&&dataArg+1<args.Length) root=System.IO.Path.GetFullPath(args[dataArg+1]);
                string instanceKey=StableHash(root); bool created; mutex=new Mutex(true,"Local\\Weeknote-"+instanceKey,out created);
                wake=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\Weeknote-Wake-"+instanceKey);
                if(!created) { wake.Set(); return; }
                var app=new Application { ShutdownMode=ShutdownMode.OnMainWindowClose }; UI.Styles(app);
                app.DispatcherUnhandledException+=(s,e)=> { MessageBox.Show("操作未完成："+e.Exception.Message,"拾周"); e.Handled=true; };
                var source=new Store(System.IO.Path.Combine(root,"data.json"));
                if((preview||render)&&source.Data.Activities.Count==0&&source.Data.Deadlines.Count==0) Seed(source);
                var main=new MainWindow(source,preview||render); app.MainWindow=main;
                wakeRegistration=ThreadPool.RegisterWaitForSingleObject(wake,(s,t)=> { if(!app.Dispatcher.HasShutdownStarted) app.Dispatcher.BeginInvoke(new Action(main.Restore)); },null,Timeout.Infinite,false);
                if(render) { string output=System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"周记示例.png"); main.SaveWeekImage(output,Dates.Monday(DateTime.Today)); return; }
                app.Run(main);
            } catch(Exception e) { File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(),"weeknote-error.txt"),e.ToString()); MessageBox.Show(e.Message,"拾周启动失败"); }
            finally { if(wakeRegistration!=null) wakeRegistration.Unregister(null); if(wake!=null) wake.Dispose(); if(mutex!=null) mutex.Dispose(); }
        }
        static string StableHash(string s) { unchecked { uint h=2166136261; foreach(char c in s.ToUpperInvariant()) h=(h^c)*16777619; return h.ToString("X8"); } }
        static void Seed(Store store) {
            DateTime monday=Dates.Monday(DateTime.Today);
            store.Commit(s=> {
                s.Settings.Width=980; s.Settings.Height=760; s.Settings.View="周";
                for(int day=0;day<7;day++) {
                    DateTime date=monday.AddDays(day); bool weekend=day>=5;
                    Add(s,date,0,7.5,"睡觉","好好睡一觉"); Add(s,date,7.5,8.5,"生活","早餐 / 整理");
                    Add(s,date,8.5,12,weekend?"娱乐":day==2?"学习/上课":"科研",weekend?"出门走走":day==2?"上课 / 整理笔记":"阅读文献 / 整理思路");
                    Add(s,date,12,13.5,"生活","午饭 / 午休"); Add(s,date,13.5,17.5,weekend?"生活":day==0?"工作":"科研",weekend?"陪家人 / 去买花":day==0?"整理材料 / 日常事务":"实验 / 写作");
                    Add(s,date,17.5,19,"生活","晚饭 / 散步"); Add(s,date,19,21,"娱乐","电影 / 自由时间"); Add(s,date,21,21.5,"其他","机动时间"); Add(s,date,21.5,22.5,"生活","洗漱 / 周记"); Add(s,date,22.5,24,"睡觉","休息");
                }
                s.Deadlines.Add(new Deadline { Id=Guid.NewGuid().ToString(),Title="提交课程作业",Due=Dates.Stamp(DateTime.Today.AddDays(1)),AllDay=true,Notes="示例：检查附件，提交后勾选已完成。" });
                s.Deadlines.Add(new Deadline { Id=Guid.NewGuid().ToString(),Title="组会汇报",Due=Dates.Stamp(DateTime.Today.AddHours(14.5)),Notes="示例：准备三页进展和下周计划。" });
                s.Deadlines.Add(new Deadline { Id=Guid.NewGuid().ToString(),Title="论文初稿",Due=Dates.Stamp(monday.AddDays(4).AddHours(18)),Notes="示例数据，不会写入正式使用的数据目录。" });
            });
        }
        static void Add(State s,DateTime d,double start,double end,string category,string title) { s.Activities.Add(new Activity { Id=Guid.NewGuid().ToString(),Title=title,Category=category,Start=Dates.Stamp(d.AddHours(start)),End=Dates.Stamp(d.AddHours(end)) }); }
    }
}
