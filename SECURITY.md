# Security & Privacy Policy

## Local-First by Design
**Pebble Notes** is 100% offline and local-first:
- **Zero network requests**: No telemetry, analytics, crash uploads, or background cloud sync.
- **Local storage only**: Notes and preferences are stored exclusively in `%APPDATA%\PebbleNotes\notes.json` using atomic writes.
- **Minimal Windows integration**:
  - Uses standard Win32 `user32.dll` window positioning (`GWLP_HWNDPARENT`, `WS_EX_TOOLWINDOW`, `WS_EX_TRANSPARENT`, `RegisterHotKey`).
  - Optional Windows Startup entry is stored strictly in `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\PebbleNotes` (per-user, no administrator privileges required).

## Reporting a Vulnerability
If you discover a security issue, please open a private security advisory on GitHub or contact the maintainer directly rather than disclosing it publicly before a fix is available.
