using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Plugins;

public sealed partial class InstantMenus : GenericPlugin
{
    public override Guid Id { get { return new Guid("8954ec93-0b52-4ce4-bae4-e70737be8716"); } }
    public InstantMenus(IPlayniteAPI api) : base(api)
    {
        Properties = new GenericPluginProperties { HasSettings = false };
    }
    public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
    {
        var app = Application.Current;
        if (app == null || PlayniteApi.ApplicationInfo.Mode != ApplicationMode.Desktop) return;
        app.Dispatcher.BeginInvoke(new Action(delegate {
            if (!app.Dispatcher.HasShutdownStarted) { options = LoadPluginSettings<Preferences>() ?? new Preferences(); Apply(app); StartLayoutGuard(app); StartSearch(app); new QuickMenu(PlayniteApi); EnableDetailsArt(app); }
        }));
    }
    static void EnableDetailsArt(Application app){
        Type fade=null;
        foreach(var assembly in AppDomain.CurrentDomain.GetAssemblies()){
            if(!assembly.GetName().Name.StartsWith("Playnite"))continue;
            fade=assembly.GetType("Playnite.Controls.FadeImage",false);
            if(fade!=null)break;
        }
        LogManager.GetLogger().Info("Instant Menus artwork type: "+fade);
        if(fade==null)return;
        var delay=fade.GetProperty("SourceUpdateDelay");
        if(delay==null || !delay.CanWrite || delay.PropertyType!=typeof(double))return;
        Action<FrameworkElement> update=el=>{
            if(el==null||!fade.IsInstanceOfType(el))return;
            var owner=el.TemplatedParent as Control;
            if(owner==null||owner.GetType().Name!="DetailsViewGameOverview")return;
            try{
                var current=(double)delay.GetValue(el,null);
                if(current!=150.0)return;
                delay.SetValue(el,0.0,null);
                LogManager.GetLogger().Info("Instant Menus applied artwork timing to Details view");
            }catch(Exception ex){Debug.WriteLine(ex.Message);}        };
        EventManager.RegisterClassHandler(fade,FrameworkElement.LoadedEvent,new RoutedEventHandler((s,e)=>{var el=s as FrameworkElement;app.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(()=>update(el)));}));
        Action<DependencyObject> scan=root=>{
        var elements=new Stack<DependencyObject>();
        elements.Push(root);
        while(elements.Count>0){
            var element=elements.Pop();
            if(fade.IsInstanceOfType(element))update(element as FrameworkElement);

            for(int i=0;i<VisualTreeHelper.GetChildrenCount(element);i++)elements.Push(VisualTreeHelper.GetChild(element,i));
        }
        };
        var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromSeconds(2)};
        timer.Tick+=(s,e)=>{timer.Stop();foreach(Window w in app.Windows)scan(w);};
        timer.Start();
        var seen=new System.Runtime.CompilerServices.ConditionalWeakTable<ListBox,object>();
        EventManager.RegisterClassHandler(typeof(ListBox),Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler((s,e)=>{
            var list=(ListBox)s;
            object found;
            if(e.ChangedButton!=MouseButton.Left||list.Name!="PART_ListGames"||seen.TryGetValue(list,out found))return;
            var w=Window.GetWindow(list);if(w==null)return;
            seen.Add(list,new object());scan(w);
        }));
    }
    public static void Apply(Application app)
    {
        app.Resources[SystemParameters.MenuPopupAnimationKey] = PopupAnimation.None;
        EventManager.RegisterClassHandler(typeof(Window), Mouse.MouseLeaveEvent,
            new MouseEventHandler((s,e) => EndDetailsGesture((Window)s)));
        EventManager.RegisterClassHandler(typeof(Button), Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(PreparingMinimize));
        EventManager.RegisterClassHandler(typeof(ScrollViewer), Mouse.MouseEnterEvent, new MouseEventHandler(EnterDetails));
        EventManager.RegisterClassHandler(typeof(ScrollViewer), Mouse.PreviewMouseWheelEvent,
            new MouseWheelEventHandler(OnWheel));
        EventManager.RegisterClassHandler(typeof(ContextMenu), ContextMenu.OpenedEvent, new RoutedEventHandler(Opened),true);
    }
    public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args){
        if(PlayniteApi.ApplicationInfo.Mode!=ApplicationMode.Desktop)yield break;
        foreach (var item in SettingsMenu()) yield return item;
        yield return new MainMenuItem { Description="Measure UI pauses for 20 seconds", MenuSection="@Instant Menus",
            Action=a=>Application.Current.Dispatcher.BeginInvoke(new Action(Measure)) };
    }
    // Only the explicitly requested sample subscribes to rendering and input.
    static Stopwatch watch;
    static double release,opened,lastRender,worstRender,worstOpen,worstNext;
    static int menus,frames;
    static void Input(object sender,PreProcessInputEventArgs e){
        var mouse=e.StagingItem.Input as MouseButtonEventArgs;
        if(mouse!=null && mouse.RoutedEvent==Mouse.PreviewMouseUpEvent && mouse.ChangedButton==MouseButton.Right)
            release=watch.Elapsed.TotalMilliseconds;
    }
    static void Opened(object sender,RoutedEventArgs e){
        if(watch==null || release<0)return;
        double now=watch.Elapsed.TotalMilliseconds;
        if(now-release<1500){
            worstOpen=Math.Max(worstOpen,now-release);
            opened=release;
            menus++;
        }
        release=-1;
    }
    static void Render(object sender,EventArgs e){
        double now=watch.Elapsed.TotalMilliseconds;
        if(lastRender>=0)worstRender=Math.Max(worstRender,now-lastRender);
        frames++;
        lastRender=now;
        if(opened>=0){worstNext=Math.Max(worstNext,now-opened);opened=-1;}
    }
    static void Measure(){
        if(watch!=null)return;
        release=opened=lastRender=-1;
        worstRender=worstOpen=worstNext=0;menus=frames=0;
        var timer=new DispatcherTimer(DispatcherPriority.Input){Interval=TimeSpan.FromMilliseconds(16)};
        watch=Stopwatch.StartNew();
        InputManager.Current.PreProcessInput+=Input;
        CompositionTarget.Rendering+=Render;
        double last=0,max=0;
        int gaps=0;
        timer.Tick+=(s,e)=>{
            double now=watch.Elapsed.TotalMilliseconds, gap=now-last;
            last=now; max=Math.Max(max,gap);
            if(gap>=50)gaps++;
            if(now<20000)return;
            timer.Stop();
            InputManager.Current.PreProcessInput-=Input;
            CompositionTarget.Rendering-=Render;
            watch=null;
            var result=String.Format("WPF render callbacks per second: {0:0}\nLongest callback gap: {1:0} ms\nLongest UI timer interval: {2:0} ms\nTimer intervals over 50 ms: {3}\nRight-click menus detected: {4}",frames*1000/now,worstRender,max,gaps,menus);
            if(menus>0)result+=String.Format("\nSlowest release to opening event: {0:0} ms\nSlowest release to next render callback after opening: {1:0} ms",worstOpen,worstNext);
            MessageBox.Show(result+"\n\nThese measure application events, not monitor output. Sampling requests continuous rendering.","Instant Menus");
        };
        timer.Start();
    }
}
