print(" 00.读取特定广播包")
-- 目标设备的MAC地址
local TARGET_MAC = 'd5:aa:81:40:13:35'
-- 最大广播数据长度限制
local MAX_ADV_LEN = 38
-- 去重间隔时间(毫秒)
local DEDUP_INTERVAL = 12000

-- 存储最后一次打印时间的表(用于去重)
local _lastPrintTime = {}
-- 去重时保留的尾部字段数量
local DEDUP_TAIL = 6
--[[
构建去重键的函数
参数: rawData - 原始广播数据字符串
返回: 去重键字符串
功能: 从原始数据中提取最后几个字段作为去重键，如果字段数不足则返回完整数据
]]
local function _buildDedupKey(rawData)
    local parts = {}
    -- 按空格分割字符串
    for w in rawData:gmatch('%S+') do parts[#parts + 1] = w end
    -- 如果字段数不足则直接返回完整数据
    if #parts <= DEDUP_TAIL then return rawData end
    local result = {}
    -- 提取最后6个字段
    for i = #parts - DEDUP_TAIL + 1, #parts do result[#result + 1] = parts[i] end
    return table.concat(result, ' ')
end

--[[
清理过期缓存的函数
参数: nowTick - 当前时间戳(毫秒)
功能: 删除超过30秒未更新的缓存项
]]
local function cleanCache(nowTick)
    local expired = {}
    -- 遍历所有缓存项
    for k, v in pairs(_lastPrintTime) do
        -- 找出超过30秒未更新的项
        if nowTick - v > 30000 then expired[#expired + 1] = k end
    end
    -- 删除过期项
    for i = 1, #expired do _lastPrintTime[expired[i]] = nil end
end

-- 设置BLE设备发现回调函数
ble.onDeviceFound(function(device)
    -- 检查是否是目标设备(不区分大小写)
    if device.mac:lower() == TARGET_MAC:lower() then
        local raw = device.raw_bytes or {}
        -- 检查广播数据长度是否符合要求
        if #raw == MAX_ADV_LEN then
            -- 构建去重键
            local key = _buildDedupKey(device.raw_data)
            local nowTick = tick()
            -- 检查是否在去重间隔内
            if _lastPrintTime[key] and (nowTick - _lastPrintTime[key]) < DEDUP_INTERVAL then return end
            -- 更新最后打印时间
            _lastPrintTime[key] = nowTick
            -- 清理过期缓存
            cleanCache(nowTick)
            -- 打印设备信息
            print(now() .. ' | ' .. device.mac .. ' | ' .. device.raw_data)
        end
    end
end)

-- 开始BLE扫描
ble.startScan()
-- 主循环保持程序运行
while true do
delay(1000)
end
