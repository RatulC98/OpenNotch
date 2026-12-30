using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace OpenNotch;

internal sealed partial class App
{
    internal string? ReplacementError;
    long nextCheck;
    bool competing;
    internal bool OtherReplacement()
    {
        if(Environment.TickCount64<nextCheck)return competing;
        nextCheck=Environment.TickCount64+5000;
        var peers=Process.GetProcessesByName("NotchPixel");
        competing=false;
        using var self=Process.GetCurrentProcess();
        foreach(var peer in peers){
            using(peer)try{competing|=peer.SessionId==self.SessionId;}catch(InvalidOperationException){}
        }
        return competing;
    }
    internal void ReplacementLost()
    {
        ReplacementError=competing?"Close NotchPixel before trying replacement.":
            !Surface.Shortcut?"Ctrl+Alt+N is unavailable. Replacement needs a working settings shortcut.":
            "Replacement stopped. Check the Windows tray and try again from Taskbar settings.";
        Options=Options with{ReplaceTaskbar=false,TrialAccepted=false};
        SavePreferences();Notify();
    }
    internal void RestoreTaskbar()
    {
        ReplacementError=null;
        Apply(Options with{ReplaceTaskbar=false,TrialAccepted=false});
        SavePreferences();
    }
    Window? trialWindow;
    internal void TryReplacement(Window owner)
    {
        if(Probe || SafeMode || !Options.BarEnabled || locked){Notify();return;}
        trialWindow?.Close();
        nextCheck=0;ReplacementError=null;
        long end=Environment.TickCount64+20000;
        Apply(Options with{ReplaceTaskbar=true,TrialAccepted=false});
        if(!Options.ReplaceTaskbar)return;
        var dialog=new Window{Owner=owner,Title="Try OpenNotch taskbar",Topmost=true,
            WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
            ShowInTaskbar=false,Width=410,SizeToContent=SizeToContent.Height};
        var panel=new StackPanel{Margin=new Thickness(22)};
        dialog.Content=panel;
        var title=new TextBlock{FontSize=18,FontWeight=FontWeights.SemiBold};
        panel.Children.Add(title);
        panel.Children.Add(new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,16),
            Text="Check Start and the dock. The Windows notification area is hidden. Right-click Start on the dock to restore it, or use Ctrl+Alt+N for settings. Escape cancels this trial."});
        var buttons=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
        var undo=new Button{Content="Restore Windows",IsCancel=true,IsDefault=true,Padding=new Thickness(8)};
        var keep=new Button{Content="Keep replacement",IsEnabled=false,Margin=new Thickness(8,0,0,0)};
        buttons.Children.Add(undo);buttons.Children.Add(keep);panel.Children.Add(buttons);
        trialWindow=dialog;
        undo.Click+=(_,_)=>dialog.Close();
        dialog.PreviewKeyDown+=(_,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;dialog.Close();}};
        keep.Click+=(_,_)=>{
            if(Environment.TickCount64<end && Options.ReplaceTaskbar && Bars.ReplacementReady){
                Apply(Options with{TrialAccepted=true});SavePreferences();
            }
            dialog.Close();
        };
        var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(150)};
        void Refresh(){
            long left=end-Environment.TickCount64;
            title.Text=$"Restoring Windows in {Math.Max(0,(left+999)/1000)} s";
            keep.IsEnabled=Bars.ReplacementReady && left>0;
            if((left<=0 || !Options.ReplaceTaskbar) && dialog.IsVisible)dialog.Close();
        }
        timer.Tick+=(_,_)=>Refresh();
        dialog.Closed+=(_,_)=>{
            trialWindow=null;timer.Stop();
            if(!Dispatcher.HasShutdownStarted && Options.ReplaceTaskbar && !Options.TrialAccepted)RestoreTaskbar();
        };
        Refresh();timer.Start();dialog.Show();
    }
}
