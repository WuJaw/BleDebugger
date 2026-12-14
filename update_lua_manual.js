const { Document, Packer, Paragraph, TextRun, Table, TableRow, TableCell,
        HeadingLevel, BorderStyle, WidthType, ShadingType,
        AlignmentType, PageBreak } = require('docx');
const fs = require('fs');

const border = { style: BorderStyle.SINGLE, size: 1, color: "CCCCCC" };
const borders = { top: border, bottom: border, left: border, right: border };
const cellMargins = { top: 80, bottom: 80, left: 120, right: 120 };

function hdr(text, level) {
  return new Paragraph({ heading: level, children: [new TextRun({ text, bold: true })] });
}

function para(runs, spacing) {
  return new Paragraph({
    spacing: spacing || { before: 60, after: 60 },
    children: Array.isArray(runs) ? runs : [new TextRun({ text: runs })]
  });
}

function code(text) {
  return new TextRun({ text, font: "Courier New", size: 20, color: "1F497D" });
}

function cell(text, width, fill, bold) {
  return new TableCell({
    borders,
    width: { size: width, type: WidthType.DXA },
    shading: fill ? { fill, type: ShadingType.CLEAR } : undefined,
    margins: cellMargins,
    children: [new Paragraph({ children: [new TextRun({ text, bold: bold || false, size: 20 })] })]
  });
}

function paramsTable(rows) {
  return new Table({
    width: { size: 9360, type: WidthType.DXA },
    columnWidths: [2500, 2000, 4860],
    rows: [
      new TableRow({ children: [
        cell("参数", 2500, "D5E8F0", true),
        cell("类型", 2000, "D5E8F0", true),
        cell("说明", 4860, "D5E8F0", true),
      ]}),
      ...rows.map(([a, b, c]) => new TableRow({ children: [cell(a, 2500), cell(b, 2000), cell(c, 4860)] }))
    ]
  });
}

function section(title, content) {
  return [
    new Paragraph({ children: [new PageBreak()] }),
    hdr(title, HeadingLevel.HEADING_1),
    ...content
  ];
}

function apiHdr(sig, desc) {
  return [
    hdr(sig, HeadingLevel.HEADING_2),
    para(desc)
  ];
}

function example(lines) {
  return new Paragraph({
    spacing: { before: 60, after: 120 },
    children: [
      new TextRun({ text: "示例：", bold: true, size: 20 }),
      new TextRun({ children: ["\n", ...lines.map(l => l + "\n")], font: "Courier New", size: 20 })
    ]
  });
}

function note(text) {
  return new Paragraph({
    spacing: { before: 60, after: 120 },
    children: [new TextRun({ text, color: "C00000", size: 20 })]
  });
}

function bullet(text) {
  return new Paragraph({
    spacing: { before: 40, after: 40 },
    children: [new TextRun({ text: "  • " + text, size: 20 })]
  });
}

function gap() { return new Paragraph({ children: [new TextRun("")] }); }

