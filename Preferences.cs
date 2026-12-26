using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Playnite.SDK;
using Playnite.SDK.Plugins;

public sealed class Preferences
{
    public bool Gentle { get; set; }
    public bool Sidebar { get; set; }
    public bool Grid { get; set; }
    public bool List { get; set; }
    public bool Details { get; set; }
    public bool DetailsCache { get; set; }
    public bool FastSearch { get; set; }
    public Preferences() { Gentle = Sidebar = Grid = List = Details = DetailsCache = FastSearch = true; }
    internal bool Enabled(string name) { return (bool)GetType().GetProperty(name).GetValue(this, null); }
}

public sealed partial class InstantMenus
{
    static Preferences options = new Preferences();
    IEnumerable<MainMenuItem> SettingsMenu()
    {
        yield return Switch("Gentle", "gentle acceleration");
        yield return Switch("Sidebar", "sidebar smoothing");
        yield return Switch("Grid", "Grid smoothing");
        yield return Switch("List", "List smoothing");
        yield return Switch("Details", "details panel smoothing");
        yield return Switch("DetailsCache", "details page caching");
        yield return Switch("FastSearch", "faster library search");
    }

    MainMenuItem Switch(string key, string label)
    {
        return new MainMenuItem {
            MenuSection = "@Instant Menus",
            Description = (options.Enabled(key) ? "Disable " : "Enable ") + label,
            Action = a => Application.Current.Dispatcher.BeginInvoke(new Action(delegate {
                var property = typeof(Preferences).GetProperty(key);
                property.SetValue(options, !options.Enabled(key), null);
                SavePluginSettings(options);
                foreach (Window w in Application.Current.Windows) Refresh(w, key);
            }))
        };
    }

    static void Refresh(DependencyObject node, string key)
    {
        if (key == "FastSearch") Search(node as FrameworkElement);
        else
        {
            var motion = (Motion)node.GetValue(Attached);
            if (motion != null && (key == "Gentle" || motion.Region == key || (key == "DetailsCache" && motion.Region == "Details"))) motion.Reset();
        }
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); ++i)
            Refresh(VisualTreeHelper.GetChild(node, i), key);
    }

    static void StartSearch(Application app)
    {
        app.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(delegate {
            foreach (Window w in app.Windows) Refresh(w, "FastSearch");
        }));
        EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewGotKeyboardFocusEvent,
            new KeyboardFocusChangedEventHandler((s,e) => {
                for (var p = e.NewFocus as Visual; p != null; p = VisualTreeHelper.GetParent(p) as Visual)
                    Search(p as FrameworkElement);
            }));
    }

    static readonly DependencyProperty OriginalSearch = DependencyProperty.RegisterAttached(
        "OriginalSearch", typeof(Binding), typeof(InstantMenus), new PropertyMetadata(null));

    static void Search(FrameworkElement el)
    {
        if (el == null || el.Name != "PART_TextMainSearch" || el.GetType().Name != "SearchBox") return;
        var field = el.GetType().GetField("TextProperty", System.Reflection.BindingFlags.Static |
            System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.FlattenHierarchy);
        if (field == null) return;
        var dp = field.GetValue(null) as DependencyProperty;
        if (dp == null) return;
        var original = (Binding)el.GetValue(OriginalSearch);
        var b = BindingOperations.GetBinding(el, dp);
        if (b == null || b.Path == null || b.Path.Path != "Name" || b.Mode != BindingMode.TwoWay ||
            b.Source == null || b.Converter != null || b.ValidationRules.Count != 0) return;
        if (options.FastSearch && b.Delay == 100)
        {
            var fast = new Binding { Path = b.Path, Source = b.Source, Mode = b.Mode,
                UpdateSourceTrigger = b.UpdateSourceTrigger, Delay = 80 };
            el.SetValue(OriginalSearch, b);
            BindingOperations.SetBinding(el, dp, fast);
            LogManager.GetLogger().Info("Instant Menus shortened library search delay");
        }
        else if (!options.FastSearch && original != null && b.Source == original.Source)
        {
            BindingOperations.SetBinding(el, dp, original);
            el.ClearValue(OriginalSearch);
        }
    }
}
