print("02.获取NOTIFY数据")
-- 1. 注册蓝牙通知回调函数
-- 当设备发送通知(Notify)数据时，此函数会被自动调用
-- 参数说明：
--   data: 接收到的原始字节数组（table格式，每个元素为一个字节）
ble.onNotify(function(data)
    -- 初始化输出字符串（以逗号开头，便于后续拼接）
    local str = "," 
    
    -- 遍历字节数组，将每个字节格式化为2位十六进制字符串
    -- 示例：字节 0x1A 会被格式化为 "1A"
    for i, byte in ipairs(data) do
        str = str .. string.format("%02X ", byte) 
    end
    
    -- 打印带时间戳的通知数据（now()返回当前时间戳）
    -- 输出格式示例：1625097600,1A 2B 3C 
    print(now()..str)
end)

-- 2. 连接指定蓝牙设备（MAC地址为 "D5:AA:81:40:13:35"）
ble.connect("D5:AA:81:40:13:35")

-- 3. 等待连接完成（延迟10秒）
-- 确保：
-- - 底层链路建立完成
-- - GATT服务发现完成
-- - 避免后续操作因连接未就绪失败
delay(10000)

-- 4. 启用指定特征的通知功能
-- 参数说明：
--   "1604c08f-5b48-4f37-93c7-d743466a5cb7": 目标特征UUID
--   false: 是否启用指示(Indication)，此处设为false表示仅通知
ble.enableNotify("1604c08f-5b48-4f37-93c7-d743466a5cb7", false)

-- 5. 打印操作确认信息
print("Notify 已开启")
