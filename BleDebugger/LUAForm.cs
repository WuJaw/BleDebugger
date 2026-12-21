using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using BlueTooth_Connection;
using FastColoredTextBoxNS;
using FastColoredTextBoxNS.Types;

namespace BleDebugger
{
    public partial class LuaEdit : Form
    {
        private LuaEngine _luaEngine;
        private BleApiBridge _bleApiBridge;
        private ConnectionFrm _mainForm;
        private bool _isScriptRunning;
        private System.Windows.Forms.Timer _highlightTimer;


        // ===== VS Code Lua 风格语法高亮样式 =====
        private static readonly TextStyle _keywordStyle = new TextStyle(Brushes.Blue, null, FontStyle.Bold);
        private static readonly TextStyle _stringStyle = new TextStyle(new SolidBrush(Color.FromArgb(0xCE, 0x91, 0x78)), null, FontStyle.Regular);
        private static readonly TextStyle _commentStyle = new TextStyle(new SolidBrush(Color.FromArgb(0x6A, 0x99, 0x55)), null, FontStyle.Regular);
        private static readonly TextStyle _numberStyle = new TextStyle(new SolidBrush(Color.FromArgb(0x09, 0x85, 0x00)), null, FontStyle.Regular);
        private static readonly TextStyle _builtinFuncStyle = new TextStyle(new SolidBrush(Color.FromArgb(0xDC, 0xDC, 0xAA)), null, FontStyle.Regular);

        // ===== Lua 语法正则表达式 =====
        private static readonly Regex _keywordRegex = new Regex(
            @"\b(and|break|do|else|elseif|end|false|for|function|goto|if|in|local|nil|not|or|repeat|return|then|true|until|while)\b",
            RegexOptions.Compiled | RegexOptions.Multiline);
        private static readonly Regex _builtinFuncRegex = new Regex(
            @"\b(assert|collectgarbage|dofile|error|getfenv|getmetatable|ipairs|load|loadfile|loadstring|module|next|pairs|pcall|print|rawequal|rawget|rawset|require|select|setfenv|setmetatable|tonumber|tostring|type|unpack|xpcall)\b",
            RegexOptions.Compiled | RegexOptions.Multiline);
        private static readonly Regex _commentRegex = new Regex(
            @"--\[\[[\s\S]*?\]\]|--[^\n]*",
            RegexOptions.Compiled);
        private static readonly Regex _stringRegex = new Regex(
            @"(?<s>'(?:[^'\\]|\\.)*')|(?<s>""(?:[^""\\]|\\.)*"")",
            RegexOptions.Compiled);
        private static readonly Regex _numberRegex = new Regex(
            @"\b0[xX][0-9a-fA-F]+\b|\b\d+\.?\d*(?:[eE][+-]?\d+)?\b",
            RegexOptions.Compiled | RegexOptions.Multiline);

        public LuaEdit()
        {
            _isScriptRunning = false;
            InitializeComponent();
            InitEditor();
            WireMenuEvents();
            scriptTextBox.Text = GetDefaultScript();
            scriptTextBox.TextChanged += ScriptTextBox_TextChanged;
            scriptTextBox.KeyDown += ScriptTextBox_KeyDown;

            // 定时着色：每秒触发一次，兜底所有遗漏场景
            _highlightTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            _highlightTimer.Tick += (s, e) => DoHighlight();
            _highlightTimer.Start();

            DoHighlight();
        }

        public LuaEdit(LuaEngine luaEngine, BleApiBridge bleApiBridge) : this()
        {
            _luaEngine = luaEngine;
            _bleApiBridge = bleApiBridge;
            InitLuaEngineEvents();

            // 获取主窗体引用用于检查连接状态
            _mainForm = Application.OpenForms.OfType<ConnectionFrm>().FirstOrDefault();

            // 按钮状态完全由脚本运行状态控制，不依赖定时器或连接状态
            UpdateRunButtonState();
        }

        /// <summary>
        /// 初始化 FastColoredTextBox 的 Lua 语法高亮
        /// 配色方案（VS Code Lua 风格）
        /// 不使用内置 SyntaxHighlighter，完全手动控制
        /// </summary>
        private void InitEditor()
        {
            // 设为 Custom 语言，禁用内置高亮，避免 InitStyleSchema 干扰
            scriptTextBox.Language = FastColoredTextBoxNS.Text.Language.Custom;
        }

        /// <summary>
        /// 手动 Lua 语法高亮 - 在需要时调用
        /// </summary>
        private void DoHighlight()
        {
            // 从文首到文末，覆盖全文
            var range = scriptTextBox.GetRange(0, scriptTextBox.TextLength);

            // 清除所有已有高亮
            range.ClearStyle(_keywordStyle, _stringStyle, _commentStyle, _numberStyle, _builtinFuncStyle);

            // 按优先级从低到高设置
            range.SetStyle(_numberStyle, _numberRegex);
            range.SetStyle(_builtinFuncStyle, _builtinFuncRegex);
            range.SetStyle(_keywordStyle, _keywordRegex);
            range.SetStyle(_commentStyle, _commentRegex);
            range.SetStyle(_stringStyle, _stringRegex);
        }

