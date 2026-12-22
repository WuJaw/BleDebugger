"""生成 BleDebugger Lua 手册"""
import os
from docx import Document
from docx.shared import Pt, Cm, RGBColor
from docx.enum.text import WD_ALIGN_PARAGRAPH
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml.ns import qn
from docx.oxml import OxmlElement

doc = Document()

# 默认字体
style = doc.styles['Normal']
style.font.name = '微软雅黑'
style._element.rPr.rFonts.set(qn('w:eastAsia'), '微软雅黑')
style.font.size = Pt(10)

def set_heading_style(para, size, bold=True, color=None):
    run = para.runs[0] if para.runs else para.add_run()
    run.font.size = Pt(size)
    run.font.bold = bold
    if color:
        run.font.color.rgb = RGBColor(*color)

def add_h1(doc, text):
    p = doc.add_paragraph()
    run = p.add_run(text)
    run.font.size = Pt(16)
    run.font.bold = True
    run.font.color.rgb = RGBColor(0x1F, 0x49, 0x7D)
    p.paragraph_format.space_before = Pt(12)
    p.paragraph_format.space_after = Pt(6)
    return p

def add_h2(doc, text):
    p = doc.add_paragraph()
    run = p.add_run(text)
    run.font.size = Pt(12)
    run.font.bold = True
    run.font.color.rgb = RGBColor(0x2E, 0x75, 0xB6)
    p.paragraph_format.space_before = Pt(8)
    p.paragraph_format.space_after = Pt(4)
    return p

def add_code(doc, text):
    p = doc.add_paragraph()
    run = p.add_run(text)
    run.font.name = 'Courier New'
    run.font.size = Pt(9)
    run.font.color.rgb = RGBColor(0x1F, 0x49, 0x7D)
    p.paragraph_format.space_before = Pt(2)
    p.paragraph_format.space_after = Pt(2)
    return p

def add_note(doc, text):
    p = doc.add_paragraph()
    run = p.add_run(text)
    run.font.size = Pt(9)
    run.font.color.rgb = RGBColor(0xC0, 0x00, 0x00)
    p.paragraph_format.space_before = Pt(2)
    p.paragraph_format.space_after = Pt(4)
    return p

def add_param_table(doc, rows):
    tbl = doc.add_table(rows=1, cols=3)
    tbl.style = 'Table Grid'
    # 表头
    hdr_cells = tbl.rows[0].cells
    for i, h in enumerate(['参数', '类型', '说明']):
        hdr_cells[i].text = h
        hdr_cells[i].paragraphs[0].runs[0].font.bold = True
        hdr_cells[i].paragraphs[0].runs[0].font.size = Pt(9)
    for row_data in rows:
        cells = tbl.add_row().cells
        for i, val in enumerate(row_data):
            cells[i].text = val
            cells[i].paragraphs[0].runs[0].font.size = Pt(9)
    return tbl

def add_para(doc, text, bold=False):
    p = doc.add_paragraph(text)
    p.runs[0].font.bold = bold
    p.runs[0].font.size = Pt(10)
    p.paragraph_format.space_before = Pt(2)
    p.paragraph_format.space_after = Pt(4)
    return p

def gap(doc):
    p = doc.add_paragraph()
    p.paragraph_format.space_before = Pt(0)
    p.paragraph_format.space_after = Pt(4)

def page_break(doc):
    doc.add_page_break()

# ═══════════════════════════════════════════════════════════
# 封面
# ═══════════════════════════════════════════════════════════
add_h1(doc, 'BleDebugger Lua 脚本开发手册')
add_para(doc, '基于 MoonSharp 引擎的自定义 Lua 脚本接口，用于 BLE 设备扫描、连接、数据收发、加密通信与 TCP 桥接')
gap(doc)
add_para(doc, '版本更新说明：')
add_para(doc, '  • ble.discover() 已移除 — 连接成功后自动发现服务和特征值，无需手动调用')
add_para(doc, '  • 新增 tcp.* 命名空间 — TCP 服务桥接，支持 BLE 数据转发到局域网')
add_para(doc, '  • 新增 ble.crc16() — CRC-16/MODBUS 校验')
add_para(doc, '  • 新增 ble.isConnected() — 查询连接状态')
gap(doc)

