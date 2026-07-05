using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Controls.Primitives;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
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
    public static string ButtonInstallWindhawk => Get("button_install_windhawk");
    public static string ButtonReboot => Get("button_reboot");
    public static string ButtonInstallWSL => Get("button_install_wsl");
}

public partial class MainWindow : Window
{
    public MainWindow()
    {
        Lang.Load();
        InitializeComponent();
        Opened += async (_, __) => await ShowStartupMessageAsync();
    }

    private async Task ShowStartupMessageAsync()
    {
        try
        {
            MessageBox(IntPtr.Zero, Lang.Get("welcome_message"), Lang.AppName, 0);
        }
        catch
        {
            await Task.Yield();
        }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int MessageBox(IntPtr hWnd, string text, string caption, uint type);

    private void AppendLine(string text)
    {
        SetStatus(text);
    }

    private void SetStatus(string text)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var status = this.FindControl<TextBlock>("StatusText");
            if (status != null)
                status.Text = text;
        });
    }

    private static string EscapeForPowerShell(string command)
    {
        return command.Replace("`", "``").Replace("\"", "`\"");
    }

    private static string QuotePath(string path)
    {
        if (string.IsNullOrEmpty(path) || path.Contains(' ') || path.Contains('"'))
            return '"' + path.Replace("\"", "\\\"") + '"';
        return path;
    }

    private static string QuoteForPowerShellSingleQuotedString(string value)
    {
        return value.Replace("'", "''");
    }

    private bool LaunchInExternalTerminal(string fileName, string arguments, string? workingDirectory = null)
    {
        try
        {
            if (string.Equals(Path.GetFileNameWithoutExtension(fileName), "powershell", StringComparison.OrdinalIgnoreCase))
            {
                var psiPowershell = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = arguments,
                    UseShellExecute = true,
                };

                if (!string.IsNullOrWhiteSpace(workingDirectory))
                    psiPowershell.WorkingDirectory = workingDirectory;

                Process.Start(psiPowershell);
                return true;
            }

            var commandText = QuotePath(fileName);
            if (!string.IsNullOrWhiteSpace(arguments))
                commandText += " " + arguments;

            commandText = $"& {{ {commandText} }}";

            var psi = new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = $"-NoProfile -NoExit -Command \"{EscapeForPowerShell(commandText)}\"",
                UseShellExecute = true,
            };

            if (!string.IsNullOrWhiteSpace(workingDirectory))
                psi.WorkingDirectory = workingDirectory;

            Process.Start(psi);
            return true;
        }
        catch (Exception ex)
        {
            SetStatus($"Failed to launch terminal: {ex.Message}");
            return false;
        }
    }

    private Task<int> RunProcessAsync(string fileName, string arguments, string? workingDirectory = null)
    {
        try
        {
            SetStatus($"Launching: {fileName} {arguments}");

            if (LaunchInExternalTerminal(fileName, arguments, workingDirectory))
                return Task.FromResult(0);

            AppendLine("[ERROR] Failed to start process in external terminal");
            return Task.FromResult(-1);
        }
        catch (Exception ex)
        {
            SetStatus("[ERROR] " + ex.Message);
            return Task.FromResult(-1);
        }
    }

    private async Task<int> RunWingetAsync(string packageId)
    {
        string command = $"winget install --id {packageId} --exact --silent --accept-source-agreements --accept-package-agreements";
        return await RunProcessAsync("powershell",
            $"-NoProfile -NoExit -Command \"{EscapeForPowerShell(command)}\"");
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

    private async void ListClicked(object? sender, RoutedEventArgs e)
    {
        await InstallListAsync();
    }

    private async void WindhawkClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("installing_windhawk"));
        await RunWingetAsync("RamenSoftware.Windhawk");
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

    private async void WslClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine(Lang.Get("installing_wsl"));
        await RunProcessAsync("powershell",
            "-NoProfile -Command \"Start-Process -FilePath 'wsl' -ArgumentList '--install' -Verb RunAs\"");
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

    private async Task InstallListAsync()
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

        var listCommands = new List<string>();

        if (list?.WingetPackages is { Length: > 0 } winget)
        {
            var packageCommands = winget
                .Where(pkg => !string.IsNullOrWhiteSpace(pkg))
                .Select(pkg => $"winget install --id {pkg} --exact --silent --accept-source-agreements --accept-package-agreements")
                .ToArray();

            if (packageCommands.Length > 0)
            {
                AppendLine(Lang.Get("found_winget_packages", packageCommands.Length));
                listCommands.Add(string.Join("; ", packageCommands));
            }
        }

        if (list?.ChocoPackages is { Length: > 0 } choco)
        {
            var packages = choco.Where(pkg => !string.IsNullOrWhiteSpace(pkg)).ToArray();
            if (packages.Length > 0)
            {
                AppendLine(Lang.Get("installing_chocolatey"));
                listCommands.Add("Set-ExecutionPolicy Bypass -Scope Process -Force; " +
                    "[System.Net.ServicePointManager]::SecurityProtocol = " +
                    "[System.Net.ServicePointManager]::SecurityProtocol -bor 3072; " +
                    "iex ((New-Object System.Net.WebClient).DownloadString('https://community.chocolatey.org/install.ps1'))");
                AppendLine(Lang.Get("chocolatey_installed"));
                AppendLine(Lang.Get("found_choco_packages", packages.Length));
                listCommands.Add($"choco install {string.Join(" ", packages)} -y --no-progress");
            }
        }

        if (list?.PathAdditions is { Length: > 0 } paths)
        {
            var cleanedPaths = paths.Where(path => !string.IsNullOrWhiteSpace(path)).ToArray();
            if (cleanedPaths.Length > 0)
            {
                AppendLine(Lang.Get("adding_paths", cleanedPaths.Length));
                foreach (var path in cleanedPaths)
                    AppendLine(Lang.Get("package_arrow", path));

                listCommands.AddRange(cleanedPaths.Select(path =>
                    $"[Environment]::SetEnvironmentVariable('Path', [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';{QuoteForPowerShellSingleQuotedString(path)}', 'Machine')"));
            }
        }

        if (list?.StartMenuShortcuts is { Length: > 0 } shortcuts)
        {
            var validShortcuts = shortcuts
                .Where(shortcut => !string.IsNullOrWhiteSpace(shortcut.AppName) &&
                                   !string.IsNullOrWhiteSpace(shortcut.ExePath) &&
                                   !string.IsNullOrWhiteSpace(shortcut.IconPath))
                .ToArray();

            if (validShortcuts.Length > 0)
            {
                AppendLine(Lang.Get("creating_shortcuts", validShortcuts.Length));
                foreach (var shortcut in validShortcuts)
                    AppendLine(Lang.Get("package_arrow", shortcut.AppName));

                listCommands.AddRange(validShortcuts.Select(shortcut =>
                    "$WshShell = New-Object -ComObject WScript.Shell; " +
                    $"$Shortcut = $WshShell.CreateShortcut([Environment]::GetFolderPath('Programs') + '\\{QuoteForPowerShellSingleQuotedString(shortcut.AppName)}.lnk'); " +
                    $"$Shortcut.TargetPath = '{QuoteForPowerShellSingleQuotedString(shortcut.ExePath)}'; " +
                    $"$Shortcut.IconLocation = '{QuoteForPowerShellSingleQuotedString(shortcut.IconPath)}'; $Shortcut.Save()"));
            }
        }

        if (listCommands.Count > 0)
        {
            var script = string.Join("; ", listCommands);
            await RunProcessAsync("powershell",
                $"-NoProfile -NoExit -Command \"{EscapeForPowerShell(script)}\"");
        }

        NilesoftConfig();
        AppendLine(Lang.Get("list_installed"));
    }

    private async Task InstallRedistsAsync()
    {
        AppendLine(Lang.Get("installing_redists_alt"));

        var commands = RedistPackages
            .Select(pkg => $"winget install --id {pkg} --exact --silent --accept-source-agreements --accept-package-agreements")
            .ToArray();

        var fullCommand = string.Join("; ", commands);
        await RunProcessAsync("powershell",
            $"-NoProfile -NoExit -Command \"{EscapeForPowerShell(fullCommand)}\"");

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