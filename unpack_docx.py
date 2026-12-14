import zipfile
import os

src = r"C:\Users\wuergou\Desktop\BleDebugger\BleDebugger\bin\Debug\net8.0-windows10.0.17763.0\DOCX\Lua手册.docx"
dst = r"C:\Users\wuergou\Desktop\BleDebugger\lua_manual_unpacked"
os.makedirs(dst, exist_ok=True)

with zipfile.ZipFile(src) as z:
    z.extractall(dst)

print("Unpacked to:", dst)
