using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Models;

internal sealed class QuickMenu
{
    readonly IPlayniteAPI api;
    readonly ContextMenu popup=new ContextMenu { MinWidth=220 };
    readonly MenuItem title=new MenuItem { IsEnabled=false, MaxWidth=360 };
    readonly MenuItem launch=new MenuItem();
    readonly MenuItem favorite=new MenuItem();
    readonly MenuItem more=new MenuItem { Header="_More..." };
    sealed class Target {
        public ListBox List;
        public ListBoxItem Row;
        public FrameworkElement Host;
        public ContextMenu Full;
        public Game Game;
        public object Entry;
    }
    Target pending,shown;
    bool installed,wasFavorite;
    internal QuickMenu(IPlayniteAPI api){
        this.api=api;
        popup.Items.Add(title);
        popup.Items.Add(new Separator());
        popup.Items.Add(launch);
        popup.Items.Add(favorite);
        popup.Items.Add(new Separator());
        popup.Items.Add(more);
        launch.Click+=(s,e)=>Run(1);
        favorite.Click+=(s,e)=>Run(2);
        more.Click+=(s,e)=>Run(3);
        popup.Closed+=(s,e)=>{var old=shown;popup.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle,new Action(delegate{if(!popup.IsOpen && shown==old){shown=null;popup.PlacementTarget=null;}}));};
        EventManager.RegisterClassHandler(typeof(Window),Mouse.PreviewMouseDownEvent,new MouseButtonEventHandler(Down));
        EventManager.RegisterClassHandler(typeof(Window),Mouse.PreviewMouseUpEvent,new MouseButtonEventHandler(Up));
    }
    static Target Hit(MouseButtonEventArgs e){
        if(Keyboard.Modifiers!=ModifierKeys.None)return null;
        var node=e.OriginalSource as DependencyObject;
        var content=node as FrameworkContentElement;
        if(content!=null)node=content.Parent;
        var hit=new Target();
        for(var p=node as Visual;p!=null;p=VisualTreeHelper.GetParent(p) as Visual){
            var el=p as FrameworkElement;
            if(el==null)continue;
            if(el is ButtonBase || el is ScrollBar)return null;
            if(el.ContextMenu!=null){
                if(el.ContextMenu.GetType().Name!="GameMenu")return null;
                hit.Host=el;hit.Full=el.ContextMenu;
            }
            if(el is ListBoxItem)hit.Row=(ListBoxItem)el;
            if(el is ListBox){
                hit.List=(ListBox)el;
                if(el.Name!="PART_ListGames" || hit.List.SelectedItems.Count>1)return null;
            }
            if(el.GetType().Name!="LibraryDetailsView")continue;
            if(hit.List==null||hit.Row==null||hit.Host==null)return null;
            hit.Entry=hit.Row.Content;
            if(hit.Entry==null)return null;
            var prop=hit.Entry.GetType().GetProperty("Game");
            if(prop==null)return null;
            hit.Game=prop.GetValue(hit.Entry,null) as Game;
            return hit.Game==null?null:hit;
        }
        return null;
    }
    void Down(object sender,MouseButtonEventArgs e){
        pending=null;
        if(e.Handled||e.ChangedButton!=MouseButton.Right)return;
        pending=Hit(e);
        if(pending!=null)e.Handled=true;
    }
    void Up(object sender,MouseButtonEventArgs e){
        if(e.ChangedButton!=MouseButton.Right || pending==null)return;
        var t=pending;pending=null;
        var now=Hit(e);
        if(now==null||now.Game.Id!=t.Game.Id)return;
        e.Handled=true;
        shown=t;
        installed=t.Game.IsInstalled;wasFavorite=t.Game.Favorite;
        title.Header=(t.Game.Name??"Game").Replace("_","__");
        launch.Header=installed?"_Play":"_Install";
        favorite.Header=wasFavorite?"Remove from _Favorites":"Add to _Favorites";
        popup.PlacementTarget=t.Host;
        popup.Placement=PlacementMode.MousePoint;
        popup.IsOpen=true;
    }
    void Run(int command){
        var t=shown; bool installed=this.installed,wasFavorite=this.wasFavorite;
        if(t==null)return;
        popup.IsOpen=false;
        t.List.Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate{
            try{
                var game=api.Database.Games.Get(t.Game.Id);
                if(game==null)return;
                if(command==1){
                    if(game.IsInstalled!=installed)return;
                    if(installed)api.StartGame(game.Id);else api.InstallGame(game.Id);
                }else if(command==2){
                    if(game.Favorite!=wasFavorite)return;
                    game.Favorite=!wasFavorite;
                    api.Database.Games.Update(game);
                }else{
                    if(!t.Host.IsLoaded || t.Row.Content!=t.Entry)return;
                    t.List.SelectedItem=t.Entry;
                    t.Row.Focus();
                    if(t.List.SelectedItem!=t.Entry || t.Row.Content!=t.Entry)return;
                    t.Full.PlacementTarget=t.Host;
                    t.Full.Placement=PlacementMode.MousePoint;
                    t.Full.IsOpen=true;
                }
            }catch(Exception ex){api.Dialogs.ShowErrorMessage(ex.Message,"Instant Menus");}
        }));
    }
}

