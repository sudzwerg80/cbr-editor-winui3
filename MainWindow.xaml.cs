using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.Win32;
using SharpCompress.Archives;
using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Reflection;
using Windows.Storage.Pickers;
using Windows.System;
using Windows.UI.Core;
using WinRT.Interop;
using Color = Windows.UI.Color;

namespace CbrEditor;

public sealed partial class MainWindow : Window
{
    private const string ThemeRegistryPath = @"Software\CbrEditor";
    private const string ThemeDarkValueName = "ThemeDark";
    private const string ThemeAccentValueName = "ThemeAccentHex";
    private const string ThemeDarknessValueName = "ThemeDarkness";
    private const int PreviewCacheCapacity = 4;
    private const int CopyBufferSize = 128 * 1024;

    private readonly List<string> _pages = [];
    private readonly Dictionary<string, BitmapImage> _previewCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Queue<string> _previewCacheOrder = new();
    private string? _workingFolder;
    private string? _projectName;
    private bool _workingFolderIsSourceFolder;
    private int _currentPageIndex = -1;
    private double _zoom = 1.0;
    private bool _isTwoPageMode;
    private Storyboard? _pageTurnAnimation;
    private bool _isDarkTheme;
    private string _accentHex = "#2E6DFF";
    private double _darknessIntensity = 0.88;
    private int _previewDecodePixelHeight;
    private nint _windowHandle;
    private string _versionTag = "Version dev";
    private string _infoText = "README.md not found in the application folder.";

