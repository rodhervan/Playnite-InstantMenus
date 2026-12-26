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
    enum Area { Sidebar, Grid, List, Details }
    static readonly DependencyProperty Attached = DependencyProperty.RegisterAttached(
        "Attached", typeof(Motion), typeof(InstantMenus), new PropertyMetadata(null));

    static Motion Identify(ScrollViewer v)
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

    static void EnterDetails(object sender, MouseEventArgs e)
    {
        var viewer = (ScrollViewer)sender;
        if (viewer.Name != "PART_ScrollViewHost" || viewer.ScrollableHeight <= 0 || !options.DetailsCache) return;
        var motion = (Motion)viewer.GetValue(Attached);
        if (motion == null)
        {
            motion = Identify(viewer);
            if (motion == null) return;
            viewer.SetValue(Attached, motion);
        }
        motion.Warm();
    }

    static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var v = (ScrollViewer)sender;
        if (e.Handled || e.Delta == 0 || Keyboard.Modifiers != ModifierKeys.None || v.ScrollableHeight <= 0) return;

        var motion = (Motion)v.GetValue(Attached);
        for (var p = e.OriginalSource as Visual; p != null && p != v; p = VisualTreeHelper.GetParent(p) as Visual)
        {
            var inner = p as ScrollViewer;
            if (inner == null || inner.ScrollableHeight <= 0) continue;
            if (inner.Name != "PART_ElemDescription" || v.Name != "PART_ScrollViewHost") return;
            // Keep a stationary wheel gesture on the page as the description passes underneath.
            // A fresh gesture inside the description still scrolls its text first.
            bool canScroll = e.Delta > 0 ? inner.VerticalOffset > 0 : inner.VerticalOffset < inner.ScrollableHeight;
            if (canScroll && (motion == null || !motion.ContinuesPage(e))) return;
        }
        if (motion == null)
        {
            motion = Identify(v);
            if (motion == null) return;
            v.SetValue(Attached, motion);
        }
        motion.Wheel(e);
    }

    sealed class Motion
    {
        struct Pulse { public double Start, Distance; }
        readonly List<Pulse> pulses = new List<Pulse>();
        readonly Stopwatch clock = new Stopwatch();
        readonly ScrollViewer viewer;
        readonly ItemsControl box;
        readonly Area area;
        public string Region { get { return area.ToString(); } }
        readonly ScrollUnit original;
        double origin, target;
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

        public void Warm()
        {
            if (clock.IsRunning || !options.Details || !viewer.IsVisible) return;
            CacheDetails();
            if (cachedPanel != null) releaseTimer.Start();
        }

        public Motion(ScrollViewer v, ItemsControl b, Area region)
        {
            viewer = v;
            box = b;
            area = region;
            if (b != null) original = VirtualizingPanel.GetScrollUnit(b);
            if (area == Area.Details)
                v.DataContextChanged += (s,e) => { pageDirection = 0; Stop(); ReleaseCache(); };
            v.Unloaded += (s,e) => { pageDirection = 0; Stop(); ReleaseCache(); };
            v.PreviewKeyDown += (s,e) => { pageDirection = 0; Stop(); };
            v.PreviewMouseDown += (s,e) => { pageDirection = 0; Stop(); };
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
            pulses.Clear();
            if (cachedPanel != null) releaseTimer.Start();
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
            double distance = -e.Delta * (area == Area.Details ? .75 : 1.25);
            double now = viewer.VerticalOffset;
            if (!clock.IsRunning || (target - now) * distance <= 0)
            {
                Stop();
                origin = target = now;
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
                if (end != target) pulses.Add(new Pulse { Start = clock.Elapsed.TotalMilliseconds, Distance = end - target });
            }
            else { origin = now; clock.Restart(); }
            target = end;
        }

        void Frame(object sender, EventArgs e)
        {
            if (!viewer.IsVisible) { Stop(); return; }
            double ms = clock.Elapsed.TotalMilliseconds;
            if (!options.Gentle)
            {
                double t = Math.Min(1, ms / 115);
                viewer.ScrollToVerticalOffset(target + (origin - target) * Math.Pow(1 - t, 3));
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
            viewer.ScrollToVerticalOffset(pulses.Count == 0 ? target : offset);
            if (pulses.Count == 0) Stop();
        }
    }
}
