using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Animation;
using System.Reflection;

public sealed partial class InstantMenus
{
    enum Area { Sidebar, Grid, List, Details, Description, Other }
    static readonly DependencyProperty Attached = DependencyProperty.RegisterAttached(
        "Attached", typeof(Motion), typeof(InstantMenus), new PropertyMetadata(null));

    static Motion LibraryMotion(ScrollViewer v)
    {
        var host = v.TemplatedParent as FrameworkElement;
        if (v.Name == "PART_ScrollViewHost" && host != null &&
            (host.GetType().Name == "DetailsViewGameOverview" || host.GetType().Name == "GridViewGameOverview"))
            return new Motion(v, null, Area.Details);

        ItemsControl box = null;
        for (var p = VisualTreeHelper.GetParent(v); p != null; p = VisualTreeHelper.GetParent(p))
        {
            if (p is ScrollViewer) return null;
            if (p is ItemsControl)
            {
                if (box != null || (((ItemsControl)p).Name != "PART_ListGames" && !(p is ListView && ((ListView)p).Name == "GridGames"))) return null;
                box = (ItemsControl)p;
            }
            if (box == null) continue;
            switch (p.GetType().Name)
            {
                case "LibraryDetailsView": return new Motion(v, box, Area.Sidebar);
                case "LibraryGridView": return new Motion(v, box, Area.Grid);
                case "LibraryListView": return new Motion(v, box, Area.List);
            }
        }
        return null;
    }

    static Motion Identify(ScrollViewer v)
    {
        if (v.Name == "PART_ElemDescription") return new Motion(v, null, Area.Description);
        var library = LibraryMotion(v);
        if (library != null) return library;
        // Standard panels and windows (including those created after startup).
        // Logical item offsets need pixel units before they can be interpolated.
        return new Motion(v, v.CanContentScroll ? v.TemplatedParent as ItemsControl : null, Area.Other);
    }

    static Motion MotionFor(ScrollViewer v)
    {
        var motion = (Motion)v.GetValue(Attached);
        if (motion != null) return motion;
        motion = Identify(v);
        v.SetValue(Attached, motion);
        return motion;
    }

    static WeakReference activeDetails;

    static void EndDetailsGesture(Window window)
    {
        var motion = activeDetails == null ? null : activeDetails.Target as Motion;
        if (motion != null && motion.Owner == window) motion.Reset();
    }

    static void PreparingMinimize(object sender, MouseButtonEventArgs e)
    {
        var button = (Button)sender;
        if (button.Name != "PART_ButtonMinimize" || e.ChangedButton != MouseButton.Left) return;
        var window = Window.GetWindow(button);
        if (window != null) EndDetailsGesture(window);
    }

    static void EnterDetails(object sender, MouseEventArgs e)
    {
        var viewer = (ScrollViewer)sender;
        if (viewer.Name != "PART_ScrollViewHost" || viewer.ScrollableHeight <= 0 || !options.DetailsCache) return;
        MotionFor(viewer).Warm();
    }

    static DependencyObject ParentOf(DependencyObject element)
    {
        var content = element as ContentElement;
        if (content != null) return ContentOperations.GetParent(content) ?? LogicalTreeHelper.GetParent(content);
        return element is Visual || element is System.Windows.Media.Media3D.Visual3D
            ? VisualTreeHelper.GetParent(element) : null;
    }

