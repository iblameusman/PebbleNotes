using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using PebbleNotes.Interop;
using PebbleNotes.Models;
using PebbleNotes.Services;
using Button = System.Windows.Controls.Button;
using TextBox = System.Windows.Controls.TextBox;
using Brushes = System.Windows.Media.Brushes;

namespace PebbleNotes.Views;

public partial class StickyNoteWindow : Window
{
    private readonly StickyNoteData _data;
    private readonly Action _onSaveRequested;
    private readonly Action<StickyNoteWindow> _onNewNoteRequested;
    private readonly Action<StickyNoteWindow> _onDeleteRequested;

    private bool _isHovered;
    private bool _isEditing;
    private bool _isSourceInitialized;
    private bool _isPeeking;
    private HwndSource? _hwndSource;

    public StickyNoteData NoteData => _data;

    public StickyNoteWindow(
        StickyNoteData data,
        Action onSaveRequested,
        Action<StickyNoteWindow> onNewNoteRequested,
        Action<StickyNoteWindow> onDeleteRequested)
    {
        InitializeComponent();

        _data = data;
        _onSaveRequested = onSaveRequested;
        _onNewNoteRequested = onNewNoteRequested;
        _onDeleteRequested = onDeleteRequested;

        DataContext = _data;

        Width = Math.Max(MinWidth, _data.Width);
        Height = Math.Max(MinHeight, _data.Height);

        // Clamp position to virtual screen so notes can never spawn off-screen
        double minX = SystemParameters.VirtualScreenLeft;
        double minY = SystemParameters.VirtualScreenTop;
        double maxX = minX + SystemParameters.VirtualScreenWidth - Math.Min(Width, 240);
        double maxY = minY + SystemParameters.VirtualScreenHeight - Math.Min(Height, 200);
        Left = Math.Clamp(_data.Left, minX, Math.Max(minX, maxX));
        Top = Math.Clamp(_data.Top, minY, Math.Max(minY, maxY));

        ApplyTheme(_data.ThemeKey);
        BuildColorSwatches();
        UpdateStatsAndProgress();
        UpdateToolbarState();

        SourceInitialized += OnSourceInitialized;
        Deactivated += (_, _) =>
        {
            if (_isPeeking)
            {
                _isPeeking = false;
                if (_data.PinMode == PinMode.Desktop)
                {
                    Topmost = false;
                    Win32Helper.SetAlwaysOnTop(this, false);
                    Win32Helper.AttachToDesktop(this, true);
                    Win32Helper.SendToDesktopBottom(this);
                }
                UpdateGhostVisuals(immediate: false);
            }
        };
        LocationChanged += (_, _) =>
        {
            if (!_isSourceInitialized) return;
            _data.Left = Left;
            _data.Top = Top;
        };
        SizeChanged += (_, _) =>
        {
            if (!_isSourceInitialized) return;
            _data.Width = Width;
            _data.Height = Height;
            UpdateProgressBarWidth();
        };
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        _isSourceInitialized = true;
        var hwnd = new WindowInteropHelper(this).Handle;
        Win32Helper.ApplyToolWindowStyle(this);

        _hwndSource = HwndSource.FromHwnd(hwnd);
        _hwndSource?.AddHook(WndProc);

        ApplyWindowBehavior();
        UpdateGhostVisuals(immediate: true);
        AppLogger.Info($"Note window initialized: '{_data.Title}' HWND=0x{hwnd.ToInt64():X} Pos=({Left:0},{Top:0}) Size=({Width:0}x{Height:0}) Pin={_data.PinMode} Locked={_data.IsPositionLocked} Ghost={_data.IsGhostMode}");
    }

    protected override void OnClosed(EventArgs e)
    {
        _hwndSource?.RemoveHook(WndProc);
        _hwndSource = null;
        base.OnClosed(e);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        // Prevent Win+D / Show Desktop from minimizing desktop-locked notes
        if (msg == Win32Helper.WM_SYSCOMMAND && _data.PinMode == PinMode.Desktop)
        {
            int command = wParam.ToInt32() & 0xFFF0;
            if (command == Win32Helper.SC_MINIMIZE)
            {
                handled = true;
                return IntPtr.Zero;
            }
        }

        return IntPtr.Zero;
    }

