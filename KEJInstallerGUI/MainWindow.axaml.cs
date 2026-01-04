using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace KEJInstaller.Gui;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        AppendLine("Первым делом необходимо активировать Windows, затем выберите 'Установить Редисты', 'Установить из списка', по желанию можете поставить офис и/или Rectify11. \nЕсли не желаете использовать список, то установите браузер используя соотвествующую кнопку и по желанию Nilesoft Shell. \nДискорд убран из списков из-за того что его невозможно скачать без прокси/запрета в Росисе, так что теперь он выведен в отдельную кнопку.");

    }
    private async void PoshalkoClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine("Зря...");
        await RunProcessAsync("powershell",
            "-NoProfile -ExecutionPolicy Bypass -File \"C:\\KEJInstaller\\Prikol\\poshalko.ps1\"");
    }
    private async void RedistsClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine("Ставим редисты...");
        await InstallRedistsAsync();
        AppendLine("Готово.");
    }

    private async void DiscordClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine("Ставим Discord...");
        await RunWingetAsync("Discord.Discord");
    }

    private async void ActivateClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine("ОФИЦИАЛЬНО АКТИВИРУЕМ (Пиратство это плохо)...");
        await RunProcessAsync("powershell",
            "-NoProfile -Command \"irm https://get.activated.win | iex\"");
    }

    private void RebootClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine("Rebooting system...");
        Process.Start("shutdown", "/r /t 0");
    }

    private void ListClicked(object? sender, RoutedEventArgs e)
    {
        InstallListAsync();
    }

    private async void RectifyClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine("Ставим Rectify11...");
        await RunProcessAsync(@"C:\KEJInstaller\Rectify11\Rectify11Installer.exe", "", @"C:\KEJInstaller\Rectify11");
    }
    private async void ShellClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine("Ставим Nilesoft Shell...");
        await RunWingetAsync("Nilesoft.Shell");
        NilesoftConfig();
    }
    private async void BrowserClicked(object? sender, RoutedEventArgs e)
    {
        var choice = await ShowBrowserInstallDialogAsync();
        if (string.IsNullOrWhiteSpace(choice))
        {
            AppendLine("Установка браузера отменена.");
            return;
        }

        var packageId = GetPackageIdForBrowser(choice);
        if (packageId == null)
        {
            return;
        }

        AppendLine($"Ставим {choice}...");
        var exitCode = await RunWingetAsync(packageId);

        if (exitCode == 0)
            AppendLine("Готово");
        else
            AppendLine($"Ошибка: {exitCode}");
    }
    private async void OfficeClicked(object? sender, RoutedEventArgs e)
    {
        AppendLine("Ставим Microsoft Office...");
        await RunProcessAsync(@"C:\KEJInstaller\Office\Office Tool Plus.exe", @"/loadconfig C:\KEJInstaller\Office\Configuration.xml", @"C:\KEJInstaller\Office");
    }
    // Functions
    private Task<string?> ShowBrowserInstallDialogAsync()
    {
        var dlg = new Window
        {
            Title = "Выбор Браузера",
            Width = 520,
            Height = 320,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };

        var panel = new StackPanel
        {
            Margin = new Avalonia.Thickness(12),
            Spacing = 8
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Выберите какой браузер установить:",
            FontSize = 14
        });

        var browsers = new[]
        {
            "Google Chrome",
            "Microsoft Edge",
            "Mozilla Firefox",
            "Brave",
            "Vivaldi",
            "Opera",
            "Thorium Browser (AVX2)",
            "Waterfox",
            "Helium"
        };

        const int columns = 3;
        var grid = new Grid
        {
            Margin = new Avalonia.Thickness(0, 4, 0, 0)
        };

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

        var scroll = new ScrollViewer
        {
            Content = grid,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Height = 180
        };

        panel.Children.Add(scroll);

        dlg.Content = panel;

        return dlg.ShowDialog<string?>(this);
    }
    private static string? GetPackageIdForBrowser(string choice)
    {
        return choice switch
        {
            "Google Chrome" => "Google.Chrome",
            "Microsoft Edge" => "Microsoft.Edge",
            "Mozilla Firefox" => "Mozilla.Firefox",
            "Brave" => "Brave.Brave",
            "Vivaldi" => "Vivaldi.Vivaldi",
            "Opera" => "Opera.Opera",
            "Thorium Browser (AVX2)" => "Alex313031.Thorium.AVX2",
            "Waterfox" => "Waterfox.Waterfox",
            "Helium" => "ImputNet.Helium",
            _ => null
        };
    }

    private string GetFriendlyName(string file)
    {
        string jsonfile = File.ReadAllText(file);
        using JsonDocument doc = JsonDocument.Parse(jsonfile);
        JsonElement root = doc.RootElement;
        if (!root.TryGetProperty("FriendlyName", out _))
            return string.Empty;
        string? friendlyname = root.GetProperty("FriendlyName").GetString();
        return friendlyname ?? string.Empty;
    }
    private async void InstallListAsync()
    {
        const string ListsFolder = @"C:\\KEJInstaller\List";

        AppendLine($"Ищем JSON файлы в: {ListsFolder}");

        if (!Directory.Exists(ListsFolder))
        {
            AppendLine("Папка не найдена, KEJInstaller поврежден");
            return;
        }

        var files = Directory.GetFiles(ListsFolder, "*.json");

        if (files.Length == 0)
        {
            AppendLine("JSON Файлов не найдено, KEJInstaller поврежден");
            return;
        }

        AppendLine("Файлы найдены:");
        foreach (var f in files)
            AppendLine(" - " + Path.GetFileName(f));

        var dlg = new Window
        {
            Title = "Выберите список",
            Width = 520,
            Height = 320,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
            CanResize = false
        };

        var panel = new StackPanel
        {
            Margin = new Avalonia.Thickness(12),
            Spacing = 8
        };

        panel.Children.Add(new TextBlock
        {
            Text = "Выберите список для установки:",
            FontSize = 14
        });

        const int columns = 2;
        var grid = new Grid
        {
            Margin = new Avalonia.Thickness(0, 4, 0, 0)
        };

        for (int c = 0; c < columns; c++)
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));

        for (int i = 0; i < files.Length; i++)
        {
            int row = i / columns;
            int col = i % columns;

            if (grid.RowDefinitions.Count <= row)
                grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));

            var fileName = Path.GetFileName(files[i]);
            var friendlyname = GetFriendlyName(files[i]);

            var btn = new Button
            {
                Content = !string.IsNullOrWhiteSpace(friendlyname) ? friendlyname : fileName,
                Margin = new Avalonia.Thickness(6),
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch,
                Tag = files[i]
            };

            btn.Click += (_, __) => dlg.Close((string?)btn.Tag);

            Grid.SetRow(btn, row);
            Grid.SetColumn(btn, col);
            grid.Children.Add(btn);
        }

        var scroll = new ScrollViewer
        {
            Content = grid,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Height = 180
        };

        panel.Children.Add(scroll);

        var cancelBtn = new Button
        {
            Content = "Отмена",
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right,
            Width = 90,
            Margin = new Avalonia.Thickness(0, 8, 0, 0)
        };
        cancelBtn.Click += (_, __) => dlg.Close(null);
        panel.Children.Add(cancelBtn);

        dlg.Content = panel;

        string? selectedPath;
        try
        {
            selectedPath = await dlg.ShowDialog<string?>(this);
        }
        catch (Exception ex)
        {
            AppendLine("[ОШИБКА] Не удалось показать диалог: " + ex.Message);
            return;
        }

        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            AppendLine("Файл не был выбран.");
            return;
        }

        AppendLine($"Выбрано: {Path.GetFileName(selectedPath)}");
        AppendLine("Импортируем список...");

        string json;
        try
        {
            json = await File.ReadAllTextAsync(selectedPath, Encoding.UTF8);
        }
        catch (Exception ex)
        {
            AppendLine("[ОШИБКА] Не удалось прочитать файл: " + ex.Message);
            return;
        }

        InstallListFile? list;
        try
        {
            list = JsonSerializer.Deserialize<InstallListFile>(json, new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true
            });
        }
        catch (Exception ex)
        {
            AppendLine("[ОШИБКА] Парсинг JSONа не удался: " + ex.Message);
            return;
        }

        if (list != null && list.WingetPackages != null && list.WingetPackages.Length != 0)
        {
            AppendLine($"Найдено {list.WingetPackages.Length} пакетов winget. Начинаю установку...");

            foreach (var pkg in list.WingetPackages)
            {
                if (string.IsNullOrWhiteSpace(pkg))
                    continue;

                AppendLine($"→ {pkg}");
                var exitCode = await RunWingetAsync(pkg);

                if (exitCode == 0)
                    AppendLine("Готово.");
                else
                    AppendLine($"Ошибка {exitCode}");
            }
        }

        if (list != null && list.ChocoPackages != null && list.ChocoPackages.Length != 0)
        {
            AppendLine("Ставим Chocolatey...");
            await RunProcessAsync("powershell",
                "-NoProfile -Command \"Set-ExecutionPolicy Bypass -Scope Process -Force; [System.Net.ServicePointManager]::SecurityProtocol = [System.Net.ServicePointManager]::SecurityProtocol -bor 3072; iex ((New-Object System.Net.WebClient).DownloadString('https://community.chocolatey.org/install.ps1'))\"");

            AppendLine("Chocolatey установлен.");

            AppendLine($"Найдено {list.ChocoPackages.Length} пакетов Chocolatey. Начинаю установку...");

            foreach (var pkg in list.ChocoPackages)
            {
                if (string.IsNullOrWhiteSpace(pkg))
                    continue;

                AppendLine($"→ {pkg}");
                var exitCode = await RunProcessAsync("choco",
                    $"install {pkg} -y --no-progress");

                if (exitCode == 0)
                    AppendLine("Готово.");
                else
                    AppendLine($"ОШИБКА {exitCode}");
            }
        }

        if (list != null && list.PathAdditions != null && list.PathAdditions.Length != 0)
        {
            AppendLine($"Добавляю {list.PathAdditions.Length} папок в PATH...");
            foreach (var path in list.PathAdditions)
            {
                if (string.IsNullOrWhiteSpace(path))
                    continue;
                AppendLine($"→ {path}");
                var exitCode = await RunProcessAsync("powershell",
                    $"-NoProfile -Command \"[Environment]::SetEnvironmentVariable('Path', [Environment]::GetEnvironmentVariable('Path', 'Machine') + ';{path}', 'Machine')\"");
                if (exitCode == 0)
                    AppendLine("Готово.");
                else
                    AppendLine($"Ошибка {exitCode}");
            }
        }

        if (list != null && list.StartMenuShortcuts != null && list.StartMenuShortcuts.Length != 0)
        {
            AppendLine($"Создаю {list.StartMenuShortcuts.Length} Ярлыков в меню Пуск...");
            foreach (var shortcut in list.StartMenuShortcuts)
            {
                if (string.IsNullOrWhiteSpace(shortcut.AppName) ||
                    string.IsNullOrWhiteSpace(shortcut.ExePath) ||
                    string.IsNullOrWhiteSpace(shortcut.IconPath))
                    continue;
                AppendLine($"→ {shortcut.AppName}");
                var exitCode = await RunProcessAsync("powershell",
                    $"-NoProfile -Command \"$WshShell = New-Object -ComObject WScript.Shell; $Shortcut = $WshShell.CreateShortcut([Environment]::GetFolderPath('Programs') + '\\{shortcut.AppName}.lnk'); $Shortcut.TargetPath = '{shortcut.ExePath}'; $Shortcut.IconLocation = '{shortcut.IconPath}'; $Shortcut.Save()\"");
                if (exitCode == 0)
                    AppendLine("Готово");
                else
                    AppendLine($"Ошибка {exitCode}");
            }
        }
        NilesoftConfig();
        AppendLine("Список установлен.");
    }

    private async Task InstallRedistsAsync()
    {
        AppendLine("Ставлю редисты...");

        foreach (var pkg in RedistPackages)
        {
            AppendLine($"→ {pkg}");

            var exitCode = await RunWingetAsync(pkg);

            if (exitCode == 0)
                AppendLine("Готово.");
            else
                AppendLine($"Ошибка {exitCode}");
        }

        AppendLine("Установка редистов завершена");
    }

    private async Task<int> RunWingetAsync(string packageId)
    {
        return await RunProcessAsync(
            "winget",
            $"install --id {packageId} --exact --silent " +
            "--accept-source-agreements --accept-package-agreements"
        );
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
            {
                psi.WorkingDirectory = workingDirectory;
            }

            using var process = new Process { StartInfo = psi };

            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data != null)
                    Dispatcher.UIThread.Post(() => AppendLine(e.Data));
            };

            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data != null)
                    Dispatcher.UIThread.Post(() => AppendLine("[ERR] " + e.Data));
            };

            if (!process.Start())
            {
                AppendLine("[ОШИБКА] Не удалось запустить процесс");
                return -1;
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            await process.WaitForExitAsync();

            return process.ExitCode;
        }
        catch (Exception ex)
        {
            Dispatcher.UIThread.Post(() =>
                AppendLine("[ОШИБКА] " + ex.Message)
            );

            return -1;
        }
    }

    private void NilesoftConfig()
    {
        const string src = @"C:\KEJInstaller\Installer\modify.nss";
        const string destDir = @"C:\Program Files\Nilesoft Shell\imports";
        string dest = Path.Combine(destDir, Path.GetFileName(src));

        AppendLine($"Конфигурируем Nilesoft Shell: копирую {src} -> {dest}");

        try
        {
            if (!File.Exists(src))
            {
                AppendLine("[ОШИБКА] Файл-источник не найден: " + src);
                return;
            }

            if (!Directory.Exists(destDir))
            {
                AppendLine("Папка назначения не найдена, создаю: " + destDir);
                Directory.CreateDirectory(destDir);
            }

            File.Copy(src, dest, true);
            AppendLine("Файл успешно скопирован.");
        }
        catch (UnauthorizedAccessException)
        {
            AppendLine("[ОШИБКА] Отказ в доступе. Попробуйте запустить от имени администратора.");
        }
        catch (Exception ex)
        {
            AppendLine("[ОШИБКА] " + ex.Message);
        }
    }
    private void AppendLine(string text)
    {
        ConsoleBox.Text += text + Environment.NewLine;
        ConsoleBox.CaretIndex = ConsoleBox.Text.Length;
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
            "Microsoft.DotNet.Runtime.3_1",
            "Microsoft.DotNet.Runtime.5",
            "Microsoft.DotNet.Runtime.6",
            "Microsoft.DotNet.Runtime.7",
            "Microsoft.DotNet.Runtime.8",
            "Microsoft.DotNet.Runtime.9",
            "Microsoft.DotNet.DesktopRuntime.3_1",
            "Microsoft.DotNet.DesktopRuntime.5",
            "Microsoft.DotNet.DesktopRuntime.6",
            "Microsoft.DotNet.DesktopRuntime.7",
            "Microsoft.DotNet.DesktopRuntime.8",
            "Microsoft.DotNet.DesktopRuntime.9",
            "Microsoft.VCRedist.2005.x86",
            "Microsoft.VCRedist.2005.x64",
            "Microsoft.VCRedist.2008.x86",
            "Microsoft.VCRedist.2008.x64",
            "Microsoft.VCRedist.2010.x86",
            "Microsoft.VCRedist.2010.x64",
            "Microsoft.VCRedist.2012.x86",
            "Microsoft.VCRedist.2012.x64",
            "Microsoft.VCRedist.2013.x86",
            "Microsoft.VCRedist.2013.x64",
            "Microsoft.VCRedist.2015+.x86",
            "Microsoft.VCRedist.2015+.x64"
        ];

}