# 目录
add_h1(doc, '目录')
add_para(doc, '1. 概述')
add_para(doc, '2. 全局函数')
add_para(doc, '3. BLE 接口 (ble.*)')
add_para(doc, '4. AES 加密接口 (aes.*)')
add_para(doc, '5. TCP 桥接接口 (tcp.*)')
add_para(doc, '6. 回调数据结构')
add_para(doc, '7. 典型示例脚本')

# ═══════════════════════════════════════════════════════════
# 第1章
# ═══════════════════════════════════════════════════════════
page_break(doc)
add_h1(doc, '1. 概述')
add_para(doc, 'BleDebugger 集成了 MoonSharp Lua 引擎，允许用户通过 Lua 脚本自动化控制 BLE 设备的扫描、连接、数据收发、加密通信和 TCP 桥接。')
add_para(doc, '脚本在专用线程（LuaEngine_Thread）上执行，所有 BLE 和 TCP 回调（onDeviceFound、onNotify、tcp.onData、tcp.onEvent）均经由该线程调度，无需手动处理线程安全问题。')
add_note(doc, '📌 重要： 脚本执行后若需持续监听 BLE/TCP 事件，必须用 while true do delay(1000) end 保持脚本运行，否则脚本结束后回调将不再触发。')
gap(doc)
add_h2(doc, '可用命名空间')
add_param_table(doc, [
    ('命名空间', '说明', ''),
    ('ble.*', 'BLE 操作接口（扫描/连接/读写/通知）', ''),
    ('aes.*', 'AES-128-CBC-PKCS7 加密/解密', ''),
    ('tcp.*', 'TCP 服务桥接（服务端/客户端数据转发）', ''),
    ('print()', '输出日志到调试窗口', ''),
    ('delay()', '毫秒级延时', ''),
    ('tick()', '获取当前 Unix 时间戳（毫秒）', ''),
    ('now()', '获取当前时间字符串', ''),
])

# ═══════════════════════════════════════════════════════════
# 第2章
# ═══════════════════════════════════════════════════════════
page_break(doc)
add_h1(doc, '2. 全局函数')

add_h2(doc, 'print(msg)')
add_para(doc, '将字符串输出到调试日志窗口。仅接受字符串参数，如需输出数字或 table，请先用 tostring() 转换。')
add_param_table(doc, [('msg', 'string', '要输出的文本（nil 时输出 "nil"）')])
add_para(doc, '返回值： 无')
add_code(doc, "print('Hello BLE!')")
add_code(doc, "print('RSSI = ' .. tostring(device.rssi))")
gap(doc)

add_h2(doc, 'delay(ms)')
add_para(doc, '阻塞当前 Lua 脚本线程指定的毫秒数。常用于等待连接或收包间隔。')
add_param_table(doc, [('ms', 'number', '延时毫秒数（整数）')])
add_para(doc, '返回值： 无')
add_code(doc, 'delay(1000)   -- 等待 1 秒')
add_note(doc, '⚠ delay 会阻塞 Lua 线程，不可用于 UI 线程。脚本停止时，delay 会因 OperationCanceledException 中断。')
gap(doc)

add_h2(doc, 'tick() -> number')
add_para(doc, '返回 UTC Unix 时间戳，单位毫秒，可用于计时或打时间戳日志。')
add_para(doc, '返回值： number — 当前 UTC 毫秒时间戳')
add_code(doc, 'local t0 = tick()')
add_code(doc, 'delay(500)')
add_code(doc, "print('耗时 ms: ' .. tostring(tick() - t0))")
gap(doc)