    public void ApplyWindowBehavior()
    {
        if (!_isSourceInitialized) return;

        switch (_data.PinMode)
        {
            case PinMode.Desktop:
                Topmost = false;
                Win32Helper.SetAlwaysOnTop(this, false);
                var desktopOwner = Win32Helper.AttachToDesktop(this, !_isPeeking);
                if (!_isPeeking)
                {
                    Win32Helper.SendToDesktopBottom(this);
                    AppLogger.Info($"Attached '{_data.Title}' to Desktop owner HWND=0x{desktopOwner.ToInt64():X}");
                }
                break;

            case PinMode.AlwaysOnTop:
                Win32Helper.AttachToDesktop(this, false);
                Topmost = true;
                Win32Helper.SetAlwaysOnTop(this, true);
                break;

            case PinMode.Normal:
                Win32Helper.AttachToDesktop(this, false);
                Topmost = false;
                Win32Helper.SetAlwaysOnTop(this, false);
                break;
        }

        Win32Helper.SetClickThrough(this, _data.IsClickThrough);
        UpdateToolbarState();
        UpdateGhostVisuals(immediate: false);
    }

    public void SetClickThrough(bool enabled)
    {
        _data.IsClickThrough = enabled;
        ApplyWindowBehavior();
        _onSaveRequested();
    }

    public void BringTemporarilyToFront()
    {
        if (_data.IsClickThrough)
        {
            _data.IsClickThrough = false;
            Win32Helper.SetClickThrough(this, false);
        }

        _isPeeking = true;
        if (_data.PinMode == PinMode.Desktop)
        {
            Win32Helper.AttachToDesktop(this, false);
        }

        Show();
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Topmost = true;
        Activate();
        if (_data.PinMode != PinMode.AlwaysOnTop)
        {
            Topmost = false;
        }

        UpdateToolbarState();
        UpdateGhostVisuals(immediate: false);
        AppLogger.Info($"Surfaced note '{_data.Title}' to front.");
    }

    private void ApplyTheme(string themeKey)
    {
        var theme = PastelThemes.Get(themeKey);
        _data.ThemeKey = theme.Key;

        Resources["SurfaceBrush"] = theme.SurfaceBrush;
        Resources["HeaderBrush"] = theme.HeaderBrush;
        Resources["BorderBrush"] = theme.BorderBrush;
        Resources["InkBrush"] = theme.InkBrush;
        Resources["MutedInkBrush"] = theme.MutedInkBrush;
        Resources["AccentBrush"] = theme.AccentBrush;
        Resources["PillBgBrush"] = theme.PillBgBrush;

        UpdateToolbarState();
    }

    private void BuildColorSwatches()
    {
        SwatchPanel.Children.Clear();
        foreach (var theme in PastelThemes.All)
        {
            var dot = new Button
            {
                Width = 24,
                Height = 24,
                Margin = new Thickness(3, 0, 3, 0),
                Cursor = System.Windows.Input.Cursors.Hand,
                ToolTip = theme.Name,
                Tag = theme.Key,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent
            };

            bool selected = string.Equals(theme.Key, _data.ThemeKey, StringComparison.OrdinalIgnoreCase);
            var ellipse = new Ellipse
            {
                Width = selected ? 20 : 17,
                Height = selected ? 20 : 17,
                Fill = theme.SwatchBrush,
                Stroke = selected ? theme.InkBrush : Brushes.White,
                StrokeThickness = selected ? 2.2 : 1.5
            };

            dot.Content = ellipse;
            dot.Click += (_, _) =>
            {
                ApplyTheme(theme.Key);
                BuildColorSwatches();
                PaletteBar.Visibility = Visibility.Collapsed;
                _onSaveRequested();
            };

            SwatchPanel.Children.Add(dot);
        }
    }

