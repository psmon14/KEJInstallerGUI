using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Globalization;

namespace KEJInstaller.Gui;

public static class Lang
{
    private static Dictionary<string, string> _strings = new();
    private static string _langFolder = "lang";

    public static void Load()
    {
        string cultureName = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        string filePath = Path.Combine(_langFolder, $"{cultureName}.json");

        if (!File.Exists(filePath))
            filePath = Path.Combine(_langFolder, "en.json");

        string json = File.ReadAllText(filePath);
        _strings = JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new();
    }

    public static string Get(string key)
    {
        return _strings.TryGetValue(key, out string? val) ? val : $"[{key}]";
    }

    public static string Get(string key, params object[] args)
    {
        string template = Get(key);
        return string.Format(template, args);
    }

    public static string AppName => Get("app_name");
    public static string TitleMain => Get("title_main");
    public static string ButtonActivate => Get("button_activate");
    public static string ButtonInstallDiscord => Get("button_install_discord");
    public static string ButtonInstallOffice => Get("button_install_office");
    public static string ButtonInstallRedists => Get("button_install_redists");
    public static string ButtonInstallFromList => Get("button_install_from_list");
    public static string ButtonInstallBrowser => Get("button_install_browser");
    public static string ButtonInstallNilesoft => Get("button_install_nilesoft");
    public static string ButtonInstallRectify11 => Get("button_install_rectify11");
    public static string ButtonReboot => Get("button_reboot");
}

public partial class MainWindow : Window
{
    public MainWindow()
    {
        Lang.Load();
        InitializeComponent();
        AppendLine(Lang.Get("welcome_message") + "\n");
    }

    private void AppendLine(string text)
    {
        ConsoleBox.Text += text + Environment.NewLine;
        ConsoleBox.CaretIndex = ConsoleBox.Text.Length;
    }

    private async Task ReadRawOutputAsync(StreamReader reader, bool isError)
    {
        var buffer = new char[256];
        var chunk = new StringBuilder();

        while (true)
        {
            int read = await reader.ReadAsync(buffer, 0, buffer.Length);
            if (read == 0) break;

            for (int i = 0; i < read; i++)
            {
                char c = buffer[i];
                chunk.Append(c);

                if (c == '\n' || c == '\r')
                {
                    string prefix = isError ? "[ERR] " : "";
                    string captured = prefix + chunk.ToString();
                    chunk.Clear();
                    Dispatcher.UIThread.Post(() => AppendLine(captured));
                }
            }
        }

        if (chunk.Length > 0)
        {
            string captured = (isError ? "[ERR] " : "") + chunk.ToString();
            Dispatcher.UIThread.Post(() => AppendLine(captured));
        }
    }

