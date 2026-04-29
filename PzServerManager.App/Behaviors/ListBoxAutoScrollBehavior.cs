using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PzServerManager.App.Behaviors;

public static class ListBoxAutoScrollBehavior
{
    public static readonly DependencyProperty EnableAutoScrollProperty =
        DependencyProperty.RegisterAttached(
            "EnableAutoScroll",
            typeof(bool),
            typeof(ListBoxAutoScrollBehavior),
            new PropertyMetadata(false, OnEnableAutoScrollChanged));

    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached(
            "State",
            typeof(AutoScrollState),
            typeof(ListBoxAutoScrollBehavior),
            new PropertyMetadata(null));

    public static bool GetEnableAutoScroll(DependencyObject obj)
    {
        return (bool)obj.GetValue(EnableAutoScrollProperty);
    }

    public static void SetEnableAutoScroll(DependencyObject obj, bool value)
    {
        obj.SetValue(EnableAutoScrollProperty, value);
    }

    private static void OnEnableAutoScrollChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not ListBox listBox)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            var state = new AutoScrollState();
            listBox.SetValue(StateProperty, state);
            listBox.Loaded += OnListBoxLoaded;
            listBox.Unloaded += OnListBoxUnloaded;
            listBox.IsVisibleChanged += OnListBoxIsVisibleChanged;
        }
        else
        {
            Detach(listBox);
        }
    }

    private static void OnListBoxLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not ListBox listBox)
        {
            return;
        }

        EnsureScrollViewer(listBox);
        SubscribeItemsChanged(listBox);
        ScrollToEndDeferred(listBox);
    }

    private static void OnListBoxUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is ListBox listBox)
        {
            Detach(listBox);
        }
    }

    private static void OnListBoxIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not ListBox listBox || e.NewValue is not true)
        {
            return;
        }

        var state = GetState(listBox);
        if (state?.FollowTail == true)
        {
            ScrollToEndDeferred(listBox);
        }
    }

    private static void OnItemsCollectionChanged(ListBox listBox)
    {
        EnsureScrollViewer(listBox);
        var state = GetState(listBox);
        var viewer = state?.ScrollViewer;
        if (state is null || viewer is null)
        {
            return;
        }

        if (state?.FollowTail == true)
        {
            ScrollToEndDeferred(listBox);
            return;
        }

        RestoreOffsetDeferred(listBox, viewer.VerticalOffset);
    }

    private static void OnScrollViewerScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer viewer)
        {
            return;
        }

        var listBox = FindAncestor<ListBox>(viewer);
        if (listBox is null)
        {
            return;
        }

        var state = GetState(listBox);
        if (state is null)
        {
            return;
        }

        if (e.ExtentHeightChange == 0 || state.IsProgrammaticScroll)
        {
            state.FollowTail = IsAtBottom(viewer);
            return;
        }

        if (state.FollowTail)
        {
            ScrollToEndDeferred(listBox);
        }
    }

    private static void EnsureScrollViewer(ListBox listBox)
    {
        var state = GetState(listBox);
        if (state is null || state.ScrollViewer is not null)
        {
            return;
        }

        listBox.ApplyTemplate();
        var viewer = FindDescendant<ScrollViewer>(listBox);
        if (viewer is null)
        {
            return;
        }

        state.ScrollViewer = viewer;
        state.FollowTail = true;
        viewer.ScrollChanged += OnScrollViewerScrollChanged;
    }

    private static void SubscribeItemsChanged(ListBox listBox)
    {
        var state = GetState(listBox);
        if (state is null || state.ItemsSubscriptionAttached)
        {
            return;
        }

        if (listBox.Items is INotifyCollectionChanged items)
        {
            NotifyCollectionChangedEventHandler handler = (_, _) => OnItemsCollectionChanged(listBox);
            items.CollectionChanged += handler;
            state.ItemsChangedHandler = handler;
            state.ItemsSubscriptionAttached = true;
        }
    }

    private static void Detach(ListBox listBox)
    {
        listBox.Loaded -= OnListBoxLoaded;
        listBox.Unloaded -= OnListBoxUnloaded;
        listBox.IsVisibleChanged -= OnListBoxIsVisibleChanged;

        var state = GetState(listBox);
        if (state?.ScrollViewer is not null)
        {
            state.ScrollViewer.ScrollChanged -= OnScrollViewerScrollChanged;
        }

        if (state?.ItemsSubscriptionAttached == true &&
            state.ItemsChangedHandler is not null &&
            listBox.Items is INotifyCollectionChanged items)
        {
            items.CollectionChanged -= state.ItemsChangedHandler;
        }

        listBox.ClearValue(StateProperty);
    }

    private static void ScrollToEndDeferred(ListBox listBox)
    {
        listBox.Dispatcher.BeginInvoke(
            () =>
            {
                EnsureScrollViewer(listBox);
                var state = GetState(listBox);
                var viewer = state?.ScrollViewer;
                if (state is null || viewer is null || listBox.Items.Count == 0)
                {
                    return;
                }

                state.IsProgrammaticScroll = true;
                try
                {
                    listBox.UpdateLayout();
                    var lastItem = listBox.Items[listBox.Items.Count - 1];
                    listBox.ScrollIntoView(lastItem);
                    viewer.ScrollToEnd();
                    viewer.ScrollToVerticalOffset(viewer.ScrollableHeight);
                    state.FollowTail = true;
                }
                finally
                {
                    state.IsProgrammaticScroll = false;
                }
            },
            DispatcherPriority.Background);
    }

    private static void RestoreOffsetDeferred(ListBox listBox, double targetOffset)
    {
        listBox.Dispatcher.BeginInvoke(
            () =>
            {
                EnsureScrollViewer(listBox);
                var state = GetState(listBox);
                var viewer = state?.ScrollViewer;
                if (state is null || viewer is null)
                {
                    return;
                }

                state.IsProgrammaticScroll = true;
                try
                {
                    listBox.UpdateLayout();
                    viewer.ScrollToVerticalOffset(Math.Max(0d, Math.Min(targetOffset, viewer.ScrollableHeight)));
                    state.FollowTail = IsAtBottom(viewer);
                }
                finally
                {
                    state.IsProgrammaticScroll = false;
                }
            },
            DispatcherPriority.Background);
    }

    private static bool IsAtBottom(ScrollViewer viewer)
    {
        return viewer.VerticalOffset >= viewer.ScrollableHeight - 1d;
    }

    private static AutoScrollState? GetState(DependencyObject dependencyObject)
    {
        return (AutoScrollState?)dependencyObject.GetValue(StateProperty);
    }

    private static T? FindDescendant<T>(DependencyObject root)
        where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T typedChild)
            {
                return typedChild;
            }

            var nested = FindDescendant<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    private static T? FindAncestor<T>(DependencyObject child)
        where T : DependencyObject
    {
        var current = VisualTreeHelper.GetParent(child);
        while (current is not null)
        {
            if (current is T typed)
            {
                return typed;
            }

            current = VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private sealed class AutoScrollState
    {
        public ScrollViewer? ScrollViewer { get; set; }

        public bool FollowTail { get; set; } = true;

        public bool IsProgrammaticScroll { get; set; }

        public bool ItemsSubscriptionAttached { get; set; }

        public NotifyCollectionChangedEventHandler? ItemsChangedHandler { get; set; }
    }
}