    private void UpdateToolbarState()
    {
        var theme = PastelThemes.Get(_data.ThemeKey);
        bool isDesktopLocked = _data.PinMode == PinMode.Desktop && _data.IsPositionLocked;

        if (_data.IsClickThrough)
        {
            DesktopLockGlyph.Text = "\uE72E";
            DesktopLockText.Text = "Ghost Locked";
            DesktopLockBtn.Background = theme.AccentBrush;
            DesktopLockBtn.Foreground = Brushes.White;
            DesktopLockBtn.ToolTip = "Click-through Ghost Lock active — press Ctrl+Alt+L to unlock";
        }
        else if (isDesktopLocked)
        {
            DesktopLockGlyph.Text = "\uE72E"; // Lock icon
            DesktopLockText.Text = "On Desktop";
            DesktopLockBtn.Background = theme.AccentBrush;
            DesktopLockBtn.Foreground = Brushes.White;
            DesktopLockBtn.ToolTip = "Locked on your Desktop wallpaper (behind open windows). Click to unlock & move.";
        }
        else
        {
            DesktopLockGlyph.Text = "\uE7F4"; // Desktop monitor icon
            DesktopLockText.Text = "Lock to Desktop";
            DesktopLockBtn.Background = new SolidColorBrush(System.Windows.Media.Color.FromArgb(30, 0, 0, 0));
            DesktopLockBtn.Foreground = theme.InkBrush;
            DesktopLockBtn.ToolTip = "Pin & lock this note onto your Desktop (behind apps, not floating on screen)";
        }

        // Float-on-Top button state
        FloatBtn.Content = _data.PinMode == PinMode.AlwaysOnTop ? "\uE840" : "\uE718";
        FloatBtn.Opacity = _data.PinMode == PinMode.AlwaysOnTop ? 1.0 : 0.6;
        FloatBtn.ToolTip = _data.PinMode == PinMode.AlwaysOnTop
            ? "Floating on Top: ON (click to turn off)"
            : "Float above open windows (Always on Top)";

        // Resize handles stay available unless full Click-Through Ghost Lock is active
        var resizeVis = _data.IsClickThrough ? Visibility.Collapsed : Visibility.Visible;
        ResizeThumb.Visibility = resizeVis;
        ResizeLeft.Visibility = resizeVis;
        ResizeRight.Visibility = resizeVis;
        ResizeTop.Visibility = resizeVis;
        ResizeBottom.Visibility = resizeVis;

        // Ghost auto-fade state
        GhostBtn.Opacity = _data.IsGhostMode ? 1.0 : 0.45;
        GhostBtn.ToolTip = _data.IsGhostMode
            ? "Ghost Auto-Fade: ON (fades softly when idle · Right-click for Click-Through)"
            : "Ghost Auto-Fade: OFF (always 100% opaque · Right-click for Click-Through)";
    }

    private void UpdateGhostVisuals(bool immediate)
    {
        bool isActive = (_isHovered || _isEditing || _isPeeking) && !_data.IsClickThrough;
        bool isDesktopLocked = _data.PinMode == PinMode.Desktop && _data.IsPositionLocked;

        double targetCardOpacity = isActive
            ? 1.0
            : (_data.IsGhostMode || _data.IsClickThrough ? _data.IdleOpacity : 0.97);

        double targetChromeOpacity = isActive ? 1.0 : 0.0;
        double targetLockPillOpacity = isActive ? 1.0 : (isDesktopLocked || _data.IsClickThrough ? 0.72 : 0.0);
        double targetFooterOpacity = isActive ? 1.0 : (_data.IsGhostMode || _data.IsClickThrough ? 0.0 : 0.82);

        AnimateOpacity(CardBorder, targetCardOpacity, immediate ? 0 : 220);
        AnimateOpacity(HeaderControls, targetChromeOpacity, immediate ? 0 : 180);
        AnimateOpacity(NewNoteBtn, targetChromeOpacity, immediate ? 0 : 180);
        AnimateOpacity(DesktopLockBtn, targetLockPillOpacity, immediate ? 0 : 180);
        AnimateOpacity(FooterBar, targetFooterOpacity, immediate ? 0 : 200);
        AnimateOpacity(ResizeThumb, isActive && !_data.IsClickThrough ? 0.72 : 0.0, immediate ? 0 : 180);

        if (!isActive)
        {
            PaletteBar.Visibility = Visibility.Collapsed;
        }
    }

