import zipfile
import os

HERE = os.path.dirname(os.path.abspath(__file__))
DOCX = os.path.join(HERE, "..", "DOCX")
src = os.path.join(DOCX, "Lua手册_new.docx")
dst = os.path.join(DOCX, "lua_manual_unpacked")
os.makedirs(dst, exist_ok=True)

with zipfile.ZipFile(src) as z:
    z.extractall(dst)

print("Unpacked to:", dst)
