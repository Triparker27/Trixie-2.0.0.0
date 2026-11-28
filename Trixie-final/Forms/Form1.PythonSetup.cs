using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Python.Runtime;

namespace Trixie_final
{
    // Finds Python on this computer (no fixed path), and when there is none, offers to install the
    // latest one with winget in a terminal window. The window closes by itself when the install is done,
    // and Trixie then starts its diagnostics and server without needing a restart.
    public partial class Form1
    {
        private sealed record PythonInstall(string Exe, string Dll, int Version);

        private PythonInstall? pythonInstall;
        private bool pythonInstalling;

        // Looks in the usual places and returns the newest Python that has both python.exe and pythonXY.dll
        private static PythonInstall? FindPython()
        {
            var folders = new List<string>();

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            AddMatching(folders, Path.Combine(local, "Python"), "pythoncore-*");          // Python install manager
            AddMatching(folders, Path.Combine(local, "Programs", "Python"), "Python3*");  // python.org / winget (this user)
            AddMatching(folders, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Python3*");
            AddMatching(folders, Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Python3*");

            // Anything on the PATH (the Microsoft Store shortcut in WindowsApps is not a real Python)
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                if (dir.Contains("WindowsApps", StringComparison.OrdinalIgnoreCase)) continue;
                folders.Add(dir.Trim().Trim('"'));
            }

            PythonInstall? best = null;

            foreach (string folder in folders.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    string exe = Path.Combine(folder, "python.exe");
                    if (!File.Exists(exe)) continue;

                    foreach (string dll in Directory.GetFiles(folder, "python3*.dll"))
                    {
                        var m = Regex.Match(Path.GetFileName(dll), @"^python3(\d+)\.dll$", RegexOptions.IgnoreCase);
                        if (!m.Success) continue;

                        int version = int.Parse(m.Groups[1].Value);
                        if (best == null || version > best.Version)
                            best = new PythonInstall(exe, dll, version);
                    }
                }
                catch { /* unreadable folder: skip it */ }
            }

            return best;
        }

        private static void AddMatching(List<string> folders, string root, string pattern)
        {
            try
            {
                if (Directory.Exists(root))
                    folders.AddRange(Directory.GetDirectories(root, pattern));
            }
            catch { }
        }

        // Called once the window is showing: when there is no Python, ask whether to install it
        private void OfferPythonInstall()
        {
            if (pythonInstall != null || pythonInstalling) return;

            var answer = MessageBox.Show(this,
                "Python was not found on this computer.\n\n" +
                "Trixie uses Python for the automatic error checking and for the live server (phones).\n\n" +
                "Install the latest Python now? A terminal window will show the progress and close by itself when it is done.",
                "Python needed", MessageBoxButtons.YesNo, MessageBoxIcon.Question);

            if (answer == DialogResult.Yes) InstallPython();
        }

        private void InstallPython()
        {
            string script = Path.Combine(Path.GetTempPath(), "trixie-install-python.ps1");

            File.WriteAllText(script, """
                $Host.UI.RawUI.WindowTitle = 'Installing Python for Trixie'
                if (-not (Get-Command winget -ErrorAction SilentlyContinue)) {
                    Write-Host 'winget is not available on this computer.'
                    Start-Sleep -Seconds 3
                    exit 2
                }
                Write-Host 'Looking for the latest Python...'
                $ids = winget search Python.Python.3 --source winget --accept-source-agreements |
                    Select-String -Pattern 'Python\.Python\.3\.\d+' -AllMatches |
                    ForEach-Object { $_.Matches.Value } | Sort-Object -Unique
                $latest = $ids | Sort-Object { [version]($_ -replace 'Python\.Python\.', '') } | Select-Object -Last 1
                if (-not $latest) {
                    Write-Host 'Could not find a Python package.'
                    Start-Sleep -Seconds 3
                    exit 3
                }
                Write-Host "Installing $latest ..."
                winget install -e --id $latest --scope user --silent --accept-package-agreements --accept-source-agreements
                exit $LASTEXITCODE
                """);

            try
            {
                var info = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    UseShellExecute = false,
                    CreateNoWindow = false      // the terminal is visible while it works and closes when the script ends
                };
                info.ArgumentList.Add("-NoProfile");
                info.ArgumentList.Add("-ExecutionPolicy");
                info.ArgumentList.Add("Bypass");
                info.ArgumentList.Add("-File");
                info.ArgumentList.Add(script);

                var process = new Process { StartInfo = info, EnableRaisingEvents = true };
                process.Exited += (s, e) =>
                {
                    try { File.Delete(script); } catch { }
                    if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(AfterPythonInstall));
                };

                pythonInstalling = true;
                process.Start();
                ShowSaved("Installing Python...");
            }
            catch (Exception ex)
            {
                pythonInstalling = false;
                MessageBox.Show(this, "Could not start the installer:\n" + ex.Message +
                    "\n\nInstall Python from python.org, then restart Trixie.",
                    "Python", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        // The terminal has closed: look for Python again and start everything that needed it
        private void AfterPythonInstall()
        {
            pythonInstalling = false;
            InitPython();

            if (pyScope == null)
            {
                MessageBox.Show(this,
                    "Python still could not be started.\n\n" + pythonError +
                    "\n\nInstall Python from python.org, then restart Trixie.",
                    "Python", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            ShowSaved("Python is ready");
            RunAutoDiagnostics();

            if (pythonServerEnabled && webView.Visible) StartPythonServer();
            UpdateServerLight();
        }
    }
}
