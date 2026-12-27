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
    public bool StableRestore { get; set; }
    public bool Description { get; set; }
    public bool Other { get; set; }
    public Preferences() { Gentle = Sidebar = Grid = List = Details = DetailsCache = FastSearch = StableRestore = Description = Other = true; }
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
        yield return Switch("Description", "game description smoothing");
        yield return Switch("Other", "other scroll areas (filters, settings and more)");
        yield return Switch("DetailsCache", "details page caching");
        yield return Switch("StableRestore", "keep maximized layout during minimize");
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
        if (key == "StableRestore") { UpdateLayoutGuard(node as Window); return; }
        else if (key == "FastSearch") Search(node as FrameworkElement);
        else
        {
            var motion = (Motion)node.GetValue(Attached);
            if (motion != null && (key == "Gentle" || motion.Region == key || (key == "DetailsCache" && motion.Region == "Details"))) motion.Reset();
        }
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(node); ++i)
            Refresh(VisualTreeHelper.GetChild(node, i), key);
    }

    // Desktop themes may remove WindowBorder padding on the way to Minimized.
    // Keep the same effective value so WPF does not reflow the library offscreen.
    static readonly DependencyProperty PaddingOwner = DependencyProperty.RegisterAttached(
        "PaddingOwner", typeof(object), typeof(InstantMenus), new PropertyMetadata(null));

    static void KeepPadding(Border border, WindowState state, bool enabled)
    {
        var property = Border.PaddingProperty;
        var owner = border.GetValue(PaddingOwner);
        if (owner != null)
        {
            if (enabled && state != WindowState.Normal) return;
            if (ReferenceEquals(owner, border.ReadLocalValue(property))) border.ClearValue(property);
            border.ClearValue(PaddingOwner);
            return;
        }
        if (!enabled || state != WindowState.Maximized ||
            border.ReadLocalValue(property) != DependencyProperty.UnsetValue ||
            border.Padding != new Thickness(8)) return;
        var source = DependencyPropertyHelper.GetValueSource(border, property);
        if (source.IsAnimated || source.IsExpression || source.IsCoerced) return;
        object padding = border.Padding;
        border.SetValue(property, padding);
        border.SetValue(PaddingOwner, padding);
    }

    static void UpdateLayoutGuard(Window window)
    {
        if (window == null || window.GetType().FullName != "Playnite.DesktopApp.Windows.MainWindow" ||
            window.Template == null || !window.IsLoaded) return;
        var border = window.Template.FindName("WindowBorder", window) as Border;
        if (border != null) KeepPadding(border, window.WindowState, options.StableRestore);
    }

    static void AttachLayoutGuard(Window window)
    {
        if (window == null || window.GetType().FullName != "Playnite.DesktopApp.Windows.MainWindow") return;
        window.StateChanged -= WindowStateChanged;
        window.StateChanged += WindowStateChanged;
        UpdateLayoutGuard(window);
    }

    static void WindowStateChanged(object sender, EventArgs args)
    {
        var window = (Window)sender;
        UpdateLayoutGuard(window);
        if (window.WindowState == WindowState.Maximized)
            window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => UpdateLayoutGuard(window)));
    }

    static void StartLayoutGuard(Application app)
    {
        EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
            new RoutedEventHandler((s,e) => AttachLayoutGuard((Window)s)));
        foreach (Window w in app.Windows) AttachLayoutGuard(w);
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
