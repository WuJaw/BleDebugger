namespace BlueTooth_Connection
{
    partial class ConnectionFrm
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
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
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(ConnectionFrm));
            Log_textBox = new TextBox();
            btnClose = new Button();
            btnStopScan = new Button();
            btnConnec = new Button();
            BtnScan = new Button();
            ComboBox_Mac = new ComboBox();
            button_send = new Button();
            send_textBox = new TextBox();
            comboBox_notify = new ComboBox();
            comboBox_wirte = new ComboBox();
            btnOpenScript = new Button();
            txtFilter = new TextBox();
            comboBox_code = new ComboBox();
            mainPanel = new Panel();
            button2 = new Button();
            mainPanel.SuspendLayout();
            SuspendLayout();
            // 
            // Log_textBox
            // 
            Log_textBox.BorderStyle = BorderStyle.FixedSingle;
            Log_textBox.Font = new Font("黑体", 10F);
            Log_textBox.Location = new Point(8, 39);
            Log_textBox.Margin = new Padding(4);
            Log_textBox.Multiline = true;
            Log_textBox.Name = "Log_textBox";
            Log_textBox.ReadOnly = true;
            Log_textBox.ScrollBars = ScrollBars.Vertical;
            Log_textBox.Size = new Size(772, 527);
            Log_textBox.TabIndex = 31;
            Log_textBox.Text = resources.GetString("Log_textBox.Text");
            Log_textBox.TextChanged += Log_textBox_TextChanged_1;
            // 
            // btnClose
            // 
            btnClose.Enabled = false;
            btnClose.Font = new Font("黑体", 9.5F);
            btnClose.ForeColor = SystemColors.ControlText;
            btnClose.Location = new Point(550, 8);
            btnClose.Margin = new Padding(3, 2, 3, 2);
            btnClose.Name = "btnClose";
            btnClose.Size = new Size(70, 25);
            btnClose.TabIndex = 23;
            btnClose.Text = "❌断开";
            btnClose.TextAlign = ContentAlignment.BottomCenter;
            btnClose.UseVisualStyleBackColor = true;
            btnClose.Click += btnClose_Click;
            // 
            // btnStopScan
            // 
            btnStopScan.Enabled = false;
            btnStopScan.Font = new Font("黑体", 9.5F);
            btnStopScan.Location = new Point(82, 8);
            btnStopScan.Margin = new Padding(3, 2, 3, 2);
            btnStopScan.Name = "btnStopScan";
            btnStopScan.Size = new Size(70, 25);
            btnStopScan.TabIndex = 21;
            btnStopScan.Text = "\U0001f6d1停止";
            btnStopScan.TextAlign = ContentAlignment.BottomCenter;
            btnStopScan.UseVisualStyleBackColor = true;
            btnStopScan.Click += btnStopScan_Click;
            // 
            // btnConnec
            // 
            btnConnec.Enabled = false;
            btnConnec.Font = new Font("黑体", 9.5F);
            btnConnec.ForeColor = SystemColors.ControlText;
            btnConnec.Location = new Point(473, 8);
            btnConnec.Margin = new Padding(3, 2, 3, 2);
            btnConnec.Name = "btnConnec";
            btnConnec.Size = new Size(70, 25);
            btnConnec.TabIndex = 22;
            btnConnec.Text = "🔗连接";
            btnConnec.TextAlign = ContentAlignment.BottomCenter;
            btnConnec.UseVisualStyleBackColor = true;
            btnConnec.Click += btnConnec_Click;
            // 
            // BtnScan
            // 
            BtnScan.Font = new Font("黑体", 9.5F);
            BtnScan.Location = new Point(5, 8);
            BtnScan.Margin = new Padding(3, 2, 3, 2);
            BtnScan.Name = "BtnScan";
            BtnScan.Size = new Size(70, 25);
            BtnScan.TabIndex = 17;
            BtnScan.Text = "🔍扫描";
            BtnScan.TextAlign = ContentAlignment.BottomCenter;
            BtnScan.UseVisualStyleBackColor = true;
            BtnScan.Click += BtnScan_Click;
            // 
            // ComboBox_Mac
            // 
            ComboBox_Mac.Font = new Font("黑体", 9.2F);
            ComboBox_Mac.Location = new Point(311, 9);
            ComboBox_Mac.Margin = new Padding(3, 2, 3, 2);
            ComboBox_Mac.Name = "ComboBox_Mac";
            ComboBox_Mac.Size = new Size(155, 23);
            ComboBox_Mac.Sorted = true;
            ComboBox_Mac.TabIndex = 33;
            ComboBox_Mac.SelectedIndexChanged += ComboBox_Mac_SelectedIndexChanged;
            // 
            // button_send
            // 
            button_send.Enabled = false;
            button_send.Font = new Font("黑体", 9.5F);
            button_send.ForeColor = SystemColors.ControlText;
            button_send.Location = new Point(705, 571);
            button_send.Margin = new Padding(3, 2, 3, 2);
            button_send.Name = "button_send";
            button_send.Size = new Size(70, 25);
            button_send.TabIndex = 34;
            button_send.Text = "📤发送";
            button_send.TextAlign = ContentAlignment.BottomCenter;
            button_send.UseVisualStyleBackColor = true;
            button_send.Click += button1_Click;
            // 
            // send_textBox
            // 
            send_textBox.BorderStyle = BorderStyle.FixedSingle;
            send_textBox.Font = new Font("黑体", 10F);
            send_textBox.ImeMode = ImeMode.Disable;
            send_textBox.Location = new Point(4, 603);
            send_textBox.Margin = new Padding(4);
            send_textBox.Multiline = true;
            send_textBox.Name = "send_textBox";
            send_textBox.ScrollBars = ScrollBars.Vertical;
            send_textBox.Size = new Size(771, 261);
            send_textBox.TabIndex = 35;
            send_textBox.Text = "我是发送框ocamar@43001265";
            send_textBox.TextChanged += textBox1_TextChanged;
            send_textBox.KeyPress += textBox1_key;
            // 
            // comboBox_notify
            // 
            comboBox_notify.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBox_notify.Font = new Font("黑体", 9F);
            comboBox_notify.FormattingEnabled = true;
            comboBox_notify.Location = new Point(3, 572);
            comboBox_notify.Margin = new Padding(3, 2, 3, 2);
            comboBox_notify.Name = "comboBox_notify";
            comboBox_notify.Size = new Size(308, 23);
            comboBox_notify.TabIndex = 36;
            comboBox_notify.SelectedIndexChanged += comboBox_notify_SelectedIndexChanged;
            // 
            // comboBox_wirte
            // 
            comboBox_wirte.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBox_wirte.Font = new Font("黑体", 9F);
            comboBox_wirte.FormattingEnabled = true;
            comboBox_wirte.Location = new Point(316, 572);
            comboBox_wirte.Margin = new Padding(3, 2, 3, 2);
            comboBox_wirte.Name = "comboBox_wirte";
            comboBox_wirte.Size = new Size(308, 23);
            comboBox_wirte.TabIndex = 37;
            comboBox_wirte.SelectedIndexChanged += comboBox_wirte_SelectedIndexChanged;
            // 
            // btnOpenScript
            // 
            btnOpenScript.Font = new Font("黑体", 9.5F);
            btnOpenScript.Location = new Point(704, 8);
            btnOpenScript.Margin = new Padding(3, 2, 3, 2);
            btnOpenScript.Name = "btnOpenScript";
            btnOpenScript.Size = new Size(70, 25);
            btnOpenScript.TabIndex = 44;
            btnOpenScript.Text = "📜脚本";
            btnOpenScript.TextAlign = ContentAlignment.BottomCenter;
            btnOpenScript.UseVisualStyleBackColor = true;
            btnOpenScript.Click += btnOpenScript_Click;
            // 
            // txtFilter
            // 
            txtFilter.Font = new Font("黑体", 9F);
            txtFilter.ImeMode = ImeMode.Disable;
            txtFilter.Location = new Point(159, 8);
            txtFilter.Margin = new Padding(3, 2, 3, 2);
            txtFilter.Name = "txtFilter";
            txtFilter.PlaceholderText = "⏳ 输入MAC过滤";
            txtFilter.Size = new Size(145, 25);
            txtFilter.TabIndex = 45;
            txtFilter.TextAlign = HorizontalAlignment.Center;
            txtFilter.TextChanged += txtFilter_TextChanged;
            // 
            // comboBox_code
            // 
            comboBox_code.DropDownStyle = ComboBoxStyle.DropDownList;
            comboBox_code.Font = new Font("黑体", 10.5F);
            comboBox_code.FormattingEnabled = true;
            comboBox_code.Items.AddRange(new object[] { "ASCII", "HEX" });
            comboBox_code.Location = new Point(630, 571);
            comboBox_code.Name = "comboBox_code";
            comboBox_code.Size = new Size(70, 25);
            comboBox_code.TabIndex = 47;
            comboBox_code.SelectedIndexChanged += comboBox_code_SelectedIndexChanged;
            // 
            // mainPanel
            // 
            mainPanel.Controls.Add(comboBox_code);
            mainPanel.Controls.Add(button2);
            mainPanel.Controls.Add(btnOpenScript);
            mainPanel.Controls.Add(btnClose);
            mainPanel.Controls.Add(btnConnec);
            mainPanel.Controls.Add(btnStopScan);
            mainPanel.Controls.Add(BtnScan);
            mainPanel.Controls.Add(txtFilter);
            mainPanel.Controls.Add(ComboBox_Mac);
            mainPanel.Controls.Add(Log_textBox);
            mainPanel.Controls.Add(comboBox_notify);
            mainPanel.Controls.Add(comboBox_wirte);
            mainPanel.Controls.Add(button_send);
            mainPanel.Controls.Add(send_textBox);
            mainPanel.Dock = DockStyle.Fill;
            mainPanel.Location = new Point(0, 0);
            mainPanel.Margin = new Padding(3, 2, 3, 2);
            mainPanel.Name = "mainPanel";
            mainPanel.Size = new Size(780, 866);
            mainPanel.TabIndex = 0;
            mainPanel.Paint += mainPanel_Paint;
            // 
            // button2
            // 
            button2.Font = new Font("黑体", 9.5F);
            button2.Location = new Point(627, 8);
            button2.Margin = new Padding(3, 2, 3, 2);
            button2.Name = "button2";
            button2.Size = new Size(70, 25);
            button2.TabIndex = 50;
            button2.Text = "\U0001f9f9清除";
            button2.TextAlign = ContentAlignment.BottomCenter;
            button2.UseVisualStyleBackColor = true;
            button2.Click += button2_Click;
            // 
            // ConnectionFrm
            // 
            AutoScaleDimensions = new SizeF(120F, 120F);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(780, 866);
            Controls.Add(mainPanel);
            Font = new Font("黑体", 9F, FontStyle.Regular, GraphicsUnit.Point, 134);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            Icon = (Icon)resources.GetObject("$this.Icon");
            Margin = new Padding(4);
            MaximizeBox = false;
            Name = "ConnectionFrm";
            StartPosition = FormStartPosition.Manual;
            Text = "BleDebuggerV1.5";
            Load += ConnectionFrm_Load;
            mainPanel.ResumeLayout(false);
            mainPanel.PerformLayout();
            ResumeLayout(false);

        }

        #endregion
        public System.Windows.Forms.TextBox Log_textBox;
        private System.Windows.Forms.Button btnClose;
        private System.Windows.Forms.Button btnStopScan;
        private System.Windows.Forms.Button btnConnec;
        private System.Windows.Forms.Button BtnScan;
        private System.Windows.Forms.ComboBox ComboBox_Mac;
        private System.Windows.Forms.Button button_send;
        public System.Windows.Forms.TextBox send_textBox;
        private System.Windows.Forms.ComboBox comboBox_notify;
        private System.Windows.Forms.ComboBox comboBox_wirte;
        private System.Windows.Forms.Panel mainPanel;
        private System.Windows.Forms.Button btnOpenScript;
        private System.Windows.Forms.TextBox txtFilter;
        private System.Windows.Forms.Button button2;
        private System.Windows.Forms.ComboBox comboBox_code;
    }
}
