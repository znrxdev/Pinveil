# Pinveil v0.1.0

> Your thoughts, one shortcut away.

Pinveil is an open-source Windows app for sticky notes and checklists. Press **Ctrl + Shift + N** from any app to open the floating board. Press the shortcut again, click **×**, or press **Esc** to tuck the board away. Pinveil stays available in the notification area.

![Pinveil board with pastel sticky notes and checklists on Windows](docs/images/board.jpg)

[Deletion confirmation](docs/images/confirmation.jpg)

## Features

- Multiline sticky notes and checklists with editable tasks, completion counts, and six pastel colors.
- Explicit saving. Hide and restore notes without losing pending edits during the session.
- A configurable global shortcut, three animation modes, and optional startup with Windows.
- Adjustable board background transparency and optional visual effects for saving and deleting notes.
- Local JSON storage with backup recovery. Data stays in `%LocalAppData%\Pinveil\`. Pinveil works offline.

## Install and run

1. [Build the Windows x64 portable ZIP](#build-the-portable-release) and extract it into a folder you can keep.
2. Run `Pinveil.exe` from the extracted folder. The distribution includes the .NET runtime.
3. To quit, choose **Exit Pinveil** from the notification-area menu. If any notes have pending edits, choose whether to save or discard them.

The target platforms are Windows 10 and Windows 11 x64. If you move the portable folder, toggle **Start with Windows** off and on from Settings to update the registered path.

In Settings, **Balanced** is the default animation mode. Choose **Instant** to show and hide the board immediately, or **Smooth** to let the Avalonia compositor animate the board at the pace available on your system. Changes apply as soon as you click **Apply**.

**Enable special animations** controls the save glow and the deletion effect in Balanced and Smooth. It is on by default. Instant remains immediate.

Use **Background transparency** to preview how much of the desktop shows through the board. The slider ranges from **0%** (opaque) to **100%** (clear) and defaults to **50%**. Notes and controls stay fully opaque when the board is open. Select **Apply** to save the setting. Cancel restores the saved value.

## Build from source

Install the .NET 10 SDK or a newer SDK that can target .NET 10. Open `Pinveil.sln` in a compatible version of Visual Studio or use PowerShell from the repository root.

```powershell
dotnet build Pinveil.sln -c Release
dotnet test Pinveil.sln -c Release
dotnet run --project src/Pinveil -c Release
```

Pinveil uses C# 14, .NET 10, Avalonia 11.3, XAML, MVVM, System.Text.Json, and the Win32 notification-area and hotkey APIs.

## Build the portable release

```powershell
pwsh -File ./scripts/Publish-Windows.ps1
```

The script builds a self-contained Release for Windows x64 and writes these files under the repository root.

- Executable and bundled dependencies in `artifacts/Pinveil-0.1.0-win-x64/`.
- ZIP at `artifacts/Pinveil-0.1.0-win-x64.zip`.

Use `-OutputDirectory artifacts/portable` to build into a separate folder while another portable copy is running.

After review, the ZIP is the asset to attach to the matching GitHub Release. To open the board from another app, first launch the ZIP's extracted copy and close other running Pinveil instances.

## Learn the code

- [Architecture](docs/ARCHITECTURE.md)
- [Code walkthrough and breakpoints](docs/LEARNING.md)

## License

Pinveil is licensed under the [MIT License](LICENSE). The GitHub icon is from [Primer Octicons](https://github.com/primer/octicons/blob/main/icons/mark-github-16.svg) and includes its [license notice](src/Pinveil/Assets/OCTICONS-LICENSE.txt).
