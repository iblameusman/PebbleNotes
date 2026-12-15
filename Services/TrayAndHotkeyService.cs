using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using PebbleNotes.Interop;

namespace PebbleNotes.Services;

public sealed class TrayAndHotkeyService : IDisposable
{
    private const int HotkeyNewNoteId = 9001;
    private const int HotkeyUnlockGhostId = 9002;
    private const int HotkeyArrangeGridId = 9003;
    private const uint VkN = 0x4E;
    private const uint VkL = 0x4C;
    private const uint VkA = 0x41;

    private readonly NotifyIcon _notifyIcon;
    private readonly HotkeyMessageWindow _hotkeyWindow;
    private readonly ToolStripMenuItem _startupItem;
    private readonly ToolStripMenuItem _autoArrangeItem;

    public event Action? NewNoteRequested;
    public event Action? UnlockAllGhostRequested;
    public event Action? ArrangeGridRequested;
    public event Action<bool>? AutoArrangeToggled;
    public event Action? ShowAllNotesRequested;
    public event Action? ExitRequested;

    public TrayAndHotkeyService(bool autoArrangeOnStartup)
    {
        _hotkeyWindow = new HotkeyMessageWindow();
        _hotkeyWindow.HotkeyPressed += OnHotkeyPressed;

        Win32Helper.RegisterHotKey(
            _hotkeyWindow.Handle,
            HotkeyNewNoteId,
            Win32Helper.MOD_CONTROL | Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT,
            VkN);

        Win32Helper.RegisterHotKey(
            _hotkeyWindow.Handle,
            HotkeyUnlockGhostId,
            Win32Helper.MOD_CONTROL | Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT,
            VkL);

        Win32Helper.RegisterHotKey(
            _hotkeyWindow.Handle,
            HotkeyArrangeGridId,
            Win32Helper.MOD_CONTROL | Win32Helper.MOD_ALT | Win32Helper.MOD_NOREPEAT,
            VkA);

        var menu = new ContextMenuStrip();

        var newNoteItem = new ToolStripMenuItem("+ New Pastel Note   (Ctrl+Alt+N)");
        newNoteItem.Click += (_, _) => NewNoteRequested?.Invoke();

        var arrangeItem = new ToolStripMenuItem("Auto-Arrange Square Grid   (Ctrl+Alt+A)");
        arrangeItem.Click += (_, _) => ArrangeGridRequested?.Invoke();

        var unlockItem = new ToolStripMenuItem("Unlock All Ghost Notes   (Ctrl+Alt+L)");
        unlockItem.Click += (_, _) => UnlockAllGhostRequested?.Invoke();

        var showAllItem = new ToolStripMenuItem("Show All Notes");
        showAllItem.Click += (_, _) => ShowAllNotesRequested?.Invoke();

        _autoArrangeItem = new ToolStripMenuItem("Auto-Arrange on Startup")
        {
            Checked = autoArrangeOnStartup,
            CheckOnClick = true
        };
        _autoArrangeItem.Click += (_, _) => AutoArrangeToggled?.Invoke(_autoArrangeItem.Checked);

        _startupItem = new ToolStripMenuItem("Start with Windows")
        {
            Checked = Win32Helper.IsStartupEnabled(),
            CheckOnClick = true
        };
        _startupItem.Click += (_, _) => Win32Helper.SetStartupEnabled(_startupItem.Checked);

        var exitItem = new ToolStripMenuItem("Exit Pebble Notes");
        exitItem.Click += (_, _) => ExitRequested?.Invoke();

        menu.Items.Add(newNoteItem);
        menu.Items.Add(arrangeItem);
        menu.Items.Add(unlockItem);
        menu.Items.Add(showAllItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_autoArrangeItem);
        menu.Items.Add(_startupItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = "Pebble Notes — Minimalist Desktop Todos",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.DoubleClick += (_, _) => ShowAllNotesRequested?.Invoke();
    }

    public void ShowBalloon(string title, string text)
    {
        _notifyIcon.BalloonTipTitle = title;
        _notifyIcon.BalloonTipText = text;
        _notifyIcon.ShowBalloonTip(2200);
    }

    private void OnHotkeyPressed(int id)
    {
        if (id == HotkeyNewNoteId)
        {
            NewNoteRequested?.Invoke();
        }
        else if (id == HotkeyUnlockGhostId)
        {
            UnlockAllGhostRequested?.Invoke();
        }
        else if (id == HotkeyArrangeGridId)
        {
            ArrangeGridRequested?.Invoke();
        }
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var streamInfo = System.Windows.Application.GetResourceStream(
                new Uri("pack://application:,,,/Assets/PebbleNotes.ico", UriKind.Absolute));
            if (streamInfo?.Stream != null)
            {
                using var s = streamInfo.Stream;
                return new Icon(s, new Size(32, 32));
            }

            if (!string.IsNullOrEmpty(Environment.ProcessPath))
            {
                var extracted = Icon.ExtractAssociatedIcon(Environment.ProcessPath);
                if (extracted != null) return extracted;
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to load PebbleNotes.ico for tray, using fallback", ex);
        }

        return CreatePastelTrayIcon();
    }

    private static Icon CreatePastelTrayIcon()
    {
        using var bmp = new Bitmap(32, 32);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.Transparent);

        using var path = RoundedRect(new Rectangle(3, 3, 26, 26), 7);
        using var fill = new SolidBrush(Color.FromArgb(231, 213, 252)); // Soft lavender
        using var border = new Pen(Color.FromArgb(139, 92, 246), 2f);   // Violet accent
        g.FillPath(fill, path);
        g.DrawPath(border, path);

        // Two minimalist todo lines
        using var linePen = new Pen(Color.FromArgb(75, 52, 115), 2.2f)
        {
            StartCap = LineCap.Round,
            EndCap = LineCap.Round
        };
        g.DrawLine(linePen, 9, 13, 22, 13);
        g.DrawLine(linePen, 9, 19, 18, 19);

        var hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            Win32Helper.DestroyIcon(hIcon);
        }
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public void Dispose()
    {
        Win32Helper.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyNewNoteId);
        Win32Helper.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyUnlockGhostId);
        Win32Helper.UnregisterHotKey(_hotkeyWindow.Handle, HotkeyArrangeGridId);
        _hotkeyWindow.DestroyHandle();
        _notifyIcon.Visible = false;
        _notifyIcon.Icon?.Dispose();
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Dispose();
    }

    private sealed class HotkeyMessageWindow : NativeWindow
    {
        public event Action<int>? HotkeyPressed;

        public HotkeyMessageWindow()
        {
            CreateHandle(new CreateParams());
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32Helper.WM_HOTKEY)
            {
                HotkeyPressed?.Invoke(m.WParam.ToInt32());
            }
            base.WndProc(ref m);
        }
    }
}