add_h2(doc, 'now() -> string')
add_para(doc, '返回本地时间字符串，格式 yyyy-MM-dd HH:mm:ss.fff，适合在日志中打可读时间戳。')
add_para(doc, '返回值： string — 本地时间字符串')
add_code(doc, "print('[' .. now() .. '] 连接完成')")

# ═══════════════════════════════════════════════════════════
# 第3章
# ═══════════════════════════════════════════════════════════
page_break(doc)
add_h1(doc, '3. BLE 接口 (ble.*)')

add_h2(doc, 'ble.scan(timeout?)')
add_para(doc, '触发主窗口启动 BLE 扫描，fire-and-forget，不阻塞 Lua 线程。扫描结果显示在主窗口设备列表中。')
add_param_table(doc, [('timeout', 'number?', '扫描超时毫秒数，默认 5000')])
add_para(doc, '返回值： number — 始终返回 0')
add_code(doc, 'ble.scan(3000)   -- 触发 3 秒扫描，不等待')
gap(doc)

add_h2(doc, 'ble.startScan()')
add_para(doc, '启动 BLE 持续扫描（不自动停止），直到调用 ble.stopScan()。适合配合 ble.onDeviceFound 回调使用。')
add_code(doc, 'ble.startScan()')
add_code(doc, 'delay(5000)')
add_code(doc, 'ble.stopScan()')
gap(doc)

add_h2(doc, 'ble.stopScan()')
add_para(doc, '停止正在进行的 BLE 扫描。')
add_code(doc, 'ble.stopScan()')
gap(doc)

add_h2(doc, 'ble.connect(mac)')
add_para(doc, '向指定 MAC 地址的 BLE 设备发起连接。连接建立后自动发现服务和特征值，无需额外调用 discover。')
add_param_table(doc, [('mac', 'string', '设备 MAC 地址，格式 AA:BB:CC:DD:EE:FF（大写，冒号分隔）')])
add_para(doc, '返回值： 无')
add_code(doc, "ble.connect('AA:BB:CC:DD:EE:FF')")
add_code(doc, 'delay(2000)   -- 等待连接和服务发现完成')
add_code(doc, '-- 连接成功后即可使用 ble.write / ble.enableNotify')
gap(doc)

add_h2(doc, 'ble.isConnected() -> bool')
add_para(doc, '查询当前是否已连接到 BLE 设备。')
add_para(doc, '返回值： bool — 已连接返回 true')
add_code(doc, "if ble.isConnected() then print('已连接') end")
gap(doc)

add_h2(doc, 'ble.disconnect()')
add_para(doc, '断开当前已连接的 BLE 设备。调用为 fire-and-forget，不阻塞 Lua 线程。')
add_code(doc, 'ble.disconnect()')
gap(doc)

add_h2(doc, 'ble.write(svc, char, data)')
add_para(doc, '向指定特征值写入字节数组。data 为 Lua table（索引从 1 开始，每个元素为 0~255 的整数）。')
add_param_table(doc, [
    ('svc', 'string', '服务 UUID（完整格式，小写）'),
    ('char', 'string', '特征值 UUID（完整格式，小写）'),
    ('data', 'table', '字节数组，例如 {0x01, 0x02, 0xFF}'),
])
add_para(doc, '返回值： 无')
add_code(doc, "local svc  = '0000fff0-0000-1000-8000-00805f9b34fb'")
add_code(doc, "local char = '0000fff2-0000-1000-8000-00805f9b34fb'")
add_code(doc, 'ble.write(svc, char, {0x01, 0xA0, 0xFF})')
gap(doc)

add_h2(doc, 'ble.read(svc, char) -> table')
add_para(doc, '从指定特征值读取数据，返回 Lua table（字节数组）。')
add_param_table(doc, [
    ('svc', 'string', '服务 UUID'),
    ('char', 'string', '特征值 UUID（需具有 Read 属性）'),
])
add_para(doc, '返回值： table — 字节数组（索引从 1 开始）')
add_code(doc, "local data = ble.read('0000fff0-...', '0000fff1-...')")
add_code(doc, "print('读取长度: ' .. tostring(#data))")
gap(doc)

