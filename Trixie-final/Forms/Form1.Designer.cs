namespace Trixie_final
{
    partial class Form1
    {
        /// <summary>
        ///  Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        ///  Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        ///  Required method for Designer support - do not modify
        ///  the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            menuStrip1 = new MenuStrip();
            hTMLToolStripMenuItem = new ToolStripMenuItem();
            cSSToolStripMenuItem = new ToolStripMenuItem();
            saveAsToolStripMenuItem = new ToolStripMenuItem();
            openToolStripMenuItem = new ToolStripMenuItem();
            webViewToolStripMenuItem = new ToolStripMenuItem();
            button1 = new ToolStripMenuItem();
            textBox1 = new ScintillaNET.Scintilla();
            sidePanel = new Panel();
            FullPokeCard2 = new Button();
            FullCard = new Button();
            Card = new Button();
            Cards = new Label();
            Slider = new Button();
            ScrollSnap = new Button();
            Carousel = new Label();
            UnorderedList = new Button();
            OrderedList = new Button();
            label4 = new Label();
            button6 = new Button();
            button5 = new Button();
            button4 = new Button();
            GridRow = new Button();
            GridRow1 = new Button();
            Container = new Button();
            label3 = new Label();
            LightNav = new Button();
            DarkNav = new Button();
            label2 = new Label();
            label1 = new Label();
            webView = new Microsoft.Web.WebView2.WinForms.WebView2();
            contextMenuStrip1 = new ContextMenuStrip(components);
            toolStrip1 = new ToolStrip();
            panel1 = new Panel();
            textBox2 = new TextBox();
            button2 = new Button();
            menuStrip1.SuspendLayout();
            sidePanel.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)webView).BeginInit();
            panel1.SuspendLayout();
            SuspendLayout();
            // 
            // menuStrip1
            // 
            menuStrip1.BackColor = SystemColors.WindowFrame;
            menuStrip1.Items.AddRange(new ToolStripItem[] { hTMLToolStripMenuItem, cSSToolStripMenuItem, saveAsToolStripMenuItem, openToolStripMenuItem, webViewToolStripMenuItem, button1 });
            menuStrip1.Location = new Point(0, 0);
            menuStrip1.Name = "menuStrip1";
            menuStrip1.Size = new Size(1311, 24);
            menuStrip1.TabIndex = 0;
            menuStrip1.Text = "menuStrip1";
            // 
            // hTMLToolStripMenuItem
            // 
            hTMLToolStripMenuItem.Name = "hTMLToolStripMenuItem";
            hTMLToolStripMenuItem.Size = new Size(52, 20);
            hTMLToolStripMenuItem.Text = "HTML";
            hTMLToolStripMenuItem.Click += hTMLToolStripMenuItem_Click;
            // 
            // cSSToolStripMenuItem
            // 
            cSSToolStripMenuItem.Name = "cSSToolStripMenuItem";
            cSSToolStripMenuItem.Size = new Size(39, 20);
            cSSToolStripMenuItem.Text = "CSS";
            cSSToolStripMenuItem.Click += cSSToolStripMenuItem_Click;
            // 
            // saveAsToolStripMenuItem
            // 
            saveAsToolStripMenuItem.Name = "saveAsToolStripMenuItem";
            saveAsToolStripMenuItem.Size = new Size(59, 20);
            saveAsToolStripMenuItem.Text = "Save As";
            saveAsToolStripMenuItem.Click += saveAsToolStripMenuItem_Click;
            // 
            // openToolStripMenuItem
            // 
            openToolStripMenuItem.Name = "openToolStripMenuItem";
            openToolStripMenuItem.Size = new Size(12, 20);
            // 
            // webViewToolStripMenuItem
            // 
            webViewToolStripMenuItem.Name = "webViewToolStripMenuItem";
            webViewToolStripMenuItem.Size = new Size(68, 20);
            webViewToolStripMenuItem.Text = "WebView";
            webViewToolStripMenuItem.Click += previewToolStripMenuItem_Click;
            // 
            // button1
            // 
            button1.Name = "button1";
            button1.Size = new Size(76, 20);
            button1.Text = "pythontest";
            button1.Click += button1_Click;
            // 
            // textBox1
            // 
            textBox1.AutoCMaxHeight = 9;
            textBox1.BiDirectionality = ScintillaNET.BiDirectionalDisplayType.Disabled;
            textBox1.CaretForeColor = Color.FromArgb(153, 180, 209);
            textBox1.CaretLineBackColor = Color.Black;
            textBox1.CaretLineVisible = true;
            textBox1.Dock = DockStyle.Fill;
            textBox1.LexerName = null;
            textBox1.Location = new Point(0, 24);
            textBox1.Name = "textBox1";
            textBox1.ScrollWidth = 49;
            textBox1.Size = new Size(1311, 953);
            textBox1.TabIndents = true;
            textBox1.TabIndex = 1;
            textBox1.UseRightToLeftReadingLayout = false;
            textBox1.WrapMode = ScintillaNET.WrapMode.None;
            // 
            // sidePanel
            // 
            sidePanel.AutoScroll = true;
            sidePanel.BackColor = SystemColors.HighlightText;
            sidePanel.Controls.Add(FullPokeCard2);
            sidePanel.Controls.Add(FullCard);
            sidePanel.Controls.Add(Card);
            sidePanel.Controls.Add(Cards);
            sidePanel.Controls.Add(Slider);
            sidePanel.Controls.Add(ScrollSnap);
            sidePanel.Controls.Add(Carousel);
            sidePanel.Controls.Add(UnorderedList);
            sidePanel.Controls.Add(OrderedList);
            sidePanel.Controls.Add(label4);
            sidePanel.Controls.Add(button6);
            sidePanel.Controls.Add(button5);
            sidePanel.Controls.Add(button4);
            sidePanel.Controls.Add(GridRow);
            sidePanel.Controls.Add(GridRow1);
            sidePanel.Controls.Add(Container);
            sidePanel.Controls.Add(label3);
            sidePanel.Controls.Add(LightNav);
            sidePanel.Controls.Add(DarkNav);
            sidePanel.Controls.Add(label2);
            sidePanel.Controls.Add(label1);
            sidePanel.Dock = DockStyle.Right;
            sidePanel.ForeColor = SystemColors.ActiveCaption;
            sidePanel.Location = new Point(1111, 24);
            sidePanel.Name = "sidePanel";
            sidePanel.Size = new Size(200, 953);
            sidePanel.TabIndex = 2;
            sidePanel.Paint += sidePanel_Paint;
            // 
            // FullPokeCard2
            // 
            FullPokeCard2.AllowDrop = true;
            FullPokeCard2.BackColor = SystemColors.ControlLightLight;
            FullPokeCard2.Dock = DockStyle.Top;
            FullPokeCard2.ForeColor = SystemColors.ActiveCaptionText;
            FullPokeCard2.Location = new Point(0, 473);
            FullPokeCard2.Margin = new Padding(0);
            FullPokeCard2.Name = "FullPokeCard2";
            FullPokeCard2.Size = new Size(200, 25);
            FullPokeCard2.TabIndex = 23;
            FullPokeCard2.Text = "FullPokeCard(Pink)";
            FullPokeCard2.UseVisualStyleBackColor = false;
            FullPokeCard2.Click += FullPokeCard2_Click_1;
            // 
            // FullCard
            // 
            FullCard.AllowDrop = true;
            FullCard.BackColor = SystemColors.ControlLightLight;
            FullCard.Dock = DockStyle.Top;
            FullCard.ForeColor = SystemColors.ActiveCaptionText;
            FullCard.Location = new Point(0, 448);
            FullCard.Margin = new Padding(0);
            FullCard.Name = "FullCard";
            FullCard.Size = new Size(200, 25);
            FullCard.TabIndex = 22;
            FullCard.Text = "FullPokeCard(Grey)";
            FullCard.UseVisualStyleBackColor = false;
            FullCard.Click += FullCard_Click;
            // 
            // Card
            // 
            Card.AllowDrop = true;
            Card.BackColor = SystemColors.ControlLightLight;
            Card.Dock = DockStyle.Top;
            Card.ForeColor = SystemColors.ActiveCaptionText;
            Card.Location = new Point(0, 423);
            Card.Margin = new Padding(0);
            Card.Name = "Card";
            Card.Size = new Size(200, 25);
            Card.TabIndex = 21;
            Card.Text = "Card";
            Card.UseVisualStyleBackColor = false;
            Card.Click += Card_Click;
            // 
            // Cards
            // 
            Cards.BackColor = Color.MediumSlateBlue;
            Cards.Dock = DockStyle.Top;
            Cards.ForeColor = SystemColors.InactiveCaptionText;
            Cards.Location = new Point(0, 406);
            Cards.Name = "Cards";
            Cards.Size = new Size(200, 17);
            Cards.TabIndex = 20;
            Cards.Text = "Cards";
            // 
            // Slider
            // 
            Slider.AllowDrop = true;
            Slider.BackColor = SystemColors.ControlLightLight;
            Slider.Dock = DockStyle.Top;
            Slider.ForeColor = SystemColors.ActiveCaptionText;
            Slider.Location = new Point(0, 381);
            Slider.Margin = new Padding(0);
            Slider.Name = "Slider";
            Slider.Size = new Size(200, 25);
            Slider.TabIndex = 19;
            Slider.Text = "Slider";
            Slider.UseVisualStyleBackColor = false;
            Slider.Click += Slider_Click;
            // 
            // ScrollSnap
            // 
            ScrollSnap.AllowDrop = true;
            ScrollSnap.BackColor = SystemColors.ControlLightLight;
            ScrollSnap.Dock = DockStyle.Top;
            ScrollSnap.ForeColor = SystemColors.ActiveCaptionText;
            ScrollSnap.Location = new Point(0, 356);
            ScrollSnap.Margin = new Padding(0);
            ScrollSnap.Name = "ScrollSnap";
            ScrollSnap.Size = new Size(200, 25);
            ScrollSnap.TabIndex = 18;
            ScrollSnap.Text = "ScrollSnap";
            ScrollSnap.UseVisualStyleBackColor = false;
            ScrollSnap.Click += ScrollSnap_Click;
            // 
            // Carousel
            // 
            Carousel.BackColor = Color.MediumSlateBlue;
            Carousel.Dock = DockStyle.Top;
            Carousel.ForeColor = SystemColors.InactiveCaptionText;
            Carousel.Location = new Point(0, 339);
            Carousel.Name = "Carousel";
            Carousel.Size = new Size(200, 17);
            Carousel.TabIndex = 17;
            Carousel.Text = "Carousel";
            // 
            // UnorderedList
            // 
            UnorderedList.AllowDrop = true;
            UnorderedList.BackColor = SystemColors.ControlLightLight;
            UnorderedList.Dock = DockStyle.Top;
            UnorderedList.ForeColor = SystemColors.ActiveCaptionText;
            UnorderedList.Location = new Point(0, 314);
            UnorderedList.Margin = new Padding(0);
            UnorderedList.Name = "UnorderedList";
            UnorderedList.Size = new Size(200, 25);
            UnorderedList.TabIndex = 16;
            UnorderedList.Text = "UnorderedList";
            UnorderedList.UseVisualStyleBackColor = false;
            UnorderedList.Click += UnorderedList_Click;
            // 
            // OrderedList
            // 
            OrderedList.AllowDrop = true;
            OrderedList.BackColor = SystemColors.ControlLightLight;
            OrderedList.Dock = DockStyle.Top;
            OrderedList.ForeColor = SystemColors.ActiveCaptionText;
            OrderedList.Location = new Point(0, 289);
            OrderedList.Margin = new Padding(0);
            OrderedList.Name = "OrderedList";
            OrderedList.Size = new Size(200, 25);
            OrderedList.TabIndex = 15;
            OrderedList.Text = "OrderedList";
            OrderedList.UseVisualStyleBackColor = false;
            OrderedList.Click += OrderedList_Click;
            // 
            // label4
            // 
            label4.BackColor = Color.MediumSlateBlue;
            label4.Dock = DockStyle.Top;
            label4.ForeColor = SystemColors.InactiveCaptionText;
            label4.Location = new Point(0, 272);
            label4.Name = "label4";
            label4.Size = new Size(200, 17);
            label4.TabIndex = 14;
            label4.Text = "Lists";
            // 
            // button6
            // 
            button6.AllowDrop = true;
            button6.BackColor = SystemColors.ControlLightLight;
            button6.Dock = DockStyle.Top;
            button6.ForeColor = SystemColors.ActiveCaptionText;
            button6.Location = new Point(0, 247);
            button6.Margin = new Padding(0);
            button6.Name = "button6";
            button6.Size = new Size(200, 25);
            button6.TabIndex = 13;
            button6.Text = "col-2";
            button6.UseVisualStyleBackColor = false;
            // 
            // button5
            // 
            button5.AllowDrop = true;
            button5.BackColor = SystemColors.ControlLightLight;
            button5.Dock = DockStyle.Top;
            button5.ForeColor = SystemColors.ActiveCaptionText;
            button5.Location = new Point(0, 222);
            button5.Margin = new Padding(0);
            button5.Name = "button5";
            button5.Size = new Size(200, 25);
            button5.TabIndex = 12;
            button5.Text = "col-2";
            button5.UseVisualStyleBackColor = false;
            // 
            // button4
            // 
            button4.AllowDrop = true;
            button4.BackColor = SystemColors.ControlLightLight;
            button4.Dock = DockStyle.Top;
            button4.ForeColor = SystemColors.ActiveCaptionText;
            button4.Location = new Point(0, 197);
            button4.Margin = new Padding(0);
            button4.Name = "button4";
            button4.Size = new Size(200, 25);
            button4.TabIndex = 11;
            button4.Text = "col-2";
            button4.UseVisualStyleBackColor = false;
            // 
            // GridRow
            // 
            GridRow.AllowDrop = true;
            GridRow.BackColor = SystemColors.ControlLightLight;
            GridRow.Dock = DockStyle.Top;
            GridRow.ForeColor = SystemColors.ActiveCaptionText;
            GridRow.Location = new Point(0, 172);
            GridRow.Margin = new Padding(0);
            GridRow.Name = "GridRow";
            GridRow.Size = new Size(200, 25);
            GridRow.TabIndex = 10;
            GridRow.Text = "GridRow";
            GridRow.UseVisualStyleBackColor = false;
            GridRow.Click += GridRow_Click_1;
            // 
            // GridRow1
            // 
            GridRow1.AllowDrop = true;
            GridRow1.BackColor = SystemColors.ControlLightLight;
            GridRow1.Dock = DockStyle.Top;
            GridRow1.ForeColor = SystemColors.ActiveCaptionText;
            GridRow1.Location = new Point(0, 147);
            GridRow1.Margin = new Padding(0);
            GridRow1.Name = "GridRow1";
            GridRow1.Size = new Size(200, 25);
            GridRow1.TabIndex = 9;
            GridRow1.Text = "GridRowWithColumn";
            GridRow1.UseVisualStyleBackColor = false;
            GridRow1.Click += GridRow1_Click;
            // 
            // Container
            // 
            Container.AllowDrop = true;
            Container.BackColor = SystemColors.ControlLightLight;
            Container.Dock = DockStyle.Top;
            Container.ForeColor = SystemColors.ActiveCaptionText;
            Container.Location = new Point(0, 122);
            Container.Margin = new Padding(0);
            Container.Name = "Container";
            Container.Size = new Size(200, 25);
            Container.TabIndex = 5;
            Container.Text = "Container";
            Container.UseVisualStyleBackColor = false;
            Container.Click += Container_Click;
            // 
            // label3
            // 
            label3.BackColor = Color.MediumSlateBlue;
            label3.Dock = DockStyle.Top;
            label3.ForeColor = SystemColors.InactiveCaptionText;
            label3.Location = new Point(0, 105);
            label3.Name = "label3";
            label3.Size = new Size(200, 17);
            label3.TabIndex = 4;
            label3.Text = "Containers";
            label3.Click += label3_Click;
            // 
            // LightNav
            // 
            LightNav.AllowDrop = true;
            LightNav.BackColor = SystemColors.ControlLightLight;
            LightNav.Dock = DockStyle.Top;
            LightNav.ForeColor = SystemColors.ActiveCaptionText;
            LightNav.Location = new Point(0, 80);
            LightNav.Margin = new Padding(0);
            LightNav.Name = "LightNav";
            LightNav.Size = new Size(200, 25);
            LightNav.TabIndex = 3;
            LightNav.Text = "Light Nav";
            LightNav.UseVisualStyleBackColor = false;
            LightNav.Click += LightNav_Click;
            // 
            // DarkNav
            // 
            DarkNav.BackColor = SystemColors.ControlLightLight;
            DarkNav.Dock = DockStyle.Top;
            DarkNav.ForeColor = SystemColors.ActiveCaptionText;
            DarkNav.Location = new Point(0, 55);
            DarkNav.Name = "DarkNav";
            DarkNav.Size = new Size(200, 25);
            DarkNav.TabIndex = 2;
            DarkNav.Text = "Dark Nav";
            DarkNav.UseVisualStyleBackColor = false;
            DarkNav.Click += DarkNav_Click;
            // 
            // label2
            // 
            label2.BackColor = Color.MediumSlateBlue;
            label2.Dock = DockStyle.Top;
            label2.ForeColor = SystemColors.InactiveCaptionText;
            label2.Location = new Point(0, 40);
            label2.Name = "label2";
            label2.Size = new Size(200, 15);
            label2.TabIndex = 1;
            label2.Text = "NAVBARS";
            // 
            // label1
            // 
            label1.BackColor = SystemColors.GrayText;
            label1.Dock = DockStyle.Top;
            label1.Font = new Font("Sylfaen", 18F, FontStyle.Bold, GraphicsUnit.Point, 0);
            label1.ForeColor = SystemColors.ButtonFace;
            label1.Location = new Point(0, 0);
            label1.Name = "label1";
            label1.RightToLeft = RightToLeft.Yes;
            label1.Size = new Size(200, 40);
            label1.TabIndex = 0;
            label1.Text = "INSERT";
            label1.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // webView
            // 
            webView.AllowExternalDrop = true;
            webView.CreationProperties = null;
            webView.DefaultBackgroundColor = Color.White;
            webView.Dock = DockStyle.Fill;
            webView.Location = new Point(0, 24);
            webView.Name = "webView";
            webView.Size = new Size(1111, 953);
            webView.TabIndex = 3;
            webView.Visible = false;
            webView.ZoomFactor = 1D;
            // 
            // contextMenuStrip1
            // 
            contextMenuStrip1.Name = "contextMenuStrip1";
            contextMenuStrip1.Size = new Size(61, 4);
            // 
            // toolStrip1
            // 
            toolStrip1.Location = new Point(0, 24);
            toolStrip1.Name = "toolStrip1";
            toolStrip1.Size = new Size(1111, 25);
            toolStrip1.TabIndex = 4;
            toolStrip1.Text = "toolStrip1";
            // 
            // panel1
            // 
            panel1.Controls.Add(textBox2);
            panel1.Controls.Add(button2);
            panel1.Dock = DockStyle.Bottom;
            panel1.Location = new Point(0, 841);
            panel1.Name = "panel1";
            panel1.Size = new Size(1111, 136);
            panel1.TabIndex = 5;
            // 
            // textBox2
            // 
            textBox2.Dock = DockStyle.Fill;
            textBox2.Location = new Point(116, 0);
            textBox2.Multiline = true;
            textBox2.Name = "textBox2";
            textBox2.Size = new Size(995, 136);
            textBox2.TabIndex = 1;
            // 
            // button2
            // 
            button2.Dock = DockStyle.Left;
            button2.Location = new Point(0, 0);
            button2.Name = "button2";
            button2.Size = new Size(116, 136);
            button2.TabIndex = 0;
            button2.Text = "button2";
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // Form1
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(1311, 977);
            Controls.Add(panel1);
            Controls.Add(toolStrip1);
            Controls.Add(webView);
            Controls.Add(sidePanel);
            Controls.Add(textBox1);
            Controls.Add(menuStrip1);
            MainMenuStrip = menuStrip1;
            Name = "Form1";
            Text = "Form1";
            menuStrip1.ResumeLayout(false);
            menuStrip1.PerformLayout();
            sidePanel.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)webView).EndInit();
            panel1.ResumeLayout(false);
            panel1.PerformLayout();
            ResumeLayout(false);
            PerformLayout();
        }

        #endregion

        private MenuStrip menuStrip1;
        private ScintillaNET.Scintilla textBox1;
        private Panel sidePanel;
        private ToolStripMenuItem hTMLToolStripMenuItem;
        private ToolStripMenuItem cSSToolStripMenuItem;
        private ToolStripMenuItem saveAsToolStripMenuItem;
        private ToolStripMenuItem openToolStripMenuItem;
        private Label label1;
        private Label label2;
        private Button DarkNav;
        private ToolStripMenuItem webViewToolStripMenuItem;
        private Microsoft.Web.WebView2.WinForms.WebView2 webView;
        private Button LightNav;
        private Label label3;
        private Button Container;
        private Button Col2;
        private Button OrderedList;
        private Label label4;
        private Button button6;
        private Button button5;
        private Button button4;
        private Button GridRow;
        private Button GridRow1;
       
        private Button UnorderedList;
        private Button ScrollSnap;
        private Label Carousel;
        private Button Slider;
        private Button Card;
        private Label Cards;
        private Button FullCard;
        private Button FullPokeCard2;
        private ContextMenuStrip contextMenuStrip1;
        private ToolStrip toolStrip1;
        private ToolStripMenuItem button1;
        private Panel panel1;
        private TextBox textBox2;
        private Button button2;
    }
}
