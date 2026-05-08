using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media.Animation;

namespace PzServerManager.App.Behaviors;

public static class ProgressBarAnimationBehavior
{
    public static readonly DependencyProperty AnimatedValueProperty =
        DependencyProperty.RegisterAttached(
            "AnimatedValue",
            typeof(double),
            typeof(ProgressBarAnimationBehavior),
            new PropertyMetadata(0d, OnAnimatedValueChanged));

    public static readonly DependencyProperty AnimationMillisecondsProperty =
        DependencyProperty.RegisterAttached(
            "AnimationMilliseconds",
            typeof(int),
            typeof(ProgressBarAnimationBehavior),
            new PropertyMetadata(420));

    public static double GetAnimatedValue(DependencyObject obj)
    {
        return (double)obj.GetValue(AnimatedValueProperty);
    }

    public static void SetAnimatedValue(DependencyObject obj, double value)
    {
        obj.SetValue(AnimatedValueProperty, value);
    }

    public static int GetAnimationMilliseconds(DependencyObject obj)
    {
        return (int)obj.GetValue(AnimationMillisecondsProperty);
    }

    public static void SetAnimationMilliseconds(DependencyObject obj, int value)
    {
        obj.SetValue(AnimationMillisecondsProperty, value);
    }

    private static void OnAnimatedValueChanged(DependencyObject dependencyObject, DependencyPropertyChangedEventArgs e)
    {
        if (dependencyObject is not ProgressBar progressBar)
        {
            return;
        }

        var targetValue = Math.Max(progressBar.Minimum, Math.Min(progressBar.Maximum, (double)e.NewValue));
        var durationMilliseconds = Math.Max(0, GetAnimationMilliseconds(progressBar));

        if (durationMilliseconds == 0 || !progressBar.IsLoaded)
        {
            progressBar.BeginAnimation(RangeBase.ValueProperty, null);
            progressBar.Value = targetValue;
            return;
        }

        var animation = new DoubleAnimation
        {
            To = targetValue,
            Duration = TimeSpan.FromMilliseconds(durationMilliseconds),
            EasingFunction = new CubicEase
            {
                EasingMode = EasingMode.EaseOut
            },
            FillBehavior = FillBehavior.HoldEnd
        };

        progressBar.BeginAnimation(RangeBase.ValueProperty, animation, HandoffBehavior.SnapshotAndReplace);
    }
}
