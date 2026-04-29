using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PzServerManager.App.Behaviors;

public static class TextBoxAutoScrollBehavior
{
    public static readonly DependencyProperty EnableAutoScrollProperty =
        DependencyProperty.RegisterAttached(
            "EnableAutoScroll",
            typeof(bool),
            typeof(TextBoxAutoScrollBehavior),
            new PropertyMetadata(false, OnEnableAutoScrollChanged));

    private static readonly DependencyProperty StateProperty =
        DependencyProperty.RegisterAttached(
            "State",
            typeof(AutoScrollState),
            typeof(TextBoxAutoScrollBehavior),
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
        if (d is not TextBox textBox)
        {
            return;
        }

        if ((bool)e.NewValue)
        {
            var state = new AutoScrollState();
            textBox.SetValue(StateProperty, state);
            textBox.Loaded += OnTextBoxLoaded;
            textBox.Unloaded += OnTextBoxUnloaded;
            textBox.TextChanged += OnTextBoxTextChanged;
            textBox.IsVisibleChanged += OnTextBoxIsVisibleChanged;
        }
        else
        {
            Detach(textBox);
        }
    }

    private static void OnTextBoxLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        EnsureScrollViewer(textBox);
        ScrollToEndDeferred(textBox);
    }

    private static void OnTextBoxUnloaded(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            Detach(textBox);
        }
    }

    private static void OnTextBoxTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is not TextBox textBox)
        {
            return;
        }

        EnsureScrollViewer(textBox);
        var state = GetState(textBox);
        if (state?.FollowTail == true)
        {
            ScrollToEndDeferred(textBox);
        }
    }

    private static void OnTextBoxIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox textBox || e.NewValue is not true)
        {
            return;
        }

        var state = GetState(textBox);
        if (state?.FollowTail == true)
        {
            ScrollToEndDeferred(textBox);
        }
    }

    private static void OnScrollViewerScrollChanged(object sender, ScrollChangedEventArgs e)
    {
        if (sender is not ScrollViewer viewer || viewer.TemplatedParent is not TextBox textBox)
        {
            return;
        }

        var state = GetState(textBox);
        if (state is null)
        {
            return;
        }

        if (e.ExtentHeightChange == 0)
        {
            if (state.IsProgrammaticScroll)
            {
                state.FollowTail = IsAtBottom(viewer);
                return;
            }

            state.FollowTail = IsAtBottom(viewer);
            return;
        }

        if (state.FollowTail)
        {
            ScrollToEndDeferred(textBox);
        }
    }

    private static void EnsureScrollViewer(TextBox textBox)
    {
        var state = GetState(textBox);
        if (state is null || state.ScrollViewer is not null)
        {
            return;
        }

        textBox.ApplyTemplate();
        var viewer = FindDescendant<ScrollViewer>(textBox);
        if (viewer is null)
        {
            return;
        }

        state.ScrollViewer = viewer;
        state.FollowTail = true;
        viewer.ScrollChanged += OnScrollViewerScrollChanged;
    }

    private static void Detach(TextBox textBox)
    {
        textBox.Loaded -= OnTextBoxLoaded;
        textBox.Unloaded -= OnTextBoxUnloaded;
        textBox.TextChanged -= OnTextBoxTextChanged;
        textBox.IsVisibleChanged -= OnTextBoxIsVisibleChanged;

        var state = GetState(textBox);
        if (state?.ScrollViewer is not null)
        {
            state.ScrollViewer.ScrollChanged -= OnScrollViewerScrollChanged;
        }

        textBox.ClearValue(StateProperty);
    }

    private static void ScrollToEndDeferred(TextBox textBox)
    {
        textBox.Dispatcher.BeginInvoke(
            () =>
            {
                EnsureScrollViewer(textBox);
                var state = GetState(textBox);
                var viewer = state?.ScrollViewer;
                if (state is null || viewer is null)
                {
                    return;
                }

                state.IsProgrammaticScroll = true;
                try
                {
                    textBox.UpdateLayout();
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

    private static bool IsAtBottom(ScrollViewer viewer)
    {
        return viewer.VerticalOffset >= viewer.ScrollableHeight - 1d;
    }

    private static AutoScrollState? GetState(DependencyObject dependencyObject)
    {
        return (AutoScrollState?)dependencyObject.GetValue(StateProperty);
    }

    private static T? FindDescendant<T>(DependencyObject root) where T : DependencyObject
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

    private sealed class AutoScrollState
    {
        public ScrollViewer? ScrollViewer { get; set; }

        public bool FollowTail { get; set; } = true;

        public bool IsProgrammaticScroll { get; set; }
    }
}
