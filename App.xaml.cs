using System.Collections.ObjectModel;
using System.Threading;
using System.Windows;
using Microsoft.Win32;
using PebbleNotes.Interop;
using PebbleNotes.Models;
using PebbleNotes.Services;
using PebbleNotes.Views;

namespace PebbleNotes;

public partial class App : System.Windows.Application
{
    private const string MutexName = "PebbleNotes_SingleInstance_Mutex";
    private const string ShowEventName = "PebbleNotes_ShowNotes_Event";

    private Mutex? _singleInstanceMutex;
    private EventWaitHandle? _showEvent;
    private CancellationTokenSource? _ipcCts;
    private TrayAndHotkeyService? _trayService;
    private NotesWorkspace _workspace = new();
    private readonly List<StickyNoteWindow> _windows = new();
    private int _colorCycleIndex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        HookGlobalExceptionLogging();
        AppLogger.Info($"Starting PebbleNotes (PID {Environment.ProcessId})");

        _singleInstanceMutex = new Mutex(true, MutexName, out bool isNewInstance);
        if (!isNewInstance)
        {
            AppLogger.Info("Another instance is already running — signaling it to show all notes.");
            try
            {
                using var existingEvent = EventWaitHandle.OpenExisting(ShowEventName);
                existingEvent.Set();
            }
            catch (Exception ex)
            {
                AppLogger.Error("Failed to signal existing instance", ex);
            }

            Shutdown();
            return;
        }

        StartShowSignalListener();

