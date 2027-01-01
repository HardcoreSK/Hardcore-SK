"""Build the local screenshot comparison from two matching playtests. No image processing."""
from pathlib import Path
import json
import shutil
import struct
import sys

lab=Path(sys.argv[1])
output=lab/"Report"
shots=output/"Screens"
data=output/"Data"
for folder in [shots,data]:
    folder.mkdir(parents=True,exist_ok=True)
for group in ["Stock","Gallery"]:
    for scene in ["Chairs","Dining","Lights","Altar","Art","Floors","Studio","Doors","Paint","Tiles"]:
        src=lab/"lab"/"IdeologyData"/"Screenshots"/(group+scene+".png")
        assert struct.unpack(">II",src.read_bytes()[16:24])==(1600,1000),src
        shutil.copyfile(src,shots/src.name)
template=Path(__file__).with_name("Compare.template.html").read_text(encoding="utf-8-sig")
def rows(group,key):
    return [s.split("\t") for s in (lab/group/(key+".txt")).read_text(encoding="utf-8-sig").splitlines()]
orig=rows("Stock","inventory")
now=rows("Gallery","inventory")
assert len(orig)==len(now)==109
(output/"index.html").write_text(template.replace("INVENTORY_JSON",json.dumps(orig,ensure_ascii=False)),encoding="utf-8")
def save(name,header,items):
    with (data/(name+".tsv")).open("w",encoding="utf-8-sig") as file:
        print(*header.split(),sep="\t",file=file)
        for row in items:
            print(*row,sep="\t",file=file)
save("Inventory","Категория Объект Название Клетки База_ХСК Стиль Источник Было Класс Шейдер Размер Иконка Стало Шейдер_после Иконка_после",
     [a+[b[7],b[9],b[11]] for a,b in zip(orig,now)])
save("Graphics","Стиль Вариантов Вариант Поворот Исходная_текстура Исходный_шейдер Размер Новая_текстура Новый_шейдер",
     [a+b[4:6] for a,b in zip(rows("Stock","graphics"),rows("Gallery","graphics"))])
save("Terrain","Покрытие Стиль Было Цвет Стало",
     [a+[b[2]] for a,b in zip(sorted(rows("Stock","terrain")),sorted(rows("Gallery","terrain")))])
print(output/"index.html")
