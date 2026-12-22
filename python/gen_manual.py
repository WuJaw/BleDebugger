# -*- coding: utf-8 -*-
"""
生成 BleDebugger 完整说明书与操作手册 (docx)
依赖：python-docx
运行：python gen_manual.py
产出：BleDebugger使用说明书与操作手册.docx
"""
import os
from docx import Document
from docx.shared import Pt, RGBColor, Inches
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml.ns import qn
from docx.oxml import OxmlElement

OUT = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                   "..", "DOCX", "BleDebugger使用说明书与操作手册.docx")

doc = Document()

# ---------- 字体工具 ----------
def set_run_font(run, name="微软雅黑", size=10.5, bold=False, color=None, eastasia=True):
    run.font.name = name
    run.font.size = Pt(size)
    run.font.bold = bold
    if color is not None:
        run.font.color.rgb = color
    if eastasia:
        rPr = run._element.get_or_add_rPr()
        rFonts = rPr.find(qn('w:rFonts'))
        if rFonts is None:
            rFonts = OxmlElement('w:rFonts')
            rPr.append(rFonts)
        rFonts.set(qn('w:eastAsia'), name)

# 正文默认字体
style = doc.styles['Normal']
style.font.name = '微软雅黑'
style.font.size = Pt(10.5)
style.element.rPr.rFonts.set(qn('w:eastAsia'), '微软雅黑')

def h1(text):
    p = doc.add_heading(level=1)
    r = p.add_run(text)
    set_run_font(r, name="微软雅黑", size=16, bold=True)
    return p

def h2(text):
    p = doc.add_heading(level=2)
    r = p.add_run(text)
    set_run_font(r, name="微软雅黑", size=13, bold=True, color=RGBColor(0x1F, 0x4E, 0x79))
    return p

def h3(text):
    p = doc.add_heading(level=3)
    r = p.add_run(text)
    set_run_font(r, name="微软雅黑", size=11.5, bold=True, color=RGBColor(0x2E, 0x74, 0xB5))
    return p

def p(text="", bold=False, size=10.5):
    par = doc.add_paragraph()
    r = par.add_run(text)
    set_run_font(r, size=size, bold=bold)
    return par

def bullet(text):
    par = doc.add_paragraph(style='List Bullet')
    r = par.add_run(text)
    set_run_font(r)
    return par

def numbered(text):
    par = doc.add_paragraph(style='List Number')
    r = par.add_run(text)
    set_run_font(r)
    return par

def code(text):
    par = doc.add_paragraph()
    par.paragraph_format.left_indent = Inches(0.2)
    par.paragraph_format.space_after = Pt(6)
    for i, line in enumerate(text.split('\n')):
        if i > 0:
            par.add_run('\n')
        r = par.add_run(line)
        set_run_font(r, name="Consolas", size=9.5, eastasia=False)
    # 浅灰底纹
    pPr = par._p.get_or_add_pPr()
    shd = OxmlElement('w:shd')
    shd.set(qn('w:val'), 'clear')
    shd.set(qn('w:fill'), 'F2F2F2')
    pPr.append(shd)
    return par

def table(headers, rows, widths=None):
    t = doc.add_table(rows=1, cols=len(headers))
    t.style = 'Light Grid Accent 1'
    t.alignment = WD_TABLE_ALIGNMENT.CENTER
    hdr = t.rows[0].cells
    for i, htext in enumerate(headers):
        hdr[i].text = ""
        r = hdr[i].paragraphs[0].add_run(htext)
        set_run_font(r, size=10, bold=True, color=RGBColor(0xFF, 0xFF, 0xFF))
        # 表头底色
        tcPr = hdr[i]._tc.get_or_add_tcPr()
        shd = OxmlElement('w:shd')
        shd.set(qn('w:val'), 'clear')
        shd.set(qn('w:fill'), '4472C4')
        tcPr.append(shd)
    for row in rows:
        cells = t.add_row().cells
        for i, val in enumerate(row):
            cells[i].text = ""
            r = cells[i].paragraphs[0].add_run(str(val))
            set_run_font(r, size=9.5)
    if widths:
        for row in t.rows:
            for i, w in enumerate(widths):
                row.cells[i].width = Inches(w)
    doc.add_paragraph()
    return t

