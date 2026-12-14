-- =========================================================
-- 测试用例 02：连接 + 写数据 + 开启 Notify
-- 功能：连接下拉框选中的设备，写入一帧数据，并订阅 Notify
-- 注意：请把下方 UUID 改成你设备的真实值
-- =========================================================

-- ===== 按你的设备修改以下 UUID =====
local SERVICE_UUID     = "0000FFE0-0000-1000-8000-00805F9B34FB"
local CHAR_WRITE_UUID  = "0000FFE1-0000-1000-8000-00805F9B34FB"
local CHAR_NOTIFY_UUID = "0000FFE1-0000-1000-8000-00805F9B34FB"
-- =====================================

if not ble.isConnected() then
    print("尚未连接，请先在左侧连接一个设备")
    return
end

-- 发送一帧测试数据（HEX -> 字节 table）
local tx = "AA BB CC DD EE FF"
print("写入数据: " .. tx)
ble.write(SERVICE_UUID, CHAR_WRITE_UUID, tx)

-- 注册 Notify 回调：收到数据就打印 HEX
ble.onNotify(function(data)
    print("[Notify] 收到 " .. #data .. " 字节: " .. bytesToHex(data))
end)

-- 开启 Notify
if not ble.enableNotify(CHAR_NOTIFY_UUID, true) then
    print("开启 Notify 失败")
    return
end

print("已开启 Notify，等待数据（10 秒）...")
delay(10000)
ble.enableNotify(CHAR_NOTIFY_UUID, false)
print("测试结束")
