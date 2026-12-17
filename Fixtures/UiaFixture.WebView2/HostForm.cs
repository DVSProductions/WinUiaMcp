using System;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace UiaFixture
{
    /// <summary>
    /// A window of the app: a WinForms form filled by one WebView2 control that loads a page from web/
    /// (served under https://uiafixture.example/). The page asks the host for what a page cannot do by
    /// itself (write the log, open another window, show a system dialog) through postMessage; the host
    /// answers through PostWebMessageAsJson.
    /// </summary>
    internal sealed class HostForm : Form
    {
        private const string Host = "uiafixture.example";
        private static Task<CoreWebView2Environment>? _environment;

        private readonly WebView2 _web;
        private readonly string _page;
        private readonly string _query;
        private bool _ready;
        private bool _settingsOpen;

        /// <summary>The scenario's main window: logs "shown" once its page is ready.</summary>
        public bool IsMain;

        public HostForm(string title, string page, int width, int height, string? query = null, int location = 60, bool dialog = false)
        {
            Text = title;
            Name = Path.GetFileNameWithoutExtension(page) + "Window";
            _page = page;
            _query = Fixture.Options.Query() + (string.IsNullOrEmpty(query) ? "" : "&" + query);
            ClientSize = new Size(width, height);
            if (dialog)
            {
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MinimizeBox = false;
                MaximizeBox = false;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.CenterParent;
            }
            else
            {
                StartPosition = FormStartPosition.Manual;
                Location = new Point(location, location);
            }
            _web = new WebView2 { Name = "webView", Dock = DockStyle.Fill, DefaultBackgroundColor = SystemColors.Control };
            Controls.Add(_web);
        }

        // Dialogs and tool windows as well: a window that takes the foreground on a desktop in use gets the
        // person's keys.
        protected override bool ShowWithoutActivation => Fixture.Options.NoActivate;

        /// <summary>One browser environment per process, its user data under the build output (not the profile).</summary>
        private static Task<CoreWebView2Environment> Environment()
            => _environment ??= CoreWebView2Environment.CreateAsync(null, Path.Combine(AppContext.BaseDirectory, "WebView2Data"), new CoreWebView2EnvironmentOptions());

        protected override async void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            try
            {
                await _web.EnsureCoreWebView2Async(await Environment());
            }
            catch (Exception ex)
            {
                Fixture.Log("webview2-failed " + ex.GetType().Name + ": " + ex.Message.Replace('\n', ' '));
                return;
            }
            if (IsDisposed) return;
            var core = _web.CoreWebView2;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = false;
            core.SetVirtualHostNameToFolderMapping(Host, Path.Combine(AppContext.BaseDirectory, "web"), CoreWebView2HostResourceAccessKind.Allow);
            core.NewWindowRequested += (s, a) => a.Handled = true;
            core.WebMessageReceived += OnMessage;
            core.Navigate("https://" + Host + "/" + _page + "?" + _query);
        }

        /// <summary>Sends a message to the page (it arrives as a "message" event of chrome.webview).</summary>
        private void Post(object message)
        {
            if (IsDisposed || _web.CoreWebView2 is null) return;
            _web.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(message));
        }

        private static string Str(JsonElement m, string name)
            => m.TryGetProperty(name, out var v) ? v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : v.ToString() : "";

        /// <summary>
        /// What a page asks of its host. Every action that opens a window or blocks runs from the message loop
        /// (BeginInvoke), after the event handler has returned: WebView2 holds its events while a handler runs.
        /// </summary>
        private void OnMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            JsonElement m;
            try
            {
                using var doc = JsonDocument.Parse(e.WebMessageAsJson);
                m = doc.RootElement.Clone();
            }
            catch (JsonException) { return; }
            switch (Str(m, "t"))
            {
                case "log":
                    Fixture.Log(Str(m, "e"));
                    break;
                case "ready":
                    OnReady();
                    break;
                case "open-settings":
                    var how = Str(m, "how");
                    BeginInvoke(new Action(() => OpenSettings(how)));
                    break;
                case "close":
                    var result = Str(m, "result") == "OK" ? DialogResult.OK : DialogResult.Cancel;
                    BeginInvoke(new Action(() =>
                    {
                        if (Modal) DialogResult = result;
                        else Close();
                    }));
                    break;
                case "freeze":
                    // The page blocks its own main thread meanwhile (see settings.html).
                    BeginInvoke(new Action(() =>
                    {
                        Fixture.Log("freeze-start");
                        Thread.Sleep(15000);
                        Fixture.Log("freeze-end");
                    }));
                    break;
                case "message-box":
                    var text = Str(m, "text");
                    var title = Str(m, "title");
                    var yesNo = Str(m, "buttons") == "YesNo";
                    var id = Str(m, "id");
                    BeginInvoke(new Action(() =>
                    {
                        var r = MessageBox.Show(this, text, title, yesNo ? MessageBoxButtons.YesNo : MessageBoxButtons.OK, yesNo ? MessageBoxIcon.Question : MessageBoxIcon.Warning);
                        Post(new { t = "message-box-result", id, result = r.ToString() });
                    }));
                    break;
                case "color":
                    BeginInvoke(new Action(() =>
                    {
                        using var d = new ColorDialog { Color = Color.Red, FullOpen = true };
                        var r = d.ShowDialog(this) == DialogResult.OK ? ColorTranslator.ToHtml(d.Color) : "canceled";
                        Post(new { t = "color-result", result = r });
                    }));
                    break;
                case "font":
                    BeginInvoke(new Action(() =>
                    {
                        using var d = new FontDialog { Font = new Font("Segoe UI", 10f) };
                        var r = d.ShowDialog(this) == DialogResult.OK ? d.Font.Name + " " + d.Font.SizeInPoints.ToString(CultureInfo.InvariantCulture) : "canceled";
                        Post(new { t = "font-result", result = r });
                    }));
                    break;
                case "open-tool":
                    BeginInvoke(new Action(OpenToolWindow));
                    break;
                case "open-documents":
                    BeginInvoke(new Action(OpenDocuments));
                    break;
            }
        }

        private void OnReady()
        {
            if (_ready) return;
            _ready = true;
            if (!IsMain) return;
            Fixture.Log("shown " + Text);
            if (Fixture.Options.AutoOpenMs >= 0) After(Math.Max(1, Fixture.Options.AutoOpenMs), () => OpenSettings("auto"));
        }

        /// <summary>The Configuration dialog: a second host window, modal and owned (the owner is disabled
        /// meanwhile), its page config.html. Its own nested dialog ("New timer event") is in that page.</summary>
        private void OpenSettings(string how)
        {
            if (_settingsOpen || IsDisposed) return;
            _settingsOpen = true;
            try
            {
                using var d = new HostForm("Configuration", "config.html", 760, 560, dialog: true);
                Fixture.Log("settings-open " + how);
                var r = d.ShowDialog(this);
                Post(new { t = "status", text = "Settings closed: " + r });
                Fixture.Log("settings-closed " + r);
            }
            finally { _settingsOpen = false; }
        }

        private void OpenToolWindow()
        {
            var w = new HostForm("Tool window", "tool.html", 300, 120, location: 0) { ShowInTaskbar = false, Location = new Point(Left + 120, Top + 120) };
            w.FormClosed += (s, e) => Fixture.Log("tool window closed");
            w.Show(this);
            Fixture.Log("tool window open");
        }

        private void OpenDocuments()
        {
            var w = new HostForm("Documents", "documents.html", 600, 400, location: 0) { ShowInTaskbar = false, Location = new Point(Left + 80, Top + 80) };
            w.Show(this);
            Fixture.Log("mdi open");
        }

        /// <summary>Runs <paramref name="action"/> once after <paramref name="ms"/>, from the message loop.</summary>
        private static void After(int ms, Action action)
        {
            var t = new System.Windows.Forms.Timer { Interval = ms };
            t.Tick += (s, e) =>
            {
                t.Stop();
                t.Dispose();
                action();
            };
            t.Start();
        }
    }
}