        private void WireMenuEvents()
        {
            运行ToolStripMenuItem.Click += BtnRun_Click;
            停止ToolStripMenuItem.Click += (s, e) => StopScript();
            保存ToolStripMenuItem.Click += BtnSave_Click;
            保存日志ToolStripMenuItem.Click += BtnSaveLog_Click;
            lua手册ToolStripMenuItem.Click += (s, e) =>
            {
                string pdfPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "DOCX", "Lua手册.pdf");
                if (File.Exists(pdfPath))
                {
                    try
                    {
                        var startInfo = new ProcessStartInfo
                        {
                            FileName = pdfPath,
                            UseShellExecute = true,
                            ErrorDialog = true,
                            ErrorDialogParentHandle = this.Handle
                        };
                        Process.Start(startInfo);
                    }
                    catch (Exception ex)
                    {
                        AppendOutput("[错误] 打开手册失败: " + ex.Message);
                    }
                }
                else
                    AppendOutput("[错误] 未找到 Lua手册.pdf，请确保 DOCX 文件夹中包含此文件");

            };

            // 动态加载测试用例
            LoadTestCases();
        }

        private void InitLuaEngineEvents()
        {
            if (_luaEngine == null) return;
            _luaEngine.OnLog += msg => AppendOutput(msg);
            _luaEngine.OnError += msg =>
            {
                AppendOutput("[错误] " + msg);
            };
            // 脚本执行完毕 → 不更新按钮，保持运行状态，直到用户点击停止
            _luaEngine.OnScriptDone += () => { };
            // 脚本被停止 → 恢复按钮状态
            _luaEngine.OnScriptStopped += () =>
            {
                if (InvokeRequired)
                {
                    BeginInvoke(new Action(() => { _isScriptRunning = false; UpdateRunButtonState(); }));
                }
                else
                {
                    _isScriptRunning = false;
                    UpdateRunButtonState();
                }
            };
        }

        private void AppendOutput(string text)
        {
            if (outputTextBox.InvokeRequired)
            {
                Invoke(new Action(() => AppendOutput(text)));
                return;
            }
            // 日志只写一次（原位置在 Invoke 判断前，跨线程时会重复记两遍）
            // [错误] 前缀的 Lua 报错路由到 ERROR，其余 INFO
            if (text != null && text.StartsWith("[错误]"))
                RunLogger.Error("Lua: " + text);
            else
                RunLogger.Info("Lua: " + text);
            outputTextBox.AppendText(text + Environment.NewLine);
            outputTextBox.SelectionStart = outputTextBox.TextLength;
            outputTextBox.ScrollToCaret();
        }

        private string GetDefaultScript()
        {
            return "--                             ⬆\r\n\n";
        }

        private void BtnRun_Click(object sender, EventArgs e)
        {
            if (_luaEngine == null || _bleApiBridge == null)
            {
                AppendOutput("[错误] Lua 引擎未初始化");
                return;
            }

            string script = scriptTextBox.Text;
            if (string.IsNullOrWhiteSpace(script))
            {
                AppendOutput("[错误] 脚本为空");
                return;
            }
            _isScriptRunning = true;
            UpdateRunButtonState();
            _luaEngine.RunScriptAsync(script);
            ClearOutput();
        }

        private void StopScript()
        {
            if (_luaEngine != null) _luaEngine.ResetAll();
        }

        private void UpdateRunButtonState()
        {
            // 所有按钮始终保持可用
        }

        private void ClearOutput()
        {
            if (outputTextBox.InvokeRequired)
            {
                // 如果不在 UI 线程，则通过 Invoke 调用自身
                Invoke(new Action(ClearOutput));
                return;
            }
            // 在 UI 线程上执行清除操作
            outputTextBox.Clear();
        }


