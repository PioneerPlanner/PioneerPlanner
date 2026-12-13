using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using PioneerPlanner.Localization;

namespace PioneerPlanner.Views;

// Manage contextual help independently of WPF's ToolTipService safe area.
// A single click-through popup per window, with no keyboard-focus activation.
internal static class ContextHelp
{
    private const int ShowDelay = 500;
    private const int HideDelay = 80;
    private static readonly DependencyProperty MessageProperty = DependencyProperty.RegisterAttached(
        "Message", typeof(string), typeof(ContextHelp), new PropertyMetadata(null));
    private static readonly ConditionalWeakTable<Window, HoverHelp> Hosts = new();

    internal static void Attach(FrameworkElement element, string key)
    {
        string message = Loc.T(key);
        element.SetValue(MessageProperty, message);
        element.ToolTip = null;
        AutomationProperties.SetHelpText(element, message);
        element.Loaded += (_, _) => EnsureHost(element);
        if (element.IsLoaded) EnsureHost(element);
    }

    private static void EnsureHost(FrameworkElement element)
    {
        if (Window.GetWindow(element) is Window window)
            Hosts.GetValue(window, w => new HoverHelp(w));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ScreenPoint { public int X; public int Y; }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out ScreenPoint point);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr WindowFromPoint(ScreenPoint point);

    private sealed class HoverHelp
    {
        private readonly Window _window;
        private readonly DispatcherTimer _timer;
        private readonly TextBlock _text;
        private readonly Popup _popup;
        private FrameworkElement? _candidate;
        private FrameworkElement? _shown;
        private long _enteredAt;
        private long? _leftAt;
        private bool _closed;

        internal HoverHelp(Window window)
        {
            _window = window;
            _text = new TextBlock
            {
                MaxWidth = 280, TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.White, FontSize = 13
            };
            _popup = new Popup
            {
                AllowsTransparency = true,
                IsHitTestVisible = false,
                Focusable = false,
                StaysOpen = true,
                PopupAnimation = PopupAnimation.None,
                Placement = PlacementMode.Bottom,
                VerticalOffset = 5,
                Child = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(21, 34, 51)),
                    BorderBrush = new SolidColorBrush(Color.FromRgb(48, 75, 96)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 6, 8, 6),
                    IsHitTestVisible = false,
                    Child = _text
                }
            };
            _timer = new DispatcherTimer(DispatcherPriority.Input, window.Dispatcher)
            { Interval = TimeSpan.FromMilliseconds(25) };
            _timer.Tick += (_, _) => Refresh();
            // handledEventsToo includes controls that handle their own input.
            window.AddHandler(UIElement.PreviewMouseMoveEvent,
                new MouseEventHandler((_, _) => Refresh()), true);
            window.AddHandler(UIElement.PreviewMouseDownEvent,
                new MouseButtonEventHandler((_, _) => Reset()), true);
            window.MouseLeave += (_, _) => Refresh();
            window.Deactivated += (_, _) => Reset();
            window.IsVisibleChanged += (_, _) => { if (!window.IsVisible) Reset(); };
            window.Closed += (_, _) =>
            {
                _closed = true;
                Reset();
                Hosts.Remove(window);
            };
        }

        private FrameworkElement? FindOwner()
        {
            if (_closed || !_window.IsActive || !_window.IsVisible ||
                _window.WindowState == WindowState.Minimized || Mouse.Captured != null ||
                PresentationSource.FromVisual(_window) == null || !GetCursorPos(out var cursor))
                return null;

            // Do not show help through another window or a ComboBox drop-down.
            IntPtr hwnd = new WindowInteropHelper(_window).Handle;
            if (hwnd == IntPtr.Zero || WindowFromPoint(cursor) != hwnd) return null;

            Point position = _window.PointFromScreen(new Point(cursor.X, cursor.Y));
            if (!new Rect(_window.RenderSize).Contains(position)) return null;

            // Visual hit testing preserves help on disabled controls, and respects clipping.
            DependencyObject? hit = VisualTreeHelper.HitTest(_window, position)?.VisualHit;
            while (hit != null)
            {
                if (hit is FrameworkElement element && element.IsVisible &&
                    element.GetValue(MessageProperty) is string message && message.Length > 0)
                    return element;
                if (ReferenceEquals(hit, _window)) break;
                hit = VisualTreeHelper.GetParent(hit);
            }
            return null;
        }

        private void Refresh()
        {
            if (_closed) return;
            long now = Environment.TickCount64;
            FrameworkElement? owner = FindOwner();
            if (!ReferenceEquals(owner, _candidate))
            {
                _candidate = owner;
                _enteredAt = now;
            }

            if (_shown != null)
            {
                if (ReferenceEquals(owner, _shown)) _leftAt = null;
                else
                {
                    _leftAt ??= now;
                    if (now - _leftAt.Value >= HideDelay || !_shown.IsVisible || !_shown.IsLoaded)
                        Hide();
                }
            }
            if (_shown == null && _candidate != null && now - _enteredAt >= ShowDelay)
            {
                _shown = _candidate;
                _text.Text = (string)_shown.GetValue(MessageProperty);
                _popup.PlacementTarget = _shown;
                _popup.IsOpen = true;
            }

            // No polling when no contextual help is pending or visible.
            if (_candidate != null || _shown != null)
            {
                if (!_timer.IsEnabled) _timer.Start();
            }
            else _timer.Stop();
        }

        private void Hide()
        {
            _popup.IsOpen = false;
            _popup.PlacementTarget = null;
            _shown = null;
            _leftAt = null;
        }

        private void Reset()
        {
            _timer.Stop();
            _candidate = null;
            Hide();
        }
    }
}