add_h2(doc, 'ble.wait(timeout?) -> table')
add_para(doc, '阻塞等待一次 Notify/Indicate 数据包到达，超时后返回空 table。适合轮询式（非回调式）接收。')
add_param_table(doc, [('timeout', 'number?', '等待超时毫秒数，默认 5000')])
add_para(doc, '返回值： table — 收到的字节数组；超时返回空 table {}')
add_code(doc, 'local resp = ble.wait(3000)')
add_code(doc, "if #resp > 0 then print('收到响应') end")
add_note(doc, '⚠ ble.wait 与 ble.onNotify 不可同时使用，两者共享同一个通知信号。')
gap(doc)

add_h2(doc, 'ble.lastData() -> table')
add_para(doc, '获取最近一次收到的 Notify 数据包（字节数组）。不等待，立即返回。')
add_para(doc, '返回值： table — 字节数组（无数据时返回空 table {}）')
add_code(doc, "local last = ble.lastData()")
add_code(doc, "print('上次数据长度: ' .. tostring(#last))")
gap(doc)

add_h2(doc, 'ble.getCharacteristics(filter?) -> table')
add_para(doc, '获取已发现的特征值列表，可按属性过滤。')
add_param_table(doc, [('filter', 'string?', '"read" / "write" / "writeWithoutResponse" / "notify" / "indicate" / "all" / ""（全部，默认）')])
add_para(doc, '返回值： table — { count: number, charUuids: table, properties: table }')
add_code(doc, "local chars = ble.getCharacteristics('notify')")
add_code(doc, "print('Notify 特征值数: ' .. tostring(chars.count))")
gap(doc)

add_h2(doc, 'ble.enableNotify(char, useIndicate) -> bool')
add_para(doc, '对指定特征值启用 Notify 或 Indicate 监听。必须在 ble.connect() 等待完成后调用。')
add_param_table(doc, [
    ('char', 'string', '特征值 UUID'),
    ('useIndicate', 'bool', 'false = Notify，true = Indicate'),
])
add_para(doc, '返回值： bool — 成功返回 true，失败返回 false')
add_code(doc, "local ok = ble.enableNotify('0000fff1-0000-1000-8000-00805f9b34fb', false)")
gap(doc)

add_h2(doc, 'ble.enableIndicate(char) -> bool')
add_para(doc, 'ble.enableNotify(char, true) 的快捷形式，启用 Indicate 监听。')
add_param_table(doc, [('char', 'string', '特征值 UUID')])
add_code(doc, "ble.enableIndicate('0000fff1-0000-1000-8000-00805f9b34fb')")
gap(doc)

add_h2(doc, 'ble.setConnectionParams(interval, latency, timeout) -> bool')
add_para(doc, '向系统请求调整 BLE 连接参数（需设备和系统双方支持）。')
add_param_table(doc, [
    ('interval', 'number', '连接间隔，单位 1.25 ms，范围 6~3200（即 7.5 ms~4 s）'),
    ('latency', 'number', '从机延迟（跳过连接事件数），范围 0~499'),
    ('timeout', 'number', '链路超时，单位 10 ms，范围 10~32000（即 100 ms~320 s）'),
])
add_code(doc, '-- 高速模式：间隔 7.5ms，无延迟，超时 5s')
add_code(doc, 'ble.setConnectionParams(6, 0, 500)')
gap(doc)

add_h2(doc, 'ble.pairDevice()')
add_para(doc, '向系统发起蓝牙配对请求，弹出系统配对对话框。')
add_code(doc, 'ble.pairDevice()')
gap(doc)