    private static void AnimateOpacity(UIElement element, double toValue, int durationMs)
    {
        if (durationMs <= 0)
        {
            element.BeginAnimation(OpacityProperty, null);
            element.Opacity = toValue;
            return;
        }

        var anim = new DoubleAnimation
        {
            To = toValue,
            Duration = TimeSpan.FromMilliseconds(durationMs),
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        element.BeginAnimation(OpacityProperty, anim);
    }

    private void UpdateStatsAndProgress()
    {
        _data.NotifyStatsChanged();
        int total = _data.TotalCount;
        int done = _data.CompletedCount;

        if (total == 0)
        {
            StatusPill.Visibility = Visibility.Collapsed;
        }
        else
        {
            StatusPill.Visibility = Visibility.Visible;
            CountText.Text = done == total ? "All done! ✨" : $"{done}/{total}";
        }

        ClearDoneBtn.Visibility = done > 0 ? Visibility.Visible : Visibility.Collapsed;
        UpdateProgressBarWidth();
    }

    private void UpdateProgressBarWidth()
    {
        double trackWidth = Math.Max(0, CardBorder.ActualWidth - 2);
        if (trackWidth <= 0) trackWidth = Math.Max(0, Width - 30);

        double targetWidth = trackWidth * _data.ProgressRatio;
        var anim = new DoubleAnimation
        {
            To = targetWidth,
            Duration = TimeSpan.FromMilliseconds(260),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }
        };
        ProgressFill.BeginAnimation(WidthProperty, anim);
    }

    // --- Window Hover & Drag ---

