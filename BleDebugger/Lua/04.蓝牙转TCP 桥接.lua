print("04.蓝牙转TCP 桥接")
local MAC="D5:AA:FF:FF:FF:FF"
local TCP_PORT = 8080
local SERVICE_UUID = "c640b6f5-c2b9-419c-9e80-a77d3dccac1a"
local CHAR_WRITE_UUID = "a9fb2191-46a1-43b1-b2f6-60648f8f954d"
local CHAR_NOTIFY_UUID = "1604c08f-5b48-4f37-93c7-d743466a5cb7"

-- 1. 连接指定蓝牙设备（MAC地址为 "D5:AA:FF:FF:FF:FF"）
ble.connect(MAC)  -- 调用蓝牙连接函数
-- TCP 端口


-- 2. 等待连接成功（最多等待30次，每次间隔500ms）
for i = 1, 30 do
    delay(500)  -- 延迟500毫秒（避免频繁轮询）
    
    -- 检查是否已连接
    if ble.isConnected() then
        print("连接成功")  -- 连接成功提示
        break  -- 跳出循环
    end
end

-- 3. 检查连接状态
if not ble.isConnected() then
    print("请先连接 BLE 设备")
    return
end
delay(10000)

-- 4.启用 Notify
print("启用 Notify...")
if not ble.enableNotify(CHAR_NOTIFY_UUID, false) then
    print("启用 Notify 失败")
    return
end


-- 启动 TCP 服务
print("启动 TCP 服务，端口: " .. TCP_PORT)
if not tcp.start(TCP_PORT) then
    print("TCP 服务启动失败，端口可能被占用")
    return
end

-- 注册 TCP 连接事件日志（tcp.onEvent 会接收所有 tcp 日志消息）
tcp.onEvent(function(msg)
    print("[TCP Event] " .. msg)
end)

-- 注册 TCP 数据接收回调（收到 TCP 数据后转发到 BLE）
tcp.onData(function(clientId, data)
    print("[TCP→BLE]" .. clientId .. " :" ..bytesToStr(data))
    -- 将数据通过 BLE 发送
    ble.write(SERVICE_UUID, CHAR_WRITE_UUID, data)
end)

-- 注册 BLE Notify 接收回调（收到 BLE 数据后转发到 TCP）
ble.onNotify(function(data)
    print("[BLE→TCP]:" .. bytesToStr(data))
    -- 将数据发送到所有 TCP 客户端
    local sent = tcp.send(data)
    if sent > 0 then
        print("[BLE→TCP] 已转发到 " .. sent .. " 个客户端")
    end
end)



print("TCP 桥接已就绪，等待数据...")
while true do
    delay(5000)
    print("TCP 服务状态: " .. tcp.status())
    print("当前连接客户端数: " .. tcp.clients())
end