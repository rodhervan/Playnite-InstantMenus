using System;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

class Check {
    static PopupAnimation ReadMenu() {
        var menu = new ContextMenu();
        menu.Items.Add("Test");
        try {
            menu.IsOpen = true;
            var field = typeof(ContextMenu).GetField("_parentPopup", BindingFlags.Instance|BindingFlags.NonPublic);
            return ((Popup)field.GetValue(menu)).PopupAnimation;
        } finally { menu.IsOpen = false; }
    }
    [STAThread] static int Main(string[] args) {
        var sdk = Assembly.LoadFrom(args[0]); AppDomain.CurrentDomain.AssemblyResolve += (s,e) => e.Name == sdk.FullName ? sdk : null;
        var plugin = Assembly.LoadFrom(args[1]).GetType("InstantMenus",true);
        var app = new Application();
        var system = SystemParameters.MenuPopupAnimation;
        var before = ReadMenu();
        plugin.GetMethod("Apply").Invoke(null, new object[] {app});
        var flags=BindingFlags.NonPublic|BindingFlags.Static;
        plugin.GetField("watch",flags).SetValue(null,System.Diagnostics.Stopwatch.StartNew());
        plugin.GetField("release",flags).SetValue(null,0.0);
        var after = ReadMenu();
        int count=(int)plugin.GetField("menus",flags).GetValue(null);
        Console.WriteLine("Menu events: "+count);
        if(count!=1)return 1;
        Console.WriteLine("WPF {0} / menu {1} -> {2} / system {3} -> {4}",typeof(Application).Assembly.GetName().Version,before,after,system,SystemParameters.MenuPopupAnimation);
        app.Shutdown();
        return after == PopupAnimation.None && system == SystemParameters.MenuPopupAnimation ? 0 : 1;
    }
}