add_h2(doc, 'ble.log(msg)')
add_para(doc, '通过 BleApiBridge 的日志回调输出消息，功能等同于 print()。')
add_param_table(doc, [('msg', 'string', '日志文本')])
add_code(doc, "ble.log('自定义日志')")
gap(doc)

add_h2(doc, 'ble.crc16(data) -> number')
add_para(doc, '计算字节数组的 CRC-16/MODBUS 校验码。')
add_param_table(doc, [('data', 'table', '字节数组（索引从 1 开始）')])
add_para(doc, '返回值： number — 16 位 CRC 校验值')
add_code(doc, 'local crc = ble.crc16({0x01, 0x02, 0x03})')
add_code(doc, "print(string.format('CRC16: %04X', crc))")
gap(doc)

add_h2(doc, 'ble.onDeviceFound(callback)')
add_para(doc, '注册设备发现回调。每次 BLE 扫描发现新广播包时触发，回调在 Lua 专用线程上执行。')
add_param_table(doc, [('callback', 'function', '回调函数，接收一个 device table 参数（详见 6.1 节）')])
add_code(doc, "ble.onDeviceFound(function(dev)")
add_code(doc, "  print(dev.mac .. '  ' .. (dev.name or '') .. '  RSSI=' .. tostring(dev.rssi))")
add_code(doc, 'end)')
add_code(doc, 'ble.startScan()')
gap(doc)

add_h2(doc, 'ble.onNotify(callback)')
add_para(doc, '注册 Notify/Indicate 数据回调。每次收到通知数据时触发，回调在 Lua 专用线程上执行。应在 ble.enableNotify() 之前调用以避免漏包。')
add_param_table(doc, [('callback', 'function', '回调函数，接收一个字节数组 table（索引从 1 开始）')])
add_note(doc, '⚠ ble.onNotify 与 ble.wait 不可同时使用。')
add_code(doc, "ble.onNotify(function(data)")
add_code(doc, "  local hex = {}")
add_code(doc, '  for i = 1, #data do')
add_code(doc, "    hex[i] = string.format('%02X', data[i])")
add_code(doc, '  end')
add_code(doc, "  print('[Notify] ' .. table.concat(hex, ' '))")
add_code(doc, 'end)')

# ═══════════════════════════════════════════════════════════
# 第4章
# ═══════════════════════════════════════════════════════════
page_break(doc)
add_h1(doc, '4. AES 加密接口 (aes.*)')
add_para(doc, '内置 AES-128-CBC-PKCS7 加解密，密钥和 IV 在 BleApiBridge.cs 中硬编码，用于与特定固件通信。')
gap(doc)

add_h2(doc, 'aes.encrypt(data) -> table')
add_para(doc, '使用内置 AES-128-CBC-PKCS7 密钥加密字节数组。')
add_param_table(doc, [('data', 'table', '明文字节数组（索引从 1 开始）')])
add_para(doc, '返回值： table — 加密后字节数组')
add_code(doc, 'local enc = aes.encrypt({0x01, 0x02, 0x03, 0x04})')
add_code(doc, "print('加密后长度: ' .. tostring(#enc))")
gap(doc)

add_h2(doc, 'aes.decrypt(data) -> table')
add_para(doc, '使用内置 AES-128-CBC-PKCS7 密钥解密字节数组。')
add_param_table(doc, [('data', 'table', '密文字节数组（索引从 1 开始）')])
add_para(doc, '返回值： table — 解密后字节数组')
add_code(doc, 'local plain = aes.decrypt({0xA1, 0xB2})')
add_code(doc, "print('解密后首字节: 0x' .. string.format('%02X', plain[1] or 0))")

# ═══════════════════════════════════════════════════════════
# 第5章
# ═══════════════════════════════════════════════════════════
page_break(doc)
add_h1(doc, '5. TCP 桥接接口 (tcp.*)')
add_para(doc, 'TCP 桥接允许 Lua 脚本作为 TCP 服务端，接收客户端连接并转发数据。可用于将 BLE 设备数据桥接到局域网内的其他程序。')
gap(doc)