// ─── TCP API 章节内容（提前定义，因为引用顺序问题） ───────────────────────────
const tcpChapter = [
  // 概述
  para("TCP 桥接允许 Lua 脚本作为 TCP 服务端，接收客户端连接并转发数据。可用于将 BLE 设备数据桥接到局域网内的其他程序。"),
  gap(),
  hdr("tcp.start(port)", HeadingLevel.HEADING_2),
  para("启动 TCP 服务端，监听指定端口。"),
  paramsTable([
    ["port", "number", "端口号，范围 1~65535"]
  ]),
  para("返回值： bool — 启动成功返回 true，端口被占用返回 false"),
  example([
    "tcp.start(9000)",
    "print('TCP 服务已启动，端口 9000')"
  ]),
  gap(),
  hdr("tcp.stop()", HeadingLevel.HEADING_2),
  para("停止 TCP 服务，关闭所有客户端连接。"),
  example(["tcp.stop()"]),
  gap(),
  hdr("tcp.status()", HeadingLevel.HEADING_2),
  para("查询 TCP 服务状态。"),
  para("返回值： string — \"stopped\" 或 \"running:端口\"，例如 \"running:9000\""),
  example([
    "local st = tcp.status()",
    "if st == 'stopped' then print('未运行') else print('运行中: ' .. st) end"
  ]),
  gap(),
  hdr("tcp.clients()", HeadingLevel.HEADING_2),
  para("获取当前已连接的客户端数量。"),
  para("返回值： number — 已连接客户端数"),
  example(["print('当前客户端数: ' .. tostring(tcp.clients()))"]),
  gap(),
  hdr("tcp.send(data)", HeadingLevel.HEADING_2),
  para("发送原始字节（Lua table）到所有已连接的 TCP 客户端。"),
  paramsTable([
    ["data", "table", "字节数组，索引从 1 开始，元素为 0~255 的整数"]
  ]),
  para("返回值： number — 成功发送的客户端数量"),
  example([
    "tcp.send({0x01, 0x02, 0xFF})",
    "local n = tcp.send({0xAA, 0xBB})",
    "print('已发送给 ' .. tostring(n) .. ' 个客户端')"
  ]),
  gap(),
  hdr("tcp.sendText(text)", HeadingLevel.HEADING_2),
  para("发送文本字符串到所有已连接的 TCP 客户端（末尾不带换行符）。"),
  paramsTable([
    ["text", "string", "要发送的文本"]
  ]),
  para("返回值： number — 成功发送的客户端数量"),
  example([
    "tcp.sendText('Hello from BLE!')"
  ]),
  gap(),
  hdr("tcp.onData(callback)", HeadingLevel.HEADING_2),
  para("注册 TCP 数据接收回调。当任意客户端发来数据时触发，回调在 Lua 专用线程上执行。"),
  paramsTable([
    ["callback", "function", "回调函数，签名为 callback(clientId, data)，clientId 为客户端标识（数字），data 为字节数组 table"]
  ]),
  note("⚠ 回调在 Lua 专用线程上执行，避免在回调中执行耗时操作。"),
  example([
    "tcp.onData(function(id, data)",
    "  print('来自客户端 ' .. tostring(id) .. ': ' .. #data .. ' 字节')",
    "  -- 透传到 BLE 设备",
    "  ble.write(svc, wr, data)",
    "end)"
  ]),
  gap(),
  hdr("tcp.onEvent(callback)", HeadingLevel.HEADING_2),
  para("注册 TCP 连接/断开事件回调。当客户端连接或断开时触发，回调在 Lua 专用线程上执行。"),
  paramsTable([
    ["callback", "function", "回调函数，签名为 callback(msg)，msg 为事件描述字符串"]
  ]),
  example([
    "tcp.onEvent(function(msg)",
    "  print('[TCP 事件] ' .. msg)",
    "end)"
  ]),
  gap(),
  hdr("典型示例：BLE 桥接到 TCP", HeadingLevel.HEADING_2),
  para("将 BLE Notify 数据实时转发到 TCP 客户端，同时将收到的 TCP 数据写入 BLE 设备："),
  example([
    "local SVC = '0000fff0-0000-1000-8000-00805f9b34fb'",
    "local WR  = '0000fff2-0000-1000-8000-00805f9b34fb'",
    "local NTF = '0000fff1-0000-1000-8000-00805f9b34fb'",
    "local MAC = 'AA:BB:CC:DD:EE:FF'",
    "",
    "-- 启动 TCP 服务",
    "tcp.start(9000)",
    "print('TCP 桥接已启动，端口 9000')",
    "",
    "-- TCP 收到数据 → 写入 BLE",
    "tcp.onData(function(id, data)",
    "  ble.write(SVC, WR, data)",
    "end)",
    "",
    "-- BLE 收到 Notify → 转发到 TCP",
    "ble.onNotify(function(data)",
    "  tcp.send(data)",
    "end)",
    "",
    "-- 连接 BLE",
    "ble.connect(MAC)",
    "delay(2000)",
    "ble.enableNotify(NTF, false)",
    "",
    "-- 保活",
    "while true do delay(1000) end"
  ]),
];

