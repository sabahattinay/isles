# Isles

A taskbar replacement for Windows, made of small floating islands at the edge of the screen.

Designed, specified and tested by me; code written with AI assistance (Claude Code, Codex).

## Screenshots

Quick notes, Midnight theme:

![Quick notes panel in the Midnight theme](docs/midnight-notes.png)

| Focus timer, Paper theme | Clipboard history, Orbit theme | System panel, Midnight theme |
|---|---|---|
| ![Focus timer in the Paper theme](docs/paper-focus.png) | ![Clipboard history in the Orbit theme](docs/orbit-clipboard.png) | ![System panel in the Midnight theme](docs/midnight-system.png) |

Screenshots use sample data.

## Features

- Open and pinned apps, with live window previews, on every monitor
- Pomodoro timer with breaks and statistics
- Quick notes, searchable clipboard history (off by default), a file shelf and saved window layouts
- Volume, Wi-Fi, Bluetooth, battery, calendar and tray icons
- Search across apps, notes and the shelf
- Midnight, Paper and Orbit themes, with adjustable edge, size, colour and transparency

## Build

You need 64-bit Windows with .NET Framework 4.x. There are no other dependencies.

```bat
build.cmd
```

The result goes to `surum-<version>`.

## Try it

From the `surum-<version>` folder:

| File | What it does |
|---|---|
| `Onizleme.cmd` | 30-second preview. Does not touch the Windows taskbar or saved settings. |
| `Canli-Deneme.cmd` | Hides the Windows taskbar for 30 seconds, then restores it. |
| `Baslat.cmd` | Normal start. |
| `Restore.cmd` | Closes Isles and brings back the taskbars it hid. |
| `Show-All-Taskbars.cmd` | Forces every Windows taskbar to show. |

While running, Isles hides the Windows taskbar. To exit, use the right-click menu or `Ctrl+Alt+T` (the default).

Settings, notes and logs are kept in a local `data` folder next to the program. Do not share that folder.

## Status

Early version. Physically unplugging and reconnecting a monitor, and long continuous use, have not been fully tested.

`test.cmd` builds and runs the automated tests.

## License

[MIT](LICENSE). The bundled fonts (Inter, Manrope, Plus Jakarta Sans) are under the SIL Open Font License; see `src/fonts`.
