print("03.手卫生下发ID")
-- 蓝牙通信配置与协议定义
----------------------------------------
-- 指令协议结构 (16字节)
-- | 固定头(4B) | 保留(7B) | 模式(1B) | ID(2B) | 校验(2B) |
local CMD = {
    0x3E, 0x0F, 0x20, 0x71,  -- 固定协议头
    0xFF, 0xFF, 0xFF, 0xFF,  -- 保留字段（可扩展）
    0xFF, 0xFF, 0xFF,        -- 保留字段
    0x00,                     -- 操作模式
    0x01, 0x37,               -- 设备唯一ID
    0x48, 0x25, 0x3F          -- 校验和/结束符
}

-- 蓝牙特征UUID配置
local S1_UUID = "c640b6f5-c2b9-419c-9e80-a77d3dccac1a"  -- 主服务UUID
local N1_UUID = "1604c08f-5b48-4f37-93c7-d743466a5cb7"  -- 数据通知特征
local W1_UUID = "a9fb2191-46a1-43b1-b2f6-60648f8f954d"  -- 控制指令特征1
local W2_UUID = "e71e6fbe-6f5c-4747-896a-3be90b7dd14b"  -- 认证数据特征2


function arraysEqual(a, b)
    -- 首先检查长度是否相同
    if #a ~= #b then return false end
    
    -- 遍历比较每个元素
    for i = 1, #a do
        if a[i] ~= b[i] then
            return false
        end
    end
    
    return true
end

-- 1. 连接状态检查
----------------------------------------
if not ble.isConnected() then
    print("错误：设备未连接，请先建立蓝牙连接")
    return
end
-- 获取设备认证码
local authData = ble.getMAC().authentication 
-- 加密认证数据
local encryptedAuth = aes.encrypt(authData)

local part_no = ble.getMAC().bytes
CMD[8]=part_no[3]
CMD[9]=part_no[4]
CMD[10]=part_no[5]
CMD[11]=part_no[6]
local encryptedCmd = aes.encrypt(CMD) 

-- 2. 初始化数据通知
----------------------------------------
print("初始化数据通知通道...")
if not ble.enableNotify(N1_UUID, false) then
    print("错误：通知通道启用失败")
    return
end

-- 3. 数据接收处理
----------------------------------------
ble.onNotify(function(data)
    -- 调试输出：接收数据详情
    print(string.format("接收[%dB]: %s",#data, bytesToHex(data)))
    if arraysEqual(data,encryptedCmd) then
        print("手卫生下发id成功！")
    else
        print("手卫生下发id失败！")
    end
end)


-- 发送加密认证包（特征W2）
ble.write(S1_UUID, W2_UUID, encryptedAuth)


-- 6.发送加密控制包（特征W1）
ble.write(S1_UUID, W1_UUID, encryptedCmd)

