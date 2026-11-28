using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Trixie_final
{
    public partial class Form1
    {

        private void OpenProjectFolder()
        {
            using var fbd = new FolderBrowserDialog
            {
                Description = "Choose the website folder to open",
                UseDescriptionForTitle = true,
                SelectedPath = projectFolder ?? ""
            };
            if (fbd.ShowDialog(this) != DialogResult.OK) return;
            string folder = fbd.SelectedPath;

            // Warn before replacing anything that has unsaved changes
            SaveCurrentTab();
            var unsaved = pages.Where(p => p.Content != p.SavedContent).Select(p => p.Name).ToList();

            bool cssDirty = cssFilePath != null
                ? !File.Exists(cssFilePath) || File.ReadAllText(cssFilePath) != cssContent
                : cssContent.Length > 0;
            if (cssDirty) unsaved.Add(cssName);

            if (unsaved.Count > 0)
            {
                var answer = MessageBox.Show(this,
                    "These have unsaved changes and will be lost:\n\n" + string.Join("\n", unsaved) +
                    "\n\nOpen another project anyway?",
                    "Open project", MessageBoxButtons.YesNo, MessageBoxIcon.Warning);
                if (answer != DialogResult.Yes) return;
            }

            // Every HTML file in the folder, index.html first
            List<string> htmlFiles;
            try
            {
                htmlFiles = Directory.GetFiles(folder)
                    .Where(f => f.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
                                f.EndsWith(".htm", StringComparison.OrdinalIgnoreCase))
                    .OrderBy(f => !Path.GetFileName(f).Equals("index.html", StringComparison.OrdinalIgnoreCase))
                    .ThenBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not read that folder:\n" + ex.Message,
                    "Open project", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // Close the old project
            ShowEditor();
            foreach (var p in pages.ToList()) RemovePage(p, out _);
            activePage = null;
            currentTab = "HTML";              // set before anything activates, so the old editor text isn't saved into the new CSS
            cssContent = "";
            cssFilePath = null;
            lock (assetLock) { knownAssets.Clear(); }

            // Open the new one: the folder first, so the preview can serve its images
            SetProjectFolder(folder);

            foreach (var file in htmlFiles)
            {
                try { AddPage(Path.GetFileName(file), file, File.ReadAllText(file), activate: false); }
                catch { /* skip a file that can't be read */ }
            }

            string? cssPath = FindProjectCss(folder, htmlFiles);
            if (cssPath != null)
            {
                try { LoadCssFile(cssPath); }
                catch { cssPath = null; }
            }

            if (pages.Count == 0)
                AddPage("index.html", null, "");          // an empty folder starts with a blank page
            else
                ActivatePage(pages[0]);

            // Images are served from the folder by the preview, so there is nothing to open, but count them
            int images = 0;
            try
            {
                string[] imageExts = { ".png", ".jpg", ".jpeg", ".gif", ".svg", ".webp", ".avif", ".ico", ".bmp" };
                var options = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 };
                images = Directory.EnumerateFiles(folder, "*.*", options)
                    .Count(f => imageExts.Contains(Path.GetExtension(f).ToLower()));
            }
            catch { }

            ShowSaved("Opened " + htmlFiles.Count + (htmlFiles.Count == 1 ? " page" : " pages") +
                      (cssPath != null ? " + " + Path.GetFileName(cssPath) : "") +
                      ", " + images + (images == 1 ? " image" : " images"));
        }

        // The site's one CSS file: what the pages link to, else style.css, else any .css in the folder
        private string? FindProjectCss(string folder, List<string> htmlFiles)
        {
            foreach (var html in htmlFiles)
            {
                try
                {
                    var m = Regex.Match(File.ReadAllText(html), "<link[^>]*href\\s*=\\s*\"([^\"]+\\.css)\"", RegexOptions.IgnoreCase);
                    if (m.Success && !m.Groups[1].Value.Contains("://"))
                    {
                        string candidate = Path.GetFullPath(Path.Combine(folder, m.Groups[1].Value.TrimStart('/')));
                        if (File.Exists(candidate)) return candidate;
                    }
                }
                catch { }
            }

            string style = Path.Combine(folder, "style.css");
            if (File.Exists(style)) return style;

            return Directory.GetFiles(folder, "*.css")
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }
        private readonly System.Windows.Forms.Timer savedTimer = new() { Interval = 2000 };
        private string? titleBeforeSave;

        // Briefly shows a message in the title bar so you can see a save happened
        private void ShowSaved(string message)
        {
            titleBeforeSave ??= Text;
            Text = message;
            savedTimer.Stop();
            savedTimer.Tick -= RestoreTitle;
            savedTimer.Tick += RestoreTitle;
            savedTimer.Start();
        }

        private void RestoreTitle(object? sender, EventArgs e)
        {
            savedTimer.Stop();
            if (titleBeforeSave != null)
            {
                Text = titleBeforeSave;
                titleBeforeSave = null;
            }
        }

        // Where a file with no path yet gets saved: the website folder, under its current name
        private string? PathInProjectFolder(string fileName)
        {
            return projectFolder != null && Directory.Exists(projectFolder)
                ? Path.Combine(projectFolder, fileName)
                : null;
        }

        private bool ConfirmOverwrite(string path)
        {
            if (!File.Exists(path)) return true;
            return MessageBox.Show(this,
                Path.GetFileName(path) + " already exists in that folder. Replace it?",
                "Save", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        // Saves one page under its current name. Returns false if you cancelled.
        private bool SavePage(Page page)
        {
            string? target = page.FilePath;

            if (target == null)
            {
                target = PathInProjectFolder(page.Name);

                if (target == null)
                {
                    target = AskSavePath(page.Name);          // no website folder known yet
                    if (target == null) return false;

                    string newName = Path.GetFileName(target);
                    if (pages.Any(p => p != page && p.Name.Equals(newName, StringComparison.OrdinalIgnoreCase)))
                    {
                        MessageBox.Show(this, "A page named " + newName + " is already open.",
                            "Save", MessageBoxButtons.OK, MessageBoxIcon.Information);
                        return false;
                    }
                    page.Name = newName;
                    if (page.Item != null) page.Item.Text = newName;
                }
                else if (!ConfirmOverwrite(target))
                {
                    return false;
                }
            }

            File.WriteAllText(target, page.Content);
            page.FilePath = target;
            page.SavedContent = page.Content;
            if (page.Item != null) page.Item.ToolTipText = target;
            SetProjectFolder(Path.GetDirectoryName(target));
            return true;
        }

        // Saves the shared CSS file under its current name. Returns false if you cancelled.
        private bool SaveCss()
        {
            string? path = cssFilePath;

            if (path == null)
            {
                path = PathInProjectFolder(cssName);

                if (path == null)
                {
                    path = AskSavePath(cssName);
                    if (path == null) return false;
                }
                else if (!ConfirmOverwrite(path))
                {
                    return false;
                }
            }

            File.WriteAllText(path, cssContent);
            cssFilePath = path;
            SetProjectFolder(Path.GetDirectoryName(path));
            return true;
        }

        // Ctrl+S: save whatever is in the editor (the current page, or the CSS)
        private void SaveCurrentFile()
        {
            SaveCurrentTab();

            if (currentTab == "CSS")
            {
                if (SaveCss()) ShowSaved("Saved " + cssName);
                return;
            }

            if (activePage != null && SavePage(activePage))
                ShowSaved("Saved " + activePage.Name);
        }

        // Ctrl+Shift+S: save every open page and the CSS, each under its current name in its current folder
        private void SaveAllFiles()
        {
            SaveCurrentTab();

            // Files that have never been saved go in the website folder, so ask for one if there isn't one yet
            bool needsFolder = pages.Any(p => p.FilePath == null) || (cssFilePath == null && cssContent.Length > 0);
            if (needsFolder && (projectFolder == null || !Directory.Exists(projectFolder)))
            {
                using var fbd = new FolderBrowserDialog
                {
                    Description = "Choose the folder to save your files in",
                    UseDescriptionForTitle = true
                };
                if (fbd.ShowDialog(this) != DialogResult.OK) return;
                SetProjectFolder(fbd.SelectedPath);
            }

            int saved = 0;

            foreach (var page in pages.ToList())
                if (SavePage(page)) saved++;

            if ((cssFilePath != null || cssContent.Length > 0) && SaveCss())
                saved++;

            ShowSaved("Saved " + saved + (saved == 1 ? " file" : " files"));
        }
        private readonly List<Page> pages = new();
        private readonly object pageLock = new();
        private Page? activePage;

        private string cssContent = "";              // one CSS file shared by every page
        private string? cssFilePath;
        private string cssName => cssFilePath != null ? Path.GetFileName(cssFilePath) : "style.css";

        private string currentTab = "HTML";          // "HTML" = the active page, "CSS" = the shared stylesheet

        private Font normalFont = SystemFonts.MenuFont ?? Control.DefaultFont;
        private Font boldFont = SystemFonts.MenuFont ?? Control.DefaultFont;
        private readonly ContextMenuStrip pageMenu = new();
        private Page? pageMenuTarget;

        private HttpListener? listener;
        private const string BaseUrl = "http://localhost:5050/";

        // Auto-complete word lists (keep alphabetical; Scintilla expects sorted lists)
        private const string HtmlTags =
            "a body br button div footer form h1 h2 h3 head header hr html img input label li link main meta nav ol p script section span style table td th title tr ul";
        private const string HtmlAttributes =
            "alt class height href id name placeholder rel src style target title type value width";
        private const string CssProperties =
            "align-items background background-color border border-radius box-sizing color cursor display flex flex-direction font-family font-size font-weight gap height justify-content margin margin-bottom max-width opacity overflow padding position text-align text-decoration top transform width z-index";

        private static readonly HashSet<string> VoidTags =
            new(StringComparer.OrdinalIgnoreCase) { "img", "br", "hr", "input", "meta", "link" };

        private string autoCKind = "";   // which popup is showing: "tag", "attr" or "css"

        // The website's folder: the preview serves images (and anything else) from here
        private static readonly string ProjectFolderFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Trixie-final", "projectfolder.txt");

        private readonly object assetLock = new();
        private string? projectFolder;
        private readonly Dictionary<string, string> knownAssets = new();   // "/photo.jpg" -> full path, for images picked from elsewhere

        private void SaveCurrentTab()
        {
            if (currentTab == "HTML")
            {
                if (activePage != null) activePage.Content = textBox1.Text;
            }
            else if (currentTab == "CSS")
            {
                cssContent = textBox1.Text;
            }
        }
        private void Form1_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.Alt && e.KeyCode == Keys.A)
            {
                RemoveExtraDivTags();
                e.SuppressKeyPress = true;
            }
        }
        private void RemoveExtraDivTags()
        {
            string html = textBox1.Text; // Your Scintilla control

            int openDivs = Regex.Matches(html, @"<div\b[^>]*>",
                RegexOptions.IgnoreCase).Count;

            int closeDivs = Regex.Matches(html, @"</div>",
                RegexOptions.IgnoreCase).Count;

            int extraClosings = closeDivs - openDivs;

            if (extraClosings <= 0)
                return;

            MatchCollection closingTags =
                Regex.Matches(html, @"</div>", RegexOptions.IgnoreCase);

            for (int i = closingTags.Count - 1; i >= 0 && extraClosings > 0; i--)
            {
                html = html.Remove(
                    closingTags[i].Index,
                    closingTags[i].Length);

                extraClosings--;
            }

            textBox1.Text = html;
        }

    } 
}