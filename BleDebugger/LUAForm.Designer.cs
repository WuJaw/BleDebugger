namespace BleDebugger
{
    partial class LuaEdit
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
                components.Dispose();
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(LuaEdit));
            menuStrip2 = new MenuStrip();
            运行ToolStripMenuItem = new ToolStripMenuItem();
            停止ToolStripMenuItem = new ToolStripMenuItem();
            保存ToolStripMenuItem = new ToolStripMenuItem();
            保存日志ToolStripMenuItem = new ToolStripMenuItem();
            测试用例ToolStripMenuItem = new ToolStripMenuItem();
            lua手册ToolStripMenuItem = new ToolStripMenuItem();
            scriptTextBox = new FastColoredTextBoxNS.FastColoredTextBox();
            outputTextBox = new TextBox();
            menuStrip2.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)scriptTextBox).BeginInit();
            SuspendLayout();
            // 
            // menuStrip2
            // 
            menuStrip2.ImageScalingSize = new Size(20, 20);
            menuStrip2.Items.AddRange(new ToolStripItem[] { 运行ToolStripMenuItem, 停止ToolStripMenuItem, 保存ToolStripMenuItem, 保存日志ToolStripMenuItem, 测试用例ToolStripMenuItem, lua手册ToolStripMenuItem });
            menuStrip2.Location = new Point(0, 0);
            menuStrip2.Name = "menuStrip2";
            menuStrip2.Size = new Size(780, 28);
            menuStrip2.TabIndex = 0;
            // 
            // 运行ToolStripMenuItem
            // 
            运行ToolStripMenuItem.Font = new Font("黑体", 10F);
            运行ToolStripMenuItem.Name = "运行ToolStripMenuItem";
            运行ToolStripMenuItem.Size = new Size(58, 24);
            运行ToolStripMenuItem.Text = "运行";
            运行ToolStripMenuItem.Click += 运行ToolStripMenuItem_Click;
            // 
            // 停止ToolStripMenuItem
            // 
            停止ToolStripMenuItem.Font = new Font("黑体", 10F);
            停止ToolStripMenuItem.Name = "停止ToolStripMenuItem";
            停止ToolStripMenuItem.Size = new Size(58, 24);
            停止ToolStripMenuItem.Text = "停止";
            停止ToolStripMenuItem.Click += 停止ToolStripMenuItem_Click;
            // 
            // 保存ToolStripMenuItem
            // 
            保存ToolStripMenuItem.Font = new Font("黑体", 10F);
            保存ToolStripMenuItem.Name = "保存ToolStripMenuItem";
            保存ToolStripMenuItem.Size = new Size(94, 24);
            保存ToolStripMenuItem.Text = "保存脚本";
            保存ToolStripMenuItem.Click += 保存ToolStripMenuItem_Click;
            // 
            // 保存日志ToolStripMenuItem
            // 
            保存日志ToolStripMenuItem.Font = new Font("黑体", 10F);
            保存日志ToolStripMenuItem.Name = "保存日志ToolStripMenuItem";
            保存日志ToolStripMenuItem.Size = new Size(94, 24);
            保存日志ToolStripMenuItem.Text = "保存日志";
            // 
            // 测试用例ToolStripMenuItem
            // 
            测试用例ToolStripMenuItem.Font = new Font("黑体", 10F);
            测试用例ToolStripMenuItem.Name = "测试用例ToolStripMenuItem";
            测试用例ToolStripMenuItem.Size = new Size(94, 24);
            测试用例ToolStripMenuItem.Text = "测试用例";
            // 
            // lua手册ToolStripMenuItem
            // 
            lua手册ToolStripMenuItem.Font = new Font("黑体", 10F);
            lua手册ToolStripMenuItem.Name = "lua手册ToolStripMenuItem";
            lua手册ToolStripMenuItem.Size = new Size(94, 24);
            lua手册ToolStripMenuItem.Text = "Lua 手册";
            // 
            // scriptTextBox
            // 
            scriptTextBox.AccessibleDescription = "Textbox control";
            scriptTextBox.AccessibleName = "Fast Colored Text Box";
            scriptTextBox.AccessibleRole = AccessibleRole.Text;
            scriptTextBox.AutoCompleteBracketsList = new char[]
    {
    '(',
    ')',
    '{',
    '}',
    '[',
    ']',
    '"',
    '"',
    '\'',
    '\''
    };
            scriptTextBox.AutoIndentCharsPatterns = "^\\s*[\\w\\.]+(\\s\\w+)?\\s*(?<range>=)\\s*(?<range>[^;=]+);^\\s*(case|default)\\s*[^:]*(?<range>:)\\s*(?<range>[^;]+);";
            scriptTextBox.AutoScrollMinSize = new Size(2, 19);
            scriptTextBox.BackBrush = null;
            scriptTextBox.CharCnWidth = 18;
            scriptTextBox.CharHeight = 19;
            scriptTextBox.CharWidth = 9;
            scriptTextBox.DefaultMarkerSize = 8;
            scriptTextBox.DisabledColor = Color.FromArgb(100, 180, 180, 180);
            scriptTextBox.Dock = DockStyle.Top;
            scriptTextBox.FindForm = null;
            scriptTextBox.FoldingHighlightColor = Color.LightGray;
            scriptTextBox.FoldingHighlightEnabled = false;
            scriptTextBox.Font = new Font("Consolas", 10F);
            scriptTextBox.GoToForm = null;
            scriptTextBox.Hotkeys = resources.GetString("scriptTextBox.Hotkeys");
            scriptTextBox.ImeMode = ImeMode.On;
            scriptTextBox.IsReplaceMode = false;
            scriptTextBox.Location = new Point(0, 28);
            scriptTextBox.Name = "scriptTextBox";
            scriptTextBox.Paddings = new Padding(0);
            scriptTextBox.ReplaceForm = null;
            scriptTextBox.SelectionColor = Color.FromArgb(60, 0, 0, 255);
            scriptTextBox.ServiceColors = (FastColoredTextBoxNS.ServiceColors)resources.GetObject("scriptTextBox.ServiceColors");
            scriptTextBox.Size = new Size(780, 577);
            scriptTextBox.TabIndex = 1;
            scriptTextBox.ToolTipDelay = 100;
            scriptTextBox.UseCJK = FastColoredTextBoxNS.CJKMode.Hanzi;
            scriptTextBox.Zoom = 100;
            scriptTextBox.Load += scriptTextBox_Load;
            // 
            // outputTextBox
            // 
            outputTextBox.Dock = DockStyle.Bottom;
            outputTextBox.Font = new Font("黑体", 10F);
            outputTextBox.Location = new Point(0, 605);
            outputTextBox.Multiline = true;
            outputTextBox.Name = "outputTextBox";
            outputTextBox.ReadOnly = true;
            outputTextBox.ScrollBars = ScrollBars.Vertical;
            outputTextBox.Size = new Size(780, 261);
            outputTextBox.TabIndex = 2;
            outputTextBox.TextChanged += outputTextBox_TextChanged;
            // 
            // LuaEdit
            // 
            AutoScaleDimensions = new SizeF(120F, 120F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(780, 866);
            Controls.Add(outputTextBox);
            Controls.Add(scriptTextBox);
            Controls.Add(menuStrip2);
            Font = new Font("黑体", 9F);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = false;
            Name = "LuaEdit";
            SizeGripStyle = SizeGripStyle.Hide;
            StartPosition = FormStartPosition.Manual;
            Text = "LuaEdit";
            Load += LuaEdit_Load;
            menuStrip2.ResumeLayout(false);
            menuStrip2.PerformLayout();
            ((System.ComponentModel.ISupportInitialize)scriptTextBox).EndInit();
            ResumeLayout(false);
            PerformLayout();

        }

        #endregion

        private System.Windows.Forms.MenuStrip menuStrip2;
        private System.Windows.Forms.ToolStripMenuItem 运行ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem 停止ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem 保存ToolStripMenuItem;
        private System.Windows.Forms.ToolStripMenuItem lua手册ToolStripMenuItem;
        public FastColoredTextBoxNS.FastColoredTextBox scriptTextBox;
        public System.Windows.Forms.TextBox outputTextBox;
        private ToolStripMenuItem 保存日志ToolStripMenuItem;
        private ToolStripMenuItem 测试用例ToolStripMenuItem;
    }
}