# =================== 封面 ===================
title = doc.add_paragraph()
title.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = title.add_run("BleDebugger 蓝牙调试工具")
set_run_font(r, name="微软雅黑", size=26, bold=True, color=RGBColor(0x1F, 0x4E, 0x79))
sub = doc.add_paragraph()
sub.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = sub.add_run("完整说明书与操作手册")
set_run_font(r, name="微软雅黑", size=16, bold=True, color=RGBColor(0x2E, 0x74, 0xB5))
meta = doc.add_paragraph()
meta.alignment = WD_ALIGN_PARAGRAPH.CENTER
r = meta.add_run("软件版本：BleDebuggerV1.5\n适用平台：Windows 10 / Windows 11（需蓝牙 BLE 支持）\n文档生成日期：2026-08-24")
set_run_font(r, name="微软雅黑", size=11, color=RGBColor(0x59, 0x59, 0x59))
doc.add_paragraph()

# =================== 1. 软件概述 ===================
h1("一、软件概述")
p("BleDebugger 是一款运行在 Windows 桌面上的低功耗蓝牙（BLE）设备调试工具，基于 .NET 8 与 WinForms 开发，"
  "底层使用 Windows.Devices.Bluetooth UWP API 进行蓝牙操作。它将常见的 BLE 调试动作（扫描、连接、读写、监听通知）"
  "与脚本自动化、TCP 网络桥接、加解密辅助整合到一个界面中，适合嵌入式/物联网工程师对 BLE 设备进行快速联调与协议验证。")
h3("核心功能")
bullet("BLE 设备扫描、按 MAC 过滤、连接 / 断开")
bullet("特征值读取（Read）与写入（Write / WriteWithoutResponse）")
bullet("Notify / Indicate 特征监听，实时显示设备上报数据")
bullet("ASCII / HEX 收发编码，切换时自动转换发送内容")
bullet("内置 Lua 脚本引擎（MoonSharp），支持用脚本编排扫描→连接→收发→桥接的完整自动化流程")
bullet("TCP 桥接：把 BLE 设备与 TCP 客户端打通，实现 BLE⇄TCP 双向数据转发")
bullet("AES-128-CBC-PKCS7 加解密辅助、CRC16/MODBUS 计算")
bullet("运行日志（界面 + 文件）与全局异常兜底，便于排错")

# =================== 2. 运行环境 ===================
h1("二、运行环境与文件结构")
h3("2.1 环境要求")
table(
    ["项目", "要求"],
    [
        ["操作系统", "Windows 10 或 Windows 11（依赖 Windows.Devices.Bluetooth，需 Windows 10 SDK 17763 及以上）"],
        ["硬件", "支持蓝牙低功耗（BLE）的蓝牙适配器，并已开启"],
        ["运行时", ".NET 8 运行时（若程序以自包含方式发布则无需单独安装）"],
        ["蓝牙权限", "系统设置中已开启蓝牙，且允许应用访问蓝牙"],
        ["防火墙", "使用 TCP 桥接时，需允许程序通过防火墙的入站端口"],
    ],
    widths=[1.6, 5.2])

h3("2.2 程序目录结构")
table(
    ["路径", "说明"],
    [
        ["BleDebugger.exe", "主程序"],
        ["Lua/ 目录", "存放 Lua 测试用例脚本（*.lua），会被脚本编辑器“测试用例”菜单自动加载"],
        ["DOCX/ 目录", "存放 Lua手册.pdf（脚本编辑器“Lua 手册”菜单会尝试打开它）"],
        ["Log/ 目录", "运行日志，按连接设备名归档（由 log4net 生成）"],
        ["error.log", "全局未捕获异常记录（位于程序运行目录）"],
    ],
    widths=[2.0, 4.8])

# =================== 3. 主界面详解 ===================
h1("三、主界面详解（ConnectionFrm）")
p("主界面分为三块：顶部工具栏、中部日志框、底部发送区。窗口标题为“BleDebuggerV1.5”，固定大小、不可最大化。")

h3("3.1 顶部工具栏（从左到右）")
table(
    ["控件", "说明"],
    [
        ["🔍 扫描", "开始扫描周围 BLE 设备；点击后扫描按钮禁用、停止按钮启用、日志清空、设备列表开始填充"],
        ["🛑 停止", "停止正在进行的扫描"],
        ["过滤框（占位符“⏳ 输入MAC过滤”）", "输入 MAC 地址片段实时过滤设备列表。支持 AA:BB:CC:DD:EE:FF 或 AABBCCDDEEFF，会自动忽略分隔符做模糊匹配；清空则显示全部"],
        ["设备下拉（ComboBox_Mac）", "显示已发现设备的 MAC 地址（按 MAC 排序）；选择一个用于连接"],
        ["🔗 连接", "连接下拉中当前选中的设备"],
        ["❌ 断开", "断开当前连接并将界面复位到初始状态"],
        ["📜 脚本", "打开独立的 Lua 脚本编辑器窗口（屏幕右半边居中）"],
        ["🧹 清除", "清空中部日志框"],
    ],
    widths=[2.4, 4.4])

