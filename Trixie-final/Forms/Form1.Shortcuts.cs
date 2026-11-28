using System;
using System.Windows.Forms;

namespace Trixie_final
{
    // Every application keyboard shortcut lives here (the Scintilla editor's own shortcuts are
    // switched off in DisableEditorShortcuts() in Form1.Editor.cs so they never get in the way).
    //
    //   Ctrl+Shift+A   choose a website folder: opens every HTML file as a button + the one CSS file
    //   Ctrl+Alt+X     open file(s)
    //   Ctrl+Alt+Z     slide the insert panel in / out
    //   Ctrl+Alt+D     slide the bottom panel up / down
    //   F12            preview <-> editor
    //   Ctrl+H         next page            Ctrl+Shift+H   previous page
    //   Ctrl+G         the shared CSS file
    //   Ctrl+S         save what is in the editor
    //   Ctrl+Shift+S   save every open file
    public partial class Form1
    {
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Shift | Keys.A))      // open a whole website folder
            {
                OpenProjectFolder();
                return true;
            }

            if (keyData == (Keys.Control | Keys.Alt | Keys.X))        // open file(s)
            {
                openToolStripMenuItem_Click(null, EventArgs.Empty);
                return true;
            }

            if (keyData == (Keys.Control | Keys.Alt | Keys.Z))        // slide the insert panel in / out
            {
                panelOpen = !panelOpen;
                slideTimer.Start();
                return true;
            }

            if (keyData == (Keys.Control | Keys.Alt | Keys.D))        // slide the bottom panel up / down
            {
                ToggleBottomPanel();
                return true;
            }

            if (keyData == Keys.F12)                                  // preview <-> editor
            {
                if (webView.Visible)
                    ShowEditor();
                else
                    previewToolStripMenuItem_Click(null, EventArgs.Empty);
                return true;
            }

            if (keyData == (Keys.Control | Keys.H))                   // next page
            {
                NextPage();
                return true;
            }

            if (keyData == (Keys.Control | Keys.Shift | Keys.H))      // previous page
            {
                if (pages.Count > 1 && activePage != null && currentTab == "HTML")
                {
                    int prev = (pages.IndexOf(activePage) - 1 + pages.Count) % pages.Count;
                    ActivatePage(pages[prev]);
                }
                return true;
            }

            if (keyData == (Keys.Control | Keys.G))                   // the shared CSS
            {
                ShowCss();
                return true;
            }

            if (keyData == (Keys.Control | Keys.S))                   // save what is in the editor
            {
                SaveCurrentFile();
                return true;
            }

            if (keyData == (Keys.Control | Keys.Shift | Keys.S))      // save every open file
            {
                SaveAllFiles();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);   // always last
        }
    }
}
