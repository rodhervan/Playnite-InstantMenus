using System;using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Diagnostics;
namespace Playnite.DesktopApp.Controls.Views { public class LibraryDetailsView : Control {} }
class Test{
 static T Find<T>(DependencyObject o) where T:DependencyObject {
    if(o is T)return (T)o;
    for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++){
        var r=Find<T>(VisualTreeHelper.GetChild(o,i)); if(r!=null)return r;
    }
    return null;
 }
 static void Wheel(UIElement o,int delta){
    var e=new MouseWheelEventArgs(Mouse.PrimaryDevice,Environment.TickCount,delta){RoutedEvent=Mouse.PreviewMouseWheelEvent};
    o.RaiseEvent(e);
    Console.WriteLine("Handled "+e.Handled);
 }
 [STAThread] static int Main(string[] args){
    var sdk=Assembly.LoadFrom(args[0]+"\\Playnite.SDK.dll");
    AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>e.Name==sdk.FullName?sdk:null;
    var app=new Application();
    var lib=Assembly.LoadFrom(args[0]+"\\Playnite.dll");
    var desktop=Assembly.LoadFrom(args[0]+"\\Playnite.DesktopApp.exe");
    var view=new Playnite.DesktopApp.Controls.Views.LibraryDetailsView();
    var box=(ListBox)Activator.CreateInstance(lib.GetType("Playnite.Controls.ExtendedListBox"));
    box.Style=(Style)Application.Current.TryFindResource(typeof(ListBox));var bt=new ControlTemplate(typeof(ListBox));var sv=new FrameworkElementFactory(typeof(ScrollViewer));sv.SetValue(ScrollViewer.CanContentScrollProperty,true);sv.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));bt.VisualTree=sv;box.Template=bt;box.Name="PART_ListGames";
    for(int i=0;i<10000;i++)box.Items.Add("Test game "+i);
    var template=new ControlTemplate(view.GetType());
    template.VisualTree=new FrameworkElementFactory(typeof(Grid));
    view.Template=template;
    var win=new Window{Width=330,Height=500,ShowInTaskbar=false,ShowActivated=false,Content=view,Title="Sidebar test"};
    lib.GetTypes().First(t=>t.Name=="ScrollViewerBehaviours").GetMethod("SetCustomScrollEnabled").Invoke(null,new object[]{box,true});win.Show();view.ApplyTemplate();Find<Grid>(view).Children.Add(box);win.UpdateLayout();
    Assembly.LoadFrom(args[1]).GetType("InstantMenus").GetMethod("Apply").Invoke(null,new object[]{app});
    win.UpdateLayout();
    var v=Find<ScrollViewer>(box);
    Console.WriteLine("Pixel mode "+VirtualizingPanel.GetScrollUnit(box)+" extent "+v.ExtentHeight+" virtual "+VirtualizingPanel.GetIsVirtualizing(box));
    var plugin = Assembly.LoadFrom(args[1]).GetType("InstantMenus");
    var settings = plugin.GetField("options",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
    var sidebar = settings.GetType().GetProperty("Sidebar");
    sidebar.SetValue(settings,false,null);
    var disabled = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount,-120) { RoutedEvent=Mouse.PreviewMouseWheelEvent };
    plugin.GetMethod("OnWheel",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[] {v,disabled});
    if(disabled.Handled) throw new Exception("Disabled sidebar intercepted input");
    sidebar.SetValue(settings,true,null);
    int steps=0,phase=0;
    double prev=0,peak=0;
    v.ScrollChanged+=(s,e)=>{if(v.VerticalOffset!=prev){steps++;prev=v.VerticalOffset;peak=Math.Max(peak,prev);}};
    var timer=new DispatcherTimer(){Interval=TimeSpan.FromMilliseconds(350)};
    timer.Tick+=(s,e)=>{
        if(phase++==0)Wheel(v,-120);
        else if(phase==2)Wheel(v,120);
        else {timer.Stop();win.Close();}
    };
    timer.Start();app.Run();
    Console.WriteLine("Steps "+steps+" peak "+peak+" end "+prev);
    return steps>2 && Math.Abs(peak-150)<1 && prev==0 ? 0:1;
 }
}