h3("3.2 中部日志框")
p("只读多行文本框，显示所有操作日志与收发数据。每条日志带时间戳，格式为“[yyyy-MM-dd HH:mm:ss.fff] 内容”，"
  "两条日志之间空一行。当文本超过 20000 字符时会自动清空，防止内存无限增长。")

h3("3.3 底部发送区（从左到右）")
table(
    ["控件", "说明"],
    [
        ["Notify 特征下拉", "列出设备支持 Notify 的特征 UUID。选择某一项即自动打开该特征的_notify 监听_（再次选择会先退订旧订阅再订阅新的）"],
        ["Write 特征下拉", "列出设备支持 Write / WriteWithoutResponse 的特征 UUID；发送数据时使用该项"],
        ["编码下拉（ASCII / HEX）", "切换发送与接收的显示/解析编码；切换时会自动把发送框内容在 ASCII 与 HEX 之间转换"],
        ["发送框", "输入要发送的数据（多行）。ASCII 模式直接输入文本；HEX 模式输入十六进制字节"],
        ["📤 发送", "将发送框内容按当前编码发送到选中的 Write 特征"],
    ],
    widths=[2.0, 4.8])

h3("3.4 连接前提示标签")
p("在连接设备之前，Notify / Write 两个下拉框上方会覆盖显示淡色提示标签："
  "“⚠ 连接设备后，下拉选择 Write/Notify 属性”。连接成功并发现特征后，标签自动隐藏。"
  "（“连接设备后”指已成功连接并枚举出服务/特征，下拉框中才会出现可选项。）")

# =================== 4. 基础操作流程 ===================
h1("四、基础操作流程")
numbered("点击 🔍扫描：开始扫描，设备陆续出现在设备下拉中；可用过滤框按 MAC 片段实时筛选。")
numbered("在设备下拉中选择目标 MAC 地址，点击 🔗连接。程序会先停止扫描，解析 MAC 并异步发起连接。")
numbered("连接成功后，日志提示“连接设备成功！！！”，程序自动枚举 GATT 服务与特征，把支持 Write 的填入 Write 下拉、"
         "支持 Notify 的填入 Notify 下拉，并启用“发送”按钮。若服务数为 0，日志提示“请尝试断电后重连”。")
numbered("发送数据：在 Write 下拉选好特征 → 在发送框输入内容（ASCII 或 HEX，由编码下拉决定）→ 点击 📤发送。"
         "ASCII 模式按 UTF-8 直接发送；HEX 模式按字节解析（空格 / 逗号 / 冒号 / 横杠等非十六进制字符会被忽略，且长度必须为偶数）。")
numbered("接收数据：在 Notify 下拉选好特征 → 自动打开监听 → 设备上报的数据以 “RX (ASCII/HEX): …” 显示在日志。"
         "ASCII 模式会过滤不可见控制字符，HEX 模式显示十六进制。")
numbered("断开连接：点击 ❌断开。程序会关闭 Notify、释放 GATT 服务、断开设备、停止扫描、清空设备与特征列表，并把按钮复位到初始状态。")
numbered("切换编码：编码下拉在 ASCII / HEX 之间切换时，发送框内容会被自动双向转换；接收日志也按对应模式显示。")

h3("HEX 发送格式示例")
code("正确：48 65 6C 6C 6F        （空格分隔，等价于 Hello）\n"
     "正确：48656C6C6F            （连续十六进制，等价于 Hello）\n"
     "错误：486 56C              （长度为奇数，会提示格式错误）\n"
     "错误：48 65 ZZ             （ZZ 不是合法十六进制）")

# =================== 5. Lua 脚本编辑器 ===================
h1("五、Lua 脚本编辑器（LuaEdit）")
p("点击主界面 📜脚本 打开 LuaEdit 窗口（默认显示在屏幕右半边居中）。该窗口用于编写、运行和调试 Lua 自动化脚本。")
h3("5.1 菜单功能")
table(
    ["菜单", "说明"],
    [
        ["运行", "执行编辑器中的 Lua 脚本（同一时间只能运行一个脚本）"],
        ["停止", "停止当前脚本并重置 Lua 运行环境（与关闭脚本窗口效果一致）"],
        ["保存脚本", "将脚本另存为 .lua 文件（UTF-8 无 BOM）"],
        ["保存日志", "将下方输出控制台的内容追加保存为 .log 文件"],
        ["测试用例", "从程序目录 Lua/ 文件夹动态加载所有 *.lua 脚本到子菜单，点击即载入编辑器"],
        ["Lua 手册", "打开程序目录 DOCX/Lua手册.pdf（需该文件存在，否则提示未找到）"],
    ],
    widths=[1.8, 5.0])
