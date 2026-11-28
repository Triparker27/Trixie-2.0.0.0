using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using ScintillaNET;

namespace Trixie_final
{
    // The right-hand side of the window: the INSERT panel on top and a SETTINGS panel underneath it.
    // Both live inside one column (rightColumn) that slides in and out with Ctrl+Alt+Z
    // (the animation is SlideTimer_Tick in Form1.cs). Drag the thin bar between the two panels
    // to change how tall each one is. Both panels scroll with the mouse wheel.
    public partial class Form1
    {
        private Panel rightColumn = null!;
        private Panel settingsPanel = null!;

        private void SetupRightColumn()
        {
            // The column takes the place sidePanel used to have on the form, and starts hidden (width 0)
            rightColumn = new Panel { Name = "rightColumn", Dock = DockStyle.Right, Width = 0 };
            Controls.Add(rightColumn);

            BuildSettingsPanel();

            var splitter = new Splitter
            {
                Dock = DockStyle.Top,
                Height = 5,
                BackColor = SystemColors.GrayText
            };

            // Moving sidePanel into the column also takes it off the form.
            // The one added LAST is docked first, so sidePanel goes in last: it takes the top part,
            // then the splitter, and the settings panel fills what is left underneath.
            rightColumn.Controls.Add(settingsPanel);
            rightColumn.Controls.Add(splitter);
            rightColumn.Controls.Add(sidePanel);

            sidePanel.Dock = DockStyle.Top;
            sidePanel.Height = Math.Max(250, (int)(ClientSize.Height * 0.6));
            sidePanel.AutoScroll = true;

            // Same place in the docking order that sidePanel had (after the menu bar and toolbar)
            rightColumn.SendToBack();

            // Docked controls only scroll when the panel is told how tall its contents are
            SizeScrollArea(sidePanel);
            SizeScrollArea(settingsPanel);

            EnableWheelScroll(sidePanel);
            EnableWheelScroll(settingsPanel);
        }

        private const int PreviewPort = 5050;    // the built-in F12 preview listens here (see BaseUrl), so the Python server cannot
        private const int BaseFontSize = 11;    // the editor's font size at 100% (see SetupEditor in Form1.Editor.cs)

