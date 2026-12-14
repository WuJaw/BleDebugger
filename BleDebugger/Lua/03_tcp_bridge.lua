-- =========================================================
-- 测试用例 03：TCP <-> BLE 桥接
-- 功能：启动 TCP 服务，将 BLE Notify 转发给 TCP 客户端，
--       将 TCP 客户端发来的数据通过 BLE Write 转发出去
-- 注意：请把下方 UUID 改成你设备的真实值
-- =========================================================

local TCP_PORT = 8080

local SERVICE_UUID     = "0000FFE0-0000-1000-8000-00805F9B34FB"
local CHAR_WRITE_UUID  = "0000FFE1-0000-1000-8000-00805F9B34FB"
local CHAR_NOTIFY_UUID = "0000FFE1-0000-1000-8000-00805F9B34FB"

if not ble.isConnected() then
    print("请先连接 BLE 设备")
    return
end

print("启动 TCP 服务，端口: " .. TCP_PORT)
if not tcp.start(TCP_PORT) then
    print("TCP 服务启动失败，端口可能被占用")
    return
end

-- TCP 客户端连接/断开日志
tcp.onEvent(function(msg)
    print("[TCP] " .. msg)
end)

-- TCP -> BLE：收到的 TCP 数据转发到 BLE Write
tcp.onData(function(clientId, data)
    print("[TCP->BLE] 客户端 " .. clientId .. " 发送 " .. #data .. " 字节")
    ble.write(SERVICE_UUID, CHAR_WRITE_UUID, data)
end)

-- BLE -> TCP：BLE Notify 转发给所有 TCP 客户端
ble.onNotify(function(data)
    print("[BLE->TCP] 收到 " .. #data .. " 字节")
    local sent = tcp.send(data)
    if sent > 0 then
        print("[BLE->TCP] 已转发到 " .. sent .. " 个客户端")
    end
end)

if not ble.enableNotify(CHAR_NOTIFY_UUID, true) then
    print("开启 Notify 失败")
    return
end

print("TCP 桥接已就绪，等待数据...")
print("状态: " .. tcp.status() .. "  客户端数: " .. tcp.clients())