h3("5.2 编辑区与输出区")
bullet("上方编辑区：FastColoredTextBox 控件，提供 VS Code 风格的 Lua 语法高亮（关键字 / 字符串 / 注释 / 数字 / 内建函数分色），支持中文输入法，支持 Ctrl+S 保存、Ctrl+V 粘贴。")
bullet("下方输出区：只读文本框，显示脚本运行时的日志与 print 输出。")

# =================== 6. Lua API 参考 ===================
h1("六、Lua 脚本 API 参考")
p("脚本运行在专用 Lua 线程（LuaEngine_Thread）上，使用 MoonSharp 软沙箱（Preset_SoftSandbox）。"
  "所有蓝牙、TCP、加解密能力通过以下全局表暴露。回调（onDeviceFound / onNotify / tcp.onData / tcp.onEvent）"
  "统一调度到该专用线程执行，避免跨线程冲突。")

h3("6.1 全局函数")
table(
    ["函数", "说明"],
    [
        ["print(...) ", "打印内容到输出控制台"],
        ["delay(ms)", "睡眠指定毫秒；可被“停止”中断（停止后会抛出异常终止脚本）"],
        ["tick()", "返回 UTC 毫秒时间戳（number）"],
        ["now()", "返回本地时间字符串，格式 yyyy-MM-dd HH:mm:ss.fff"],
        ["strToBytes(str, enc)", "字符串转字节表；enc 可为 \"utf8\"(默认) / \"ascii\" / \"gbk\""],
        ["bytesToStr(data, enc)", "字节表转字符串；enc 同上"],
        ["bytesToHex(data)", "字节表转空格分隔的 HEX 字符串，如 \"48 65 6C 6C 6F\""],
    ],
    widths=[2.4, 4.4])

h3("6.2 ble.* 蓝牙 API")
table(
    ["函数", "返回值 / 说明"],
    [
        ["ble.scan(timeoutMs=5000)", "触发主窗口扫描（异步，不阻塞脚本）；返回 0"],
        ["ble.startScan()", "开始扫描"],
        ["ble.stopScan()", "停止扫描"],
        ["ble.connect(mac)", "连接指定 MAC 地址的设备"],
        ["ble.write(serviceUuid, charUuid, data)", "写数据；data 为字节表（如 {0x48,0x65}）"],
        ["ble.read(serviceUuid, charUuid)", "读特征值，返回字节表"],
        ["ble.disconnect()", "断开当前连接"],
        ["ble.isConnected()", "是否已连接（bool）"],
        ["ble.wait(timeoutMs=5000)", "阻塞等待一次 Notify 数据（可被停止中断）；超时返回空表"],
        ["ble.lastData()", "最近一次接收数据（当前版本未实现缓存，固定返回空表）"],
        ["ble.log(msg)", "输出日志到控制台"],
        ["ble.getCharacteristics(filter=\"\")", "获取已发现特征；filter 可为 read/write/writeWithoutResponse/notify/indicate/all/\"\"；返回 {count, charUuids, serviceUuids, properties}"],
        ["ble.enableNotify(charUuid, useIndicate)", "启用 Notify（useIndicate=false）或 Indicate（true）；返回 bool"],
        ["ble.enableIndicate(charUuid)", "启用 Indicate；返回 bool"],
        ["ble.setConnectionParams(interval, latency, timeout)", "设置连接参数；Windows 10 SDK 17763 不支持，固定返回 false 并给出提示"],
        ["ble.pairDevice()", "发起系统配对对话框"],
        ["ble.crc16(data)", "CRC16/MODBUS 计算，返回 number"],
        ["ble.getMAC()", "返回 {bytes={...}, str=\"AA:BB:...\", authentication={...}}；authentication 为 \"ocamar@\"+MAC 字节[2..5] 的十六进制大写（共 15 字节 ASCII）"],
        ["ble.onDeviceFound(cb)", "注册设备发现回调；cb(deviceInfo) 在每次收到广播时调用"],
        ["ble.onNotify(cb)", "注册 Notify 数据回调；cb(dataTable) 在收到 Notify 时调用"],
    ],
    widths=[3.3, 3.5])

