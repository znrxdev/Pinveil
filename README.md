# Pinveil v0.1.1

> Your thoughts, one shortcut away.

Pinveil is an open-source Windows app for sticky notes and checklists. Press **Ctrl + Shift + N** from any app to open the floating board. Press the shortcut again, click **×**, or press **Esc** to tuck the board away. Pinveil stays available in the notification area.

![Pinveil board with pastel sticky notes and checklists on Windows](docs/images/board.jpg)

[Deletion confirmation](docs/images/confirmation.jpg)

## Features

- Multiline sticky notes and checklists with editable tasks, completion counts, and six pastel colors.
- Explicit saving. Hide and restore notes without losing pending edits during the session.
- A configurable global shortcut, three animation modes, and optional startup with Windows.
- Adjustable board background transparency and optional visual effects for saving and deleting notes.
- Local JSON storage with backup recovery. Pinveil works offline. The portable edition stores data in `%LocalAppData%\Pinveil\`; the MSIX edition uses its own package-local folder.

## Install and run

1. Download the Windows x64 portable ZIP from [GitHub Releases](https://github.com/znrxdev/Pinveil/releases) or [build it from source](#build-the-portable-release), then extract it into a folder you can keep.
2. Run `Pinveil.exe` from the extracted folder. The distribution includes the .NET runtime.
3. To quit, choose **Exit Pinveil** from the notification-area menu. If any notes have pending edits, choose whether to save or discard them.

The target platforms are Windows 10 (build 17763 or later) and Windows 11 x64, using Windows versions supported by .NET 10. Local validation was performed on Windows 11 x64. If you move the portable folder, toggle **Start with Windows** off and on from Settings to update the registered path. The MSIX edition uses Windows StartupTask and honors the Startup apps settings in Windows.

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

- Executable and bundled dependencies in `artifacts/Pinveil-0.1.1-win-x64/`.
- ZIP at `artifacts/Pinveil-0.1.1-win-x64.zip`.

Use `-OutputDirectory artifacts/portable` to build into a separate folder while another portable copy is running.

The ZIP is the asset for the matching GitHub Release. To open the board from another app, first launch the extracted executable and close other running Pinveil instances.

## Microsoft Store

The MSIX package uses the same application code and JSON format. Store submission is being prepared. See the [packaging and validation guide](docs/MICROSOFT-STORE.md) for package identity, startup behavior and data migration.

Read the [privacy policy](PRIVACY.md) and [changelog](CHANGELOG.md).

## Learn the code

- [Architecture](docs/ARCHITECTURE.md)
- [Code walkthrough and breakpoints](docs/LEARNING.md)
- [Performance and memory audit](docs/PERFORMANCE.md)

## License

Pinveil is licensed under the [MIT License](LICENSE). The GitHub icon is from [Primer Octicons](https://github.com/primer/octicons/blob/main/icons/mark-github-16.svg) and includes its [license notice](src/Pinveil/Assets/OCTICONS-LICENSE.txt).