const doc = new Document({
  styles: {
    default: { document: { run: { font: "微软雅黑", size: 22 } } },
    paragraphStyles: [
      { id: "Heading1", name: "Heading 1", basedOn: "Normal", next: "Normal", quickFormat: true,
        run: { size: 36, bold: true, font: "微软雅黑", color: "1F497D" },
        paragraph: { spacing: { before: 300, after: 180 }, outlineLevel: 0 } },
      { id: "Heading2", name: "Heading 2", basedOn: "Normal", next: "Normal", quickFormat: true,
        run: { size: 28, bold: true, font: "微软雅黑", color: "2E75B6" },
        paragraph: { spacing: { before: 200, after: 120 }, outlineLevel: 1 } },
    ]
  },
  sections: [{
    properties: {
      page: {
        size: { width: 11906, height: 16838 },
        margin: { top: 1440, right: 1440, bottom: 1440, left: 1440 }
      }
    },
    children: [
      // 封面
      hdr("BleDebugger Lua 脚本开发手册", HeadingLevel.HEADING_1),
      para("基于 MoonSharp 引擎的自定义 Lua 脚本接口，用于 BLE 设备扫描、连接、数据收发、加密通信与 TCP 桥接"),
      gap(),
      new Paragraph({ children: [new PageBreak()] }),
      hdr("目录", HeadingLevel.HEADING_1),
      para("1. 概述"),
      para("2. 全局函数"),
      para("3. BLE 接口 (ble.*)"),
      para("4. AES 加密接口 (aes.*)"),
      para("5. TCP 桥接接口 (tcp.*)"),
      para("6. 回调数据结构"),
      para("7. 典型示例脚本"),

      // ─── 第1章 概述 ───────────────────────────────────────
      ...section("1. 概述", [
        para("BleDebugger 集成了 MoonSharp Lua 引擎，允许用户通过 Lua 脚本自动化控制 BLE 设备的扫描、连接、数据收发和加密通信。"),
        para("脚本在专用线程（LuaEngine_Thread）上执行，所有 BLE 和 TCP 回调（onDeviceFound、onNotify、tcp.onData、tcp.onEvent）均经由该线程调度，无需手动处理线程安全问题。"),
        note("📌 重要： 脚本执行后若需持续监听 BLE/TCP 事件，必须用 while true do delay(1000) end 保持脚本运行，否则脚本结束后回调将不再触发。"),
        gap(),
        hdr("可用命名空间", HeadingLevel.HEADING_2),
        paramsTable([
          ["命名空间", "说明", ""],
          ["ble.*", "BLE 操作接口（扫描/连接/读写/通知）", ""],
          ["aes.*", "AES-128-CBC-PKCS7 加密/解密", ""],
          ["tcp.*", "TCP 服务桥接（服务端/客户端数据转发）", ""],
          ["print()", "输出日志到调试窗口", ""],
          ["delay()", "毫秒级延时", ""],
          ["tick()", "获取当前 Unix 时间戳（毫秒）", ""],
          ["now()", "获取当前时间字符串", ""],
        ]),
      ]),

      // ─── 第2章 全局函数 ───────────────────────────────────
      ...section("2. 全局函数", [
        ...apiHdr("print(msg)", "将字符串输出到调试日志窗口。仅接受字符串参数，如需输出数字或 table，请先用 tostring() 转换。"),
        paramsTable([
          ["msg", "string", "要输出的文本（nil 时输出 \"nil\"）"]
        ]),
        para("返回值：无"),
        example(["print('Hello BLE!')", "print('RSSI = ' .. tostring(device.rssi))"]),
        gap(),

        ...apiHdr("delay(ms)", "阻塞当前 Lua 脚本线程指定的毫秒数。常用于等待连接或收包间隔。"),
        paramsTable([["ms", "number", "延时毫秒数（整数）"]]),
        para("返回值：无"),
        example(["delay(1000)   -- 等待 1 秒"]),
        note("⚠ delay 会阻塞 Lua 线程，不可用于 UI 线程。脚本停止时，delay 会因 OperationCanceledException 中断。"),
        gap(),

        ...apiHdr("tick() -> number", "返回 UTC Unix 时间戳，单位毫秒，可用于计时或打时间戳日志。"),
        para("返回值： number — 当前 UTC 毫秒时间戳"),
        example(["local t0 = tick()", "delay(500)", "print('耗时 ms: ' .. tostring(tick() - t0))"]),
        gap(),

        ...apiHdr("now() -> string", "返回本地时间字符串，格式 yyyy-MM-dd HH:mm:ss.fff，适合在日志中打可读时间戳。"),
        para("返回值： string — 本地时间字符串"),
        example(["print('[' .. now() .. '] 连接完成')"]),
      ]),

      // ─── 第3章 BLE 接口 ───────────────────────────────────
      ...section("3. BLE 接口 (ble.*)", [
        ...apiHdr("ble.scan(timeout?)", "触发主窗口启动 BLE 扫描，fire-and-forget，不阻塞 Lua 线程。扫描结果显示在主窗口设备列表中。"),
        paramsTable([["timeout", "number?", "扫描超时毫秒数，默认 5000"]]),
        para("返回值： number — 始终返回 0"),
        example(["ble.scan(3000)   -- 触发 3 秒扫描，不等待"]),
        gap(),

        ...apiHdr("ble.startScan()", "启动 BLE 持续扫描（不自动停止），直到调用 ble.stopScan()。适合配合 ble.onDeviceFound 回调使用。"),
        example(["ble.startScan()", "delay(5000)", "ble.stopScan()"]),
        gap(),

        ...apiHdr("ble.stopScan()", "停止正在进行的 BLE 扫描。"),
        example(["ble.stopScan()"]),
        gap(),

        ...apiHdr("ble.connect(mac)", "向指定 MAC 地址的 BLE 设备发起连接。连接建立后自动发现服务和特征值，无需额外调用 discover。"),
        paramsTable([["mac", "string", "设备 MAC 地址，格式 AA:BB:CC:DD:EE:FF（大写，冒号分隔）"]]),
        para("返回值：无"),
        example([
          "ble.connect('AA:BB:CC:DD:EE:FF')",
          "delay(2000)   -- 等待连接和服务发现完成",
          "-- 连接成功后即可使用 ble.write / ble.enableNotify"
        ]),
        gap(),

        ...apiHdr("ble.disconnect()", "断开当前已连接的 BLE 设备。调用为 fire-and-forget，不阻塞 Lua 线程。"),
        example(["ble.disconnect()"]),
        gap(),

        ...apiHdr("ble.isConnected() -> bool", "查询当前是否已连接到 BLE 设备。"),
        para("返回值： bool — 已连接返回 true"),
        example(["if ble.isConnected() then print('已连接') end"]),
        gap(),

        ...apiHdr("ble.write(svc, char, data)", "向指定特征值写入字节数组。data 为 Lua table（索引从 1 开始，每个元素为 0~255 的整数）。"),
        paramsTable([
          ["svc", "string", "服务 UUID（完整格式，小写）"],
          ["char", "string", "特征值 UUID（完整格式，小写）"],
          ["data", "table", "字节数组，例如 {0x01, 0x02, 0xFF}"]
        ]),
        para("返回值：无"),
        example([
          "local svc  = '0000fff0-0000-1000-8000-00805f9b34fb'",
          "local char = '0000fff2-0000-1000-8000-00805f9b34fb'",
          "ble.write(svc, char, {0x01, 0xA0, 0xFF})"
        ]),
        gap(),

        ...apiHdr("ble.read(svc, char) -> table", "从指定特征值读取数据，返回 Lua table（字节数组）。"),
        paramsTable([
          ["svc", "string", "服务 UUID"],
          ["char", "string", "特征值 UUID（需具有 Read 属性）"]
        ]),
        para("返回值： table — 字节数组（索引从 1 开始）"),
        example(["local data = ble.read('0000fff0-...', '0000fff1-...')", "print('读取长度: ' .. tostring(#data))"]),
        gap(),

        ...apiHdr("ble.wait(timeout?) -> table", "阻塞等待一次 Notify/Indicate 数据包到达，超时后返回空 table。适合轮询式（非回调式）接收。"),
        paramsTable([["timeout", "number?", "等待超时毫秒数，默认 5000"]]),
        para("返回值： table — 收到的字节数组；超时返回空 table {}"),
        example(["local resp = ble.wait(3000)", "if #resp > 0 then print('收到响应') end"]),
        note("⚠ ble.wait 与 ble.onNotify 不可同时使用，两者共享同一个通知信号。"),
        gap(),

        ...apiHdr("ble.lastData() -> table", "获取最近一次收到的 Notify 数据包（字节数组）。不等待，立即返回。"),
        para("返回值： table — 字节数组（无数据时返回空 table {}）"),
        example(["local last = ble.lastData()", "print('上次数据长度: ' .. tostring(#last))"]),
        gap(),

        ...apiHdr("ble.getCharacteristics(filter?) -> table", "获取已发现的特征值列表，可按属性过滤。"),
        paramsTable([
          ["filter", "string?", "\"read\" / \"write\" / \"writeWithoutResponse\" / \"notify\" / \"indicate\" / \"all\" / \"\"（全部，默认）"]
        ]),
        para("返回值： table — { count: number, charUuids: table, properties: table }"),
        example([
          "local chars = ble.getCharacteristics('notify')",
          "print('Notify 特征值数: ' .. tostring(chars.count))",
          "for i = 1, chars.count do print(chars.charUuids[i]) end"
        ]),
        gap(),

        ...apiHdr("ble.enableNotify(char, useIndicate) -> bool", "对指定特征值启用 Notify 或 Indicate 监听。必须在 ble.connect() 等待完成后调用。"),
        paramsTable([
          ["char", "string", "特征值 UUID"],
          ["useIndicate", "bool", "false = Notify，true = Indicate"]
        ]),
        para("返回值： bool — 成功返回 true，失败返回 false"),
        example(["local ok = ble.enableNotify('0000fff1-0000-1000-8000-00805f9b34fb', false)"]),
        gap(),

        ...apiHdr("ble.enableIndicate(char) -> bool", "ble.enableNotify(char, true) 的快捷形式，启用 Indicate 监听。"),
        paramsTable([["char", "string", "特征值 UUID"]]),
        example(["ble.enableIndicate('0000fff1-0000-1000-8000-00805f9b34fb')"]),
        gap(),

        ...apiHdr("ble.setConnectionParams(interval, latency, timeout) -> bool", "向系统请求调整 BLE 连接参数（需设备和系统双方支持）。"),
        paramsTable([
          ["interval", "number", "连接间隔，单位 1.25 ms，范围 6~3200（即 7.5 ms~4 s）"],
          ["latency", "number", "从机延迟（跳过连接事件数），范围 0~499"],
          ["timeout", "number", "链路超时，单位 10 ms，范围 10~32000（即 100 ms~320 s）"]
        ]),
        example(["-- 高速模式：间隔 7.5ms，无延迟，超时 5s", "ble.setConnectionParams(6, 0, 500)"]),
        gap(),

        ...apiHdr("ble.pairDevice()", "向系统发起蓝牙配对请求，弹出系统配对对话框。"),
        example(["ble.pairDevice()"]),
        gap(),

        ...apiHdr("ble.log(msg)", "通过 BleApiBridge 的日志回调输出消息，功能等同于 print()。"),
        paramsTable([["msg", "string", "日志文本"]]),
        example(["ble.log('自定义日志')"]),
        gap(),

        ...apiHdr("ble.crc16(data) -> number", "计算字节数组的 CRC-16/MODBUS 校验码。"),
        paramsTable([["data", "table", "字节数组（索引从 1 开始）"]]),
        para("返回值： number — 16 位 CRC 校验值"),
        example(["local crc = ble.crc16({0x01, 0x02, 0x03})", "print(string.format('CRC16: %04X', crc))"]),
        gap(),

        ...apiHdr("ble.onDeviceFound(callback)", "注册设备发现回调。每次 BLE 扫描发现新广播包时触发，回调在 Lua 专用线程上执行。"),
        paramsTable([["callback", "function", "回调函数，接收一个 device table 参数（详见 6.1 节）"]]),
        example([
          "ble.onDeviceFound(function(dev)",
          "  print(dev.mac .. '  ' .. (dev.name or '') .. '  RSSI=' .. tostring(dev.rssi))",
          "end)",
          "ble.startScan()"
        ]),
        gap(),

        ...apiHdr("ble.onNotify(callback)", "注册 Notify/Indicate 数据回调。每次收到通知数据时触发，回调在 Lua 专用线程上执行。应在 ble.enableNotify() 之前调用以避免漏包。"),
        paramsTable([["callback", "function", "回调函数，接收一个字节数组 table（索引从 1 开始）"]]),
        note("⚠ ble.onNotify 与 ble.wait 不可同时使用。"),
        example([
          "ble.onNotify(function(data)",
          "  local hex = {}",
          "  for i = 1, #data do",
          "    hex[i] = string.format('%02X', data[i])",
          "  end",
          "  print('[Notify] ' .. table.concat(hex, ' '))",
          "end)"
        ]),
      ]),

      // ─── 第4章 AES 接口 ───────────────────────────────────
      ...section("4. AES 加密接口 (aes.*)", [
        para("内置 AES-128-CBC-PKCS7 加解密，密钥和 IV 在 BleApiBridge.cs 中硬编码，用于与特定固件通信。"),
        gap(),
        ...apiHdr("aes.encrypt(data) -> table", "使用内置 AES-128-CBC-PKCS7 密钥加密字节数组。"),
        paramsTable([["data", "table", "明文字节数组（索引从 1 开始）"]]),
        para("返回值： table — 加密后字节数组"),
        example(["local enc = aes.encrypt({0x01, 0x02, 0x03, 0x04})", "print('加密后长度: ' .. tostring(#enc))"]),
        gap(),
        ...apiHdr("aes.decrypt(data) -> table", "使用内置 AES-128-CBC-PKCS7 密钥解密字节数组。"),
        paramsTable([["data", "table", "密文字节数组（索引从 1 开始）"]]),
        para("返回值： table — 解密后字节数组"),
        example(["local plain = aes.decrypt({0xA1, 0xB2})", "print('解密后首字节: 0x' .. string.format('%02X', plain[1] or 0))"]),
      ]),

      // ─── 第5章 TCP 桥接 ───────────────────────────────────
      ...section("5. TCP 桥接接口 (tcp.*)", tcpChapter.slice(1)),

      // ─── 第6章 回调数据结构 ────────────────────────────────
      ...section("6. 回调数据结构", [
        hdr("6.1 onDeviceFound — 设备信息表 (device)", HeadingLevel.HEADING_2),
        para("ble.onDeviceFound 回调中收到的 device table 包含以下字段："),
        paramsTable([
          ["字段名", "类型", "说明"],
          ["device.mac", "string", "设备 MAC 地址，格式 AA:BB:CC:DD:EE:FF"],
          ["device.name", "string", "设备广播名称（可能为空字符串）"],
          ["device.rssi", "number", "信号强度，单位 dBm（负值，越大越近）"],
          ["device.connectable", "bool", "是否为可连接广播包"],
          ["device.service_uuids", "table", "服务 UUID 字符串数组（索引从 1 开始）"],
          ["device.manufacturer_data", "string", "制造商数据，格式 CompanyId:HexData"],
          ["device.raw_data", "string", "广播原始数据十六进制字符串（空格分隔）"],
          ["device.raw_bytes", "table", "raw_data 的字节数组形式（索引从 1 开始）"],
        ]),
        gap(),
        hdr("6.2 onNotify — 数据表 (data)", HeadingLevel.HEADING_2),
        para("ble.onNotify 和 ble.wait 返回的 data table 结构："),
        paramsTable([
          ["字段名", "类型", "说明"],
          ["data[1] ~ data[n]", "number", "字节值（0~255），索引从 1 开始"],
          ["#data", "number", "数据长度（字节数）"],
        ]),
        para("💡 提示： data 是普通 Lua 数组 table，可直接用 #data 取长度，data[i] 读取第 i 字节。"),
        gap(),
        hdr("6.3 tcp.onData — TCP 数据 (clientId, data)", HeadingLevel.HEADING_2),
        para("tcp.onData 回调参数："),
        paramsTable([
          ["字段名", "类型", "说明"],
          ["clientId", "number", "客户端标识 ID（数字）"],
          ["data", "table", "收到的字节数组（索引从 1 开始）"],
        ]),
        gap(),
        hdr("6.4 tcp.onEvent — TCP 事件 (msg)", HeadingLevel.HEADING_2),
        para("tcp.onEvent 回调参数："),
        paramsTable([
          ["字段名", "类型", "说明"],
          ["msg", "string", "事件描述，例如 \"Client 1 connected\"、\"Client 1 disconnected\""],
        ]),
      ]),

      // ─── 第7章 示例 ───────────────────────────────────────
      ...section("7. 典型示例脚本", [
        hdr("7.1 扫描并打印所有设备", HeadingLevel.HEADING_2),
        para("注册 onDeviceFound 回调，启动扫描 5 秒，打印所有广播包信息："),
        example([
          "ble.onDeviceFound(function(dev)",
          "  local name = dev.name ~= '' and dev.name or '(无名)'",
          "  print(string.format('MAC=%-20s  RSSI=%4d  %s',",
          "         dev.mac, dev.rssi, name))",
          "end)",
          "ble.startScan()",
          "print('扫描中，5 秒后停止...')",
          "delay(5000)",
          "ble.stopScan()",
          "print('扫描结束')"
        ]),
        gap(),

        hdr("7.2 连接后开启 Notify 持续监听", HeadingLevel.HEADING_2),
        para("连接目标设备，开启 Notify，持续打印收到的数据："),
        example([
          "local TARGET_MAC  = 'AA:BB:CC:DD:EE:FF'",
          "local NOTIFY_CHAR = '0000fff1-0000-1000-8000-00805f9b34fb'",
          "",
          "local function bytes_to_hex(t)",
          "  local s = {}",
          "  for i = 1, #t do s[i] = string.format('%02X', t[i]) end",
          "  return table.concat(s, ' ')",
          "end",
          "",
          "-- 连接（服务发现自动完成）",
          "print('[1] 连接 ' .. TARGET_MAC)",
          "ble.connect(TARGET_MAC)",
          "delay(2000)",
          "",
          "-- 注册 Notify 回调（先注册再开启，避免漏包）",
          "ble.onNotify(function(data)",
          "  print('[Notify] ' .. bytes_to_hex(data))",
          "end)",
          "",
          "-- 开启 Notify",
          "local ok = ble.enableNotify(NOTIFY_CHAR, false)",
          "print('[2] Notify ' .. (ok and '已开启' or '开启失败'))",
          "",
          "-- 保活循环",
          "while true do delay(1000) end"
        ]),
        gap(),

        hdr("7.3 写数据并等待应答", HeadingLevel.HEADING_2),
        para("向 Write 特征值发送命令帧，然后等待 Notify 返回响应："),
        example([
          "local SVC  = '0000fff0-0000-1000-8000-00805f9b34fb'",
          "local WR   = '0000fff2-0000-1000-8000-00805f9b34fb'",
          "local NTF  = '0000fff1-0000-1000-8000-00805f9b34fb'",
          "local MAC  = 'AA:BB:CC:DD:EE:FF'",
          "",
          "ble.connect(MAC)",
          "delay(2000)",
          "",
          "ble.enableNotify(NTF, false)",
          "delay(300)",
          "",
          "local cmd = {0xAA, 0x01, 0x00, 0xFF}",
          "ble.write(SVC, WR, cmd)",
          "print('已发送命令，等待响应...')",
          "",
          "local resp = ble.wait(3000)",
          "if #resp > 0 then",
          "  local hex = {}",
          "  for i = 1, #resp do hex[i] = string.format('%02X', resp[i]) end",
          "  print('响应: ' .. table.concat(hex, ' '))",
          "else",
          "  print('超时，未收到响应')",
          "end",
          "",
          "ble.disconnect()"
        ]),
        gap(),

        hdr("7.4 BLE 桥接到 TCP", HeadingLevel.HEADING_2),
        para("将 BLE Notify 数据实时转发到 TCP 客户端，同时将收到的 TCP 数据写入 BLE 设备："),
        example([
          "local SVC = '0000fff0-0000-1000-8000-00805f9b34fb'",
          "local WR  = '0000fff2-0000-1000-8000-00805f9b34fb'",
          "local NTF = '0000fff1-0000-1000-8000-00805f9b34fb'",
          "local MAC = 'AA:BB:CC:DD:EE:FF'",
          "",
          "tcp.start(9000)",
          "print('TCP 桥接已启动，端口 9000')",
          "",
          "tcp.onData(function(id, data)",
          "  ble.write(SVC, WR, data)",
          "end)",
          "",
          "ble.onNotify(function(data)",
          "  tcp.send(data)",
          "end)",
          "",
          "ble.connect(MAC)",
          "delay(2000)",
          "ble.enableNotify(NTF, false)",
          "",
          "while true do delay(1000) end"
        ]),
      ]),
    ]
  }]
});

Packer.toBuffer(doc).then(buffer => {
  fs.writeFileSync(r"C:\Users\wuergou\Desktop\BleDebugger\BleDebugger\bin\Debug\net8.0-windows10.0.17763.0\DOCX\Lua手册.docx", buffer);
  console.log("Lua手册.docx 已生成");
});