    private async Task<int> RunProcessAsync(string fileName, string arguments, string? workingDirectory = null)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };

            if (!string.IsNullOrWhiteSpace(workingDirectory))
                psi.WorkingDirectory = workingDirectory;

            using var process = new Process { StartInfo = psi };

            if (!process.Start())
            {
                AppendLine("[ERROR] Failed to start process");
                return -1;
            }

            var stdoutTask = ReadRawOutputAsync(process.StandardOutput, false);
            var stderrTask = ReadRawOutputAsync(process.StandardError, true);

            await process.WaitForExitAsync();
            await Task.WhenAll(stdoutTask, stderrTask);

            return process.ExitCode;
        }
        catch (Exception ex)
        {
            Dispatcher.UIThread.Post(() => AppendLine("[ERROR] " + ex.Message));
            return -1;
        }
    }

    private async Task<int> RunWingetAsync(string packageId)
    {
        return await RunProcessAsync(
            "winget",
            $"install --id {packageId} --exact --silent " +
            "--accept-source-agreements --accept-package-agreements"
        );
    }

    private async void PoshalkoClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("poshalko_message"));
        await RunProcessAsync("powershell",
            "-NoProfile -ExecutionPolicy Bypass -File \"C:\\KEJInstaller\\Prikol\\poshalko.ps1\"");
    }

    private async void RedistsClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("installing_redists"));
        await InstallRedistsAsync();
        AppendLine(Lang.Get("done"));
    }

    private async void DiscordClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("installing_discord"));
        await RunWingetAsync("Discord.Discord");
    }

    private async void ActivateClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("activating_windows"));
        await RunProcessAsync("powershell",
            "-NoProfile -Command \"irm https://get.activated.win | iex\"");
    }

    private void RebootClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("rebooting_system"));
        Process.Start("shutdown", "/r /t 0");
    }

    private void ListClicked(object? sender, RoutedEventArgs e)
    {
        InstallListAsync();
    }

    private async void RectifyClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("installing_rectify11"));
        await RunProcessAsync(@"C:\KEJInstaller\Rectify11\Rectify11Installer.exe", "", @"C:\KEJInstaller\Rectify11");
    }

    private async void ShellClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("installing_nilesoft_shell"));
        await RunWingetAsync("Nilesoft.Shell");
        NilesoftConfig();
    }

    private async void BrowserClicked(object? sender, RoutedEventArgs e)
    {
        var choice = await ShowBrowserInstallDialogAsync();
        if (string.IsNullOrWhiteSpace(choice))
        {
            AppendLine(Lang.Get("browser_install_cancelled"));
            return;
        }

        var packageId = GetPackageIdForBrowser(choice);
        if (packageId == null) return;

        AppendLine(Lang.Get("installing_browser", choice));
        var exitCode = await RunWingetAsync(packageId);

        if (exitCode == 0)
            AppendLine(Lang.Get("done"));
        else
            AppendLine(Lang.Get("error_code", exitCode));
    }

    private async void OfficeClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("installing_office"));
        await RunProcessAsync(@"C:\KEJInstaller\Office\Office Tool Plus.exe",
            @"/loadconfig C:\KEJInstaller\Office\Configuration.xml",
            @"C:\KEJInstaller\Office");
    }

    private Task<string?> ShowBrowserInstallDialogAsync()
    {
        var dlg = new Window
        {
            Title = Lang.Get("browser_selection_title"),
            Width = 520,
            Height = 320,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };

        var panel = new StackPanel { Margin = new Avalonia.Thickness(12), Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = Lang.Get("select_browser_text"), FontSize = 14 });

        var browsers = new[]
        {
            "Google Chrome", "Microsoft Edge", "Mozilla Firefox",
            "Brave", "Vivaldi", "Opera",
            "Thorium Browser (AVX2)", "Waterfox", "Helium"
        };

        const int columns = 3;
        var grid = new Grid { Margin = new Avalonia.Thickness(0, 4, 0, 0) };

        for (int c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        for (int i = 0; i < browsers.Length; i++)
        {
            int row = i / columns;
            int col = i % columns;

            if (grid.RowDefinitions.Count <= row)
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

            var btn = new Button
            {
                Content = browsers[i],
                Margin = new Avalonia.Thickness(6),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch
            };
            btn.Click += (_, __) => dlg.Close(btn.Content?.ToString());
            Grid.SetRow(btn, row);
            Grid.SetColumn(btn, col);
            grid.Children.Add(btn);
        }

        panel.Children.Add(new ScrollViewer
        {
            Content = grid,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Height = 180
        });

        dlg.Content = panel;
        return dlg.ShowDialog<string?>(this);
    }

    private static string? GetPackageIdForBrowser(string choice) => choice switch
    {
        "Google Chrome"          => "Google.Chrome",
        "Microsoft Edge"         => "Microsoft.Edge",
        "Mozilla Firefox"        => "Mozilla.Firefox",
        "Brave"                  => "Brave.Brave",
        "Vivaldi"                => "Vivaldi.Vivaldi",
        "Opera"                  => "Opera.Opera",
        "Thorium Browser (AVX2)" => "Alex313031.Thorium.AVX2",
        "Waterfox"               => "Waterfox.Waterfox",
        "Helium"                 => "ImputNet.Helium",
        _                        => null
    };

    private string GetFriendlyName(string file)
    {
        string jsonfile = File.ReadAllText(file);
        using JsonDocument doc = JsonDocument.Parse(jsonfile);
        JsonElement root = doc.RootElement;
        if (!root.TryGetProperty("FriendlyName", out _))
            return string.Empty;
        return root.GetProperty("FriendlyName").GetString() ?? string.Empty;
    }

    private async void InstallListAsync()
    {
        const string ListsFolder = @"C:\KEJInstaller\List";

        AppendLine(Lang.Get("searching_json_files", ListsFolder));

        if (!Directory.Exists(ListsFolder))
        {
            AppendLine(Lang.Get("folder_not_found"));
            return;
        }

        var files = Directory.GetFiles(ListsFolder, "*.json");

        if (files.Length == 0)
        {
            AppendLine(Lang.Get("no_json_files_found"));
            return;
        }

        AppendLine(Lang.Get("files_found"));
        foreach (var f in files)
            AppendLine(Lang.Get("file_list_item", Path.GetFileName(f)));

        var dlg = new Window
        {
            Title = Lang.Get("select_list_title"),
            Width = 520,
            Height = 320,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };

        var panel = new StackPanel { Margin = new Avalonia.Thickness(12), Spacing = 8 };
        panel.Children.Add(new TextBlock { Text = Lang.Get("select_list_text"), FontSize = 14 });

        const int columns = 2;
        var grid = new Grid { Margin = new Avalonia.Thickness(0, 4, 0, 0) };

        for (int c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        for (int i = 0; i < files.Length; i++)
        {
            int row = i / columns;
            int col = i % columns;

            if (grid.RowDefinitions.Count <= row)
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

            var friendlyname = GetFriendlyName(files[i]);
            var btn = new Button
            {
                Content = !string.IsNullOrWhiteSpace(friendlyname) ? friendlyname : Path.GetFileName(files[i]),
                Margin = new Avalonia.Thickness(6),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                Tag = files[i]
            };
            btn.Click += (_, __) => dlg.Close((string?)btn.Tag);
            Grid.SetRow(btn, row);
            Grid.SetColumn(btn, col);
            grid.Children.Add(btn);
        }

        panel.Children.Add(new ScrollViewer
        {
            Content = grid,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Height = 180
        });

        var cancelBtn = new Button
        {
            Content = Lang.Get("cancel"),
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Width = 90,
            Margin = new Avalonia.Thickness(0, 8, 0, 0)
        };
        cancelBtn.Click += (_, __) => dlg.Close(null);
        panel.Children.Add(cancelBtn);
        dlg.Content = panel;

        string? selectedPath;
        try { selectedPath = await dlg.ShowDialog<string?>(this); }
        catch (Exception ex) { AppendLine(Lang.Get("error_showing_dialog", ex.Message)); return; }

        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            AppendLine(Lang.Get("file_not_selected"));
            return;
        }

        AppendLine(Lang.Get("selected_file", Path.GetFileName(selectedPath)));
        AppendLine(Lang.Get("importing_list"));

        string json;
        try { json = await File.ReadAllTextAsync(selectedPath, Encoding.UTF8); }
        catch (Exception ex) { AppendLine(Lang.Get("error_reading_file", ex.Message)); return; }

        InstallListFile? list;
        try
        {
            list = JsonSerializer.Deserialize<InstallListFile>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        }
        catch (Exception ex) { AppendLine(Lang.Get("error_parsing_json", ex.Message)); return; }

        if (list?.WingetPackages is { Length: > 0 } winget)
        {
            AppendLine(Lang.Get("found_winget_packages", winget.Length));
            foreach (var pkg in winget)
            {
                if (string.IsNullOrWhiteSpace(pkg)) continue;
                AppendLine(Lang.Get("package_arrow", pkg));
                var code = await RunWingetAsync(pkg);
                AppendLine(code == 0 ? Lang.Get("done") : Lang.Get("error_exit_code", code));
            }
        }

        if (list?.ChocoPackages is { Length: > 0 } choco)
        {
            AppendLine(Lang.Get("installing_chocolatey"));
            await RunProcessAsync("powershell",
                "-NoProfile -Command \"Set-ExecutionPolicy Bypass -Scope Process -Force; " +
                "[System.Net.ServicePointManager]::SecurityProtocol = " +
                "[System.Net.ServicePointManager]::SecurityProtocol -bor 3072; " +
                "iex ((New-Object System.Net.WebClient).DownloadString('https://community.chocolatey.org/install.ps1'))\"");
            AppendLine(Lang.Get("chocolatey_installed"));
            AppendLine(Lang.Get("found_choco_packages", choco.Length));
            foreach (var pkg in choco)
            {
                if (string.IsNullOrWhiteSpace(pkg)) continue;
                AppendLine(Lang.Get("package_arrow", pkg));
                var code = await RunProcessAsync("C:\\ProgramData\\chocolatey\\choco.exe", $"install {pkg} -y --no-progress");
                AppendLine(code == 0 ? Lang.Get("done") : Lang.Get("error_exit_code", code));
            }
        }

        if (list?.PathAdditions is { Length: > 0 } paths)
        {
            AppendLine(Lang.Get("adding_paths", paths.Length));
            foreach (var path in paths)
            {
                if (string.IsNullOrWhiteSpace(path)) continue;
                AppendLine(Lang.Get("package_arrow", path));
                var code = await RunProcessAsync("powershell",
                    $"-NoProfile -Command \"[Environment]::SetEnvironmentVariable('Path', " +
                    $"[Environment]::GetEnvironmentVariable('Path', 'Machine') + ';{path}', 'Machine')\"");
                AppendLine(code == 0 ? Lang.Get("done") : Lang.Get("error_exit_code", code));
            }
        }

        if (list?.StartMenuShortcuts is { Length: > 0 } shortcuts)
        {
            AppendLine(Lang.Get("creating_shortcuts", shortcuts.Length));
            foreach (var shortcut in shortcuts)
            {
                if (string.IsNullOrWhiteSpace(shortcut.AppName) ||
                    string.IsNullOrWhiteSpace(shortcut.ExePath) ||
                    string.IsNullOrWhiteSpace(shortcut.IconPath)) continue;
                AppendLine(Lang.Get("package_arrow", shortcut.AppName));
                var code = await RunProcessAsync("powershell",
                    $"-NoProfile -Command \"$WshShell = New-Object -ComObject WScript.Shell; " +
                    $"$Shortcut = $WshShell.CreateShortcut([Environment]::GetFolderPath('Programs') + " +
                    $"'\\{shortcut.AppName}.lnk'); $Shortcut.TargetPath = '{shortcut.ExePath}'; " +
                    $"$Shortcut.IconLocation = '{shortcut.IconPath}'; $Shortcut.Save()\"");
                AppendLine(code == 0 ? Lang.Get("done") : Lang.Get("error_exit_code", code));
            }
        }

        NilesoftConfig();
        AppendLine(Lang.Get("list_installed"));
    }

    private async Task InstallRedistsAsync()
    {
        AppendLine(Lang.Get("installing_redists_alt"));
        foreach (var pkg in RedistPackages)
        {
            AppendLine(Lang.Get("package_arrow", pkg));
            var code = await RunWingetAsync(pkg);
            AppendLine(code == 0 ? Lang.Get("done") : Lang.Get("error_exit_code", code));
        }
        AppendLine(Lang.Get("redists_installation_complete"));
    }

    private void NilesoftConfig()
    {
        const string src = @"C:\KEJInstaller\Installer\modify.nss";
        const string destDir = @"C:\Program Files\Nilesoft Shell\imports";
        string dest = Path.Combine(destDir, Path.GetFileName(src));

        AppendLine(Lang.Get("configuring_nilesoft", src, dest));

        try
        {
            if (!File.Exists(src))
            {
                AppendLine(Lang.Get("error_source_file_not_found", src));
                return;
            }
            if (!Directory.Exists(destDir))
            {
                AppendLine(Lang.Get("destination_folder_not_found", destDir));
                Directory.CreateDirectory(destDir);
            }
            File.Copy(src, dest, true);
            AppendLine(Lang.Get("file_copied_successfully"));
        }
        catch (UnauthorizedAccessException)
        {
            AppendLine(Lang.Get("error_access_denied"));
        }
        catch (Exception ex)
        {
            AppendLine(Lang.Get("error_generic", ex.Message));
        }
    }

    public sealed class StartMenuShortcut
    {
        public string AppName { get; set; } = string.Empty;
        public string ExePath { get; set; } = string.Empty;
        public string IconPath { get; set; } = string.Empty;
    }

    private class InstallListFile
    {
        public string[]? WingetPackages { get; set; }
        public string[]? ChocoPackages { get; set; }
        public string[]? PathAdditions { get; set; }
        public StartMenuShortcut[] StartMenuShortcuts { get; set; } = Array.Empty<StartMenuShortcut>();
    }

    private static readonly string[] RedistPackages =
    [
        "Microsoft.DotNet.Runtime.3_1",   "Microsoft.DotNet.Runtime.5",
        "Microsoft.DotNet.Runtime.6",     "Microsoft.DotNet.Runtime.7",
        "Microsoft.DotNet.Runtime.8",     "Microsoft.DotNet.Runtime.9",
        "Microsoft.DotNet.DesktopRuntime.3_1", "Microsoft.DotNet.DesktopRuntime.5",
        "Microsoft.DotNet.DesktopRuntime.6",   "Microsoft.DotNet.DesktopRuntime.7",
        "Microsoft.DotNet.DesktopRuntime.8",   "Microsoft.DotNet.DesktopRuntime.9",
        "Microsoft.VCRedist.2005.x86",    "Microsoft.VCRedist.2005.x64",
        "Microsoft.VCRedist.2008.x86",    "Microsoft.VCRedist.2008.x64",
        "Microsoft.VCRedist.2010.x86",    "Microsoft.VCRedist.2010.x64",
        "Microsoft.VCRedist.2012.x86",    "Microsoft.VCRedist.2012.x64",
        "Microsoft.VCRedist.2013.x86",    "Microsoft.VCRedist.2013.x64",
        "Microsoft.VCRedist.2015+.x86",   "Microsoft.VCRedist.2015+.x64"
    ];
}