        try
        {
            _workspace = NoteStore.LoadWorkspace();

            // Auto-configure Windows Startup on first run (and keep executable path updated if enabled)
            if (!_workspace.StartupConfigured)
            {
                Win32Helper.SetStartupEnabled(true);
                _workspace.StartupConfigured = true;
                NoteStore.SaveWorkspace(_workspace);
                AppLogger.Info("Auto-configured Windows Startup registry entry.");
            }
            else if (Win32Helper.IsStartupEnabled())
            {
                Win32Helper.SetStartupEnabled(true);
            }

            _trayService = new TrayAndHotkeyService(_workspace.AutoArrangeOnStartup);
            _trayService.NewNoteRequested += () => Dispatcher.Invoke(() => CreateNewNote(null));
            _trayService.ArrangeGridRequested += () => Dispatcher.Invoke(() =>
            {
                ArrangeNotesInGrid(lockToDesktop: true);
                _trayService.ShowBalloon("Pebble Notes", "Arranged all notes into a square desktop grid.");
            });
            _trayService.AutoArrangeToggled += enabled => Dispatcher.Invoke(() =>
            {
                _workspace.AutoArrangeOnStartup = enabled;
                SaveAll();
                AppLogger.Info($"AutoArrangeOnStartup set to {enabled}");
            });
            _trayService.UnlockAllGhostRequested += () => Dispatcher.Invoke(UnlockAllGhostNotes);
            _trayService.ShowAllNotesRequested += () => Dispatcher.Invoke(ShowAllNotes);
            _trayService.ExitRequested += () => Dispatcher.Invoke(ExitApp);

            AppLogger.Info($"Loaded {_workspace.Notes.Count} note(s). AutoArrangeOnStartup={_workspace.AutoArrangeOnStartup}");

            foreach (var note in _workspace.Notes)
            {
                OpenNoteWindow(note);
            }

            if (_workspace.AutoArrangeOnStartup)
            {
                ArrangeNotesInGrid(lockToDesktop: true);
            }

            // Re-arrange automatically if monitor layout or resolution changes
            SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;

            // Post-boot shell-ready safeguard: re-attach desktop-locked notes once Explorer/Progman settles
            SchedulePostBootDesktopReattach();

            // Surface non-desktop-locked notes on launch; desktop-locked notes stay attached to Progman
            foreach (var win in _windows)
            {
                if (win.NoteData.PinMode != PinMode.Desktop)
                {
                    win.BringTemporarilyToFront();
                }
            }

            _trayService.ShowBalloon(
                "Pebble Notes",
                "Desktop notes ready · Ctrl+Alt+A arrange · Ctrl+Alt+N new note");
        }
        catch (Exception ex)
        {
            AppLogger.Error("Fatal startup error", ex);
            System.Windows.MessageBox.Show(
                $"Pebble Notes encountered a startup error:\n{ex.Message}\n\nLog: {AppLogger.LogFile}",
                "Pebble Notes Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        if (!_workspace.AutoArrangeOnStartup) return;
        Dispatcher.Invoke(() =>
        {
            AppLogger.Info("Display settings changed — auto-arranging desktop notes.");
            ArrangeNotesInGrid(lockToDesktop: false);
        });
    }

    private void SchedulePostBootDesktopReattach()
    {
        _ = Task.Run(async () =>
        {
            foreach (int delayMs in new[] { 3000, 6000 })
            {
                await Task.Delay(delayMs);
                if (_ipcCts?.IsCancellationRequested == true) return;

                await Dispatcher.InvokeAsync(() =>
                {
                    foreach (var win in _windows)
                    {
                        if (win.NoteData.PinMode == PinMode.Desktop)
                        {
                            win.ApplyWindowBehavior();
                        }
                    }
                });
            }
        });
    }

    private void ArrangeNotesInGrid(bool lockToDesktop)
    {
        if (_windows.Count == 0) return;

        var wa = SystemParameters.WorkArea;
        int count = _windows.Count;
        int cols = count <= 1 ? 1 : 2;
        int rows = (int)Math.Ceiling(count / (double)cols);

        double gap = 10.0;
        double marginRight = 20.0;
        double marginTop = 28.0;
        double marginBottom = 20.0;

        // Pick a crisp square size that fits cleanly within the screen height & width
        double maxSquareH = Math.Floor((wa.Height - marginTop - marginBottom - (rows - 1) * gap) / rows);
        double maxSquareW = Math.Floor((wa.Width * 0.55 - marginRight - (cols - 1) * gap) / cols);
        double size = Math.Clamp(Math.Min(320.0, Math.Min(maxSquareH, maxSquareW)), 240.0, 340.0);

        double rightEdge = wa.Right - marginRight;

        for (int i = 0; i < count; i++)
        {
            int row = i / cols;
            int col = i % cols; // 0 = left column of the right-anchored grid, 1 = right column

            double x = rightEdge - (cols - col) * size - (cols - 1 - col) * gap;
            double y = wa.Top + marginTop + row * (size + gap);

            var win = _windows[i];
            win.Width = size;
            win.Height = size;
            win.Left = Math.Max(wa.Left + 10, x);
            win.Top = Math.Max(wa.Top + 10, y);

            win.NoteData.Width = win.Width;
            win.NoteData.Height = win.Height;
            win.NoteData.Left = win.Left;
            win.NoteData.Top = win.Top;

            if (lockToDesktop)
            {
                win.NoteData.PinMode = PinMode.Desktop;
                win.NoteData.IsPositionLocked = true;
                win.ApplyWindowBehavior();
            }
        }

        SaveAll();
        AppLogger.Info($"Auto-arranged {count} note(s) into {cols}x{rows} square grid ({size:0}x{size:0}).");
    }

    private void HookGlobalExceptionLogging()
    {
        DispatcherUnhandledException += (_, args) =>
        {
            AppLogger.Error("DispatcherUnhandledException", args.Exception);
            args.Handled = true;
        };

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            AppLogger.Error("AppDomain UnhandledException", args.ExceptionObject as Exception);
        };

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            AppLogger.Error("UnobservedTaskException", args.Exception);
            args.SetObserved();
        };
    }

    private void StartShowSignalListener()
    {
        _ipcCts = new CancellationTokenSource();
        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);

        var token = _ipcCts.Token;
        Task.Run(() =>
        {
            var handles = new WaitHandle[] { _showEvent, token.WaitHandle };
            while (!token.IsCancellationRequested)
            {
                int index = WaitHandle.WaitAny(handles);
                if (index == 0)
                {
                    AppLogger.Info("Received show-notes signal from second launch.");
                    Dispatcher.Invoke(() =>
                    {
                        ShowAllNotes();
                        _trayService?.ShowBalloon("Pebble Notes", "Notes brought forward.");
                    });
                }
                else
                {
                    break;
                }
            }
        }, token);
    }

    private void OpenNoteWindow(StickyNoteData data)
    {
        var window = new StickyNoteWindow(
            data,
            onSaveRequested: SaveAll,
            onNewNoteRequested: CreateNewNote,
            onDeleteRequested: DeleteNote);

        _windows.Add(window);
        window.Show();
    }

    private void CreateNewNote(StickyNoteWindow? sourceWindow)
    {
        _colorCycleIndex = (_colorCycleIndex + 1) % PastelThemes.All.Count;
        var nextTheme = PastelThemes.All[_colorCycleIndex].Key;

        var workArea = SystemParameters.WorkArea;
        double left = sourceWindow != null
            ? Math.Min(workArea.Right - 330, sourceWindow.Left + 32)
            : Math.Max(40, workArea.Right - 350);
        double top = sourceWindow != null
            ? Math.Min(workArea.Bottom - 340, sourceWindow.Top + 32)
            : Math.Max(40, workArea.Top + 70);

        var note = new StickyNoteData
        {
            Title = "New Note",
            ThemeKey = nextTheme,
            Left = left,
            Top = top,
            Width = 320,
            Height = 320,
            PinMode = PinMode.Normal,
            IsPositionLocked = false,
            IsGhostMode = true,
            IsClickThrough = false,
            IdleOpacity = 0.78,
            Todos = new ObservableCollection<TodoItem>()
        };

        OpenNoteWindow(note);
        _windows[^1].BringTemporarilyToFront();
        SaveAll();
        AppLogger.Info($"Created new note ({nextTheme}) at ({left:0},{top:0}).");
    }

    private void DeleteNote(StickyNoteWindow window)
    {
        if (_windows.Count <= 1)
        {
            window.NoteData.Title = "Today";
            window.NoteData.Todos.Clear();
            SaveAll();
            return;
        }

        _windows.Remove(window);
        window.Close();
        SaveAll();
    }

    private void UnlockAllGhostNotes()
    {
        bool unlockedAny = false;
        foreach (var win in _windows)
        {
            if (win.NoteData.IsClickThrough)
            {
                win.SetClickThrough(false);
                unlockedAny = true;
            }
        }

        if (unlockedAny)
        {
            _trayService?.ShowBalloon("Pebble Notes", "All ghost click-through notes are now unlocked.");
        }
    }

    private void ShowAllNotes()
    {
        if (_windows.Count == 0)
        {
            CreateNewNote(null);
            return;
        }

        foreach (var win in _windows)
        {
            win.BringTemporarilyToFront();
        }
    }

    private void SaveAll()
    {
        _workspace.Notes = _windows.Select(w => w.NoteData).ToList();
        NoteStore.SaveWorkspace(_workspace);
    }

    private void ExitApp()
    {
        AppLogger.Info("Exiting PebbleNotes.");
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SaveAll();
        _ipcCts?.Cancel();
        _showEvent?.Dispose();
        foreach (var win in _windows.ToList())
        {
            win.Close();
        }
        _windows.Clear();
        _trayService?.Dispose();
        _singleInstanceMutex?.ReleaseMutex();
        _singleInstanceMutex?.Dispose();
        Shutdown();
    }
}
