using Python.Runtime;
using ScintillaNET;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Trixie_final
{
    public partial class Form1 : Form
    {

        private int initialHeight;
        private int targetHeight;
        private bool isSlidingUp;

        private readonly System.Windows.Forms.Timer slideTimer = new System.Windows.Forms.Timer();
        private bool panelOpen = false;
        private const int PanelWidth = 300;   // fully open width
        private const int Step = 20;          // pixels per tick (bigger = faster)

        // ---------- Pages (one toolstrip button per HTML file) and the one shared CSS file ----------

        private class Page
        {
            public string Name = "";                 // file name shown on the button, e.g. "about.html"
            public string? FilePath;                 // full path on disk (null until saved)
            public string Content = "";              // what is in the editor for this page
            public string SavedContent = "";         // what is on disk, used to warn before closing
            public ToolStripButton? Item;            // the button on toolStrip1
        }
        // Ctrl+Shift+O: pick a website folder and open the whole project

        public Form1()
        {
            InitializeComponent();
            SetupColumnButtons();

            InitPython();   // starts the embedded Python (see the Python section below)
            Shown += (s, e) => { if (pythonInstall == null) OfferPythonInstall(); };   // no Python: offer to install it
            SetupServerLight();   // red / green light in the bottom panel
            SetupBottomPanel();   // Ctrl+Alt+D slides the bottom panel up / down
            SetupDiagnosticsUi(); // Form1.Diagnostics.cs: diagnostics button + results box look
            SetupLiveServer();    // Form1.LiveServer.cs: the Python server follows every keystroke

            textBox1.Indicators[0].Style = IndicatorStyle.Squiggle;
            textBox1.Indicators[0].ForeColor = Color.Red;
            textBox1.Indicators[0].Under = true;
            this.KeyPreview = true;
            // Docking runs from the back of the z-order to the front, so the order matters
            SetupRightColumn();   // Form1.RightPanels.cs: insert panel on top, settings panel underneath
            toolStrip1.SendToBack();
            openToolStripMenuItem.Owner?.SendToBack();   // the menu bar: docked first, so it sits at the very top
            textBox1.BringToFront();
            webView.BringToFront();
            LoadProjectFolder();

            FormClosing += (s, e) => { listener?.Stop(); StopPythonServer(); DeleteLiveFolder(); };



            slideTimer.Interval = 10;          // ms between ticks
            slideTimer.Tick += SlideTimer_Tick;

            textBox2.DoubleClick += ErrorList_DoubleClick;   // double-click an error to jump to its line

            SetupEditor();      // Form1.Editor.cs: colors, line numbers, folding, auto-complete
            SetupPageTabs();
        }
        // ---------- Python (embedded) ----------
        //
        // Python.NET loads python315.dll into this program. The diagnostics script (in Form1.Diagnostics.cs)
        // is compiled ONCE when the program starts. If Python is missing or the path is wrong the editor
        // still works; only the diagnostics buttons say so.

        private PyModule? pyScope;
        private string? pythonError;

        private void InitPython()
        {
            try
            {
                // Found on this computer (see Form1.PythonSetup.cs); nothing is fixed to one user or version
                pythonInstall = FindPython();
                if (pythonInstall == null)
                    throw new FileNotFoundException("Python is not installed.");

                Runtime.PythonDLL = pythonInstall.Dll;

                PythonEngine.Initialize();

                using (Py.GIL())
                {
                    pyScope = Py.CreateScope();
                    pyScope.Exec(ValidatorScript);
                }

                pythonError = null;
            }
            catch (Exception ex)
            {
                pyScope = null;
                pythonError = ex.Message;
            }
        }

        // ---------- Python web server (port 8080) ----------
        //
        // The first F12 / preview starts "python -m http.server <port>" so a phone on the same Wi-Fi can open
        // http://<this-pc>:<port>/. It serves a live copy of the site in the temp folder (not the folder on the
        // disk) that is updated with every keystroke and reloads the browser; see Form1.LiveServer.cs.
        // It starts once, and is stopped when the application closes.
        // ShowServerWindow = false runs it hidden (no terminal window); set it to true to see the console.

        private const int DefaultServerPort = 8080;
        private bool useCustomPort;                 // chosen in the SETTINGS panel (saved between runs)
        private int customServerPort = 8080;

        // The port the Python server uses right now
        private int PythonServerPort => useCustomPort ? customServerPort : DefaultServerPort;
        private const bool ShowServerWindow = false;

        // Turned on and off in the SETTINGS panel (saved between runs, see Form1.RightPanels.cs)
        private bool pythonServerEnabled = true;

        private Process? pythonServer;
        private string? pythonServerFolder;

        private string PythonExe() => (pythonInstall ?? FindPython())?.Exe ?? "python";

        private void StartPythonServer()
        {
            if (!pythonServerEnabled) return;     // switched off in SETTINGS

            // Build (or refresh) the live copy of the site the server will hand out
            SyncLiveFolder();

            // Already running: the copy is refreshed above, nothing else to do
            if (pythonServer != null && !pythonServer.HasExited) return;

            StopPythonServer();     // a dead server: start fresh

            // Windows lets a second server share a port that an old one still holds (an old one is left behind
            // when Visual Studio stops the app without closing it), and the OLD one keeps answering with its old
            // folder. So any leftover "http.server" is closed first.
            KillStaleServers();

            try
            {
                string python = PythonExe();
                var info = new ProcessStartInfo
                {
                    WorkingDirectory = LiveDir,
                    UseShellExecute = false,
                    CreateNoWindow = !ShowServerWindow
                };

                if (ShowServerWindow)
                {
                    // cmd /k keeps the window open, so an error message stays readable instead of vanishing
                    info.FileName = "cmd.exe";
                    // Set as one string (not ArgumentList) so the quotes reach cmd.exe unchanged;
                    // the outer pair of quotes is removed by cmd, which keeps paths with spaces working
                    info.Arguments = "/k \"\"" + python + "\" -m http.server " + PythonServerPort + "\"";
                    info.CreateNoWindow = false;
                }
                else
                {
                    info.FileName = python;
                    info.ArgumentList.Add("-m");
                    info.ArgumentList.Add("http.server");
                    info.ArgumentList.Add(PythonServerPort.ToString());
                }

                pythonServer = Process.Start(info);
                pythonServerFolder = LiveDir;

                // If it dies right away (wrong Python path, port already in use) say so
                if (pythonServer != null && pythonServer.WaitForExit(1200))
                {
                    int code = pythonServer.ExitCode;
                    StopPythonServer();
                    MessageBox.Show(this,
                        "The Python server stopped right after starting (exit code " + code + ").\n\nPython: " + python +
                        "\nPort: " + PythonServerPort + " (it may already be in use)",
                        "Python server", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                UpdateServerLight();
                ShowSaved("Python server running on port " + PythonServerPort + " (live copy)");
            }
            catch (Exception ex)
            {
                pythonServer = null;
                pythonServerFolder = null;
                MessageBox.Show(this, "Could not start the Python server on port " + PythonServerPort + ":\n" + ex.Message,
                    "Python server", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private static void KillStaleServers()
        {
            try
            {
                var ps = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden
                };
                ps.ArgumentList.Add("-NoProfile");
                ps.ArgumentList.Add("-Command");
                ps.ArgumentList.Add("Get-CimInstance Win32_Process | Where-Object { $_.Name -like 'python*' -and $_.CommandLine -like '*http.server*' } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force }");
                using var p = Process.Start(ps);
                p?.WaitForExit(4000);
            }
            catch { /* nothing to clean up, or PowerShell is not available */ }
        }

        private void StopPythonServer()
        {
            try
            {
                if (pythonServer != null && !pythonServer.HasExited)
                    pythonServer.Kill(true);        // true = also close anything it started
            }
            catch { /* already gone */ }

            pythonServer?.Dispose();
            pythonServer = null;
            pythonServerFolder = null;
            UpdateServerLight();
        }

        // ---------- Bottom panel slide (Ctrl+Alt+D) ----------

        private readonly System.Windows.Forms.Timer bottomTimer = new() { Interval = 10 };   // ms between ticks
        private bool bottomPanelOpen = true;     // the panel starts open, as laid out in the designer
        private int bottomPanelFullHeight;       // how tall it is when open

        private void SetupBottomPanel()
        {
            bottomPanelFullHeight = panel1.Height;
            bottomTimer.Tick += BottomTimer_Tick;
        }

        private void ToggleBottomPanel()
        {
            bottomPanelOpen = !bottomPanelOpen;
            bottomTimer.Start();
        }

        // Moves a fraction of the remaining distance each tick, so it starts quick and eases to a stop
        private void BottomTimer_Tick(object? sender, EventArgs e)
        {
            int target = bottomPanelOpen ? bottomPanelFullHeight : 0;
            int distance = target - panel1.Height;

            if (distance == 0)
            {
                bottomTimer.Stop();
                return;
            }

            int step = Math.Max(4, Math.Abs(distance) / 4);
            step = Math.Min(step, Math.Abs(distance));
            panel1.Height += distance > 0 ? step : -step;
        }

        // ---------- Server status light (bottom panel) ----------

        private Label? serverLight;
        private readonly System.Windows.Forms.Timer serverLightTimer = new() { Interval = 1000 };

        private void SetupServerLight()
        {
            serverLight = new Label
            {
                Dock = DockStyle.Right,
                Width = 190,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                BackColor = Color.FromArgb(30, 30, 30)
            };

            panel1.Controls.Add(serverLight);
            serverLight.SendToBack();        // docked first, so the text box still fills what is left

            // Checks once a second, so the light also goes red if the server dies on its own
            serverLightTimer.Tick += (s, e) => UpdateServerLight();
            serverLightTimer.Start();

            UpdateServerLight();
        }

        private void UpdateServerLight()
        {
            if (serverLight == null) return;

            bool running = false;
            try { running = pythonServer != null && !pythonServer.HasExited; }
            catch { /* the process object was already disposed */ }

            serverLight.Text = running
                ? "\u25CF  Server ON (port " + PythonServerPort + ")"
                : pythonServerEnabled ? "\u25CF  Server OFF" : "\u25CF  Server DISABLED";
            serverLight.ForeColor = running ? Color.LimeGreen : Color.Red;
        }

        // ---------- configuration for html file switching -----

        private void NextPage()
        {
            if (pages.Count == 0) return;

            // From the CSS or the preview, the first press goes back to the page you were on
            if (currentTab != "HTML" || webView.Visible || activePage == null)
            {
                GoToCurrentPage();
                return;
            }

            int next = (pages.IndexOf(activePage) + 1) % pages.Count;
            ActivatePage(pages[next]);
        }


        // ---------- Page buttons on the toolstrip ----------

        private void SetupPageTabs()
        {
            // The CSS button on the menu strip turns bold while the stylesheet is showing
            normalFont = cSSToolStripMenuItem.Font;
            boldFont = new Font(normalFont, FontStyle.Bold);

            toolStrip1.ShowItemToolTips = true;

            // Right-click a page button to close it
            var closeItem = new ToolStripMenuItem("Close page");
            closeItem.Click += (s, e) => { if (pageMenuTarget != null) ClosePage(pageMenuTarget); };
            pageMenu.Items.Add(closeItem);

            // A new site starts with one empty page
            AddPage("index.html", null, "");
        }

        private Page AddPage(string name, string? path, string content, bool activate = true)
        {
            var page = new Page { Name = name, FilePath = path, Content = content, SavedContent = content };

            lock (pageLock)
            {
                pages.Add(page);
            }

            // A text button on toolStrip1, named after the file
            var item = new ToolStripButton(name)
            {
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                ToolTipText = path ?? name,
                Tag = page
            };
            item.Click += (s, e) => ActivatePage(page);
            item.MouseUp += (s, e) =>
            {
                if (e.Button == MouseButtons.Right)
                {
                    pageMenuTarget = page;
                    pageMenu.Show(Cursor.Position);
                }
            };

            toolStrip1.Items.Add(item);     // pages stay in the order they were opened
            page.Item = item;

            if (activate) ActivatePage(page);
            return page;
        }

        private void ActivatePage(Page page)
        {
            ShowEditor();
            SaveCurrentTab();

            activePage = page;
            currentTab = "HTML";

            textBox1.Text = page.Content;

            UpdateTabHighlight();
        }

        private void ClosePage(Page page)
        {
            SaveCurrentTab();

            if (page.Content != page.SavedContent)
            {
                var answer = MessageBox.Show(this,
                    "Close " + page.Name + " without saving?",
                    "Unsaved changes", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes) return;
            }

            bool wasActive = activePage == page;
            RemovePage(page, out int index);

            if (pages.Count == 0)
            {
                AddPage("index.html", null, "");
                return;
            }

            if (wasActive)
            {
                activePage = null;
                ActivatePage(pages[Math.Min(index, pages.Count - 1)]);
            }
            else
            {
                UpdateTabHighlight();
            }
        }

        private void RemovePage(Page page, out int index)
        {
            lock (pageLock)
            {
                index = pages.IndexOf(page);
                pages.Remove(page);
            }

            if (page.Item != null)
            {
                toolStrip1.Items.Remove(page.Item);
                page.Item.Dispose();
                page.Item = null;
            }
        }

        // The current page's button looks pressed, and the CSS button is bold while the stylesheet is showing
        private void UpdateTabHighlight()
        {
            foreach (var p in pages)
            {
                if (p.Item != null)
                    p.Item.Checked = currentTab == "HTML" && p == activePage;
            }

            cSSToolStripMenuItem.Font = currentTab == "CSS" ? boldFont : normalFont;
        }

        // ---------- Local server + preview ----------

        private void StartServer()
        {
            if (listener != null && listener.IsListening) return;

            listener = new HttpListener();
            listener.Prefixes.Add(BaseUrl);
            listener.Start();
            Task.Run(ServeLoop);
        }

        private async Task ServeLoop()
        {
            while (listener != null && listener.IsListening)
            {
                try
                {
                    var ctx = await listener.GetContextAsync();
                    string path = ctx.Request.Url!.AbsolutePath.ToLower();
                    string name = Uri.UnescapeDataString(path).TrimStart('/');
                    string? body = null;
                    string type = "text/html";

                    lock (pageLock)
                    {
                        if (name.Length == 0)
                        {
                            // "/" shows index.html if there is one, otherwise the first page
                            var home = pages.FirstOrDefault(p => p.Name.Equals("index.html", StringComparison.OrdinalIgnoreCase))
                                       ?? pages.FirstOrDefault();
                            body = home?.Content;
                        }
                        else
                        {
                            var match = pages.FirstOrDefault(p => p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
                            body = match?.Content;
                        }

                        // The one shared stylesheet (also answers to style.css as a fallback)
                        if (body == null && (name == cssName.ToLower() || name == "style.css"))
                        {
                            body = cssContent;
                            type = "text/css";
                        }
                    }

                    if (body == null)
                    {
                        string? file = ResolveAsset(path);
                        if (file == null)
                        {
                            ctx.Response.StatusCode = 404;
                            ctx.Response.Close();
                            continue;
                        }

                        byte[] data = await File.ReadAllBytesAsync(file);
                        ctx.Response.ContentType = MimeFor(file);
                        ctx.Response.Headers["Cache-Control"] = "no-store";
                        ctx.Response.ContentLength64 = data.Length;
                        await ctx.Response.OutputStream.WriteAsync(data);
                        ctx.Response.Close();
                        continue;
                    }

                    // Pages and CSS are sent from here
                    byte[] bytes = Encoding.UTF8.GetBytes(body);
                    ctx.Response.ContentType = type + "; charset=utf-8";
                    ctx.Response.Headers["Cache-Control"] = "no-store";
                    ctx.Response.ContentLength64 = bytes.Length;
                    await ctx.Response.OutputStream.WriteAsync(bytes);
                    ctx.Response.Close();
                }
                catch (HttpListenerException) { break; }
                catch (ObjectDisposedException) { break; }
                catch { /* ignore a bad single request and keep serving */ }
            }
        }

        private void ShowEditor()
        {
            webView.Visible = false;
            textBox1.Visible = true;
        }

        private async void previewToolStripMenuItem_Click(object? sender, EventArgs e)
        {
            SaveCurrentTab();      // capture whatever is in the editor right now
            StartServer();
            StartPythonServer();   // runs once; does nothing if it is already serving this folder

            textBox1.Visible = false;
            webView.Visible = true;

            // Show the page you are working on; links between your pages work too
            string pageName = activePage?.Name ?? "index.html";

            // Browser data (cookies, cache) goes in the user's own app-data folder, not next to the program,
            // so the app also works when it is unzipped somewhere that cannot be written to
            if (webView.CoreWebView2 == null)      // only the first time; later previews reuse it
            {
                var webViewEnv = await Microsoft.Web.WebView2.Core.CoreWebView2Environment.CreateAsync(
                    null,
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Trixie-final", "WebView2"));
                await webView.EnsureCoreWebView2Async(webViewEnv);
            }
            webView.CoreWebView2.Navigate(BaseUrl + Uri.EscapeDataString(pageName));
        }

        // ---------- The website's folder (images for the preview) ----------

        private static string MimeFor(string file) => Path.GetExtension(file).ToLower() switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".svg" => "image/svg+xml",
            ".webp" => "image/webp",
            ".avif" => "image/avif",
            ".ico" => "image/x-icon",
            ".bmp" => "image/bmp",
            _ => "application/octet-stream"
        };

        // Remember the website's folder, and keep it for the next time the app starts
        private void SetProjectFolder(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;

            lock (assetLock)
            {
                projectFolder = dir;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ProjectFolderFile)!);
                File.WriteAllText(ProjectFolderFile, dir);
            }
            catch { /* not being able to save this setting isn't worth crashing over */ }
        }

        private void LoadProjectFolder()
        {
            try
            {
                if (File.Exists(ProjectFolderFile))
                {
                    string saved = File.ReadAllText(ProjectFolderFile).Trim();
                    if (Directory.Exists(saved)) projectFolder = saved;
                }
            }
            catch { }
        }

        // Called by the server on a background thread
        private string? ResolveAsset(string urlPath)
        {
            string key = Uri.UnescapeDataString(urlPath).ToLower();
            string rel = key.TrimStart('/');
            string? folder;

            lock (assetLock)
            {
                if (knownAssets.TryGetValue(key, out var known) && File.Exists(known))
                    return known;
                folder = projectFolder;
            }

            if (folder == null) return null;

            try
            {
                string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar;
                string full = Path.GetFullPath(Path.Combine(root, rel));

                if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;   // stay inside the folder
                return File.Exists(full) ? full : null;
            }
            catch
            {
                return null;
            }
        }

        // ---------- Tabs ----------

        // HTML button: open one or more HTML files, and each one becomes a button on toolStrip1
        private void hTMLToolStripMenuItem_Click(object? sender, EventArgs e)
        {
            OpenWithDialog("HTML Files (*.html;*.htm)|*.html;*.htm|All Files (*.*)|*.*", "Open HTML files", true);
        }

        // CSS button: open the site's CSS file, or just show it if one is already loaded
        private void cSSToolStripMenuItem_Click(object? sender, EventArgs e)
        {
            if (cssFilePath != null || cssContent.Length > 0)
                ShowCss();
            else
                OpenWithDialog("CSS Files (*.css)|*.css|All Files (*.*)|*.*", "Open the CSS file", false);
        }

        // Ctrl+H: back to the page you were editing
        private void GoToCurrentPage()
        {
            if (activePage != null) ActivatePage(activePage);
        }

        // Ctrl+G: show the one shared stylesheet
        private void ShowCss()
        {
            ShowEditor();
            SaveCurrentTab();
            currentTab = "CSS";

            textBox1.Text = cssContent;
            UpdateTabHighlight();
        }

        // ---------- File menu ----------

        private void saveAsToolStripMenuItem_Click(object? sender, EventArgs e)
        {
            SaveCurrent(true);     // always ask where to save
        }

        private string? AskSavePath(string defaultName)
        {
            using var sfd = new SaveFileDialog();

            sfd.Filter = "HTML Files (*.html)|*.html|CSS Files (*.css)|*.css|All Files (*.*)|*.*";
            sfd.FilterIndex = 3;   // start on "All Files" so every file shows up
            sfd.FileName = defaultName;

            if (projectFolder != null && Directory.Exists(projectFolder))
                sfd.InitialDirectory = projectFolder;

            return sfd.ShowDialog(this) == DialogResult.OK ? sfd.FileName : null;
        }

        // Saves whatever you are looking at: the current page, or the shared CSS
        private void SaveCurrent(bool forceDialog)
        {
            SaveCurrentTab();

            if (currentTab == "CSS")
            {
                string? cssPath = cssFilePath;
                if (cssPath == null || forceDialog)
                {
                    cssPath = AskSavePath(cssName);
                    if (cssPath == null) return;
                }

                File.WriteAllText(cssPath, cssContent);
                cssFilePath = cssPath;
                SetProjectFolder(Path.GetDirectoryName(cssPath));
                return;
            }

            var page = activePage;
            if (page == null) return;

            string? target = page.FilePath;
            if (target == null || forceDialog)
            {
                target = AskSavePath(page.Name);
                if (target == null) return;

                string newName = Path.GetFileName(target);
                if (pages.Any(p => p != page && p.Name.Equals(newName, StringComparison.OrdinalIgnoreCase)))
                {
                    MessageBox.Show(this, "A page named " + newName + " is already open.",
                        "Save", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                page.Name = newName;
                page.FilePath = target;
                if (page.Item != null)
                {
                    page.Item.Text = newName;            // the button takes the file's name
                    page.Item.ToolTipText = target;
                }
            }

            File.WriteAllText(target, page.Content);
            page.SavedContent = page.Content;
            SetProjectFolder(Path.GetDirectoryName(target));
        }

        // Open button and Ctrl+Alt+X: HTML or CSS files
        private void openToolStripMenuItem_Click(object? sender, EventArgs e)
        {
            OpenWithDialog("Web Files (*.html;*.htm;*.css)|*.html;*.htm;*.css|All Files (*.*)|*.*", "Open", true);
        }

        // Shared by Open, the HTML button and the CSS button.
        // An HTML file becomes a button on toolStrip1; a CSS file becomes the site's one stylesheet.
        private void OpenWithDialog(string filter, string title, bool multiselect)
        {
            using var ofd = new OpenFileDialog();

            ofd.Filter = filter;
            ofd.Title = title;
            ofd.Multiselect = multiselect;

            if (projectFolder != null && Directory.Exists(projectFolder))
                ofd.InitialDirectory = projectFolder;

            if (ofd.ShowDialog(this) != DialogResult.OK) return;

            ShowEditor();
            SaveCurrentTab();

            Page? lastPage = null;
            bool openedCss = false;

            foreach (string file in ofd.FileNames)
            {
                try
                {
                    if (Path.GetExtension(file).Equals(".css", StringComparison.OrdinalIgnoreCase))
                    {
                        LoadCssFile(file);
                        openedCss = true;
                    }
                    else
                    {
                        lastPage = OpenHtmlFile(file) ?? lastPage;
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not open " + Path.GetFileName(file) + ":\n" + ex.Message,
                        "Open", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }

            if (lastPage != null)
                ActivatePage(lastPage);
            else if (openedCss)
                ShowCss();
            else if (activePage == null && pages.Count > 0)
                ActivatePage(pages[0]);
        }

        // Opens an HTML file as a page with its own button on the toolstrip
        private Page? OpenHtmlFile(string path)
        {
            string name = Path.GetFileName(path);

            // Already open? Just switch to it
            var existing = pages.FirstOrDefault(p => p.FilePath != null &&
                string.Equals(p.FilePath, path, StringComparison.OrdinalIgnoreCase));
            if (existing != null) return existing;

            // An untouched starter page gets replaced instead of leaving a blank button behind
            Page? starter = (pages.Count == 1 && pages[0].FilePath == null && pages[0].Content.Length == 0)
                ? pages[0] : null;

            if (pages.Any(p => p != starter && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show(this, "A page named " + name + " is already open.",
                    "Open", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return null;
            }

            string content = File.ReadAllText(path);

            if (starter != null)
            {
                if (activePage == starter) activePage = null;
                RemovePage(starter, out _);
            }

            var page = AddPage(name, path, content, activate: false);
            SetProjectFolder(Path.GetDirectoryName(path));
            TryLoadLinkedCss(path, content);
            return page;
        }

        private void LoadCssFile(string path)
        {
            cssContent = File.ReadAllText(path);
            cssFilePath = path;
            SetProjectFolder(Path.GetDirectoryName(path));

            if (currentTab == "CSS") textBox1.Text = cssContent;
        }

        // The site has one CSS file: find it from the page's <link> tag (or style.css) if none is loaded yet
        private void TryLoadLinkedCss(string htmlPath, string html)
        {
            if (cssFilePath != null || cssContent.Length > 0) return;

            try
            {
                string? dir = Path.GetDirectoryName(htmlPath);
                if (dir == null) return;

                var candidates = new List<string>();

                var m = Regex.Match(html, "<link[^>]*href\\s*=\\s*\"([^\"]+\\.css)\"", RegexOptions.IgnoreCase);
                if (m.Success && !m.Groups[1].Value.Contains("://"))
                    candidates.Add(Path.GetFullPath(Path.Combine(dir, m.Groups[1].Value)));

                candidates.Add(Path.Combine(dir, "style.css"));

                foreach (var candidate in candidates)
                {
                    if (File.Exists(candidate))
                    {
                        LoadCssFile(candidate);
                        return;
                    }
                }
            }
            catch { /* a bad link path just means no CSS gets auto-loaded */ }
        }

        // ---------- Side panel ----------

        private void SlideTimer_Tick(object? sender, EventArgs e)
        {
            if (panelOpen)
            {
                rightColumn.Width = Math.Min(rightColumn.Width + Step, PanelWidth);
                if (rightColumn.Width >= PanelWidth) slideTimer.Stop();
            }
            else
            {
                rightColumn.Width = Math.Max(rightColumn.Width - Step, 0);
                if (rightColumn.Width <= 0) slideTimer.Stop();
            }
        }

        private void sidePanel_Paint(object? sender, PaintEventArgs e)
        {

        }

        private void toolStripDropDownButton1_Click(object? sender, EventArgs e)
        {

        }

        private void label3_Click(object? sender, EventArgs e)
        {

        }

        // ---------- Insert buttons ----------

        // Makes sure the editor is showing the current page so inserts land in the HTML
        private void EnsureHtmlTab()
        {
            ShowEditor();

            if (currentTab != "HTML" && activePage != null)
                ActivatePage(activePage);
        }

        private void AddCssOnce(string marker, string css)
        {
            if (!cssContent.Contains(marker))
            {
                cssContent += (cssContent.Length > 0 ? "\n\n" : "") + css;
                ScheduleLiveWrite(css: true);     // the CSS did not go through the editor, so tell the live copy
            }
        }

        private void DarkNav_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string navHtml = """
                <nav class="dark-nav">
                  <a href="#">Home</a>
                  <a href="#">About</a>
                  <a href="#">Contact</a>
                </nav>

                """;
            textBox1.AddText(navHtml);

            string navCss = """
                .dark-nav {
                  display: flex;
                  flex-wrap: wrap;
                  justify-content: center;
                  gap: 10px;
                  padding: 14px 20px;
                  background: #0f1117;
                }

                .dark-nav a {
                  padding: 8px 16px;
                  border: 1px solid #2c3142;
                  border-radius: 999px;
                  background: #181b24;
                  color: #e6e8ef;
                  text-decoration: none;
                  font-family: "Segoe UI", Arial, sans-serif;
                  font-size: 14px;
                }

                .dark-nav a:hover {
                  border-color: #8b7cf6;
                  color: #ffffff;
                }
                """;
            AddCssOnce(".dark-nav", navCss);
        }

        private void LightNav_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string navHtml = """
                <nav class="light-nav">
                  <a href="#">Home</a>
                  <a href="#">About</a>
                  <a href="#">Contact</a>
                </nav>

                """;
            textBox1.AddText(navHtml);

            string navCss = """
                .light-nav {
                  display: flex;
                  flex-wrap: wrap;
                  justify-content: center;
                  gap: 10px;
                  padding: 14px 20px;
                  background: #ffffff;
                  border-bottom: 1px solid #ddd;
                }

                .light-nav a {
                  padding: 8px 16px;
                  border: 1px solid #d9dce6;
                  border-radius: 999px;
                  background: #f3f4f9;
                  color: #222222;
                  text-decoration: none;
                  font-family: "Segoe UI", Arial, sans-serif;
                  font-size: 14px;
                }

                .light-nav a:hover {
                  border-color: #6f5fd0;
                  color: #000000;
                }
                """;
            AddCssOnce(".light-nav", navCss);
        }

        private void Container_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string containerHtml = """
                <div class="container">

                </div>

                """;
            textBox1.AddText(containerHtml);
        }

        private void GridRow_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string rowHtml = """
                <div class="grid-row">
                  <div class="grid-col">
                    Column 1
                  </div>
                  <div class="grid-col">
                    Column 2
                  </div>
                  <div class="grid-col">
                    Column 3
                  </div>
                </div>

                """;
            textBox1.AddText(rowHtml);

            string rowCss = """
                .grid-row {
                  display: flex;
                  gap: 20px;
                  margin-bottom: 20px;
                }

                .grid-col {
                  flex: 1;
                  padding: 10px;
                  box-sizing: border-box;
                }

                @media (max-width: 700px) {
                  .grid-row {
                    flex-direction: column;
                  }
                }
                """;
            AddCssOnce(".grid-row", rowCss);
        }

        // The three column buttons (button4, button5, button6 in the designer) each insert a row of
        // Bootstrap-style columns. The 12-column grid CSS is added to the shared stylesheet once.
        private void SetupColumnButtons()
        {
            button6.Text = "col-6 + col-6";
            button6.Click += (s, e) => InsertColumnRow(6, 6);

            button5.Text = "col-8 + col-4";
            button5.Click += (s, e) => InsertColumnRow(8, 4);

            button4.Text = "col-3 x 4";
            button4.Click += (s, e) => InsertColumnRow(3, 3, 3, 3);
        }

        private void InsertColumnRow(params int[] sizes)
        {
            EnsureHtmlTab();

            var html = new StringBuilder();
            html.AppendLine("<div class=\"row\">");
            for (int i = 0; i < sizes.Length; i++)
            {
                html.AppendLine("  <div class=\"col-" + sizes[i] + "\">");
                html.AppendLine("    Column " + (i + 1));
                html.AppendLine("  </div>");
            }
            html.AppendLine("</div>");
            html.AppendLine();
            textBox1.AddText(html.ToString());

            AddGrid12Css();
        }

        // The .row class and .col-1 to .col-12 (a 12-column grid), added once
        private void AddGrid12Css()
        {
            var css = new StringBuilder();
            css.AppendLine("/* grid-12 */");
            css.AppendLine(".row {");
            css.AppendLine("  display: flex;");
            css.AppendLine("  flex-wrap: wrap;");
            css.AppendLine("  gap: 20px;");
            css.AppendLine("  margin-bottom: 20px;");
            css.AppendLine("}");
            css.AppendLine();

            for (int n = 1; n <= 12; n++)
            {
                css.AppendLine(".col-" + n + " {");
                css.AppendLine("  flex: 0 0 auto;");
                css.AppendLine("  width: calc((100% - 220px) / 12 * " + n + " + " + ((n - 1) * 20) + "px);");
                css.AppendLine("  padding: 10px;");
                css.AppendLine("  box-sizing: border-box;");
                css.AppendLine("}");
                css.AppendLine();
            }

            css.AppendLine("/* columns stack on small screens */");
            css.AppendLine("@media (max-width: 700px) {");
            css.AppendLine("  .row > [class*=\"col-\"] {");
            css.AppendLine("    width: 100%;");
            css.AppendLine("  }");
            css.AppendLine("}");

            AddCssOnce("/* grid-12 */", css.ToString().TrimEnd());
        }

        private void OrderedList_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string listHtml = """
                <ol class="ordered-list">
                  <li>Item 1</li>
                  <li>Item 2</li>
                  <li>Item 3</li>
                </ol>

                """;
            textBox1.AddText(listHtml);

            string listCss = """
                .ordered-list {
                  font-size: 12pt;
                }
                """;
            AddCssOnce(".ordered-list", listCss);
        }

        private void UnorderedList_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string listHtml = """
                <ul class="unordered-list">
                  <li>Item 1</li>
                  <li>Item 2</li>
                  <li>Item 3</li>
                </ul>

                """;
            textBox1.AddText(listHtml);

            string listCss = """
                .unordered-list {
                  font-size: 12pt;
                }
                """;
            AddCssOnce(".unordered-list", listCss);
        }

        private void ScrollSnap_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string carouselHtml = """
                <div class="snap-wrap">
                  <button class="snap-arrow snap-prev" aria-label="Previous slide" onclick="var c=this.nextElementSibling;c.scrollBy({left:-c.clientWidth,behavior:'smooth'})">&#10094;</button>
                  <div class="snap-carousel">
                    <div class="snap-slide">
                      Slide 1
                      <img src="slide1.jpg" alt="Slide 1" onerror="this.style.display='none'">
                    </div>
                    <div class="snap-slide">
                      Slide 2
                      <img src="slide2.jpg" alt="Slide 2" onerror="this.style.display='none'">
                    </div>
                    <div class="snap-slide">
                      Slide 3
                      <img src="slide3.jpg" alt="Slide 3" onerror="this.style.display='none'">
                    </div>
                  </div>
                  <button class="snap-arrow snap-next" aria-label="Next slide" onclick="var c=this.previousElementSibling;c.scrollBy({left:c.clientWidth,behavior:'smooth'})">&#10095;</button>
                </div>

                """;
            textBox1.AddText(carouselHtml);

            string carouselCss = """
                .snap-carousel {
                  display: flex;
                  gap: 16px;
                  overflow-x: auto;
                  scroll-snap-type: x mandatory;
                  scroll-behavior: smooth;
                  -webkit-overflow-scrolling: touch;
                }

                .snap-slide {
                  flex: 0 0 100%;
                  height: 300px;
                  scroll-snap-align: start;
                  display: flex;
                  align-items: center;
                  justify-content: center;
                  font-size: 24px;
                  color: #ffffff;
                  background: #4a6fa5;
                  box-sizing: border-box;
                }

                .snap-slide:nth-child(2) {
                  background: #6a8d73;
                }

                .snap-slide:nth-child(3) {
                  background: #a5694a;
                }
                """;
            AddCssOnce(".snap-carousel", carouselCss);

            string imageCss = """
                /* snap-images */
                .snap-slide {
                  position: relative;
                  overflow: hidden;
                }

                .snap-slide img {
                  position: absolute;
                  inset: 0;
                  width: 100%;
                  height: 100%;
                  object-fit: cover;
                }
                """;
            AddCssOnce("snap-images", imageCss);

            string arrowCss = """
                .snap-wrap {
                  position: relative;
                }

                .snap-arrow {
                  display: none;
                  position: absolute;
                  top: 50%;
                  transform: translateY(-50%);
                  z-index: 1;
                  width: 44px;
                  height: 44px;
                  border: none;
                  border-radius: 50%;
                  background: rgba(0, 0, 0, 0.5);
                  color: #ffffff;
                  font-size: 20px;
                  cursor: pointer;
                }

                .snap-arrow:hover {
                  background: rgba(0, 0, 0, 0.75);
                }

                .snap-prev {
                  left: 12px;
                }

                .snap-next {
                  right: 12px;
                }

                /* Arrows only on larger screens that have a mouse (hides them on iPhone and iPad) */
                @media (min-width: 1025px) and (hover: hover) and (pointer: fine) {
                  .snap-arrow {
                    display: block;
                  }
                }
                """;
            AddCssOnce(".snap-wrap", arrowCss);
        }

        private void Slider_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            // HTML + script, both inserted at the cursor
            string sliderHtml = """
                <div class="slider" data-interval="5000">
                  <div class="slider-track">
                    <div class="slider-slide">
                      <img src="slide1.jpg" alt="First slide" onerror="this.style.display='none'">
                      <div class="slider-caption">
                        <h3>First slide</h3>
                        <p>Short description goes here.</p>
                      </div>
                    </div>
                    <div class="slider-slide">
                      <img src="slide2.jpg" alt="Second slide" onerror="this.style.display='none'">
                      <div class="slider-caption">
                        <h3>Second slide</h3>
                        <p>Short description goes here.</p>
                      </div>
                    </div>
                    <div class="slider-slide">
                      <img src="slide3.jpg" alt="Third slide" onerror="this.style.display='none'">
                      <div class="slider-caption">
                        <h3>Third slide</h3>
                        <p>Short description goes here.</p>
                      </div>
                    </div>
                  </div>
                  <button class="slider-arrow slider-prev" aria-label="Previous slide">&#10094;</button>
                  <button class="slider-arrow slider-next" aria-label="Next slide">&#10095;</button>
                  <div class="slider-dots">
                    <button class="slider-dot" aria-label="Go to slide 1"></button>
                    <button class="slider-dot" aria-label="Go to slide 2"></button>
                    <button class="slider-dot" aria-label="Go to slide 3"></button>
                  </div>
                </div>
                <script>
                document.addEventListener('DOMContentLoaded', function () {
                  document.querySelectorAll('.slider').forEach(function (s) {
                    if (s.dataset.ready) return;          // already set up by another copy of this script
                    s.dataset.ready = '1';

                    var track = s.querySelector('.slider-track');
                    var count = s.querySelectorAll('.slider-slide').length;
                    var dots = s.querySelectorAll('.slider-dot');
                    var delay = parseInt(s.dataset.interval, 10) || 5000;
                    var i = 0, timer = null, startX = 0;

                    function show(n) {
                      i = (n + count) % count;
                      track.style.transform = 'translateX(' + (-i * 100) + '%)';
                      dots.forEach(function (d, k) { d.classList.toggle('active', k === i); });
                    }
                    function stop() { clearInterval(timer); }
                    function start() { stop(); timer = setInterval(function () { show(i + 1); }, delay); }

                    s.querySelector('.slider-prev').addEventListener('click', function () { show(i - 1); start(); });
                    s.querySelector('.slider-next').addEventListener('click', function () { show(i + 1); start(); });
                    dots.forEach(function (d, k) {
                      d.addEventListener('click', function () { show(k); start(); });
                    });

                    s.addEventListener('mouseenter', stop);
                    s.addEventListener('mouseleave', start);

                    s.addEventListener('touchstart', function (e) { startX = e.touches[0].clientX; stop(); }, { passive: true });
                    s.addEventListener('touchend', function (e) {
                      var dx = e.changedTouches[0].clientX - startX;
                      if (Math.abs(dx) > 40) show(dx < 0 ? i + 1 : i - 1);
                      start();
                    });

                    show(0);
                    start();
                  });
                });
                </script>

                """;
            textBox1.AddText(sliderHtml);

            // CSS goes into the shared CSS file once
            string sliderCss = """
                /* slider */
                .slider {
                  position: relative;
                  overflow: hidden;
                }

                .slider-track {
                  display: flex;
                  transition: transform 0.6s ease;
                }

                .slider-slide {
                  position: relative;
                  flex: 0 0 100%;
                  height: 400px;
                  background: #4a6fa5;
                  overflow: hidden;
                }

                .slider-slide:nth-child(2) {
                  background: #6a8d73;
                }

                .slider-slide:nth-child(3) {
                  background: #a5694a;
                }

                .slider-slide img {
                  position: absolute;
                  inset: 0;
                  width: 100%;
                  height: 100%;
                  object-fit: cover;
                }

                .slider-caption {
                  position: absolute;
                  left: 15%;
                  right: 15%;
                  bottom: 48px;
                  z-index: 1;
                  text-align: center;
                  color: #ffffff;
                  text-shadow: 0 1px 4px rgba(0, 0, 0, 0.6);
                }

                .slider-caption h3 {
                  margin: 0 0 6px;
                  font-size: 28px;
                }

                .slider-caption p {
                  margin: 0;
                  font-size: 16px;
                }

                .slider-dots {
                  position: absolute;
                  left: 0;
                  right: 0;
                  bottom: 12px;
                  z-index: 2;
                  display: flex;
                  justify-content: center;
                  gap: 6px;
                }

                .slider-dot {
                  width: 30px;
                  height: 4px;
                  padding: 0;
                  border: none;
                  background: #ffffff;
                  opacity: 0.5;
                  cursor: pointer;
                }

                .slider-dot.active {
                  opacity: 1;
                }

                .slider-arrow {
                  display: none;
                  position: absolute;
                  top: 0;
                  bottom: 0;
                  z-index: 2;
                  width: 15%;
                  border: none;
                  background: transparent;
                  color: #ffffff;
                  font-size: 28px;
                  opacity: 0.5;
                  cursor: pointer;
                }

                .slider-arrow:hover {
                  opacity: 0.9;
                }

                .slider-prev {
                  left: 0;
                }

                .slider-next {
                  right: 0;
                }

                /* Arrows only where there is a mouse (hidden on phones and iPads, which use the timer and swipe) */
                @media (hover: hover) and (pointer: fine) {
                  .slider-arrow {
                    display: block;
                  }
                }

                @media (prefers-reduced-motion: reduce) {
                  .slider-track {
                    transition: none;
                  }
                }
                """;
            AddCssOnce("/* slider */", sliderCss);
        }

        private void Card_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string cardHtml = """
                <div class="card">
                  <p>Card content goes here.</p>
                </div>

                """;
            textBox1.AddText(cardHtml);

            string cardCss = """
                /* card */
                .card {
                  background: #ffffff;
                  border: 1px solid #e0e0e0;
                  border-radius: 8px;
                  box-shadow: 0 2px 6px rgba(0, 0, 0, 0.1);
                  padding: 20px;
                  box-sizing: border-box;
                }

                .card p {
                  margin: 0;
                }
                """;
            AddCssOnce("/* card */", cardCss);
        }

        private void FullCard_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string cardHtml = """
                <div class="poke-card">
                  <div class="poke-card-header">
                    <h3 class="poke-card-title">Card Title</h3>
                  </div>
                  <div class="poke-card-image">
                    <img src="card.jpg" alt="Card image" onerror="this.style.display='none'">
                  </div>
                  <div class="poke-card-footer">
                    <p>Short description goes here.</p>
                  </div>
                </div>

                """;
            textBox1.AddText(cardHtml);

            string cardCss = """
                /* poke-card-slate */
                .poke-card {
                  width: 280px;
                  background: #e9ecef;
                  border: 8px solid #495057;
                  border-radius: 14px;
                  padding: 10px;
                  box-sizing: border-box;
                  box-shadow: 0 4px 10px rgba(0, 0, 0, 0.25);
                  font-family: Arial, sans-serif;
                }

                .poke-card-header {
                  padding: 4px 6px 8px;
                  margin-bottom: 10px;
                  border-bottom: 2px solid #1f3a5f;
                }

                .poke-card-title {
                  margin: 0;
                  font-size: 20px;
                  color: #212529;
                }

                .poke-card-image {
                  position: relative;
                  width: 100%;
                  aspect-ratio: 1 / 1;
                  background: #ced4da;
                  border: 4px solid #6c757d;
                  box-sizing: border-box;
                  overflow: hidden;
                }

                .poke-card-image img {
                  position: absolute;
                  inset: 0;
                  width: 100%;
                  height: 100%;
                  object-fit: cover;
                }

                .poke-card-footer {
                  margin-top: 10px;
                  padding: 8px;
                  min-height: 60px;
                  background: #f8f9fa;
                  border: 1px solid #ced4da;
                  border-radius: 6px;
                  box-sizing: border-box;
                }

                .poke-card-footer p {
                  margin: 0;
                  font-size: 13px;
                  color: #343a40;
                }
                """;
            AddCssOnce("/* poke-card-slate */", cardCss);
        }

        private void FullPokeCard2_Click(object? sender, EventArgs e)
        {
            EnsureHtmlTab();

            string cardHtml = """
                <div class="poke-card-pink">
                  <div class="poke-card-pink-header">
                    <h3 class="poke-card-pink-title">Card Title</h3>
                  </div>
                  <div class="poke-card-pink-image">
                    <img src="card.jpg" alt="Card image" onerror="this.style.display='none'">
                  </div>
                  <div class="poke-card-pink-footer">
                    <p>Short description goes here.</p>
                  </div>
                </div>

                """;
            textBox1.AddText(cardHtml);

            string cardCss = """
                /* poke-card-pink */
                .poke-card-pink {
                  width: 280px;
                  background: #fce4ec;
                  border: 8px solid #b83b6b;
                  border-radius: 14px;
                  padding: 10px;
                  box-sizing: border-box;
                  box-shadow: 0 4px 10px rgba(0, 0, 0, 0.25);
                  font-family: Arial, sans-serif;
                }

                .poke-card-pink-header {
                  padding: 4px 6px 8px;
                  margin-bottom: 10px;
                  border-bottom: 2px solid #7a1f45;
                }

                .poke-card-pink-title {
                  margin: 0;
                  font-size: 20px;
                  color: #3b1a28;
                }

                .poke-card-pink-image {
                  position: relative;
                  width: 100%;
                  aspect-ratio: 1 / 1;
                  background: #f4b6cb;
                  border: 4px solid #d981a3;
                  box-sizing: border-box;
                  overflow: hidden;
                }

                .poke-card-pink-image img {
                  position: absolute;
                  inset: 0;
                  width: 100%;
                  height: 100%;
                  object-fit: cover;
                }

                .poke-card-pink-footer {
                  margin-top: 10px;
                  padding: 8px;
                  min-height: 60px;
                  background: #fff5f8;
                  border: 1px solid #f4b6cb;
                  border-radius: 6px;
                  box-sizing: border-box;
                }

                .poke-card-pink-footer p {
                  margin: 0;
                  font-size: 13px;
                  color: #4a2433;
                }
                """;
            AddCssOnce("/* poke-card-pink */", cardCss);
        }

        private void GridRow1_Click(object sender, EventArgs e)
        {
            EnsureHtmlTab();

            // A row with three equal columns, inserted at the cursor
            string rowHtml = """
        <div class="row">
          <div class="col-4">
            Column 1
          </div>
          <div class="col-4">
            Column 2
          </div>
          <div class="col-4">
            Column 3
          </div>
        </div>

        """;
            textBox1.AddText(rowHtml);

            AddGrid12Css();
        }

        private void FullPokeCard2_Click_1(object sender, EventArgs e)
        {
            EnsureHtmlTab();

            string cardHtml = """
                <div class="poke-card-pink">
                  <div class="poke-card-pink-header">
                    <h3 class="poke-card-pink-title">Card Title</h3>
                  </div>
                  <div class="poke-card-pink-image">
                    <img src="card.jpg" alt="Card image" onerror="this.style.display='none'">
                  </div>
                  <div class="poke-card-pink-footer">
                    <p>Short description goes here.</p>
                  </div>
                </div>

                """;
            textBox1.AddText(cardHtml);

            string cardCss = """
                /* poke-card-pink */
                .poke-card-pink {
                  width: 280px;
                  background: #fce4ec;
                  border: 8px solid #b83b6b;
                  border-radius: 14px;
                  padding: 10px;
                  box-sizing: border-box;
                  box-shadow: 0 4px 10px rgba(0, 0, 0, 0.25);
                  font-family: Arial, sans-serif;
                }

                .poke-card-pink-header {
                  padding: 4px 6px 8px;
                  margin-bottom: 10px;
                  border-bottom: 2px solid #7a1f45;
                }

                .poke-card-pink-title {
                  margin: 0;
                  font-size: 20px;
                  color: #3b1a28;
                }

                .poke-card-pink-image {
                  position: relative;
                  width: 100%;
                  aspect-ratio: 1 / 1;
                  background: #f4b6cb;
                  border: 4px solid #d981a3;
                  box-sizing: border-box;
                  overflow: hidden;
                }

                .poke-card-pink-image img {
                  position: absolute;
                  inset: 0;
                  width: 100%;
                  height: 100%;
                  object-fit: cover;
                }

                .poke-card-pink-footer {
                  margin-top: 10px;
                  padding: 8px;
                  min-height: 60px;
                  background: #fff5f8;
                  border: 1px solid #f4b6cb;
                  border-radius: 6px;
                  box-sizing: border-box;
                }

                .poke-card-pink-footer p {
                  margin: 0;
                  font-size: 13px;
                  color: #4a2433;
                }
                """;
            AddCssOnce("/* poke-card-pink */", cardCss);
        }

        private void GridRow_Click_1(object sender, EventArgs e)
        {
            EnsureHtmlTab();

            string gridHtml = """
                <div class="grid-row">
                  
                </div>
                """;
            textBox1.AddText(gridHtml);

            string gridCss = """
                /* grid-row */
                .grid-row {
                  display: flex;
                  justify-content: space-between;
                  gap: 10px;
                  margin-bottom: 20px;
                }

     
                """;
            AddCssOnce("/* grid-row */", gridCss);
        }
    }
}