        private void BuildSettingsPanel()
        {
            settingsPanel = new Panel
            {
                Name = "settingsPanel",
                Dock = DockStyle.Fill,
                AutoScroll = true,
                BackColor = sidePanel.BackColor
            };

            LoadServerSetting();
            LoadPortSetting();

            // ---- Server port: a checkbox, and a number box that is only usable while it is checked
            var portRow = new Panel { Dock = DockStyle.Top, Height = 38 };
            var portLabel = new Label
            {
                Location = new Point(0, 0),
                Size = new Size(60, 38),
                Text = "Port",
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(24, 0, 0, 0),
                ForeColor = Color.Black
            };
            var portInput = new NumericUpDown
            {
                Location = new Point(64, 7),
                Width = 84,
                Minimum = 1024,
                Maximum = 65535,
                Value = Math.Clamp(customServerPort, 1024, 65535),
                Enabled = useCustomPort
            };
            var portApply = new Button
            {
                Location = new Point(156, 6),
                Size = new Size(70, 26),
                Text = "Apply",
                FlatStyle = FlatStyle.Flat,
                Enabled = useCustomPort
            };
            portRow.Controls.Add(portLabel);
            portRow.Controls.Add(portInput);
            portRow.Controls.Add(portApply);

            var portBox = new CheckBox
            {
                Dock = DockStyle.Top,
                Height = 30,
                Text = "Use another port (default " + DefaultServerPort + ")",
                Checked = useCustomPort,
                Padding = new Padding(8, 0, 0, 0),
                ForeColor = Color.Black
            };

            void ApplyPort()
            {
                bool wantCustom = portBox.Checked;
                int port = (int)portInput.Value;

                if (wantCustom && port == PreviewPort)
                {
                    MessageBox.Show(this, "Port " + PreviewPort + " is used by the built-in preview. Choose another one.",
                        "Server port", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }

                bool wasRunning = pythonServer != null && !pythonServer.HasExited;

                useCustomPort = wantCustom;
                customServerPort = port;
                SavePortSetting();

                // A running server has to restart to move to the new port
                StopPythonServer();
                if (wasRunning && pythonServerEnabled) StartPythonServer();

                UpdateServerLight();
            }

            portBox.CheckedChanged += (s, e) =>
            {
                portInput.Enabled = portApply.Enabled = portBox.Checked;
                ApplyPort();                                   // unchecking goes back to the default port
            };
            portApply.Click += (s, e) => ApplyPort();

            // ---- Server on / off
            var serverBox = new CheckBox
            {
                Dock = DockStyle.Top,
                Height = 30,
                Text = "Run the Python server (for phones)",
                Checked = pythonServerEnabled,
                Padding = new Padding(8, 0, 0, 0),
                ForeColor = Color.Black
            };
            serverBox.CheckedChanged += (s, e) =>
            {
                pythonServerEnabled = serverBox.Checked;
                SaveServerSetting();

                if (!pythonServerEnabled)
                    StopPythonServer();                  // switching it off stops a running server
                else if (webView.Visible)
                    StartPythonServer();                 // switching it on while previewing starts it now

                UpdateServerLight();
            };

            var serverSection = new Label
            {
                Dock = DockStyle.Top,
                Height = 15,
                Text = "SERVER",
                BackColor = Color.MediumSlateBlue,
                ForeColor = SystemColors.InactiveCaptionText
            };

            // ---- Zoom: [ - ]  100%  [ + ]  [reset], shown as a percentage
            var zoomRow = new Panel { Dock = DockStyle.Top, Height = 38 };
            var zoomLabel = new Label
            {
                Location = new Point(0, 0),
                Size = new Size(100, 38),
                Text = "Editor zoom",
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(8, 0, 0, 0),
                ForeColor = Color.Black
            };
            var zoomOut = new Button { Location = new Point(104, 5), Size = new Size(30, 28), Text = "−", FlatStyle = FlatStyle.Flat };
            var zoomPercent = new Label
            {
                Location = new Point(138, 0),
                Size = new Size(58, 38),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                ForeColor = Color.Black
            };
            var zoomIn = new Button { Location = new Point(200, 5), Size = new Size(30, 28), Text = "+", FlatStyle = FlatStyle.Flat };
            var zoomReset = new Button { Location = new Point(236, 5), Size = new Size(46, 28), Text = "100%", FlatStyle = FlatStyle.Flat };

            // Scintilla zooms in whole points, so the percentage is worked out from the real font size
            void ShowZoom() =>
                zoomPercent.Text = (int)Math.Round((BaseFontSize + textBox1.Zoom) * 100.0 / BaseFontSize) + "%";

            zoomOut.Click += (s, e) => { textBox1.Zoom = Math.Max(-10, textBox1.Zoom - 1); ShowZoom(); };
            zoomIn.Click += (s, e) => { textBox1.Zoom = Math.Min(20, textBox1.Zoom + 1); ShowZoom(); };
            zoomReset.Click += (s, e) => { textBox1.Zoom = 0; ShowZoom(); };
            textBox1.UpdateUI += (s, e) => ShowZoom();      // also follows Ctrl + mouse wheel zooming
            ShowZoom();

            zoomRow.Controls.Add(zoomLabel);
            zoomRow.Controls.Add(zoomOut);
            zoomRow.Controls.Add(zoomPercent);
            zoomRow.Controls.Add(zoomIn);
            zoomRow.Controls.Add(zoomReset);

            var wrap = new CheckBox
            {
                Dock = DockStyle.Top,
                Height = 30,
                Text = "Word wrap",
                Padding = new Padding(8, 0, 0, 0),
                ForeColor = Color.Black
            };
            wrap.CheckedChanged += (s, e) =>
                textBox1.WrapMode = wrap.Checked ? WrapMode.Word : WrapMode.None;

            var section = new Label
            {
                Dock = DockStyle.Top,
                Height = 15,
                Text = "EDITOR",
                BackColor = Color.MediumSlateBlue,
                ForeColor = SystemColors.InactiveCaptionText
            };

            var header = new Label
            {
                Dock = DockStyle.Top,
                Height = 40,
                Text = "SETTINGS",
                Font = new Font("Sylfaen", 18F, FontStyle.Bold, GraphicsUnit.Point),
                ForeColor = SystemColors.ButtonFace,
                BackColor = SystemColors.GrayText,
                TextAlign = ContentAlignment.MiddleCenter
            };

            // Added bottom-to-top: the last one added ends up at the very top
            settingsPanel.Controls.Add(portRow);
            settingsPanel.Controls.Add(portBox);
            settingsPanel.Controls.Add(serverBox);
            settingsPanel.Controls.Add(serverSection);
            settingsPanel.Controls.Add(zoomRow);
            settingsPanel.Controls.Add(wrap);
            settingsPanel.Controls.Add(section);
            settingsPanel.Controls.Add(header);
        }

        // The server on/off choice is kept in a small file so it is the same next time the app starts
        private static readonly string ServerSettingFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Trixie-final", "pythonserver.txt");

        // 0 (or no file) = the default port; any other number = that port
        private static readonly string PortSettingFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Trixie-final", "pythonport.txt");

        private void LoadPortSetting()
        {
            try
            {
                if (File.Exists(PortSettingFile) && int.TryParse(File.ReadAllText(PortSettingFile).Trim(), out int port)
                    && port >= 1024 && port <= 65535)
                {
                    useCustomPort = true;
                    customServerPort = port;
                }
            }
            catch { /* no saved port: use the default */ }
        }

        private void SavePortSetting()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(PortSettingFile)!);
                File.WriteAllText(PortSettingFile, useCustomPort ? customServerPort.ToString() : "0");
            }
            catch { /* not worth crashing over */ }
        }

        private void LoadServerSetting()
        {
            try
            {
                if (File.Exists(ServerSettingFile))
                    pythonServerEnabled = File.ReadAllText(ServerSettingFile).Trim() != "0";
            }
            catch { /* no saved setting: leave it on */ }
        }

        private void SaveServerSetting()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ServerSettingFile)!);
                File.WriteAllText(ServerSettingFile, pythonServerEnabled ? "1" : "0");
            }
            catch { /* not worth crashing over */ }
        }

        // Tells a panel full of top-docked controls how tall its contents are, so the scroll bar appears
        private static void SizeScrollArea(Panel panel)
        {
            int height = 0;
            foreach (Control c in panel.Controls)
            {
                if (c.Dock == DockStyle.Top) height += c.Height;
            }

            panel.AutoScrollMinSize = new Size(0, height);
        }

        // Mouse wheel scrolling that works while the pointer is over any button or label in the panel
        private static void EnableWheelScroll(ScrollableControl panel)
        {
            void Hook(Control c)
            {
                c.MouseWheel += (s, e) =>
                {
                    int y = -panel.AutoScrollPosition.Y - e.Delta / 2;    // half a notch of 120 = 60 pixels
                    panel.AutoScrollPosition = new Point(0, Math.Max(0, y));

                    if (e is HandledMouseEventArgs h) h.Handled = true;    // stops the number box changing its value
                };

                foreach (Control child in c.Controls) Hook(child);
            }

            foreach (Control c in panel.Controls) Hook(c);
        }
    }
}
