using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace Trixie_final
{
    // The Python server does not serve your folder on the disk. It serves a LIVE COPY in the Windows temp
    // folder that follows what is in the editor:
    //
    //   * every page and the CSS are written to the copy from the editor, about 30 ms after each
    //     keystroke, even when they have never been saved;
    //   * images and the rest of the website folder are copied in too, so relative links keep working;
    //   * a tiny script is added to the pages in the copy only (never to your own files). It checks for
    //     changes about eight times a second: a change to a page reloads it, a change to the CSS swaps the
    //     stylesheet without reloading. Open the site on your phone and it updates as you type.
    //
    // The copy is deleted when the application closes.
    public partial class Form1
    {
        private static readonly string LiveDir = Path.Combine(Path.GetTempPath(), "Trixie-final", "live");

        private int liveHtmlVersion;
        private int liveCssVersion;
        private string? liveSyncedFolder;
        private bool liveStarted;
        private readonly System.Windows.Forms.Timer liveTimer = new() { Interval = 30 };   // groups very fast typing into one write

        private const long LiveCopyLimit = 300L * 1024 * 1024;     // never copy more than 300 MB of other files

        private static readonly HashSet<string> LiveSkipFolders =
            new(StringComparer.OrdinalIgnoreCase) { ".git", ".vs", "node_modules", "bin", "obj" };

        private const string LiveSnippet = """
            <script>/* live reload, added by Trixie to this temporary copy only */
            (function () {
              var seen = null;
              function check() {
                fetch('/__live.json?' + Date.now(), { cache: 'no-store' })
                  .then(function (r) { return r.json(); })
                  .then(function (v) {
                    if (seen === null) { seen = v; return; }
                    if (v.p && v.p !== seen.p) { location.href = '/' + v.p; return; }
                    if (v.h !== seen.h) { location.reload(); return; }
                    if (v.c !== seen.c) {
                      seen = v;
                      document.querySelectorAll('link[rel~=stylesheet]').forEach(function (l) {
                        var u = new URL(l.href); u.searchParams.set('_live', v.c); l.href = u.href;
                      });
                    }
                  }).catch(function () {});
              }
              setInterval(check, 120);
            })();
            </script>
            """;

        // Call once from the constructor
        private void SetupLiveServer()
        {
            liveTimer.Tick += (s, e) =>
            {
                liveTimer.Stop();
                WriteLiveCurrent();
            };

            // Every change restarts a 30 ms countdown; when typing pauses for that long the file is written.
            // Insert and Delete are also watched, because text added by the insert buttons (AddText) and
            // text replaced by code is not always reported as a TextChanged.
            textBox1.TextChanged += (s, e) => ScheduleLiveWrite();
            textBox1.Insert += (s, e) => ScheduleLiveWrite();
            textBox1.Delete += (s, e) => ScheduleLiveWrite();

            // Changing to another HTML tab makes the browser follow: it stops showing the previous page
            // and shows (and from then on reloads) the one now open in the editor.
            var tabWatch = new System.Windows.Forms.Timer { Interval = 150 };
            tabWatch.Tick += (s, e) =>
            {
                string key = currentTab + "|" + (activePage?.Name ?? "") + "|" + (activePage?.FilePath ?? "");
                if (key == liveTabKey) return;
                liveTabKey = key;
                if (PythonServerRunning()) WriteLiveCurrent(forcePage: true);
            };
            tabWatch.Start();
        }

        private string liveTabKey = "";
        private string livePagePath = "";      // the page the browser should be showing, as a web address

        private bool liveCssDirty;      // the CSS changed without being the text in the editor (insert buttons)

        private void ScheduleLiveWrite(bool css = false)
        {
            if (css) liveCssDirty = true;
            if (!PythonServerRunning()) return;

            liveTimer.Stop();
            liveTimer.Start();
        }

        private bool PythonServerRunning()
        {
            try { return pythonServer != null && !pythonServer.HasExited; }
            catch { return false; }
        }

        // Builds the whole live copy: website folder files first, then every page and the CSS from the editor
        private void SyncLiveFolder()
        {
            try
            {
                Directory.CreateDirectory(LiveDir);

                string? folder = projectFolder != null && Directory.Exists(projectFolder) ? projectFolder : null;

                // First time this session, or a different website folder: start from an empty copy
                if (!liveStarted || !string.Equals(folder, liveSyncedFolder, StringComparison.OrdinalIgnoreCase))
                {
                    ClearLiveFolder();
                    liveStarted = true;
                }
                liveSyncedFolder = folder;

                if (folder != null)
                {
                    long budget = LiveCopyLimit;
                    CopyTree(folder, LiveDir, 0, ref budget);
                }

                SaveCurrentTab();

                List<Page> snapshot;
                lock (pageLock) { snapshot = pages.ToList(); }

                foreach (var page in snapshot)
                    WriteLiveFile(LiveRelPath(page.FilePath, page.Name), page.Content, isHtml: true);

                if (cssFilePath != null || cssContent.Length > 0)
                    WriteLiveFile(LiveRelPath(cssFilePath, cssName), cssContent, isHtml: false);

                liveHtmlVersion++;      // open browsers reload once
                liveCssVersion++;
                WriteLiveVersion();
            }
            catch { /* the live copy is a convenience; never crash the editor over it */ }
        }

        // Writes just the page or the stylesheet that is showing in the editor
        private void WriteLiveCurrent(bool forcePage = false)
        {
            if (!PythonServerRunning()) return;

            try
            {
                SaveCurrentTab();

                // The stylesheet: when it is showing, or when a button added CSS behind the scenes
                if (currentTab == "CSS" || liveCssDirty)
                {
                    WriteLiveFile(LiveRelPath(cssFilePath, cssName), cssContent, isHtml: false);
                    liveCssVersion++;
                    liveCssDirty = false;
                }

                // The page being edited
                if (activePage != null && (currentTab == "HTML" || forcePage))
                {
                    WriteLiveFile(LiveRelPath(activePage.FilePath, activePage.Name), activePage.Content, isHtml: true);
                    if (currentTab == "HTML") liveHtmlVersion++;
                }

                WriteLiveVersion();
            }
            catch { /* try again on the next keystroke */ }
        }

        // The file's place inside the website folder (so "css/style.css" stays in its sub-folder),
        // or just its name when it is not saved yet or lives somewhere else
        private string LiveRelPath(string? filePath, string name)
        {
            if (filePath != null && projectFolder != null)
            {
                try
                {
                    string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(projectFolder)) + Path.DirectorySeparatorChar;
                    string full = Path.GetFullPath(filePath);
                    if (full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                        return full.Substring(root.Length);
                }
                catch { /* fall back to the plain name */ }
            }

            return name;
        }

        private void WriteLiveFile(string relativePath, string content, bool isHtml)
        {
            string root = Path.GetFullPath(LiveDir) + Path.DirectorySeparatorChar;
            string dest = Path.GetFullPath(Path.Combine(root, relativePath));
            if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return;     // stay inside the copy

            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

            string text = isHtml ? InjectLiveSnippet(content) : content;
            WriteAtomically(dest, text);
        }

        // Writes to a side file and swaps it in, so the server never sends a half-written page
        private static void WriteAtomically(string dest, string text)
        {
            string temp = dest + ".writing~";
            try
            {
                File.WriteAllText(temp, text, new UTF8Encoding(false));
                File.Move(temp, dest, overwrite: true);
            }
            catch (IOException)
            {
                File.WriteAllText(dest, text, new UTF8Encoding(false));       // the server had it open; write directly
                try { File.Delete(temp); } catch { }
            }
        }

        private static string InjectLiveSnippet(string html)
        {
            if (html.Contains("__live.json", StringComparison.Ordinal)) return html;

            int body = html.LastIndexOf("</body>", StringComparison.OrdinalIgnoreCase);
            return body >= 0
                ? html.Insert(body, LiveSnippet + "\n")
                : html + "\n" + LiveSnippet + "\n";
        }

        private void WriteLiveVersion()
        {
            // "p" is the page open in the editor; browsers move to it when it changes (the CSS tab keeps the last page)
            if (activePage != null)
            {
                string rel = LiveRelPath(activePage.FilePath, activePage.Name).Replace('\\', '/');
                livePagePath = string.Join("/", rel.Split('/').Select(Uri.EscapeDataString));
            }

            WriteAtomically(Path.Combine(LiveDir, "__live.json"),
                "{\"h\":" + liveHtmlVersion + ",\"c\":" + liveCssVersion + ",\"p\":\"" + livePagePath + "\"}");
        }

        // Copies the website folder (images and everything else) into the live copy, skipping files that are unchanged
        private static void CopyTree(string from, string to, int depth, ref long budget)
        {
            if (depth > 6 || budget <= 0) return;

            Directory.CreateDirectory(to);

            foreach (string file in Directory.GetFiles(from))
            {
                try
                {
                    var source = new FileInfo(file);
                    if (source.Length > 50L * 1024 * 1024) continue;

                    string dest = Path.Combine(to, source.Name);
                    var existing = new FileInfo(dest);
                    if (existing.Exists && existing.Length == source.Length &&
                        existing.LastWriteTimeUtc == source.LastWriteTimeUtc)
                        continue;

                    budget -= source.Length;
                    if (budget <= 0) return;

                    File.Copy(file, dest, overwrite: true);
                }
                catch { /* a file that is locked or unreadable is just left out */ }
            }

            foreach (string dir in Directory.GetDirectories(from))
            {
                if (LiveSkipFolders.Contains(Path.GetFileName(dir))) continue;

                try { CopyTree(dir, Path.Combine(to, Path.GetFileName(dir)), depth + 1, ref budget); }
                catch { }
            }
        }

        // Empties the live copy but keeps the folder itself (the server is running inside it)
        private static void ClearLiveFolder()
        {
            try
            {
                foreach (string entry in Directory.GetFileSystemEntries(LiveDir))
                {
                    try
                    {
                        if (Directory.Exists(entry)) Directory.Delete(entry, true);
                        else File.Delete(entry);
                    }
                    catch { }
                }
            }
            catch { }
        }

        // When the application closes (after the server has been stopped)
        private static void DeleteLiveFolder()
        {
            try { Directory.Delete(LiveDir, true); }
            catch { /* something still had it open; it is only a temp folder */ }
        }
    }
}