add_h2(doc, 'tcp.start(port) -> bool')
add_para(doc, '启动 TCP 服务端，监听指定端口。')
add_param_table(doc, [('port', 'number', '端口号，范围 1~65535')])
add_para(doc, '返回值： bool — 启动成功返回 true，端口被占用返回 false')
add_code(doc, 'tcp.start(9000)')
add_code(doc, "print('TCP 服务已启动，端口 9000')")
gap(doc)

add_h2(doc, 'tcp.stop()')
add_para(doc, '停止 TCP 服务，关闭所有客户端连接。')
add_code(doc, 'tcp.stop()')
gap(doc)

add_h2(doc, 'tcp.status() -> string')
add_para(doc, '查询 TCP 服务状态。')
add_para(doc, '返回值： string — "stopped" 或 "running:端口"，例如 "running:9000"')
add_code(doc, "local st = tcp.status()")
add_code(doc, "if st == 'stopped' then print('未运行') else print('运行中: ' .. st) end")
gap(doc)

add_h2(doc, 'tcp.clients() -> number')
add_para(doc, '获取当前已连接的客户端数量。')
add_para(doc, '返回值： number — 已连接客户端数')
add_code(doc, "print('当前客户端数: ' .. tostring(tcp.clients()))")
gap(doc)

add_h2(doc, 'tcp.send(data) -> number')
add_para(doc, '发送原始字节（Lua table）到所有已连接的 TCP 客户端。')
add_param_table(doc, [('data', 'table', '字节数组，索引从 1 开始，元素为 0~255 的整数')])
add_para(doc, '返回值： number — 成功发送的客户端数量')
add_code(doc, 'tcp.send({0x01, 0x02, 0xFF})')
add_code(doc, "local n = tcp.send({0xAA, 0xBB})")
add_code(doc, "print('已发送给 ' .. tostring(n) .. ' 个客户端')")
gap(doc)

add_h2(doc, 'tcp.sendText(text) -> number')
add_para(doc, '发送文本字符串到所有已连接的 TCP 客户端（末尾不带换行符）。')
add_param_table(doc, [('text', 'string', '要发送的文本')])
add_para(doc, '返回值： number — 成功发送的客户端数量')
add_code(doc, "tcp.sendText('Hello from BLE!')")
gap(doc)

add_h2(doc, 'tcp.onData(callback)')
add_para(doc, '注册 TCP 数据接收回调。当任意客户端发来数据时触发，回调在 Lua 专用线程上执行。')
add_param_table(doc, [
    ('callback', 'function', '回调函数，签名为 callback(clientId, data)，clientId 为客户端标识（数字），data 为字节数组 table'),
])
add_note(doc, '⚠ 回调在 Lua 专用线程上执行，避免在回调中执行耗时操作。')
add_code(doc, "tcp.onData(function(id, data)")
add_code(doc, "  print('来自客户端 ' .. tostring(id) .. ': ' .. #data .. ' 字节')")
add_code(doc, '  -- 透传到 BLE 设备')
add_code(doc, '  ble.write(svc, wr, data)')
add_code(doc, 'end)')
gap(doc)

add_h2(doc, 'tcp.onEvent(callback)')
add_para(doc, '注册 TCP 连接/断开事件回调。当客户端连接或断开时触发，回调在 Lua 专用线程上执行。')
add_param_table(doc, [('callback', 'function', '回调函数，签名为 callback(msg)，msg 为事件描述字符串')])
add_code(doc, "tcp.onEvent(function(msg)")
add_code(doc, "  print('[TCP 事件] ' .. msg)")
add_code(doc, 'end)')

# ═══════════════════════════════════════════════════════════
# 第6章
# ═══════════════════════════════════════════════════════════
page_break(doc)
add_h1(doc, '6. 回调数据结构')