p("deviceInfo 回调参数（表）字段：mac、name、rssi、connectable、advertisement_type、channel、"
  "service_uuids(表)、manufacturer_data(表)、service_data(表)、raw_data(HEX 字符串)、raw_bytes(字节表)。")

h3("6.3 aes.* 加解密")
p("AES-128-CBC-PKCS7，使用代码中固定的密钥与 IV。encrypt / decrypt 输入输出均为字节表。")
code("aes.encrypt(data) -> table   加密\n"
     "aes.decrypt(data) -> table   解密\n\n"
     "固定 Key = {0x60,0x15,0x18,0x62,0x3A,0x90,0xD9,0xCB,\n"
     "             0xC7,0xB6,0x7C,0xC1,0xCF,0xB7,0xF2,0x2A}\n"
     "固定 IV  = {0x42,0x1A,0xDF,0x93,0x0C,0xCF,0x8A,0x0F,\n"
     "             0xA3,0x28,0x54,0x96,0x2C,0xDF,0xBB,0xE7}")

h3("6.4 tcp.* TCP 桥接 API")
table(
    ["函数", "说明"],
    [
        ["tcp.start(port)", "启动 TCP 服务监听指定端口；返回 bool"],
        ["tcp.stop()", "停止 TCP 服务"],
        ["tcp.status()", "返回 \"stopped\" 或 \"running:端口\""],
        ["tcp.clients()", "当前已连接客户端数量（int）"],
        ["tcp.send(data)", "把字节表发送到所有客户端，返回成功发送的客户端数"],
        ["tcp.sendText(text)", "把文本发送到所有客户端，返回成功发送的客户端数"],
        ["tcp.onData(cb)", "注册 TCP 数据接收回调；cb(clientId, dataTable)"],
        ["tcp.onEvent(cb)", "注册客户端连接 / 断开事件回调；cb(msg)"],
    ],
    widths=[2.2, 4.6])

h3("6.5 数据格式约定")
bullet("字节在 Lua 中用 1-based 索引的 table 表示，例如 {0x48, 0x65, 0x6C, 0x6C, 0x6F} 表示 \"Hello\"。")
bullet("字符串与字节互转使用 strToBytes / bytesToStr；字节与 HEX 字符串互转使用 bytesToHex / 手动解析。")
bullet("ble.write 的 data 参数、ble.onNotify 回调的入参、tcp.send 的 data 参数均为上述字节表。")

h3("6.6 脚本运行机制与注意事项")
bullet("脚本在专用 Lua 线程执行，DoString 不阻塞 UI。")
bullet("点“停止”会立即中断 delay()/ble.wait() 并清空回调队列；关闭脚本窗口等同于停止。")
bullet("同一时间只能运行一个脚本；脚本正在运行时再点“运行”会提示“脚本正在运行中，请先停止”。")
bullet("脚本停止后会重建 Lua 运行环境（Script 实例重建），旧回调自动失效，无需手动清理。")

# =================== 7. TCP 桥接实战 ===================
h1("七、TCP 桥接实战")
p("TCP 桥接用于把 BLE 设备与 TCP 网络打通，典型场景是把 BLE 设备当作“串口”接入上位机或云端。"
  "双向转发原理如下：")
bullet("TCP 客户端发来的数据 → 转发到 BLE 的 Write 特征（依赖主界面选中的 Write 特征，即 BleApiBridge.WriteService / WriteCharacteristic）。")
bullet("BLE Notify 收到的数据 → 由脚本在 onNotify 回调中调用 tcp.send() 转发给所有 TCP 客户端。")
p("注意：TCP→BLE 方向依赖主界面先在 Write 下拉选好特征；BLE→TCP 方向由 Lua 脚本驱动。")

h3("典型桥接脚本示例")
code("-- 启动 TCP 服务，监听 8888\n"
     "tcp.start(8888)\n"
     "ble.log(\"TCP bridge started\")\n\n"
     "-- TCP 收到的数据，转发给 BLE 写特征（需先在界面选好 Write 特征）\n"
     "tcp.onData(function(clientId, data)\n"
     "    ble.write(\"0000ffe0-0000-1000-8000-00805f9b34fb\",\n"
     "              \"0000ffe1-0000-1000-8000-00805f9b34fb\", data)\n"
     "end)\n\n"
     "-- BLE Notify 收到的数据，转发给所有 TCP 客户端\n"
     "ble.onNotify(function(data)\n"
     "    tcp.send(data)\n"
     "end)\n\n"
     "-- 连接设备并启用 Notify（charUuid 换成实际特征值）\n"
     "ble.connect(\"AA:BB:CC:DD:EE:FF\")\n"
     "ble.enableNotify(\"0000ffe1-0000-1000-8000-00805f9b34fb\", false)")

