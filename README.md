<p align="center">
  <img src="Assets/PebbleNotes.png" alt="Pebble Notes Icon" width="96" />
</p>

<h1 align="center">Pebble Notes</h1>

<p align="center">
  <strong>Minimalist, joyful pastel desktop sticky todos for Windows 10 &amp; 11.</strong><br/>
  Pin your todos directly to your desktop wallpaper, auto-arrange into crisp squares, and stay focused with zero clutter.
</p>

---

## Features

- **Native Desktop Lock (`Lock to Desktop`)**: Glues notes directly onto your Windows desktop (`Progman` / `SHELLDLL_DefView` ownership) so they stay **behind your open apps** and **remain visible when you click Show Desktop or press `Win + D`**.
- **8 Joyful Pastel Themes**: Lavender Pop, Peach Sorbet, Mint Matcha, Lemon Zest, Berry Blush, Sky Soda, Coral Fizz, and Periwinkle.
- **Ghost Auto-Fade & Click-Through**: Smoothly hides toolbar chrome and softens opacity when idle; right-click the eye icon for full click-through pass-through mode.
- **Auto-Arrange Square Grid**: Automatically snaps your notes into a pixel-aligned 2-column square grid on startup, on monitor/resolution changes, or anytime with **`Ctrl + Alt + A`**.
- **All-Edge Resizable**: Smoothly resize any note from all four edges or the bottom-right corner — even while locked to your desktop.
- **Smart Minimalist Todos**:
  - Prefix any new task with `!` to add a priority accent indicator.
  - Inline title and task editing, animated top progress strip, and an **`All done!`** celebration badge when complete.
- **100% Local & Private**: Zero telemetry, zero network calls, zero accounts. All notes auto-save atomically to `%APPDATA%\PebbleNotes\notes.json`.
- **Lightweight Native WPF (.NET 10)**: Instant launch, low memory footprint, single-instance IPC, and system tray integration with optional Windows Startup.

---

## Keyboard Shortcuts

| Shortcut | Action |
| :--- | :--- |
| `Ctrl + Alt + N` | Create a new pastel todo note |
| `Ctrl + Alt + A` | Auto-arrange all notes into a square desktop grid |
| `Ctrl + Alt + L` | Unlock all click-through ghost notes |
| `!Task name` | Add a priority-highlighted todo inside a note |

---

## Build & Run

### Prerequisites
- Windows 10 or Windows 11
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)

### Development Build
```powershell
dotnet build -c Release
```

### Publish Standalone Single-File `.exe` (for distribution)
```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o ./publish
```

---

## Project Structure

```text
PebbleNotes/
├── Assets/                     # Multi-resolution .ico & PNG icon
├── Interop/
│   └── Win32Helper.cs          # Desktop owner attachment, click-through, hotkeys, startup registry
├── Models/
│   └── NoteModels.cs           # Note, TodoItem, and Workspace data models
├── Services/
│   ├── AppLogger.cs            # Rotating local diagnostic logger (2 MB cap)
│   ├── NoteStore.cs            # Atomic JSON persistence (%APPDATA%\PebbleNotes)
│   ├── PastelThemes.cs         # 8 curated pastel color palettes
│   └── TrayAndHotkeyService.cs # System tray menu & global hotkey message loop
├── Views/
│   ├── StickyNoteWindow.xaml   # Frameless pastel card UI & edge resize handles
│   └── StickyNoteWindow.xaml.cs
├── App.xaml / App.xaml.cs      # Single-instance IPC, auto-arrange grid, lifecycle
└── PebbleNotes.csproj
```

---

## License

MIT License — see [LICENSE](LICENSE) for details.