    static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var v = (ScrollViewer)sender;
        if (e.Handled || e.Delta == 0 || Keyboard.Modifiers != ModifierKeys.None || !v.IsEnabled) return;
        // Dispatch to the innermost movable viewer during the outer preview.
        // Waiting for the child's preview lets Playnite jump the page first.
        for (var p = e.OriginalSource as DependencyObject; p != null && p != v; p = ParentOf(p))
        {
            var inner = p as ScrollViewer;
            if (inner == null || !inner.IsEnabled || inner.ScrollableHeight <= 0) continue;
            if (inner.Name == "PART_ElemDescription")
            {
                for (var ancestor = ParentOf(inner); ancestor != null; ancestor = ParentOf(ancestor))
                {
                    var page = ancestor as ScrollViewer;
                    if (page == null || page.Name != "PART_ScrollViewHost") continue;
                    var active = page.GetValue(Attached) as Motion;
                    if (active != null && active.ContinuesPage(e) && active.CanMove(e.Delta))
                    {
                        active.Wheel(e);
                        return;
                    }
                    break;
                }
            }
            var nested = MotionFor(inner);
            if (!nested.CanMove(e.Delta)) continue;
            nested.Wheel(e);
            return;
        }
        if (v.ScrollableHeight > 0) MotionFor(v).Wheel(e);
    }

    sealed class Motion
    {
        struct Pulse { public double Start, Distance; }
        readonly List<Pulse> pulses = new List<Pulse>();
        readonly Stopwatch clock = new Stopwatch();
        double previousFrame, motionTime;
        // A delayed render should not consume an entire Details wheel tick.
        double Advance(double elapsed)
        {
            if (!PanelMotion) return elapsed;
            motionTime += Math.Min(32, Math.Max(0, elapsed - previousFrame));
            previousFrame = elapsed;
            return motionTime;
        }
        readonly ScrollViewer viewer;
        readonly ItemsControl box;
        readonly Area area;
        bool PanelMotion { get { return area == Area.Details || area == Area.Description || area == Area.Other; } }
        public bool CanMove(int delta)
        {
            double position = clock.IsRunning ? target : viewer.VerticalOffset;
            return delta > 0 ? position > 0.01 : position < viewer.ScrollableHeight - 0.01;
        }
        public Window Owner { get { return Window.GetWindow(viewer); } }
        public string Region { get { return area.ToString(); } }
        readonly ScrollUnit original;
        double origin, target, requested;
        bool changed;
        int pageTime, pageDirection;
        Point pagePoint;

        public bool ContinuesPage(MouseWheelEventArgs e)
        {
            if (area != Area.Details || Math.Sign(e.Delta) != pageDirection ||
                unchecked((uint)(e.Timestamp - pageTime)) > 260) return false;
            return (e.GetPosition(viewer) - pagePoint).LengthSquared <= 144;
        }
        FrameworkElement cachedPanel;
        FrameworkElement badges;
        BitmapCache badgeCache;
        BitmapCache ownedCache;
        DispatcherTimer releaseTimer;


        AnimationClock pauseClock;

        // Compose with the bound value. Removing our clock leaves the original
        // binding and any later animations from other extensions intact.
        void PauseGlow(UIElement element, DependencyProperty prop)
        {
            if (prop == null || prop.PropertyType != typeof(bool) || prop.ReadOnly ||
                !(bool)element.GetValue(prop) || DependencyPropertyHelper.GetValueSource(element,prop).IsAnimated) return;
            if (pauseClock == null)
            {
                var pause = new BooleanAnimationUsingKeyFrames { Duration = Duration.Forever };
                pause.KeyFrames.Add(new DiscreteBooleanKeyFrame(false, KeyTime.FromTimeSpan(TimeSpan.Zero)));
                pauseClock = (AnimationClock)pause.CreateClock(true);
            }
            try { element.ApplyAnimationClock(prop, pauseClock, HandoffBehavior.Compose); }
            catch (ArgumentException) { /* A theme may prohibit animation on this property. */ }
        }

        void PauseGlows(DependencyObject root)
        {
            var type = root.GetType();
            if (root is UIElement && type.Namespace != null &&
                type.Namespace.StartsWith("PlayniteAchievements.", StringComparison.Ordinal) &&
                type.Assembly.GetName().Name == "PlayniteAchievements")
            {
                var field = type.GetField("AnimateRarityGlowsProperty",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy);
                if (field != null) PauseGlow((UIElement)root, field.GetValue(null) as DependencyProperty);
            }
            for (int i = VisualTreeHelper.GetChildrenCount(root)-1; i >= 0; --i)
                PauseGlows(VisualTreeHelper.GetChild(root,i));
        }

        void CacheDetails()
        {
            if (area != Area.Details || !options.DetailsCache) return;
            if (releaseTimer != null) releaseTimer.Stop();
            if (cachedPanel != null) return;
            var host = viewer.TemplatedParent as Control;
            if (host == null || host.Template == null || !host.IsLoaded) return;
            var panel = viewer.Content as FrameworkElement;
            if (panel == null || !panel.IsVisible || panel.CacheMode != null ||
                panel.ReadLocalValue(UIElement.CacheModeProperty) != DependencyProperty.UnsetValue ||
                panel.ActualHeight <= 0 || panel.ActualWidth <= 0 ||
                panel.ActualHeight * panel.ActualWidth > 7000000) return;

            var icons = host.Template.FindName("PlayniteAchievementsPanel",host) as FrameworkElement;
            if (icons != null && icons != panel && icons.IsVisible && icons.CacheMode == null &&
                icons.ReadLocalValue(UIElement.CacheModeProperty) == DependencyProperty.UnsetValue &&
                icons.ActualHeight * icons.ActualWidth < 1500000)
            {
                PauseGlows(icons);
                badges = icons;
                badgeCache = new BitmapCache { SnapsToDevicePixels = true };
                badges.CacheMode = badgeCache;
            }

            // WPF invalidates this bitmap when the underlying controls change.
            ownedCache = new BitmapCache { SnapsToDevicePixels = true };
            activeDetails = new WeakReference(this);
            cachedPanel = panel;
            panel.CacheMode = ownedCache;
            if (releaseTimer == null)
            {
                releaseTimer = new DispatcherTimer(DispatcherPriority.Background, viewer.Dispatcher);
                releaseTimer.Interval = TimeSpan.FromMilliseconds(1250);
                releaseTimer.Tick += (s,e) => ReleaseCache();
            }
        }

        void ReleaseCache()
        {
            if (releaseTimer != null) releaseTimer.Stop();
            if (cachedPanel != null && cachedPanel.ReadLocalValue(UIElement.CacheModeProperty) == ownedCache)
                cachedPanel.ClearValue(UIElement.CacheModeProperty);
            if (badges != null && badges.ReadLocalValue(UIElement.CacheModeProperty) == badgeCache)
                badges.ClearValue(UIElement.CacheModeProperty);
            if (pauseClock != null) pauseClock.Controller.Remove();
            pauseClock = null;
            badgeCache = null;
            badges = null;
            cachedPanel = null;
            ownedCache = null;
        }

        void ScheduleRelease()
        {
            releaseTimer.Stop();
            releaseTimer.Interval = TimeSpan.FromMilliseconds(viewer.VerticalOffset <= 1 || target <= 1 ? 2400 : 1250);
            releaseTimer.Start();
        }

        public void Warm()
        {
            if (clock.IsRunning || !options.Details || !viewer.IsVisible) return;
            CacheDetails();
            if (cachedPanel != null) ScheduleRelease();
        }

        public Motion(ScrollViewer v, ItemsControl b, Area region)
        {
            viewer = v;
            box = b;
            area = region;
            if (b != null) original = VirtualizingPanel.GetScrollUnit(b);
            if (area == Area.Other && b is DataGrid)
                v.ScrollChanged += GridScrollChanged;
            if (PanelMotion)
                v.DataContextChanged += (s,e) => { pageDirection = 0; Stop(); ReleaseCache(); };
            v.Unloaded += (s,e) => { pageDirection = 0; Stop(); ReleaseCache(); };
            v.PreviewKeyDown += (s,e) => { pageDirection = 0; Stop(); };
            v.PreviewMouseDown += (s,e) => { pageDirection = 0; Stop(); };
        }

        // A virtualized grid can revise the estimated height of rows above
        // the viewport and shift its offset without moving the visible rows.
        // Keep the remaining glide relative to that new coordinate system.
        void GridScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (!clock.IsRunning || e.OriginalSource != viewer || e.VerticalChange == 0 ||
                e.ViewportHeightChange != 0) return;
            // An extent update can precede the offset correction by a layout pass.
            // Ignore pixel rounding and intermediate steps toward our request.
            double shift = e.VerticalOffset - requested;
            if (Math.Abs(shift) <= 1 || shift * e.VerticalChange <= 0) return;
            origin += shift;
            target = Math.Max(0, Math.Min(viewer.ScrollableHeight, target + shift));
            requested = e.VerticalOffset;
        }

        public void Reset()
        {
            Stop();
            ReleaseCache();
            if (changed) box.SetCurrentValue(VirtualizingPanel.ScrollUnitProperty, original);
            changed = false;
        }

        void Stop()
        {
            if (clock.IsRunning) CompositionTarget.Rendering -= Frame;
            clock.Reset();
            previousFrame = motionTime = 0;
            pulses.Clear();
            if (cachedPanel != null) ScheduleRelease();
        }

        public void Wheel(MouseWheelEventArgs e)
        {
            if (!options.Enabled(area.ToString())) return;
            if (box != null && VirtualizingPanel.GetScrollUnit(box) != ScrollUnit.Pixel)
            {
                box.SetCurrentValue(VirtualizingPanel.ScrollUnitProperty, ScrollUnit.Pixel);
                changed = true;
                viewer.UpdateLayout();
                if (VirtualizingPanel.GetScrollUnit(box) != ScrollUnit.Pixel) return;
            }
            double distance = -e.Delta * (area == Area.Other ? .4 : PanelMotion ? .75 : 1.25);
            double now = viewer.VerticalOffset;
            if (!clock.IsRunning || (target - now) * distance <= 0)
            {
                Stop();
                origin = target = requested = now;
            }
            double end = Math.Max(0, Math.Min(viewer.ScrollableHeight, target + distance));
            if (end == now) { Stop(); return; }
            e.Handled = true;
            if (area == Area.Details)
            {
                pageTime = e.Timestamp;
                pageDirection = Math.Sign(e.Delta);
                pagePoint = e.GetPosition(viewer);
            }
            if (!clock.IsRunning)
            {
                CacheDetails();
                CompositionTarget.Rendering += Frame;
                clock.Start();
            }
            if (options.Gentle)
            {
                // Independent ticks overlap without restarting acceleration on every event.
                if (end != target) pulses.Add(new Pulse { Start = PanelMotion ? motionTime : clock.Elapsed.TotalMilliseconds, Distance = end - target });
            }
            else { origin = now; previousFrame = motionTime = 0; clock.Restart(); }
            target = end;
        }

        void Frame(object sender, EventArgs e)
        {
            if (!viewer.IsVisible) { Stop(); return; }
            double ms = Advance(clock.Elapsed.TotalMilliseconds);
            if (!options.Gentle)
            {
                double t = Math.Min(1, ms / 115);
                requested = target + (origin - target) * Math.Pow(1 - t, 3);
                viewer.ScrollToVerticalOffset(requested);
                if (t >= 1) Stop();
                return;
            }
            double offset = origin;
            for (int i = pulses.Count - 1; i >= 0; --i)
            {
                var p = pulses[i];
                double t = Math.Min(1, (ms - p.Start) / 190);
                offset += p.Distance * t * t * (3 - 2 * t);
                if (t >= 1) { origin += p.Distance; pulses.RemoveAt(i); }
            }
            requested = pulses.Count == 0 ? target : offset;
            viewer.ScrollToVerticalOffset(requested);
            if (pulses.Count == 0) Stop();
        }
    }
}
