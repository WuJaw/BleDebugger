print("01.获取GATT特征UUID")
-- 1. 连接指定蓝牙设备（MAC地址为 "D5:AA:FF:FF:FF:FF"）
-- 调用BLE连接函数，传入目标设备的MAC地址
ble.connect("D5:AA:FF:FF:FF:FF")  

-- 2. 等待连接成功（最多等待30次，每次间隔500ms）
-- 使用循环进行轮询检查，避免阻塞式等待
for i = 1, 30 do
    delay(500)  -- 延迟500毫秒（避免频繁轮询消耗资源）
    
    -- 检查当前蓝牙连接状态
    if ble.isConnected() then
        print("连接成功")  -- 连接成功时输出提示信息
        break  -- 跳出等待循环
    end
end

-- 3. 连接超时处理（30次*500ms=15秒后仍未连接）
-- 检查最终连接状态，判断是否超时
if not ble.isConnected() then
    print("连接超时")  -- 连接失败时输出超时提示
    -- 可在此处添加：
    -- - 重试连接逻辑
    -- - 错误上报机制
    -- - 程序退出或复位操作
end

-- 4. 稳定连接等待（确保连接完全建立）
-- 额外延迟5秒，确保：
-- - 底层链路完全就绪
-- - 设备完成初始化
-- - 避免后续操作因连接不稳定失败
delay(5000)  

-- 5. 获取所有蓝牙特征（Characteristics）信息
-- 调用接口获取设备支持的GATT特征列表
-- 返回包含特征信息的表结构
local info = ble.getCharacteristics()  

-- 6. 遍历并打印所有特征信息
-- 遍历特征列表（info.count表示特征总数）
for i = 1, info.count do  
    -- 获取当前特征的详细信息：
    -- - serviceUuid: 所属服务的UUID（16位或128位）
    -- - charUuid: 特征本身的UUID
    -- - properties: 特征属性（如可读/可写/可通知等）
    local serviceUuid = info.serviceUuids[i]  
    local charUuid = info.charUuids[i]      
    local properties = info.properties[i]    
    
    -- 格式化输出特征信息（CSV格式：服务UUID,特征UUID,属性）
    -- 示例输出：0000180d-0000-1000-8000-00805f9b34fb,00002a37-0000-1000-8000-00805f9b34fb,Read|Notify
    print(string.format(" %s,%s,%s", serviceUuid, charUuid, properties))
end