    private void Window_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isHovered = true;
        UpdateGhostVisuals(immediate: false);
    }

    private void Window_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _isHovered = false;
        UpdateGhostVisuals(immediate: false);
    }

    private void HeaderBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (_data.IsPositionLocked || _data.IsClickThrough) return;
        if (e.LeftButton == MouseButtonState.Pressed)
        {
            DragMove();
            _data.Left = Left;
            _data.Top = Top;
            _onSaveRequested();
        }
    }

    private void ResizeThumb_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_data.IsClickThrough) return;
        Width = Math.Max(MinWidth, Width + e.HorizontalChange);
        Height = Math.Max(MinHeight, Height + e.VerticalChange);
    }

    private void ResizeRight_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_data.IsClickThrough) return;
        Width = Math.Max(MinWidth, Width + e.HorizontalChange);
    }

    private void ResizeBottom_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_data.IsClickThrough) return;
        Height = Math.Max(MinHeight, Height + e.VerticalChange);
    }

    private void ResizeLeft_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_data.IsClickThrough) return;
        double newWidth = Math.Max(MinWidth, Width - e.HorizontalChange);
        double actualDelta = Width - newWidth;
        Left += actualDelta;
        Width = newWidth;
    }

    private void ResizeTop_DragDelta(object sender, DragDeltaEventArgs e)
    {
        if (_data.IsClickThrough) return;
        double newHeight = Math.Max(MinHeight, Height - e.VerticalChange);
        double actualDelta = Height - newHeight;
        Top += actualDelta;
        Height = newHeight;
    }

    private void ResizeThumb_DragCompleted(object sender, DragCompletedEventArgs e)
    {
        _data.Left = Left;
        _data.Top = Top;
        _data.Width = Width;
        _data.Height = Height;
        _onSaveRequested();
    }

    // --- Toolbar Actions ---

    private void NewNoteBtn_Click(object sender, RoutedEventArgs e) => _onNewNoteRequested(this);

    private void DesktopLockBtn_Click(object sender, RoutedEventArgs e)
    {
        bool currentlyDesktopLocked = _data.PinMode == PinMode.Desktop && _data.IsPositionLocked;

        if (currentlyDesktopLocked)
        {
            // Unlock from desktop so user can move/resize freely
            _data.PinMode = PinMode.Normal;
            _data.IsPositionLocked = false;
            _isPeeking = false;
            AppLogger.Info($"Unlocked note '{_data.Title}' from desktop.");
        }
        else
        {
            // Lock directly onto desktop wallpaper (behind open windows, NOT floating on screen)
            _data.PinMode = PinMode.Desktop;
            _data.IsPositionLocked = true;
            _isPeeking = false;
            AppLogger.Info($"Locked note '{_data.Title}' onto desktop (HWND_BOTTOM, position locked).");
        }

        ApplyWindowBehavior();
        _onSaveRequested();
    }

    private void FloatBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_data.PinMode == PinMode.AlwaysOnTop)
        {
            _data.PinMode = PinMode.Normal;
        }
        else
        {
            _data.PinMode = PinMode.AlwaysOnTop;
            _data.IsPositionLocked = false;
        }
        _isPeeking = false;
        ApplyWindowBehavior();
        _onSaveRequested();
    }

    private void GhostBtn_Click(object sender, RoutedEventArgs e)
    {
        _data.IsGhostMode = !_data.IsGhostMode;
        UpdateToolbarState();
        UpdateGhostVisuals(immediate: false);
        _onSaveRequested();
    }

    private void GhostBtn_RightClick(object sender, MouseButtonEventArgs e)
    {
        SetClickThrough(!_data.IsClickThrough);
    }

    private void PaletteBtn_Click(object sender, RoutedEventArgs e)
    {
        PaletteBar.Visibility = PaletteBar.Visibility == Visibility.Visible
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private void DeleteNoteBtn_Click(object sender, RoutedEventArgs e)
    {
        _onDeleteRequested(this);
    }

    // --- Todo Interactions ---

    private void TodoCheckBox_Click(object sender, RoutedEventArgs e)
    {
        UpdateStatsAndProgress();
        _onSaveRequested();
    }

    private void TogglePriorityBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: TodoItem item })
        {
            item.IsPriority = !item.IsPriority;
            _onSaveRequested();
        }
    }

    private void DeleteTodoBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: TodoItem item })
        {
            _data.Todos.Remove(item);
            UpdateStatsAndProgress();
            _onSaveRequested();
        }
    }

    private void ClearDoneBtn_Click(object sender, RoutedEventArgs e)
    {
        var completed = _data.Todos.Where(t => t.IsDone).ToList();
        foreach (var item in completed)
        {
            _data.Todos.Remove(item);
        }
        UpdateStatsAndProgress();
        _onSaveRequested();
    }

    private void NewTodoBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        PlaceholderText.Visibility = string.IsNullOrEmpty(NewTodoBox.Text)
            ? Visibility.Visible
            : Visibility.Collapsed;
    }

    private void NewTodoBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;

        var raw = NewTodoBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(raw)) return;

        bool isPriority = false;
        if (raw.StartsWith('!'))
        {
            isPriority = true;
            raw = raw.TrimStart('!').Trim();
        }

        if (!string.IsNullOrWhiteSpace(raw))
        {
            _data.Todos.Add(new TodoItem
            {
                Text = raw,
                IsPriority = isPriority,
                IsDone = false
            });
            NewTodoBox.Clear();
            UpdateStatsAndProgress();
            _onSaveRequested();
        }

        e.Handled = true;
    }

    private void TitleBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Keyboard.ClearFocus();
            _onSaveRequested();
            e.Handled = true;
        }
    }

    private void TodoTextBox_KeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Keyboard.ClearFocus();
            _onSaveRequested();
            e.Handled = true;
        }
    }

    private void TodoTextBox_LostFocus(object sender, RoutedEventArgs e)
    {
        Input_LostFocus(sender, e);
        if (sender is TextBox { DataContext: TodoItem item } && string.IsNullOrWhiteSpace(item.Text))
        {
            _data.Todos.Remove(item);
            UpdateStatsAndProgress();
        }
        _onSaveRequested();
    }

    private void Input_GotFocus(object sender, RoutedEventArgs e)
    {
        _isEditing = true;
        UpdateGhostVisuals(immediate: false);
    }

    private void Input_LostFocus(object sender, RoutedEventArgs e)
    {
        _isEditing = false;
        _onSaveRequested();
        UpdateGhostVisuals(immediate: false);
    }
}
