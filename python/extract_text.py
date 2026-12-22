import xml.etree.ElementTree as ET
import re

ns = {'w': 'http://schemas.openxmlformats.org/wordprocessingml/2006/main'}

tree = ET.parse(r'C:\Users\wuergou\Desktop\BleDebugger\lua_manual_unpacked\word\document.xml')
root = tree.getroot()

paragraphs = []
for para in root.iter('{http://schemas.openxmlformats.org/wordprocessingml/2006/main}p'):
    texts = []
    for t in para.iter('{http://schemas.openxmlformats.org/wordprocessingml/2006/main}t'):
        if t.text:
            texts.append(t.text)
    line = ''.join(texts)
    if line.strip():
        paragraphs.append(line)

with open(r'C:\Users\wuergou\Desktop\BleDebugger\lua_manual_current.txt', 'w', encoding='utf-8') as f:
    f.write('\n'.join(paragraphs))

print(f"Extracted {len(paragraphs)} paragraphs")