        private void BtnSave_Click(object sender, EventArgs e)
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "Lua 脚本|*.lua|所有文件|*.*";
                dlg.DefaultExt = "lua";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        File.WriteAllText(dlg.FileName, scriptTextBox.Text, new System.Text.UTF8Encoding(false));
                        AppendOutput("[系统] 已保存: " + Path.GetFileName(dlg.FileName));
                    }
                    catch (Exception ex)
                    {
                        AppendOutput("[错误] 保存失败: " + ex.Message);
                    }
                }
            }
        }

        private void BtnSaveLog_Click(object sender, EventArgs e)
        {
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "日志文件|*.log|所有文件|*.*";
                dlg.DefaultExt = "log";
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    try
                    {
                        File.AppendAllText(dlg.FileName, outputTextBox.Text);
                        AppendOutput("[系统] 日志已追加保存到: " + Path.GetFileName(dlg.FileName));
                    }
                    catch (Exception ex)
                    {
                        AppendOutput("[错误] 保存日志失败: " + ex.Message);
                    }
                }
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            _highlightTimer?.Stop();
            _highlightTimer?.Dispose();
            if (_isScriptRunning && _luaEngine != null)
            {
                _luaEngine.StopScript();
                _isScriptRunning = false;
            }
            base.OnFormClosing(e);
        }

        public string ScriptText
        {
            get => scriptTextBox.Text;
            set => scriptTextBox.Text = value;
        }

        private void LuaEdit_Load(object sender, EventArgs e) { }

        private void outputTextBox_TextChanged(object sender, EventArgs e) { }

        private void ScriptTextBox_TextChanged(object sender, EventArgs e)
        {
            DoHighlight();
        }

        private void ScriptTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            // Ctrl+S 保存、Ctrl+V 粘贴可能干扰控件状态导致着色丢失，手动恢复
            if (e.Control && (e.KeyCode == Keys.S || e.KeyCode == Keys.V))
            {
                BeginInvoke(new Action(() => DoHighlight()));
            }
        }

        /// <summary>
        /// 从 Lua/ 文件夹动态加载测试用例到菜单
        /// </summary>
        private void LoadTestCases()
        {
            string casesDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Lua");
            try
            {
                // 目录缺失则自动创建（保证部署后该目录一定存在，便于后续放入测试脚本）
                if (!Directory.Exists(casesDir))
                {
                    Directory.CreateDirectory(casesDir);
                }
            }
            catch (Exception ex)
            {
                AppendOutput("[警告] 创建 Lua 测试用例目录失败: " + ex.Message);
            }

            var files = Directory.Exists(casesDir)
                ? Directory.GetFiles(casesDir, "*.lua")
                : Array.Empty<string>();

            if (files.Length == 0)
            {
                // 无测试用例：禁用菜单并给出原因提示，但不再因目录缺失而不可恢复
                测试用例ToolStripMenuItem.Enabled = false;
                测试用例ToolStripMenuItem.ToolTipText = "未找到测试用例脚本（请将 .lua 放入程序目录下的 Lua 文件夹）";
                return;
            }

            测试用例ToolStripMenuItem.Enabled = true;
            测试用例ToolStripMenuItem.ToolTipText = string.Empty;

            foreach (var file in files.OrderBy(f => f))
            {
                var item = new ToolStripMenuItem
                {
                    Text = Path.GetFileNameWithoutExtension(file),
                    Tag = file
                };
                item.Click += (s, e) =>
                {
                    var mi = (ToolStripMenuItem)s;
                    try
                    {
                        scriptTextBox.Text = File.ReadAllText((string)mi.Tag, new System.Text.UTF8Encoding(false));
                        DoHighlight();
                        AppendOutput("[系统] 已加载测试用例: " + mi.Text);
                    }
                    catch (Exception ex)
                    {
                        AppendOutput("[错误] 加载失败: " + ex.Message);
                    }
                };
                测试用例ToolStripMenuItem.DropDownItems.Add(item);
            }
        }

        private void 保存ToolStripMenuItem_Click(object sender, EventArgs e)
        {

        }

        private void 停止ToolStripMenuItem_Click(object sender, EventArgs e)
        {

        }

        private void 运行ToolStripMenuItem_Click(object sender, EventArgs e)
        {

        }

        private void scriptTextBox_Load(object sender, EventArgs e)
        {

        }

        #region IME 中文输入支持

        private const int WM_IME_COMPOSITION = 0x010F;
        private const int GCS_RESULTSTR = 0x0800;

        [DllImport("imm32.dll")]
        private static extern IntPtr ImmGetContext(IntPtr hWnd);

        [DllImport("imm32.dll")]
        private static extern bool ImmReleaseContext(IntPtr hWnd, IntPtr hIMC);

        [DllImport("imm32.dll", CharSet = CharSet.Unicode)]
        private static extern int ImmGetCompositionString(IntPtr hIMC, int dwIndex, StringBuilder lpBuf, int dwBufLen);

        protected override void WndProc(ref Message m)
        {
            // 当 IME 组合结束时，将最终的组合字符串插入光标位置
            if (m.Msg == WM_IME_COMPOSITION && scriptTextBox != null && !scriptTextBox.IsDisposed)
            {
                IntPtr hIMC = ImmGetContext(scriptTextBox.Handle);
                if (hIMC != IntPtr.Zero)
                {
                    try
                    {
                        int len = ImmGetCompositionString(hIMC, GCS_RESULTSTR, null, 0);
                        if (len > 0)
                        {
                            StringBuilder sb = new StringBuilder(len);
                            ImmGetCompositionString(hIMC, GCS_RESULTSTR, sb, len);
                            string composition = sb.ToString();
                            int selStart = scriptTextBox.SelectionStart;
                            string before = scriptTextBox.Text.Substring(0, selStart);
                            string after = selStart < scriptTextBox.Text.Length
                                ? scriptTextBox.Text.Substring(selStart)
                                : string.Empty;
                            scriptTextBox.Text = before + composition + after;
                            scriptTextBox.SelectionStart = selStart + composition.Length;
                        }
                    }
                    finally
                    {
                        ImmReleaseContext(scriptTextBox.Handle, hIMC);
                    }
                }
            }
            base.WndProc(ref m);
        }

        #endregion

        private void 清除控制台ToolStripMenuItem_Click(object sender, EventArgs e)
        {

        }
    }
}
