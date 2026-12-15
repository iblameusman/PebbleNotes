using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using PebbleNotes.Models;

namespace PebbleNotes.Services;

public static class NoteStore
{
    private static readonly string DataDir = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "PebbleNotes");

    private static readonly string DataFile = Path.Combine(DataDir, "notes.json");

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static readonly object SaveLock = new();

    public static NotesWorkspace LoadWorkspace()
    {
        try
        {
            if (File.Exists(DataFile))
            {
                var json = File.ReadAllText(DataFile);
                var workspace = JsonSerializer.Deserialize<NotesWorkspace>(json, JsonOptions);
                if (workspace?.Notes is { Count: > 0 })
                {
                    return workspace;
                }
            }
        }
        catch (Exception ex)
        {
            AppLogger.Error("Failed to load notes.json, falling back to defaults", ex);
        }

        var defaults = new NotesWorkspace
        {
            AutoArrangeOnStartup = true,
            StartupConfigured = false,
            Notes = CreateDefaultNotes()
        };
        SaveWorkspace(defaults);
        return defaults;
    }

    public static void SaveWorkspace(NotesWorkspace workspace)
    {
        lock (SaveLock)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                var json = JsonSerializer.Serialize(workspace, JsonOptions);
                var tempFile = DataFile + ".tmp";
                File.WriteAllText(tempFile, json);
                File.Move(tempFile, DataFile, overwrite: true);
            }
            catch (Exception ex)
            {
                AppLogger.Error("Failed to save notes.json", ex);
            }
        }
    }

    private static List<StickyNoteData> CreateDefaultNotes()
    {
        var workArea = System.Windows.SystemParameters.WorkArea;
        double startX = Math.Max(40, workArea.Right - 360);
        double startY = Math.Max(40, workArea.Top + 70);

        return new List<StickyNoteData>
        {
            new()
            {
                Title = "Today's Focus",
                ThemeKey = "lavender",
                Left = startX,
                Top = startY,
                Width = 315,
                Height = 370,
                PinMode = PinMode.Normal,
                IsPositionLocked = false,
                IsGhostMode = true,
                IsClickThrough = false,
                IdleOpacity = 0.72,
                Todos = new ObservableCollection<TodoItem>
                {
                    new() { Text = "Click 'Lock to Desktop' to glue this to wallpaper", IsDone = false, IsPriority = true },
                    new() { Text = "Tap the palette icon for 8 joyful colors", IsDone = false },
                    new() { Text = "Start a task with ! for priority highlight", IsDone = false },
                    new() { Text = "Check off all tasks for a surprise!", IsDone = false },
                    new() { Text = "Launch Pebble Notes on Windows", IsDone = true }
                }
            }
        };
    }
}
