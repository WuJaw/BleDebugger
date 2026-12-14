-- =========================================================
-- TcpBridge 示例脚本
-- 功能：启动 TCP 服务，将 BLE Notify 数据转发到 TCP 客户端，
--       并将 TCP 客户端发送的数据转发到 BLE Write
-- =========================================================

-- TCP 端口
local TCP_PORT = 8080

-- 检查连接状态
if not ble.isConnected() then
    print("请先连接 BLE 设备")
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
    print("[TCP→BLE] 客户端 " .. clientId .. " 发送: " .. #data .. " 字节")
    -- 将数据通过 BLE 发送
    ble.write(SERVICE_UUID, CHAR_WRITE_UUID, data)
end)

-- 注册 BLE Notify 接收回调（收到 BLE 数据后转发到 TCP）
ble.onNotify(function(data)
    print("[BLE→TCP] 收到 BLE Notify: " .. #data .. " 字节")
    -- 将数据发送到所有 TCP 客户端
    local sent = tcp.send(data)
    if sent > 0 then
        print("[BLE→TCP] 已转发到 " .. sent .. " 个客户端")
    end
end)

-- 启用 Notify
print("启用 Notify...")
if not ble.enableNotify(CHAR_NOTIFY_UUID, true) then
    print("启用 Notify 失败")
    return
end

print("TCP 桥接已就绪，等待数据...")
print("TCP 服务状态: " .. tcp.status())
print("当前连接客户端数: " .. tcp.clients())

-- =========================================================
-- 使用说明：
-- 1. 修改 SERVICE_UUID, CHAR_WRITE_UUID, CHAR_NOTIFY_UUID 为实际 UUID
-- 2. TCP 客户端连接到 127.0.0.1:8080
-- 3. TCP 发送的数据会自动转发到 BLE Write
-- 4. BLE Notify 的数据会自动转发到所有 TCP 客户端
-- =========================================================
