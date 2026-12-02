using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new LiteWindow());
    }
}

sealed class LiteWindow : Form
{
    readonly WebView2 web = new() { Dock = DockStyle.Fill };
    readonly ToolStripLabel memory = new("Iniciando...");
    readonly NotifyIcon tray = new() { Text = "Discord Lite" };
    readonly System.Windows.Forms.Timer timer = new() { Interval = 5000 };
    bool exiting;
    public LiteWindow()
    {
        Text = "Discord Lite V1 — não oficial"; Width = 1100; Height = 720;
        MinimumSize = new Size(480, 360);
        var dark = Color.FromArgb(32, 29, 46);
        BackColor = dark;
        var appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Icon = appIcon ?? SystemIcons.Application;
        tray.Icon = Icon;
        var iconImage = Icon.ToBitmap();
        var menu = new ContextMenuStrip();
        menu.Items.Add("Abrir", null, (_, _) => RestoreWindow());
        menu.Items.Add("Ocultar", null, (_, _) => Hide());
        menu.Items.Add("Recarregar", null, (_, _) => web.CoreWebView2?.Reload());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(memory);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Sair", null, (_, _) => ExitApp());
        tray.ContextMenuStrip = menu; tray.DoubleClick += (_, _) => RestoreWindow();
        tray.Visible = true;

        var bar = new ToolStrip
        {
            GripStyle = ToolStripGripStyle.Hidden,
            Dock = DockStyle.Top,
            BackColor = dark,
            ForeColor = Color.WhiteSmoke,
            RenderMode = ToolStripRenderMode.System
        };
        bar.Items.Add(new ToolStripLabel("Discord Lite", iconImage));
        var options = new ToolStripButton("Menu") { Alignment = ToolStripItemAlignment.Right };
        options.Click += (_, _) => menu.Show(bar, new Point(options.Bounds.Right, bar.Height), ToolStripDropDownDirection.BelowLeft);
        bar.Items.Add(options);
        Controls.Add(web);
        Controls.Add(bar);

        timer.Tick += (_, _) => UpdateMemory();
        Shown += async (_, _) => await StartWeb();
        FormClosing += (_, e) => { if (!exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); } };
        FormClosed += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            tray.Dispose();
            menu.Dispose();
            web.Dispose();
            bar.Dispose();
            iconImage.Dispose();
            appIcon?.Dispose();
        };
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
    void RestoreWindow() { Show(); WindowState = FormWindowState.Normal; Activate(); }
    void ExitApp() { exiting = true; Close(); }
}
