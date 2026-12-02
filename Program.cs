using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class Program
{
    const string InstanceName = @"Local\DiscordLite.V1";

    [STAThread]
    static void Main()
    {
        using var reopen = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceName + ".Reopen");
        using var instance = new Mutex(false, InstanceName);
        bool ownsInstance;
        try
        {
            ownsInstance = instance.WaitOne(0);
        }
        catch (AbandonedMutexException)
        {
            ownsInstance = true;
        }

        if (!ownsInstance)
        {
            reopen.Set();
            return;
        }

        try
        {
            RunWindow(reopen);
        }
        finally
        {
            instance.ReleaseMutex();
        }
    }

    static void RunWindow(EventWaitHandle reopen)
    {
        ApplicationConfiguration.Initialize();
        using var window = new LiteWindow();
        RegisteredWaitHandle? registration = null;
        window.Shown += (_, _) =>
        {
            registration = ThreadPool.RegisterWaitForSingleObject(
                reopen, (_, _) => window.RequestRestore(), null, Timeout.Infinite, false);
        };
        try
        {
            Application.Run(window);
        }
        finally
        {
            registration?.Unregister(null);
        }
    }
}

sealed class LiteWindow : Form
{
    const int UseImmersiveDarkMode = 20;
    const int CaptionColor = 35;
    const int CaptionTextColor = 36;
    static readonly Color WindowColor = Color.FromArgb(32, 29, 46);

    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    readonly ToolStripLabel memory = new("Iniciando...");
    readonly NotifyIcon tray = new() { Text = "Discord Lite" };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 5000 };
    public LiteWindow()
    {
        Text = "Discord Lite V1 — não oficial"; Width = 1100; Height = 720;
        MinimumSize = new Size(480, 360);
        BackColor = WindowColor;
        var appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Icon = appIcon ?? SystemIcons.Application;
        tray.Icon = Icon;
        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir", null, (_, _) => RestoreWindow());
        menu.Items.Add("Ocultar", null, (_, _) => Hide());
        menu.Items.Add("Recarregar", null, (_, _) => web.CoreWebView2?.Reload());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(memory);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => Close());
        tray.ContextMenuStrip = menu; tray.DoubleClick += (_, _) => RestoreWindow();
        tray.Visible = true;

        Controls.Add(web);

        timer.Tick += (_, _) => UpdateMemory();
        Shown += async (_, _) => await StartWeb();
        FormClosed += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            tray.Dispose();
            menu.Dispose();
            web.Dispose();
            appIcon?.Dispose();
        };
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!e.Cancel)
            tray.Visible = false;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
        {
            int enabled = 1;
            DwmSetWindowAttribute(Handle, UseImmersiveDarkMode, ref enabled, sizeof(int));
        }
        if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000) && !SystemInformation.HighContrast)
        {
            int background = ColorTranslator.ToWin32(WindowColor);
            int foreground = ColorTranslator.ToWin32(Color.WhiteSmoke);
            DwmSetWindowAttribute(Handle, CaptionColor, ref background, sizeof(int));
            DwmSetWindowAttribute(Handle, CaptionTextColor, ref foreground, sizeof(int));
        }
    }

    async Task StartWeb()
    {
        try {
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DiscordLite", "WebProfile");
            var env = await CoreWebView2Environment.CreateAsync(null, folder);
            await web.EnsureCoreWebView2Async(env);
            var core = web.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = true;
            core.NewWindowRequested += (_, e) => { e.Handled = true; OpenExternal(e.Uri); };
            core.NavigationStarting += (_, e) => {
                if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) || uri.Scheme != "https" || !(uri.Host == "discord.com" || uri.Host.EndsWith(".discord.com", StringComparison.OrdinalIgnoreCase))) { e.Cancel = true; OpenExternal(e.Uri); }
            };
            core.Navigate("https://discord.com/app"); timer.Start(); UpdateMemory();
        } catch (Exception ex) { MessageBox.Show("Não foi possível iniciar o WebView2. Verifique o runtime do Edge.\n" + ex.Message); memory.Text = "Falha na inicialização"; }
    }
    static void OpenExternal(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme == "https")
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
    }
    void UpdateMemory()
    {
        try {
            using var self = Process.GetCurrentProcess();
            long bytes = self.PrivateMemorySize64;
            var infos = web.CoreWebView2?.Environment.GetProcessInfos();
            if (infos != null) foreach (var info in infos) {
                try { using var p = Process.GetProcessById(info.ProcessId); bytes += p.PrivateMemorySize64; } catch { }
            }
            memory.Text = $"Memória privada: {bytes / 1048576.0:F0} MB";
        } catch { memory.Text = "Memória indisponível"; }
    }
    public void RequestRestore()
    {
        try
        {
            BeginInvoke(RestoreWindow);
        }
        catch (InvalidOperationException) when (!IsHandleCreated || IsDisposed)
        {
            // The window closed while a second launch was requesting activation.
        }
    }

    void RestoreWindow()
    {
        Show();
        if (WindowState == FormWindowState.Minimized)
            WindowState = FormWindowState.Normal;
        Activate();
    }
}
