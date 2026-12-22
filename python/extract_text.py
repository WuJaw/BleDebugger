import xml.etree.ElementTree as ET
import re
import os

ns = {'w': 'http://schemas.openxmlformats.org/wordprocessingml/2006/main'}

HERE = os.path.dirname(os.path.abspath(__file__))
DOCX = os.path.join(HERE, "..", "DOCX")
INPUT_XML = os.path.join(DOCX, "lua_manual_unpacked", "word", "document.xml")

tree = ET.parse(INPUT_XML)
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

with open(os.path.join(DOCX, 'lua_manual_current.txt'), 'w', encoding='utf-8') as f:
    f.write('\n'.join(paragraphs))

print(f"Extracted {len(paragraphs)} paragraphs")
