# CBR Editor (WinUI 3)

A Windows App SDK/WinUI 3 desktop editor for comic book archives.

## Features

- Open and preview `.cbz` and `.cbr` archives.
- Preview JPEG, PNG, BMP, GIF, TIFF, and WebP pages from imported projects or comic book archives.
- Import multiple images into the current project; use Open to load a `.cbz` or `.cbr` archive.
- Export projects as `.cbz` or `.cbr` archives.
- Create one `.cbz` archive per subfolder with batch export.
- Automatically fit images to the preview area and navigate pages with buttons or the mouse wheel; hold Ctrl while scrolling to zoom.
- Use a permanent side-by-side book spread with a realistic animated page turn; navigation advances two pages at a time.
- Save the selected light or dark theme.

## Build

Requires the .NET 8 SDK or later and a Windows 10/11 development machine.

```powershell
dotnet restore
dotnet build
dotnet run
```

## Publish

```powershell
.\scripts\publish.ps1
```

The publish script creates an unpackaged, self-contained WinUI 3 build under `publish\win-x64`.

## CBR export

CBR files are written by WinRAR's `rar.exe`. Install WinRAR or add `rar.exe` to `PATH`; CBR reading does not require WinRAR.
