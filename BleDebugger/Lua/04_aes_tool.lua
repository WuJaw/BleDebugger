-- =========================================================
-- 测试用例 04：AES 加解密小工具
-- 功能：对一帧 HEX 数据做 AES 加解密并打印（用于验证加密链路）
-- =========================================================

-- 待加密的明文（HEX 字符串）
local plainHex = "01 02 03 04 05 06 07 08 09 0A 0B 0C 0D 0E 0F 10"
print("明文 HEX: " .. plainHex)

-- HEX -> 字节 table
local plain = {}
for byte in plainHex:gmatch("%x%x") do
    plain[#plain + 1] = tonumber(byte, 16)
end

-- 加密
local cipher = aes.encrypt(plain)
print("密文 HEX: " .. bytesToHex(cipher))

-- 解密回来
local back = aes.decrypt(cipher)
print("解密 HEX: " .. bytesToHex(back))

-- 校验往返一致
local ok = #plain == #back
for i = 1, #plain do
    if plain[i] ~= back[i] then ok = false end
end
print(ok and "AES 加解密往返一致 ✓" or "AES 往返不一致 ✗")
