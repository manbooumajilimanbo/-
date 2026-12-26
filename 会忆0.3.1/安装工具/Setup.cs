using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms = System.Windows.Forms;

[assembly: AssemblyTitle("会忆0.3.1 安装程序")]
[assembly: AssemblyProduct("会忆0.3.1")]
[assembly: AssemblyVersion("0.3.1.0")]
[assembly: AssemblyFileVersion("0.3.1.0")]

internal sealed class Setup : Window {
    const string AppName = "会忆0.3.1";
    const string Exe = AppName + ".exe";
    static readonly string[] Files = {
        Exe, "Microsoft.Web.WebView2.Core.dll", "Microsoft.Web.WebView2.Wpf.dll",
        "WebView2Loader.dll", "LICENSE", "WebView2-LICENSE.txt",
        "WebView2-NOTICE.txt", "使用说明.txt"
    };

    static bool Exists(string path) { return File.Exists(path) || Directory.Exists(path); }

    // The destination is never reused, even for a second install of this version.
    static string NewTarget(string parent) {
        string path = Path.Combine(parent, AppName);
        for (int i = 2; Exists(path); i++) path = Path.Combine(parent, AppName + " (" + i + ")");
        return path;
    }

    static string SuggestedTarget() {
        string system = Path.GetPathRoot(Environment.SystemDirectory);
        foreach (var drive in DriveInfo.GetDrives().OrderBy(x => x.Name)) {
            try {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady &&
                    !String.Equals(drive.Name, system, StringComparison.OrdinalIgnoreCase) &&
                    drive.AvailableFreeSpace > 1024L * 1024 * 100) return NewTarget(drive.Name);
            } catch (IOException) { }
              catch (UnauthorizedAccessException) { }
        }
        return NewTarget(Path.Combine(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData), "Programs"));
    }

    static string Extract(string name) {
        name = name.Trim();
        if (name.Length < 4 || !Char.IsLetter(name[0]) || name[1] != ':' ||
            name[2] != '\\' || name.IndexOf(':', 2) >= 0)
            throw new IOException("请指定本机磁盘上的新文件夹，例如 D:\\会忆0.3.1。");
        var target = new DirectoryInfo(name);
        if (target.Parent == null || Exists(target.FullName))
            throw new IOException("所选位置已经存在。请换一个新文件夹，原有文件将保留。");
        var staging = Path.Combine(target.Parent.FullName, ".huiyi-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try {
            foreach (string file in Files) {
                using (var packed = Assembly.GetExecutingAssembly().GetManifestResourceStream("App." + file)) {
                    if (packed == null || packed.Length == 0) throw new IOException("安装包不完整，请重新下载。");
                    using (var output = new FileStream(Path.Combine(staging, file), FileMode.CreateNew, FileAccess.Write)) {
                        packed.CopyTo(output);
                        if (output.Length != packed.Length) throw new IOException("文件写入不完整。");
                    }
                }
            }
            Directory.Move(staging, target.FullName);
        } catch {
            // Clean up only these resources, never recursively delete the parent or destination.
            try {
                foreach (string file in Files) File.Delete(Path.Combine(staging, file));
                Directory.Delete(staging);
            } catch { }
            throw;
        }
        return target.FullName;
    }

    static string AddShortcut(string target) {
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (!Directory.Exists(desktop)) throw new IOException("未找到桌面。");
        string name = AppName;
        for (int i = 2; Exists(Path.Combine(desktop, name + ".lnk")); i++) name = AppName + " (" + i + ")";
        string final = Path.Combine(desktop, name + ".lnk");
        string stage = Path.Combine(target, Guid.NewGuid().ToString("N") + ".lnk");
        try {
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
            dynamic entry = shell.CreateShortcut(stage);
            entry.TargetPath = Path.Combine(target, Exe);
            entry.WorkingDirectory = target;
            entry.IconLocation = Path.Combine(target, Exe) + ",0";
            entry.Description = "会忆 0.3.1  ·  资料与创作工作室";
            entry.Save();
            File.Move(stage, final);
        } finally {
            if (File.Exists(stage)) File.Delete(stage);
        }
        return name;
    }

    readonly TextBox path = new TextBox { Padding = new Thickness(9, 7, 9, 7), FontSize = 14 };
    readonly CheckBox shortcut = new CheckBox { Content = "在桌面创建快捷方式", IsChecked = true,
        Margin = new Thickness(0, 18, 0, 0), VerticalContentAlignment = VerticalAlignment.Center };
    readonly Button start = new Button { Content = "开始安装", MinWidth = 112, Height = 39,
        Foreground = Brushes.White, Background = Brushes.Black, BorderThickness = new Thickness(0) };
    readonly Button select = new Button { Content = "浏览…", Width = 75, Margin = new Thickness(8, 0, 0, 0) };
    readonly TextBlock status = new TextBlock { Foreground = Brushes.DimGray, TextWrapping = TextWrapping.Wrap,
        Margin = new Thickness(0, 16, 0, 20), LineHeight = 22 };
    string installed;

    Setup() {
        Title = "安装 " + AppName;
        FontFamily = new FontFamily("Microsoft YaHei UI");
        FontSize = 14;
        Background = Brushes.White;
        Width = Math.Min(530, SystemParameters.WorkArea.Width);
        MaxHeight = SystemParameters.WorkArea.Height;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ResizeMode = ResizeMode.CanMinimize;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Brand.ico"))
            Icon = BitmapFrame.Create(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        var panel = new StackPanel { Margin = new Thickness(30, 25, 30, 27) };
        Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = panel };
        var title = new StackPanel { Orientation = Orientation.Horizontal };
        title.Children.Add(new Image { Source = Icon, Width = 40, Height = 40 });
        title.Children.Add(new TextBlock { Text = "会忆", FontSize = 27, FontWeight = FontWeights.Bold,
            Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        title.Children.Add(new TextBlock { Text = "0.3.1", Foreground = Brushes.DimGray, FontSize = 16,
            Margin = new Thickness(9, 0, 0, 3), VerticalAlignment = VerticalAlignment.Bottom });
        panel.Children.Add(title);
        panel.Children.Add(new TextBlock { Text = "整理对话、阅读文章、制作图文卡。", Foreground = Brushes.DimGray,
            Margin = new Thickness(0, 10, 0, 24) });
        panel.Children.Add(new TextBlock { Text = "安装位置", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 0, 0, 8) });
        var row = new DockPanel();
        DockPanel.SetDock(select, Dock.Right);
        row.Children.Add(select);
        row.Children.Add(path);
        path.Text = SuggestedTarget();
        panel.Children.Add(row);
        panel.Children.Add(shortcut);
        status.Text = "适用于 64 位 Windows 10 / 11。平台阅读需要 Edge WebView2。使用 AI 整理时请配置自己的 DeepSeek 密钥，服务商可能会收费。";
        panel.Children.Add(status);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        var cancel = new Button { Content = "取消", Width = 82, Height = 39, Background = Brushes.White,
            BorderBrush = Brushes.LightGray, Margin = new Thickness(0, 0, 12, 0) };
        buttons.Children.Add(cancel);
        buttons.Children.Add(start);
        panel.Children.Add(buttons);
        cancel.Click += (s, e) => Close();
        select.Click += (s, e) => {
            using (var dialog = new Forms.FolderBrowserDialog()) {
                dialog.Description = "选择存放位置。安装程序会在其中新建会忆文件夹。";
                if (dialog.ShowDialog() == Forms.DialogResult.OK) path.Text = NewTarget(dialog.SelectedPath);
            }
        };
        start.Click += (s, e) => {
            if (installed != null) {
                try {
                    Process.Start(new ProcessStartInfo(Path.Combine(installed, Exe)) {
                        UseShellExecute = false, WorkingDirectory = installed });
                    Close();
                } catch (Exception ex) { MessageBox.Show(this, "请从安装位置打开程序。\n" + ex.Message, Title); }
                return;
            }
            try {
                installed = Extract(path.Text);
            } catch (Exception ex) {
                status.Foreground = Brushes.Firebrick;
                status.Text = "未能安装。请选择可写的新文件夹。\n" + ex.Message;
                return;
            }
            path.Text = installed;
            path.IsReadOnly = true;
            select.IsEnabled = shortcut.IsEnabled = false;
            status.Foreground = Brushes.Black;
            status.Text = "安装完成。";
            if (shortcut.IsChecked == true) {
                try { status.Text += "已在桌面创建「" + AddShortcut(installed) + "」。"; }
                catch { status.Text += "未能创建桌面快捷方式，请在安装位置双击“" + Exe + "”。"; }
            }
            start.Content = "打开会忆";
            cancel.Content = "完成";
        };
    }

    [STAThread]
    public static int Main(string[] args) {
        if (args.Length == 2 && args[0] == "--extract") {
            try { Extract(args[1]); return 0; }
            catch { return 1; }
        }
        if (args.Length != 0) return 2;
        try { return new Application().Run(new Setup()); }
        catch (Exception ex) {
            MessageBox.Show("无法启动安装程序。\n" + ex.Message, AppName);
            return 1;
        }
    }
}
