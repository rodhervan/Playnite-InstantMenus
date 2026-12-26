using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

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

    static void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var v = (ScrollViewer)sender;
        if (e.Handled || e.Delta == 0 || Keyboard.Modifiers != ModifierKeys.None || v.ScrollableHeight <= 0) return;
        for (var p = e.OriginalSource as Visual; p != null && p != v; p = VisualTreeHelper.GetParent(p) as Visual)
            {
                var inner = p as ScrollViewer;
                if (inner == null || inner.ScrollableHeight <= 0) continue;
                if (inner.Name != "PART_ElemDescription" || v.Name != "PART_ScrollViewHost") return;
                if (e.Delta > 0 ? inner.VerticalOffset > 0 : inner.VerticalOffset < inner.ScrollableHeight) return;
            }
        var motion = (Motion)v.GetValue(Attached);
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

        public Motion(ScrollViewer v, ItemsControl b, Area region)
        {
            viewer = v;
            box = b;
            area = region;
            if (b != null) original = VirtualizingPanel.GetScrollUnit(b);
            v.Unloaded += (s,e) => Stop();
            v.PreviewKeyDown += (s,e) => Stop();
            v.PreviewMouseDown += (s,e) => Stop();
        }

        public void Reset()
        {
            Stop();
            if (changed) box.SetCurrentValue(VirtualizingPanel.ScrollUnitProperty, original);
            changed = false;
        }

        void Stop()
        {
            if (clock.IsRunning) CompositionTarget.Rendering -= Frame;
            clock.Reset();
            pulses.Clear();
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
            if (!clock.IsRunning)
            {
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