    public MainWindow()
    {
        InitializeComponent();

        _windowHandle = WindowNative.GetWindowHandle(this);
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1180, 760));
        SetWindowIcon();
        AppWindow.Changed += AppWindow_Changed;

        LoadThemeSettingsFromRegistry();

        ApplyTheme(_isDarkTheme);
        SetVersionTag();
        LoadReadme();
    }

    private void SetWindowIcon()
    {
        var iconPath = Path.Combine(AppContext.BaseDirectory, "cbr.ico");
        if (File.Exists(iconPath))
        {
            AppWindow.SetIcon(iconPath);
        }
    }

    public void ProcessCommandLineArgs(string[] args)
    {
        if (args.Length == 0)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(async () =>
        {
            try
            {
                await OpenPathAsync(args[0]);
            }
            catch (Exception ex)
            {
                await ShowMessageAsync(ex.Message, "Error");
            }
        });
    }

    private void ThemeToggle_Click(object sender, RoutedEventArgs e)
    {
        ApplyTheme(!_isDarkTheme);
        SaveThemeSettingsToRegistry();
    }

    private void LoadThemeSettingsFromRegistry()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(ThemeRegistryPath, false);
            if (key is null)
            {
                return;
            }

            if (key.GetValue(ThemeDarkValueName) is int or string)
            {
                _isDarkTheme = Convert.ToInt32(key.GetValue(ThemeDarkValueName), CultureInfo.InvariantCulture) == 1;
            }

            if (key.GetValue(ThemeAccentValueName) is string accent && !string.IsNullOrWhiteSpace(accent))
            {
                _ = ParseHexColor(accent);
                _accentHex = accent;
            }

            if (key.GetValue(ThemeDarknessValueName) is string darknessRaw &&
                double.TryParse(darknessRaw, NumberStyles.Float, CultureInfo.InvariantCulture, out var darkness))
            {
                _darknessIntensity = Math.Clamp(darkness, 0.60, 1.00);
            }
        }
        catch
        {
            StatusText.Text = "Theme settings could not be loaded; defaults are in use.";
        }
    }

    private void SaveThemeSettingsToRegistry()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(ThemeRegistryPath, true);
            if (key is null)
            {
                return;
            }

            key.SetValue(ThemeDarkValueName, _isDarkTheme ? 1 : 0, RegistryValueKind.DWord);
            key.SetValue(ThemeAccentValueName, _accentHex, RegistryValueKind.String);
            key.SetValue(ThemeDarknessValueName, _darknessIntensity.ToString("0.00", CultureInfo.InvariantCulture), RegistryValueKind.String);
        }
        catch (Exception ex)
        {
            StatusText.Text = $"Theme settings could not be saved: {ex.Message}";
        }
    }

    private void ApplyTheme(bool isDark)
    {
        _isDarkTheme = isDark;
        var accent = ParseHexColor(_accentHex);
        var accentContrast = IsBrightColor(accent) ? ParseHexColor("#081018") : Colors.White;

        if (isDark)
        {
            var intensity = Math.Clamp((_darknessIntensity - 0.60) / 0.40, 0.0, 1.0);
            SetBrushResource("WindowBgBrush", BlendColor(ParseHexColor("#161616"), Colors.Black, intensity));
            SetBrushResource("SurfaceBrush", BlendColor(ParseHexColor("#222222"), ParseHexColor("#080808"), intensity));
            SetBrushResource("SurfaceBorderBrush", BlendColor(ParseHexColor("#3F3F3F"), ParseHexColor("#232323"), intensity));
            SetBrushResource("SoftSurfaceBrush", BlendColor(ParseHexColor("#2E2E2E"), ParseHexColor("#121212"), intensity));
            SetBrushResource("SoftSurfaceBorderBrush", BlendColor(ParseHexColor("#4A4A4A"), ParseHexColor("#2C2C2C"), intensity));
            SetBrushResource("PrimaryTextBrush", Colors.White);
            SetBrushResource("SecondaryTextBrush", ParseHexColor("#D5D5D5"));
            SetBrushResource("CanvasBgBrush", Colors.Black);
            SetBrushResource("AccentBrush", accent);
            SetBrushResource("AccentContrastBrush", accentContrast);
            SetBrushResource("SecondaryButtonBgBrush", BlendColor(ParseHexColor("#1A1A1A"), accent, 0.35));
            SetBrushResource("SecondaryButtonFgBrush", Colors.White);
            SetBrushResource("SecondaryButtonBorderBrush", BlendColor(accent, Colors.White, 0.18));
        }
        else
        {
            SetBrushResource("WindowBgBrush", ParseHexColor("#F3F7FF"));
            SetBrushResource("SurfaceBrush", Colors.White);
            SetBrushResource("SurfaceBorderBrush", ParseHexColor("#D8E3FF"));
            SetBrushResource("SoftSurfaceBrush", ParseHexColor("#F6F9FF"));
            SetBrushResource("SoftSurfaceBorderBrush", ParseHexColor("#DEE9FF"));
            SetBrushResource("PrimaryTextBrush", ParseHexColor("#1A2A4A"));
            SetBrushResource("SecondaryTextBrush", ParseHexColor("#5D7296"));
            SetBrushResource("CanvasBgBrush", Colors.White);
            SetBrushResource("AccentBrush", accent);
            SetBrushResource("AccentContrastBrush", Colors.White);
            SetBrushResource("SecondaryButtonBgBrush", ParseHexColor("#EAF1FF"));
            SetBrushResource("SecondaryButtonFgBrush", ParseHexColor("#1D3C75"));
            SetBrushResource("SecondaryButtonBorderBrush", ParseHexColor("#C8D9FF"));
        }

        ThemeToggleButton.Content = isDark ? "Light" : "Dark";
        RootGrid.RequestedTheme = isDark ? ElementTheme.Dark : ElementTheme.Light;
    }

    private void SetBrushResource(string key, Color color)
    {
        if (RootGrid.Resources.ContainsKey(key) && RootGrid.Resources[key] is SolidColorBrush brush)
        {
            brush.Color = color;
        }
        else
        {
            RootGrid.Resources[key] = new SolidColorBrush(color);
        }
    }

    private static Color ParseHexColor(string hex)
    {
        var value = hex.TrimStart('#');
        if (value.Length != 6)
        {
            throw new FormatException($"Invalid color '{hex}'.");
        }

        return Color.FromArgb(
            255,
            byte.Parse(value[..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(value[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
            byte.Parse(value[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
    }

    private static Color BlendColor(Color from, Color to, double amount)
    {
        amount = Math.Clamp(amount, 0.0, 1.0);
        return Color.FromArgb(
            (byte)Math.Round(from.A + (to.A - from.A) * amount),
            (byte)Math.Round(from.R + (to.R - from.R) * amount),
            (byte)Math.Round(from.G + (to.G - from.G) * amount),
            (byte)Math.Round(from.B + (to.B - from.B) * amount));
    }

    private static bool IsBrightColor(Color color) =>
        (0.299 * color.R) + (0.587 * color.G) + (0.114 * color.B) > 165;

    private void SetVersionTag()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        _versionTag = $"Version {informational?.Split('+')[0] ?? assembly.GetName().Version?.ToString(3) ?? "dev"}";
    }

    private void LoadReadme()
    {
        var readmePath = Path.Combine(AppContext.BaseDirectory, "README.md");
        _infoText = File.Exists(readmePath)
            ? File.ReadAllText(readmePath)
            : "README.md not found in the application folder.";
    }

    private async void InfoButton_Click(object sender, RoutedEventArgs e)
    {
        await ShowMessageAsync(_infoText, _versionTag);
    }

    private async void OpenButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = CreateOpenFilePicker();
        var file = await picker.PickSingleFileAsync();
        if (file is null)
        {
            return;
        }

        try
        {
            await OpenPathAsync(file.Path);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync(ex.Message, "Open Error");
        }
    }

    private async void ImportButton_Click(object sender, RoutedEventArgs e)
    {
        var picker = CreateImageImportPicker();
        var files = await picker.PickMultipleFilesAsync();
        if (files.Count == 0)
        {
            return;
        }

        try
        {
            await Task.Run(() =>
            {
                EnsureEditableWorkingFolder();
                var firstDirectory = Path.GetDirectoryName(files[0].Path);
                _projectName = string.IsNullOrWhiteSpace(firstDirectory) ? null : Path.GetFileName(firstDirectory);
                var nextIndex = GetNextPageIndex();

                foreach (var file in files)
                {
                    ImportImageIntoWorkingFolder(file.Path, nextIndex++);
                }
            });

            await LoadPagesAsync();
        }
        catch (Exception ex)
        {
            await ShowMessageAsync(ex.Message, "Import Error");
        }
    }

    private FileOpenPicker CreateImageImportPicker()
    {
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, _windowHandle);
        picker.SuggestedStartLocation = PickerLocationId.PicturesLibrary;
        foreach (var extension in new[] { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp" })
        {
            picker.FileTypeFilter.Add(extension);
        }

        return picker;
    }

    private FileOpenPicker CreateOpenFilePicker()
    {
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, _windowHandle);
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        foreach (var extension in new[] { ".cbz", ".cbr", ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff", ".webp" })
        {
            picker.FileTypeFilter.Add(extension);
        }

        return picker;
    }

    private async Task OpenPathAsync(string path)
    {
        if (Directory.Exists(path))
        {
            await LoadPagesFromFolderAsync(path);
            return;
        }

        if (!File.Exists(path))
        {
            await ShowMessageAsync($"File not found: {path}", "Open Error");
            return;
        }

        if (IsImagePath(path))
        {
            var folder = Path.GetDirectoryName(path);
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
            {
                await ShowMessageAsync("Could not determine the image folder.", "Open Error");
                return;
            }

            await LoadPagesFromFolderAsync(folder, path);

            return;
        }

        if (!IsArchivePath(path))
        {
            await ShowMessageAsync($"Unsupported file type: {path}", "Open Error");
            return;
        }

        _projectName = Path.GetFileNameWithoutExtension(path);
        await Task.Run(() => ExtractArchive(path));
        await LoadPagesAsync();
    }

    private void ExtractArchive(string path)
    {
        _workingFolder = Path.Combine(Path.GetTempPath(), "CbrEditor", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_workingFolder);
        _workingFolderIsSourceFolder = false;
        ImportArchiveIntoWorkingFolder(path);
    }

    private void ImportArchiveIntoWorkingFolder(string archivePath)
    {
        EnsureWorkingFolder();
        if (_workingFolder is null)
        {
            return;
        }

        using var stream = new FileStream(
            archivePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            CopyBufferSize,
            FileOptions.SequentialScan);
        using var archive = ArchiveFactory.OpenArchive(stream);
        var nextIndex = GetNextPageIndex();
        foreach (var entry in archive.Entries
                     .Where(entry => !entry.IsDirectory && entry.Key is not null && IsImagePath(entry.Key))
                     .OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase))
        {
            var index = nextIndex++;
            var entryPath = entry.Key!;
            var entryName = Path.GetFileName(entryPath);
            var name = string.IsNullOrWhiteSpace(entryName)
                ? $"page_{index:D6}{Path.GetExtension(entryPath)}"
                : entryName;
            var outputPath = Path.Combine(_workingFolder, $"{index:D6}_{name}");

            using var entryStream = entry.OpenEntryStream();
            using var output = new FileStream(
                outputPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                CopyBufferSize,
                FileOptions.SequentialScan);
            entryStream.CopyTo(output, CopyBufferSize);
        }
    }

    private void ImportImageIntoWorkingFolder(string source, int index)
    {
        EnsureWorkingFolder();
        if (_workingFolder is null)
        {
            return;
        }

        var destination = Path.Combine(_workingFolder, $"{index:D6}_{Path.GetFileName(source)}");
        File.Copy(source, destination, true);
    }

    private void EnsureWorkingFolder()
    {
        if (_workingFolder is not null)
        {
            return;
        }

        _workingFolder = Path.Combine(Path.GetTempPath(), "CbrEditor", Guid.NewGuid().ToString());
        Directory.CreateDirectory(_workingFolder);
        _workingFolderIsSourceFolder = false;
    }

    private void EnsureEditableWorkingFolder()
    {
        if (!_workingFolderIsSourceFolder)
        {
            EnsureWorkingFolder();
            return;
        }

        if (_workingFolder is null)
        {
            throw new InvalidOperationException("The source folder is no longer available.");
        }

        var sourcePages = _pages.ToArray();
        var editableFolder = Path.Combine(Path.GetTempPath(), "CbrEditor", Guid.NewGuid().ToString());
        Directory.CreateDirectory(editableFolder);
        try
        {
            for (var index = 0; index < sourcePages.Length; index++)
            {
                var destination = Path.Combine(editableFolder, $"{index + 1:D6}_{Path.GetFileName(sourcePages[index])}");
                File.Copy(sourcePages[index], destination);
            }
        }
        catch
        {
            Directory.Delete(editableFolder, recursive: true);
            throw;
        }

        _workingFolder = editableFolder;
        _workingFolderIsSourceFolder = false;
    }

    private int GetNextPageIndex()
    {
        if (_workingFolder is null || !Directory.Exists(_workingFolder))
        {
            return 1;
        }

        var maxPrefix = 0;
        var fileCount = 0;
        foreach (var path in Directory.EnumerateFiles(_workingFolder, "*.*", SearchOption.TopDirectoryOnly))
        {
            fileCount++;
            var name = Path.GetFileName(path);
            if (name.Length >= 7 &&
                name[6] == '_' &&
                int.TryParse(name.AsSpan(0, 6), NumberStyles.None, CultureInfo.InvariantCulture, out var prefix))
            {
                maxPrefix = Math.Max(maxPrefix, prefix);
            }
        }

        return maxPrefix > 0 ? maxPrefix + 1 : fileCount + 1;
    }

    private async Task LoadPagesFromFolderAsync(string folder, string? selectedPath = null)
    {
        var pages = await Task.Run(() => GetOrderedImageFiles(folder, includeSubfolders: true));
        _workingFolder = folder;
        _projectName = Path.GetFileName(folder.TrimEnd(Path.DirectorySeparatorChar));
        _workingFolderIsSourceFolder = true;
        SetPages(pages);

        if (selectedPath is not null)
        {
            var index = _pages.FindIndex(page => string.Equals(page, selectedPath, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                ShowPreviewByIndex(index);
            }
        }
    }

    private async Task LoadPagesAsync()
    {
        if (_workingFolder is null)
        {
            return;
        }

        var pages = await Task.Run(() =>
        {
            EnsurePrefixedFilenames();
            return GetOrderedImageFiles(_workingFolder, includeSubfolders: false);
        });
        SetPages(pages);
    }

    private void SetPages(List<string> pages)
    {
        ClearPreviewCache();
        _pages.Clear();
        _pages.AddRange(pages);
        if (_pages.Count > 0)
        {
            ShowPreviewByIndex(0);
        }
        else
        {
            _currentPageIndex = -1;
            PreviewImage.Source = null;
            PreviewNextImage.Source = null;
            StopPageTurn();
            StatusText.Text = "No supported images found";
        }
    }

    private static List<string> GetOrderedImageFiles(string folder, bool includeSubfolders)
    {
        try
        {
            var option = includeSubfolders ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly;
            return Directory.EnumerateFiles(folder, "*.*", option)
                .Where(IsImagePath)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    private void ShowPreviewByIndex(int index)
    {
        if (_pages.Count == 0)
        {
            _currentPageIndex = -1;
            PreviewImage.Source = null;
            PreviewNextImage.Source = null;
            StopPageTurn();
            return;
        }

        _currentPageIndex = Math.Clamp(index, 0, _pages.Count - 1);
        var path = _pages[_currentPageIndex];
        try
        {
            StopPageTurn();
            PreviewImage.Source = GetPreviewImage(path);
            var nextPath = _isTwoPageMode && _currentPageIndex + 1 < _pages.Count
                ? _pages[_currentPageIndex + 1]
                : null;
            PreviewNextImage.Source = nextPath is null ? null : GetPreviewImage(nextPath);
            StatusText.Text = nextPath is null
                ? $"Image {_currentPageIndex + 1}/{_pages.Count} - {Path.GetDirectoryName(path)}"
                : $"Images {_currentPageIndex + 1}-{_currentPageIndex + 2}/{_pages.Count} - {Path.GetDirectoryName(path)}";
            ScheduleFitToScreen();
        }
        catch (Exception ex)
        {
            PreviewImage.Source = null;
            PreviewNextImage.Source = null;
            StatusText.Text = $"Unable to display image: {ex.Message}";
        }
    }

    private BitmapImage GetPreviewImage(string path)
    {
        if (_previewCache.TryGetValue(path, out var cached))
        {
            return cached;
        }

        var decodePixelHeight = GetPreviewDecodePixelHeight();
        _previewDecodePixelHeight = decodePixelHeight;
        var image = new BitmapImage
        {
            DecodePixelHeight = Math.Max(1, decodePixelHeight),
            UriSource = new Uri(path)
        };
        _previewCache[path] = image;
        _previewCacheOrder.Enqueue(path);

        while (_previewCache.Count > PreviewCacheCapacity && _previewCacheOrder.TryDequeue(out var expiredPath))
        {
            _previewCache.Remove(expiredPath);
        }

        return image;
    }

    private void ClearPreviewCache()
    {
        _previewCache.Clear();
        _previewCacheOrder.Clear();
        _previewDecodePixelHeight = 0;
    }

    private int GetPreviewDecodePixelHeight()
    {
        var rasterizationScale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;
        return PreviewHost.ActualHeight > 0
            ? Math.Max(1, (int)Math.Ceiling(PreviewHost.ActualHeight * rasterizationScale))
            : 1080;
    }

    private void PrevButton_Click(object sender, RoutedEventArgs e) => NavigateByStep(-1);

    private void NextButton_Click(object sender, RoutedEventArgs e) => NavigateByStep(1);

    private void TwoPageToggle_Click(object sender, RoutedEventArgs e)
    {
        _isTwoPageMode = TwoPageToggle.IsChecked == true;
        StopPageTurn();
        SecondPageColumn.Width = _isTwoPageMode ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        PreviewImage.HorizontalAlignment = _isTwoPageMode ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        PreviewNextImage.HorizontalAlignment = HorizontalAlignment.Left;
        if (_currentPageIndex >= 0)
        {
            ShowPreviewByIndex(_currentPageIndex);
        }
    }

    private void ReprefixPagesByOrder(IReadOnlyList<string> orderedPages)
    {
        if (_workingFolder is null ||
            orderedPages.Any(path => !string.Equals(Path.GetDirectoryName(path), _workingFolder, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException("Pages can only be reordered when they are in the same folder.");
        }

        var pendingMoves = orderedPages.Select((path, index) =>
        {
            var name = Path.GetFileName(path);
            if (name.Length > 7 && name[6] == '_' &&
                int.TryParse(name[..6], NumberStyles.None, CultureInfo.InvariantCulture, out _))
            {
                name = name[7..];
            }

            var destination = Path.Combine(_workingFolder, $"{index + 1:D6}_{name}");
            var temporary = Path.Combine(_workingFolder, $".reorder-{Guid.NewGuid():N}");
            return (Source: path, Temporary: temporary, Destination: destination);
        }).ToList();

        var movedToTemporary = new List<(string Source, string Temporary, string Destination)>();
        try
        {
            foreach (var move in pendingMoves)
            {
                File.Move(move.Source, move.Temporary);
                movedToTemporary.Add(move);
            }
        }
        catch
        {
            foreach (var move in movedToTemporary.AsEnumerable().Reverse())
            {
                File.Move(move.Temporary, move.Source);
            }

            throw;
        }

        var movedToDestination = new List<(string Source, string Temporary, string Destination)>();
        try
        {
            foreach (var move in movedToTemporary)
            {
                File.Move(move.Temporary, move.Destination);
                movedToDestination.Add(move);
            }
        }
        catch
        {
            foreach (var move in movedToDestination.AsEnumerable().Reverse())
            {
                File.Move(move.Destination, move.Source);
            }

            foreach (var move in movedToTemporary.Except(movedToDestination).Reverse())
            {
                File.Move(move.Temporary, move.Source);
            }

            throw;
        }
    }

    private void NavigateByStep(int delta)
    {
        if (_pages.Count == 0)
        {
            return;
        }

        var current = Math.Max(0, _currentPageIndex);
        var next = Math.Clamp(current + delta, 0, _pages.Count - 1);
        if (next != _currentPageIndex)
        {
            var outgoing = _isTwoPageMode
                ? (delta > 0 ? PreviewNextImage.Source : PreviewImage.Source)
                : null;
            ShowPreviewByIndex(next);
            if (outgoing is not null)
            {
                BeginPageTurn(outgoing, delta > 0);
            }
        }
    }

    private void BeginPageTurn(ImageSource outgoing, bool forward)
    {
        var incoming = forward ? PreviewImage.Source : PreviewNextImage.Source;
        if (incoming is null)
        {
            return;
        }

        Grid.SetColumn(FlipOverlay, forward ? 1 : 0);
        FlipOverlayImage.Source = outgoing;
        FlipOverlay.HorizontalAlignment = forward ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        FlipProjection.CenterOfRotationX = forward ? 0 : 1;
        FlipProjection.RotationY = 0;
        FlipShade.Opacity = 0;
        FlipOverlay.Visibility = Visibility.Visible;
        StartPageTurnPhase(0, forward ? -88 : 88, 0, 0.42, EasingMode.EaseIn, () =>
        {
            Grid.SetColumn(FlipOverlay, forward ? 0 : 1);
            FlipOverlayImage.Source = incoming;
            FlipOverlay.HorizontalAlignment = forward ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            FlipProjection.CenterOfRotationX = forward ? 1 : 0;
            StartPageTurnPhase(forward ? 88 : -88, 0, 0.42, 0, EasingMode.EaseOut, StopPageTurn);
        });
    }

    private void StartPageTurnPhase(
        double rotationFrom,
        double rotationTo,
        double shadeFrom,
        double shadeTo,
        EasingMode easingMode,
        Action completed)
    {
        var rotationAnimation = new DoubleAnimation
        {
            From = rotationFrom,
            To = rotationTo,
            Duration = new Duration(TimeSpan.FromMilliseconds(190)),
            EasingFunction = new CubicEase { EasingMode = easingMode }
        };
        Storyboard.SetTarget(rotationAnimation, FlipProjection);
        Storyboard.SetTargetProperty(rotationAnimation, "RotationY");

        var shadeAnimation = new DoubleAnimation
        {
            From = shadeFrom,
            To = shadeTo,
            Duration = rotationAnimation.Duration,
            EasingFunction = new CubicEase { EasingMode = easingMode }
        };
        Storyboard.SetTarget(shadeAnimation, FlipShade);
        Storyboard.SetTargetProperty(shadeAnimation, "Opacity");

        var storyboard = new Storyboard();
        storyboard.Children.Add(rotationAnimation);
        storyboard.Children.Add(shadeAnimation);
        storyboard.Completed += (_, _) =>
        {
            if (_pageTurnAnimation == storyboard)
            {
                storyboard.Stop();
                _pageTurnAnimation = null;
                completed();
            }
        };
        _pageTurnAnimation = storyboard;
        storyboard.Begin();
    }

    private void StopPageTurn()
    {
        _pageTurnAnimation?.Stop();
        _pageTurnAnimation = null;
        FlipOverlay.Visibility = Visibility.Collapsed;
        FlipOverlayImage.Source = null;
        FlipProjection.RotationY = 0;
        FlipShade.Opacity = 0;
    }

    private void RootGrid_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var delta = e.GetCurrentPoint(RootGrid).Properties.MouseWheelDelta;
        var controlState = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
        if (controlState.HasFlag(CoreVirtualKeyStates.Down))
        {
            SetZoom(delta > 0 ? _zoom * 1.1 : _zoom / 1.1);
            e.Handled = true;
            return;
        }

        NavigateByStep(delta > 0 ? -1 : 1);
        e.Handled = true;
    }

    private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        EditorContentGrid.Height = e.NewSize.Height;
    }

    private void PreviewHost_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyPreviewSize();
        if (IsMaximizedOrFullScreen())
        {
            ScheduleFitToScreen();
        }

        if (PreviewImage.Source is not null &&
            _currentPageIndex >= 0 &&
            GetPreviewDecodePixelHeight() > _previewDecodePixelHeight * 1.1)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                ClearPreviewCache();
                ShowPreviewByIndex(_currentPageIndex);
            });
        }
    }

    private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args)
    {
        if (args.DidPresenterChange || args.DidSizeChange)
        {
            DispatcherQueue.TryEnqueue(SyncRootSizeToWindow);
            if (IsMaximizedOrFullScreen())
            {
                ScheduleFitToScreen();
            }
        }
    }

    private void SyncRootSizeToWindow()
    {
        var rasterizationScale = RootGrid.XamlRoot?.RasterizationScale ?? 1.0;
        var clientHeight = AppWindow.ClientSize.Height / rasterizationScale;
        if (clientHeight <= 0)
        {
            return;
        }

        RootGrid.Height = clientHeight;
        EditorContentGrid.Height = clientHeight;
    }

    private bool IsMaximizedOrFullScreen()
    {
        return AppWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen ||
               AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Maximized };
    }

    private void SetZoom(double zoom)
    {
        _zoom = Math.Clamp(zoom, 0.1, 4.0);
        ApplyZoom();
    }

    private void ApplyZoom()
    {
        ApplyPreviewSize();
        StatusText.Text = _zoom == 1.0 ? "Fit to screen" : $"Zoom: {_zoom * 100:F0}%";

    }

    private void ApplyPreviewSize()
    {
        PreviewLayout.Width = PreviewHost.ActualWidth * _zoom;
        PreviewLayout.Height = PreviewHost.ActualHeight * _zoom;
    }

    private void ScheduleFitToScreen()
    {
        if (PreviewImage.Source is not null)
        {
            DispatcherQueue.TryEnqueue(FitToScreen);
        }
    }

    private void FitToScreen()
    {
        if (PreviewImage.Source is not null)
        {
            SetZoom(1.0);
            PreviewScrollViewer.ChangeView(0, 0, null);
        }
    }

    private async void ExportButton_Click(object sender, RoutedEventArgs e)
    {
        if (_workingFolder is null)
        {
            await ShowMessageAsync("No project is loaded. Import or open an archive first.", "Export");
            return;
        }

        var path = await PickSaveArchivePathAsync(_projectName is null ? "comic.cbz" : $"{_projectName}.cbz");
        if (path is null)
        {
            return;
        }

        try
        {
            await ExportFolderToArchiveAsync(_workingFolder, path);
        }
        catch (Exception ex)
        {
            await ShowMessageAsync(ex.Message, "Export Error");
        }
    }

    private async Task<string?> PickSaveArchivePathAsync(string suggestedName)
    {
        var picker = new FileSavePicker();
        InitializeWithWindow.Initialize(picker, _windowHandle);
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        picker.SuggestedFileName = Path.GetFileNameWithoutExtension(suggestedName);
        picker.FileTypeChoices.Add("CBZ comic archive", [".cbz"]);
        picker.FileTypeChoices.Add("CBR comic archive", [".cbr"]);
        var file = await picker.PickSaveFileAsync();
        return file?.Path;
    }

    private async Task ExportFolderToArchiveAsync(string folder, string archivePath)
    {
        var extension = Path.GetExtension(archivePath).ToLowerInvariant();
        if (extension == ".cbz")
        {
            var files = FindImageFilesRecursively(folder);
            if (files.Count == 0)
            {
                await ShowMessageAsync("No image files were found in the selected folder.", "Export");
                return;
            }

            if (File.Exists(archivePath))
            {
                File.Delete(archivePath);
            }

            using var zip = ZipFile.Open(archivePath, ZipArchiveMode.Create);
            foreach (var file in files)
            {
                zip.CreateEntryFromFile(file, Path.GetFileName(file), CompressionLevel.Optimal);
            }

            await ShowMessageAsync("Exported .cbz successfully.", "Export");
            return;
        }

        if (extension == ".cbr")
        {
            var rar = FindRarExecutable();
            if (rar is null)
            {
                await ShowMessageAsync("Could not find rar.exe. Install WinRAR or add rar.exe to PATH to enable .cbr export.", "RAR Not Found");
                return;
            }

            var result = await RunRarAsync(rar, folder, archivePath);
            await ShowMessageAsync(
                result.ExitCode == 0
                    ? "Exported .cbr successfully."
                    : $"RAR failed (exit {result.ExitCode}):\n{result.StandardError}\n{result.StandardOutput}",
                result.ExitCode == 0 ? "Export" : "Export Error");
            return;
        }

        await ShowMessageAsync("Unsupported export format.", "Export Error");
    }

    private async void BatchExportButton_Click(object sender, RoutedEventArgs e)
    {
        var sourceRoot = await PickFolderAsync("Select folder containing subfolders to export");
        if (sourceRoot is null)
        {
            return;
        }

        var outputRoot = await PickFolderAsync("Select output folder for generated archives");
        if (outputRoot is null)
        {
            return;
        }

        var folders = Directory.GetDirectories(sourceRoot);
        if (folders.Length == 0)
        {
            await ShowMessageAsync("No subfolders were found to export.", "Batch Export");
            return;
        }

        StatusText.Text = "Batch export running...";
        var successes = 0;
        var failures = new List<string>();
        var progress = new Progress<(int Current, int Total, string Name)>(item =>
        {
            var percent = (int)Math.Round(item.Current * 100.0 / item.Total);
            StatusText.Text = $"Batch export {item.Current}/{item.Total} ({percent}%) - {item.Name}";
        });

        await Task.Run(() =>
        {
            for (var index = 0; index < folders.Length; index++)
            {
                var folder = folders[index];
                var name = Path.GetFileName(folder);
                ((IProgress<(int Current, int Total, string Name)>)progress).Report((index + 1, folders.Length, name));
                try
                {
                    var outputPath = Path.Combine(outputRoot, $"{name}.cbz");
                    var images = FindImageFilesRecursively(folder);
                    if (images.Count == 0)
                    {
                        lock (failures)
                        {
                            failures.Add(folder);
                        }
                        continue;
                    }

                    if (File.Exists(outputPath))
                    {
                        File.Delete(outputPath);
                    }

                    using var zip = ZipFile.Open(outputPath, ZipArchiveMode.Create);
                    foreach (var image in images)
                    {
                        zip.CreateEntryFromFile(image, Path.GetFileName(image), CompressionLevel.Optimal);
                    }

                    successes++;
                }
                catch
                {
                    lock (failures)
                    {
                        failures.Add(folder);
                    }
                }
            }
        });

        StatusText.Text = $"Batch export finished. Success: {successes}, Failed: {failures.Count}";
        if (failures.Count == 0)
        {
            await ShowMessageAsync($"Batch export finished. Success: {successes}, Failed: 0", "Batch Export");
            return;
        }

        var logPath = Path.Combine(outputRoot, "failed_folders.txt");
        try
        {
            await File.WriteAllLinesAsync(logPath, failures);
            await ShowMessageAsync($"Batch export finished. Success: {successes}, Failed: {failures.Count}.\nFailed folders were written to:\n{logPath}", "Batch Export");
        }
        catch (Exception ex)
        {
            await ShowMessageAsync($"Batch export finished with {failures.Count} failures, and the failure log could not be written: {ex.Message}", "Batch Export");
        }
    }

    private async Task<string?> PickFolderAsync(string description)
    {
        var picker = new FolderPicker();
        InitializeWithWindow.Initialize(picker, _windowHandle);
        picker.SuggestedStartLocation = PickerLocationId.DocumentsLibrary;
        picker.FileTypeFilter.Add("*");
        picker.CommitButtonText = description;
        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }

    private static List<string> FindImageFilesRecursively(string root)
    {
        try
        {
            return Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
                .Where(IsImagePath)
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch
        {
            return [];
        }
    }

    private static bool IsImagePath(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".gif" or ".tif" or ".tiff" or ".webp";

    private static bool IsArchivePath(string path) =>
        Path.GetExtension(path).ToLowerInvariant() is ".cbz" or ".cbr";

    private static string? FindRarExecutable()
    {
        var candidates = new[]
        {
            @"C:\Program Files\WinRAR\Rar.exe",
            @"C:\Program Files (x86)\WinRAR\Rar.exe"
        };

        var fromPath = Environment.GetEnvironmentVariable("PATH")?
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(folder => Path.Combine(folder, "rar.exe"))
            .FirstOrDefault(File.Exists);

        return fromPath ?? candidates.FirstOrDefault(File.Exists);
    }

    private static async Task<(int ExitCode, string StandardOutput, string StandardError)> RunRarAsync(
        string rar, string workingDirectory, string archivePath)
    {
        var start = new ProcessStartInfo
        {
            FileName = rar,
            Arguments = $"a -ep1 \"{archivePath}\" *",
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        using var process = Process.Start(start) ?? throw new InvalidOperationException("Failed to start rar.exe.");
        var outputTask = process.StandardOutput.ReadToEndAsync();
        var errorTask = process.StandardError.ReadToEndAsync();
        await process.WaitForExitAsync();
        return (process.ExitCode, await outputTask, await errorTask);
    }

    private void EnsurePrefixedFilenames()
    {
        if (_workingFolder is null)
        {
            return;
        }

        var files = Directory.EnumerateFiles(_workingFolder, "*.*", SearchOption.TopDirectoryOnly)
            .Where(IsImagePath)
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToList();
        var renames = files
            .Select((path, index) =>
            {
                var fileName = Path.GetFileName(path);
                var pageIndex = index + 1;
                if (fileName.Length > 7 &&
                    fileName[6] == '_' &&
                    int.TryParse(fileName.AsSpan(0, 6), NumberStyles.None, CultureInfo.InvariantCulture, out _))
                {
                    fileName = fileName[7..];
                }

                return (Source: path, Destination: Path.Combine(_workingFolder, $"{pageIndex:D6}_{fileName}"));
            })
            .Where(rename => rename.Source != rename.Destination)
            .ToList();
        if (renames.Count == 0)
        {
            return;
        }

        var temporary = renames
            .Select(rename => (Source: rename.Source, Temporary: $"{rename.Source}.rename-{Guid.NewGuid():N}", rename.Destination))
            .ToList();
        foreach (var rename in temporary)
        {
            File.Move(rename.Source, rename.Temporary);
        }

        foreach (var rename in temporary)
        {
            File.Move(rename.Temporary, rename.Destination);
        }
    }

    private async void ClearButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (_workingFolder is not null)
            {
                var tempRoot = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "CbrEditor"));
                var working = Path.GetFullPath(_workingFolder);
                if (working.StartsWith(tempRoot, StringComparison.OrdinalIgnoreCase) && Directory.Exists(working))
                {
                    Directory.Delete(working, true);
                }
            }
        }
        catch (Exception ex)
        {
            await ShowMessageAsync($"The workspace was reset, but temporary files could not be deleted: {ex.Message}", "Reset");
        }

        _workingFolder = null;
        _projectName = null;
        _workingFolderIsSourceFolder = false;
        _currentPageIndex = -1;
        ClearPreviewCache();
        _pages.Clear();
        PreviewImage.Source = null;
        PreviewNextImage.Source = null;
        StopPageTurn();
        SetZoom(1.0);
        StatusText.Text = "Reset complete";
    }

    private async Task ShowMessageAsync(string message, string title)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "OK",
            XamlRoot = Content.XamlRoot
        };
        await dialog.ShowAsync();
    }
}
