using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

namespace OpenNotch;

internal partial class CompanionBar : Window,IDisposable
{
    readonly App app;
    readonly DispatcherTimer watch=new(){Interval=TimeSpan.FromMilliseconds(80)};
    readonly DispatcherTimer hover=new(){Interval=TimeSpan.FromMilliseconds(320)};
    readonly MotionClock slide;
    readonly TranslateTransform shift=new();
    double reveal,fromReveal,toReveal;
    int slideDuration;
    long slideStart;
    readonly Dictionary<string,int> cycles=new(StringComparer.OrdinalIgnoreCase);
    readonly List<Action> updates=new();
    readonly nint handle;
    BarLayout layout;
    BarPreview config=new();
    TaskGroup[] groups=[];
    WindowChooser? chooser;
    LiquidMenu? menu;
    internal LiquidMenu? Flyout=>menu;
    Button? pending;
    Box bounds;
    bool blocked=true,primary,disposed,keyboard;
    Button? previewAnchor;
    long edgeSince,leftAt;
    internal BarState State{get;private set;}=BarState.Hidden;
    internal Materials Materials=>app.Materials;
    internal SurfaceSkin Skin {get;}
    internal WindowChooser? Chooser=>chooser;
    internal CompanionBar(App owner)
    {
        app=owner;
        slide=new MotionClock(app);
        InitializeComponent();
        Skin=app.Materials.Attach(this,Face,Rim);
        handle=new WindowInteropHelper(this).EnsureHandle();
        Desktop.SetWindowLongW(handle,-20,Desktop.GetWindowLongW(handle,-20)|0x80);
        Closed+=(_,_)=>{
            if(disposed)return;
            disposed=true;
            watch.Stop();hover.Stop();slide.Stop();
            if(!Dispatcher.HasShutdownStarted)Dispatcher.InvokeAsync(()=>{
                if(!Dispatcher.HasShutdownStarted && app.Options.BarEnabled)Disable();
            });
        };
        InitDock();
        watch.Tick+=(_,_)=>Watch();
        hover.Tick+=(_,_)=>{
            hover.Stop();
            if(pending is {IsMouseOver:true,Tag:TaskGroup g} button && menu==null)Choose(g,button,false);
        };
        Face.RenderTransform=shift;
        slide.Tick+=(_,_)=>{
            double t=System.Diagnostics.Stopwatch.GetElapsedTime(slideStart).TotalMilliseconds/slideDuration;
            if(t>=1 || !Motion.Enabled(app.Options)){Finish(toReveal==1);return;}
            reveal=fromReveal+(toReveal-fromReveal)*Motion.Ease(t);
            Place();
        };
        Closed+=(_,_)=>slide.Stop();
        PreviewMouseDown+=(_,_)=>keyboard=false;
        Deactivated+=(_,_)=>keyboard=false;
        PreviewKeyDown+=(_,e)=>{
            if(e.Key==Key.Tab)keyboard=true;
            if(e.Key!=Key.Escape)return;
            keyboard=false;Dismiss();Keyboard.ClearFocus();
            if(config.AutoHide)Transition(false);
        };
        MouseRightButtonUp+=(_,e)=>{
            if(!e.Handled)OpenMenu(this,[("Taskbar settings",Settings),("Disable companion",Disable)]);
        };
    }
    internal void FocusBar()
    {
        if(blocked || disposed)return;
        Finish(true);Activate();keyboard=true;
        if(Row.Children.Count>0)Row.Children[0].Focus();
    }
    internal void Update(BarLayout area,BarPreview p,bool main,TaskGroup[] items,bool suppressed)
    {
        if(disposed)return;
        if(!Motion.Enabled(app.Options) && (gain!=0 || spread!=0 || DockMoving))ResetDock();
        bool changed=hasRestore!=app.Options.ReplaceTaskbar || layout!=area || config!=p || primary!=main || groups.Length!=items.Length ||
            groups.Where((g,i)=>g.Key!=items[i].Key||g.Pinned!=items[i].Pinned||!g.Windows.SequenceEqual(items[i].Windows)).Any();
        bool resume=blocked;
        blocked=suppressed;
        if(blocked){if(!resume){Dismiss(true);Finish(false);watch.Stop();}return;}
        // Keep an open chooser stable while unrelated apps change titles.
        if(changed && hasRestore==app.Options.ReplaceTaskbar && !resume && layout==area && config==p && primary==main &&
            (menu!=null || chooser!=null && chooser.Group.Windows.All(BarTasks.Alive)))return;
        if(changed || resume){
            Dismiss(true);ResetDock();
            layout=area;config=p;primary=main;groups=items;
            Build();
            if(keyboard && Row.Children.Count>0)Row.Children[0].Focus();
            if(resume || !config.AutoHide)Finish(!config.AutoHide);
            if(config.AutoHide)watch.Start();else watch.Stop();
        }
        if(IsVisible)foreach(var update in updates)update();
    }
    void Watch()
    {
        long now=Environment.TickCount64;
        if(blocked||disposed)return;
        bool held=menu!=null || chooser?.IsMouseOver==true || chooser?.IsKeyboardFocusWithin==true ||
            (chooser==null?IsMouseOver:previewAnchor?.IsMouseOver==true) || IsMouseCaptureWithin || keyboard && IsKeyboardFocusWithin && IsActive;
        if(chooser!=null && !chooser.Group.Windows.All(BarTasks.Alive))Dismiss();
        if(!config.AutoHide && chooser==null && menu==null){watch.Stop();State=BarState.Visible;return;}
        if(held){
            leftAt=0;
            if(State==BarState.Hiding)Transition(true);
            if(State==BarState.Visible)State=BarState.Held;
            return;
        }
        if(State==BarState.Held)State=BarState.Visible;
        if(State==BarState.Hidden){
            if(!layout.AtEdge(Forms.Cursor.Position,bounds) || Forms.Control.MouseButtons!=Forms.MouseButtons.None){edgeSince=0;return;}
            if(edgeSince==0)edgeSince=now;
            if(now-edgeSince>=130){edgeSince=0;Transition(true);}
            return;
        }
        if(leftAt==0)leftAt=now;
        if(now-leftAt<410 || Forms.Control.MouseButtons!=Forms.MouseButtons.None)return;
        Dismiss();
        if(config.AutoHide && !IsMouseOver && State==BarState.Visible)Transition(false);
    }
    internal void Transition(bool show)
    {
        slide.Stop();
        fromReveal=reveal;toReveal=show?1:0;
        var speed=config.Speed switch{"Slow"=>270,"Fast"=>95,"Instant"=>0,_=>165};
        slideDuration=Motion.Duration(app.Options,speed*Math.Sqrt(Math.Abs(toReveal-reveal)));
        if(slideDuration==0){Finish(show);return;}
        State=show?BarState.Revealing:BarState.Hiding;
        if(show&&!IsVisible){Opacity=0;Show();}
        Place();
        slideStart=System.Diagnostics.Stopwatch.GetTimestamp();
        slide.Start();
    }
    void Finish(bool show)
    {
        slide.Stop();reveal=show?1:0;Opacity=1;
        leftAt=edgeSince=0;
        State=show?BarState.Visible:BarState.Hidden;
        if(show){if(!IsVisible)Show();Place();}else Hide();
    }
    void Place()
    {
        bounds=layout.Place(Row.Children.Count,gain*112+spread,gain*44);
        Width=bounds.Width/layout.Dpi;Height=bounds.Height/layout.Dpi;
        var points=layout.OutlinePoints(bounds);
        Rim.Data=Face.Clip=Outline.Path(points,layout.Dpi);
        // The HWND stays inside the display. Translate the hit region with
        // the face so the vacated edge passes clicks through during travel.
        int dx=layout.Side?(int)Math.Round((layout.Edge=="Left"?-1:1)*bounds.Width*(1-reveal)):0;
        int dy=layout.Side?0:(int)Math.Round(bounds.Height*(1-reveal));
        shift.X=dx/layout.Dpi;shift.Y=dy/layout.Dpi;
        Opacity=Math.Min(1,reveal*3);
        if(dx!=0||dy!=0)for(int i=0;i<points.Length;i++)points[i].Offset(dx,dy);
        Desktop.Place(handle,bounds,points);
    }
    internal void Dismiss(bool immediate=false)
    {
        hover.Stop();pending=null;
        chooser?.Close();
        menu?.Dismiss(immediate);
    }
    void Disable()=>app.Apply(app.Options with{BarEnabled=false});
    void Settings()=>app.OpenTaskbarSettings();
    void Run(Action action)
    {
        try{action();}
        catch(Exception){app.Send(Signal.Problem,"Action unavailable");}
    }
    internal void OpenMenu(FrameworkElement anchor,List<(string,Action)> commands,bool overflow=false)
    {
        if(commands.Count==0 || disposed || blocked)return;
        Dismiss(true);
        if(overflow)Spread(true);
        var popup=new LiquidMenu(this,app,layout,bounds,anchor,commands,Run);
        popup.Closed+=(_,_)=>{
            if(menu!=popup)return;
            menu=null;Spread(false);
        };
        menu=popup;watch.Start();popup.Show();
    }
    internal void QuickActions(FrameworkElement anchor)
    {
        List<(string,Action)> actions=[("Windows Start",()=>BarTasks.ShellKey(false)),("Playback and timer",app.OpenSettings),
            ("Taskbar settings",Settings),("Disable companion",Disable)];
        if(app.Options.ReplaceTaskbar)actions.Insert(0,("Restore Windows taskbar and tray",app.RestoreTaskbar));
        OpenMenu(anchor,actions);
    }
    internal void Choose(TaskGroup g,FrameworkElement button,bool activate)
    {
        if(!IsVisible || g.Windows.Length==0 || !g.Windows.All(BarTasks.Alive))return;
        if(chooser?.Group!=g){
            Dismiss();
            var view=new WindowChooser(this,g,button,layout);
            view.Closed+=(_,_)=>{if(chooser==view){chooser=null;previewAnchor=null;if(!IsMouseOver)RelaxDock();}};
            previewAnchor=button as Button;
            chooser=view;watch.Start();view.Show();
        }
        if(activate && chooser!=null){
            chooser.Activate();
            if(keyboard)chooser.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }
    internal void Act(TaskEntry window,bool close=false)
    {
        Dismiss();
        if(!BarTasks.Act(window,close))app.Send(Signal.Problem,close?"Cannot close window":"Cannot switch window");
    }
    void ClickGroup(TaskGroup g,Button button)
    {
        if(g.Windows.Length==0){BarTasks.Launch(g.Key);return;}
        if(g.Windows.Length>1 && config.Thumbnails){Choose(g,button,true);return;}
        int index=cycles.GetValueOrDefault(g.Key)%g.Windows.Length;
        cycles[g.Key]=index+1;
        Act(g.Windows[index]);
    }
    void Pin(TaskGroup g)
    {
        var pins=(app.Options.Pins??[]).Where(k=>!string.Equals(k,g.Key,StringComparison.OrdinalIgnoreCase)).ToList();
        if(!g.Pinned){
            if(pins.Count>=16){app.Send(Signal.Problem,"16 pinned apps maximum");return;}
            pins.Add(g.Key);
        }
        app.Apply(app.Options with{Pins=pins.ToArray()});
    }
    sealed record Item(string Label,object Visual,Action<Button> Click,TaskGroup? Group=null,Action<Button>? Refresh=null);
    static TextBlock Glyph(string glyph)=>new(){Text=glyph,FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=18};
    static TextBlock Text(string text)=>new(){Text=text,FontSize=11,TextAlignment=TextAlignment.Center,FontWeight=FontWeights.SemiBold};
    Item TaskItem(TaskGroup group)
    {
        var grid=new Grid{Width=36,Height=39};
        var icon=app.Bars.Icon(group.Key);
        if(icon!=null)grid.Children.Add(new Image{Source=icon,Height=29,Width=29});
        else grid.Children.Add(new TextBlock{Text="\uE737",FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=22,
            HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center});
        if(group.Windows.Length>0){
            var marker=new Border{Height=3,Width=group.Windows.Length>1?18:8,
                CornerRadius=new CornerRadius(2),VerticalAlignment=VerticalAlignment.Bottom};
            grid.Children.Add(marker);
            updates.Add(()=>{
                var foreground=Desktop.GetForegroundWindow();
                marker.Background=group.Windows.Any(t=>t.Handle==foreground)?Brushes.Aquamarine:Brushes.SlateGray;
            });
        }
        if(group.Windows.Length>1)grid.Children.Add(new Border{Background=Brushes.DarkSlateBlue,CornerRadius=new CornerRadius(7),
            MinWidth=15,HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Top,
            Child=Text(group.Windows.Length.ToString())});
        return new(group.Label,grid,b=>ClickGroup(group,b),group);
    }
    bool hasRestore;
    void Build()
    {
        foreach(string key in cycles.Keys.Where(k=>!groups.Any(g=>g.Key==k)).ToArray())cycles.Remove(key);
        updates.Clear();Row.Children.Clear();
        Row.Orientation=layout.Side?Orientation.Vertical:Orientation.Horizontal;
        var items=new List<Item>{new("Start",Glyph("\uE8A9"),_=>BarTasks.ShellKey(false))};
        hasRestore=app.Options.ReplaceTaskbar;
        if(hasRestore)items.Add(new("Restore Windows taskbar and tray",Glyph("\uE73F"),_=>app.RestoreTaskbar()));
        items.AddRange(groups.Select(TaskItem));
        if(!config.Minimal){
            if(config.Music){
                var visual=new Grid{Width=32,Height=32};
                var art=new Image{Stretch=Stretch.UniformToFill,Opacity=.66,Clip=new RectangleGeometry(new Rect(0,0,32,32),7,7)};
                var symbol=Glyph("");symbol.HorizontalAlignment=HorizontalAlignment.Center;symbol.VerticalAlignment=VerticalAlignment.Center;
                visual.Children.Add(art);visual.Children.Add(symbol);
                items.Add(new("Playback",visual,_=>{
                    if(app.Song.Toggle)app.Player?.Command(0);else app.OpenSettings();
                },Refresh:b=>{
                    art.Source=app.Song.Cover;
                    symbol.Text=app.Song.Playing?"\uE769":"\uE768";
                    Label(b,(app.Song.Playing?"Pause · ":"Play · ")+app.Song.Title);
                }));
            }
            if(config.Timer){
                var timer=Text("");
                items.Add(new("Focus timer",timer,_=>{
                    if(app.State.Done)app.Send(Signal.Dismiss);else app.FocusAction();
                },Refresh:b=>{
                    timer.Text=app.State.Done?"Done":OpenNotch.Focus.Format(app.Seconds);
                    Label(b,(app.Timer.Until!=null?"Pause focus ":app.State.Done?"Dismiss ":"Start focus ")+timer.Text);
                }));
            }
            if(config.Battery){
                var battery=Text("");
                items.Add(new("Battery",battery,_=>BarTasks.Settings("powersleep"),Refresh:b=>{
                    battery.Text=app.Battery.EndsWith('%')?app.Battery.Split(' ')[^1]:"AC";
                    Label(b,app.Battery);
                }));
            }
            if(primary){
                if(config.Network)items.Add(new("Network settings",Glyph("\uE701"),_=>BarTasks.Settings("network-status")));
                if(config.Sound){
                    var speaker=Glyph("");
                    items.Add(new("Sound settings",speaker,_=>BarTasks.Settings("sound"),Refresh:b=>{
                        speaker.Text=app.Sound?.Muted==true?"\uE74F":"\uE767";
                        Label(b,(app.Sound?.Label??"Sound")+" · Scroll to adjust");
                    }));
                }
                if(config.Clock){
                    var clock=Text("");
                    items.Add(new("Date and time",clock,_=>BarTasks.Settings("dateandtime"),Refresh:b=>{
                        clock.Text=DateTime.Now.ToString("HH:mm\nMM/dd");Label(b,DateTime.Now.ToLongDateString());
                    }));
                }
                if(config.Notices)items.Add(new("Notifications",Glyph("\uE91C"),_=>BarTasks.ShellKey(true)));
            }
        }
        if(items.Count>layout.Capacity){
            var extras=items.Skip(layout.Capacity-1).ToList();
            items.RemoveRange(layout.Capacity-1,extras.Count);
            items.Add(new("More",Glyph("\uE712"),button=>{
                var actions=new List<(string,Action)>();
                foreach(var item in extras){
                    if(item.Group is {} g){
                        foreach(var entry in g.Windows)actions.Add((entry.Title,()=>Act(entry)));
                        if(g.Windows.Length==0)actions.Add((g.Name,()=>BarTasks.Launch(g.Key)));
                        if(BarTasks.CanPin(g.Key))actions.Add(((g.Pinned?"Unpin ":"Pin ")+g.Name,()=>Pin(g)));
                    }else actions.Add((item.Label,()=>item.Click(button)));
                }
                OpenMenu(button,actions,true);
            }));
        }
        foreach(var item in items){
            var button=new Button{Content=item.Visual,Tag=item.Group};
            AutomationProperties.SetName(button,item.Label);
            if(item.Refresh!=null){
                updates.Add(()=>item.Refresh(button));
                item.Refresh(button);
            }else if(item.Group==null || !config.Thumbnails || item.Group.Windows.Length==0)button.ToolTip=item.Label;
            if(item.Label=="Sound settings" && item.Group==null)
                button.PreviewMouseWheel+=(_,e)=>{if(app.Sound is {Ready:true} audio)audio.Set(audio.Level+Math.Sign(e.Delta)*2);e.Handled=true;};
            if(item.Label=="Playback" && item.Group==null)
                button.PreviewMouseWheel+=(_,e)=>{if(app.Sound is {Ready:true} audio)audio.Set(audio.Level+Math.Sign(e.Delta)*2);e.Handled=true;};
            button.Click+=(_,_)=>Run(()=>item.Click(button));
            if(item.Label=="Start" && item.Group==null){
                button.PreviewMouseRightButtonUp+=(_,e)=>{e.Handled=true;QuickActions(button);};
                button.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Apps || e.Key==Key.F10 && Keyboard.Modifiers==ModifierKeys.Shift){e.Handled=true;QuickActions(button);}};
            }
            if(item.Group is {} g){
                button.MouseEnter+=(_,_)=>{
                    if(config.Thumbnails && g.Windows.Length>0){pending=button;hover.Stop();hover.Start();}
                };
                button.MouseLeave+=(_,_)=>{if(pending==button){pending=null;hover.Stop();}};
                void Commands()
                {
                    var actions=new List<(string,Action)>();
                    if(BarTasks.CanPin(g.Key)){
                        actions.Add((g.Pinned?"Unpin":"Pin to companion",()=>Pin(g)));
                        actions.Add(("Launch",()=>BarTasks.Launch(g.Key)));
                    }
                    foreach(var t in g.Windows)actions.Add(("Close "+t.Title,()=>Act(t,true)));
                    actions.Add(("Taskbar settings",Settings));
                    actions.Add(("Disable companion",Disable));
                    OpenMenu(button,actions);
                }
                button.PreviewMouseRightButtonUp+=(_,e)=>{e.Handled=true;Commands();};
                button.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Apps || e.Key==Key.F10 && Keyboard.Modifiers==ModifierKeys.Shift){e.Handled=true;Commands();}};
            }
            Row.Children.Add(button);
        }
        Place();
    }
    static void Label(Button button,string label)
    {
        if(button.ToolTip as string==label)return;
        button.ToolTip=label;
        AutomationProperties.SetName(button,label);
    }
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        watch.Stop();hover.Stop();slide.Stop();Dismiss(true);Close();
    }
}