add_h2(doc, '6.1 onDeviceFound — 设备信息表 (device)')
add_para(doc, 'ble.onDeviceFound 回调中收到的 device table 包含以下字段：')
add_param_table(doc, [
    ('字段名', '类型', '说明'),
    ('device.mac', 'string', '设备 MAC 地址，格式 AA:BB:CC:DD:EE:FF'),
    ('device.name', 'string', '设备广播名称（可能为空字符串）'),
    ('device.rssi', 'number', '信号强度，单位 dBm（负值，越大越近）'),
    ('device.connectable', 'bool', '是否为可连接广播包'),
    ('device.service_uuids', 'table', '服务 UUID 字符串数组（索引从 1 开始）'),
    ('device.manufacturer_data', 'string', '制造商数据，格式 CompanyId:HexData'),
    ('device.raw_data', 'string', '广播原始数据十六进制字符串（空格分隔）'),
    ('device.raw_bytes', 'table', 'raw_data 的字节数组形式（索引从 1 开始）'),
])
gap(doc)

add_h2(doc, '6.2 onNotify — 数据表 (data)')
add_para(doc, 'ble.onNotify 和 ble.wait 返回的 data table 结构：')
add_param_table(doc, [
    ('字段名', '类型', '说明'),
    ('data[1] ~ data[n]', 'number', '字节值（0~255），索引从 1 开始'),
    ('#data', 'number', '数据长度（字节数）'),
])
gap(doc)

add_h2(doc, '6.3 tcp.onData — TCP 数据 (clientId, data)')
add_para(doc, 'tcp.onData 回调参数：')
add_param_table(doc, [
    ('字段名', '类型', '说明'),
    ('clientId', 'number', '客户端标识 ID（数字）'),
    ('data', 'table', '收到的字节数组（索引从 1 开始）'),
])
gap(doc)

add_h2(doc, '6.4 tcp.onEvent — TCP 事件 (msg)')
add_para(doc, 'tcp.onEvent 回调参数：')
add_param_table(doc, [
    ('字段名', '类型', '说明'),
    ('msg', 'string', '事件描述，例如 "Client 1 connected"、"Client 1 disconnected"'),
])

# ═══════════════════════════════════════════════════════════
# 第7章
# ═══════════════════════════════════════════════════════════
page_break(doc)
add_h1(doc, '7. 典型示例脚本')

add_h2(doc, '7.1 扫描并打印所有设备')
add_para(doc, '注册 onDeviceFound 回调，启动扫描 5 秒，打印所有广播包信息：')
add_code(doc, "ble.onDeviceFound(function(dev)")
add_code(doc, "  local name = dev.name ~= '' and dev.name or '(无名)'")
add_code(doc, "  print(string.format('MAC=%-20s  RSSI=%4d  %s',")
add_code(doc, "         dev.mac, dev.rssi, name))")
add_code(doc, 'end)')
add_code(doc, "ble.startScan()")
add_code(doc, "print('扫描中，5 秒后停止...')")
add_code(doc, 'delay(5000)')
add_code(doc, 'ble.stopScan()')
add_code(doc, "print('扫描结束')")
gap(doc)

add_h2(doc, '7.2 连接后开启 Notify 持续监听')
add_para(doc, '连接目标设备，开启 Notify，持续打印收到的数据：')
add_code(doc, "local TARGET_MAC  = 'AA:BB:CC:DD:EE:FF'")
add_code(doc, "local NOTIFY_CHAR = '0000fff1-0000-1000-8000-00805f9b34fb'")
gap(doc)
add_code(doc, "local function bytes_to_hex(t)")
add_code(doc, '  local s = {}')
add_code(doc, '  for i = 1, #t do s[i] = string.format("%02X", t[i]) end')
add_code(doc, '  return table.concat(s, " ")')
add_code(doc, 'end')
gap(doc)
add_code(doc, "-- 连接（服务发现自动完成）")
add_code(doc, "print('[1] 连接 ' .. TARGET_MAC)")
add_code(doc, 'ble.connect(TARGET_MAC)')
add_code(doc, 'delay(2000)')
add_code(doc, '')
add_code(doc, '-- 注册 Notify 回调（先注册再开启，避免漏包）')
add_code(doc, "ble.onNotify(function(data)")
add_code(doc, "  print('[Notify] ' .. bytes_to_hex(data))")
add_code(doc, 'end)')
add_code(doc, '')
add_code(doc, '-- 开启 Notify')
add_code(doc, "local ok = ble.enableNotify(NOTIFY_CHAR, false)")
add_code(doc, "print('[2] Notify ' .. (ok and '已开启' or '开启失败'))")
gap(doc)
add_code(doc, '-- 保活循环')
add_code(doc, 'while true do delay(1000) end')
gap(doc)