# =================== 8. 日志与调试 ===================
h1("八、日志与调试")
bullet("主窗口日志框：所有操作、收发数据、错误提示都会在此显示，便于实时观察。")
bullet("文件日志：通过 log4net 输出到 Log/{设备名}/ 目录，按连接设备名归档，适合长期抓包分析。")
bullet("全局异常兜底：Lua 线程 / TCP 接收线程 / Notify 回调中任何未捕获异常，不再直接带走整个进程，"
      "而是写入程序运行目录的 error.log 并弹窗提示。遇到崩溃先看 error.log 即可定位根因。")

# =================== 9. 快捷键与技巧 ===================
h1("九、使用技巧与注意事项")
bullet("过滤框输入数字为正常半角显示（旧版本曾因输入法全角模式导致数字显示异常放大，现已修复）。")
bullet("编码下拉在 ASCII/HEX 间切换时，发送框内容会被自动双向转换，无需手动重输。")
bullet("连接前，Notify/Write 下拉上方有淡色提示标签引导你选择特征。")
bullet("点击“连接”会自动停止正在进行的扫描。")
bullet("扫描到的设备较多时，设备列表刷新做了 250ms 限流，避免界面卡顿。")

# =================== 10. 常见问题 ===================
h1("十、常见问题与排错（FAQ）")
table(
    ["现象", "可能原因与处理"],
    [
        ["连接后 Write/Notify 下拉为空，或服务数 0", "设备 GATT 尚未就绪。日志会提示“请尝试断电后重连”，设备重新上电后再连即可"],
        ["点击连接后软件卡死无响应", "旧版本 Notify 死循环导致；当前版本已修复（设备不可达时不再在 UI 线程无限自旋）。若仍卡，检查是否已有其他 BleDebugger 实例锁定 exe"],
        ["HEX 发送报“格式错误”", "检查十六进制长度是否为偶数，且只包含 0-9 A-F（大小写均可），分隔符仅可为空格/逗号/冒号/横杠"],
        ["TCP 客户端连不上", "确认程序已 tcp.start(port)、端口正确、Windows 防火墙已放行该入站端口"],
        ["脚本收不到 Notify", "确认已调用 ble.enableNotify(charUuid, false) 且传入的 charUuid 真实存在、设备确实在下发 Notify"],
        ["脚本运行时点“运行”无反应", "同一时间只能运行一个脚本，请先点“停止”"],
        ["程序异常退出", "查看程序目录 error.log，其中记录了未捕获异常的堆栈"],
    ],
    widths=[2.6, 4.2])

# =================== 11. 版本修复记录 ===================
h1("十一、本版已修复的重要问题")
h3("连接卡死（主因）")
p("旧版在 Notify / EnableNotify 中使用 do { GetResults() } while(Unreachable) 死循环。"
  "由于异步操作已完成，GetResults() 会立即返回同一结果且不会重新发起写操作，"
  "一旦设备返回 Unreachable 就会在 UI 线程无限自旋导致整个程序冻结。现改为仅取一次结果，"
  "不可达时按失败处理（日志提示“特征值不可用”），不再自旋。")
h3("健壮性修复")
bullet("Lua 消费线程竞态死亡：旧版 Stop 后线程可能“自杀”，导致 onNotify / onDeviceFound / tcp.onData 等回调永久失效且无报错；现改为线程自行排空并复位，永不主动退出。")
bullet("全局未捕获异常兜底：新增 ThreadException / UnhandledException 处理，异常写入 error.log 并弹窗。")
bullet("Notify 空选择 NRE：未选择特征时不再抛出 NullReferenceException。")
bullet("扫描线程忙等 + 广播风暴：恢复线程让出 CPU，并对 UI 刷新做 250ms 限流，避免高负载下界面卡顿。")
bullet("TcpBridge 客户端清理：修复重复删除后 Close 导致的空引用。")
bullet("过滤框输入法：ImeMode 由全角（AlphaFull）改为禁用（Disable），输入数字恢复正常半角显示。")

doc.save(OUT)
print("SAVED:", OUT)
