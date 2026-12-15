using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace PebbleNotes.Models;

public enum PinMode
{
    Desktop = 0,     // Stays pinned to desktop wallpaper (behind normal windows)
    AlwaysOnTop = 1, // Floats above all other windows
    Normal = 2       // Standard window z-order
}

public class TodoItem : INotifyPropertyChanged
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _text = string.Empty;
    private bool _isDone;
    private bool _isPriority;
    private DateTime _createdAt = DateTime.Now;

    public string Id
    {
        get => _id;
        set => SetField(ref _id, value);
    }

    public string Text
    {
        get => _text;
        set => SetField(ref _text, value);
    }

    public bool IsDone
    {
        get => _isDone;
        set => SetField(ref _isDone, value);
    }

    public bool IsPriority
    {
        get => _isPriority;
        set => SetField(ref _isPriority, value);
    }

    public DateTime CreatedAt
    {
        get => _createdAt;
        set => SetField(ref _createdAt, value);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

public class StickyNoteData : INotifyPropertyChanged
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _title = "Today";
    private string _themeKey = "lavender";
    private double _left = 80;
    private double _top = 80;
    private double _width = 300;
    private double _height = 340;
    private PinMode _pinMode = PinMode.Desktop;
    private bool _isPositionLocked;
    private bool _isGhostMode = true;
    private bool _isClickThrough;
    private double _idleOpacity = 0.62;
    private ObservableCollection<TodoItem> _todos = new();

    public string Id
    {
        get => _id;
        set => SetField(ref _id, value);
    }

    public string Title
    {
        get => _title;
        set => SetField(ref _title, value);
    }

    public string ThemeKey
    {
        get => _themeKey;
        set => SetField(ref _themeKey, value);
    }

    public double Left
    {
        get => _left;
        set => SetField(ref _left, value);
    }

    public double Top
    {
        get => _top;
        set => SetField(ref _top, value);
    }

    public double Width
    {
        get => _width;
        set => SetField(ref _width, value);
    }

    public double Height
    {
        get => _height;
        set => SetField(ref _height, value);
    }

    public PinMode PinMode
    {
        get => _pinMode;
        set => SetField(ref _pinMode, value);
    }

    public bool IsPositionLocked
    {
        get => _isPositionLocked;
        set => SetField(ref _isPositionLocked, value);
    }

    public bool IsGhostMode
    {
        get => _isGhostMode;
        set => SetField(ref _isGhostMode, value);
    }

    public bool IsClickThrough
    {
        get => _isClickThrough;
        set => SetField(ref _isClickThrough, value);
    }

    public double IdleOpacity
    {
        get => _idleOpacity;
        set => SetField(ref _idleOpacity, Math.Clamp(value, 0.25, 1.0));
    }

    public ObservableCollection<TodoItem> Todos
    {
        get => _todos;
        set => SetField(ref _todos, value);
    }

    [JsonIgnore]
    public int CompletedCount => Todos.Count(t => t.IsDone);

    [JsonIgnore]
    public int TotalCount => Todos.Count;

    [JsonIgnore]
    public double ProgressRatio => TotalCount == 0 ? 0 : (double)CompletedCount / TotalCount;

    public void NotifyStatsChanged()
    {
        OnPropertyChanged(nameof(CompletedCount));
        OnPropertyChanged(nameof(TotalCount));
        OnPropertyChanged(nameof(ProgressRatio));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetField<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

public class NotesWorkspace
{
    public bool AutoArrangeOnStartup { get; set; } = true;
    public bool StartupConfigured { get; set; }
    public List<StickyNoteData> Notes { get; set; } = new();
}