add_h2(doc, '7.3 写数据并等待应答')
add_para(doc, '向 Write 特征值发送命令帧，然后等待 Notify 返回响应：')
add_code(doc, "local SVC  = '0000fff0-0000-1000-8000-00805f9b34fb'")
add_code(doc, "local WR   = '0000fff2-0000-1000-8000-00805f9b34fb'")
add_code(doc, "local NTF  = '0000fff1-0000-1000-8000-00805f9b34fb'")
add_code(doc, "local MAC  = 'AA:BB:CC:DD:EE:FF'")
gap(doc)
add_code(doc, 'ble.connect(MAC)')
add_code(doc, 'delay(2000)')
add_code(doc, '')
add_code(doc, 'ble.enableNotify(NTF, false)')
add_code(doc, 'delay(300)')
add_code(doc, '')
add_code(doc, 'local cmd = {0xAA, 0x01, 0x00, 0xFF}')
add_code(doc, 'ble.write(SVC, WR, cmd)')
add_code(doc, "print('已发送命令，等待响应...')")
add_code(doc, '')
add_code(doc, 'local resp = ble.wait(3000)')
add_code(doc, 'if #resp > 0 then')
add_code(doc, '  local hex = {}')
add_code(doc, '  for i = 1, #resp do hex[i] = string.format("%02X", resp[i]) end')
add_code(doc, '  print("响应: " .. table.concat(hex, " "))')
add_code(doc, 'else')
add_code(doc, "  print('超时，未收到响应')")
add_code(doc, 'end')
gap(doc)
add_code(doc, 'ble.disconnect()')
gap(doc)

add_h2(doc, '7.4 BLE 桥接到 TCP')
add_para(doc, '将 BLE Notify 数据实时转发到 TCP 客户端，同时将收到的 TCP 数据写入 BLE 设备：')
add_code(doc, "local SVC = '0000fff0-0000-1000-8000-00805f9b34fb'")
add_code(doc, "local WR  = '0000fff2-0000-1000-8000-00805f9b34fb'")
add_code(doc, "local NTF = '0000fff1-0000-1000-8000-00805f9b34fb'")
add_code(doc, "local MAC = 'AA:BB:CC:DD:EE:FF'")
gap(doc)
add_code(doc, "tcp.start(9000)")
add_code(doc, "print('TCP 桥接已启动，端口 9000')")
gap(doc)
add_code(doc, "tcp.onData(function(id, data)")
add_code(doc, '  ble.write(SVC, WR, data)')
add_code(doc, 'end)')
gap(doc)
add_code(doc, "ble.onNotify(function(data)")
add_code(doc, '  tcp.send(data)')
add_code(doc, 'end)')
gap(doc)
add_code(doc, 'ble.connect(MAC)')
add_code(doc, 'delay(2000)')
add_code(doc, 'ble.enableNotify(NTF, false)')
gap(doc)
add_code(doc, 'while true do delay(1000) end')

# 保存
out_path = os.path.join(os.path.dirname(os.path.abspath(__file__)),
                        "..", "DOCX", "Lua手册_new.docx")
doc.save(out_path)
print(f"Lua手册.docx 已保存: {out_path}")
