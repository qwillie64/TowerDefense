r"""
產生遊戲使用的中文字型子集：Assets/Resources/Fonts/NotoSansTC-Regular-Subset.ttf

為什麼需要：Unity 內建字型（LegacyRuntime／Arial）沒有中文字。桌面版會向作業系統借字型，
WebGL 沒有系統字型可借，中文字會整個消失，因此專案必須自帶中文字型。

來源：Noto Sans TC 可變字型（SIL Open Font License 1.1），Windows 內建於
C:\Windows\Fonts\NotoSansTC-VF.ttf，也可從 https://github.com/notofonts/noto-cjk 取得。
可變字型的預設粗細是 100（極細），這裡先固定為 400（Regular），再精簡字集以縮小 WebGL 包體：
  - ASCII、Latin-1、常用標點、箭頭與幾何符號、CJK 標點、全形字元
  - Big5 常用字（A440～C67E，約 5,401 字）
  - 專案文字檔（.cs／.unity／.prefab／.asset／.json／.txt／.md）中出現的所有非 ASCII 字元（含 \uXXXX 跳脫碼）

新增文字後若 EditMode 測試 GameFont_CoversAllProjectText 失敗，重新執行本腳本即可：
    python Tools/Fonts/build_cjk_font.py [來源字型路徑]
需要 fontTools（pip install fonttools）。
"""
import os
import re
import sys

from fontTools import subset
from fontTools.ttLib import TTFont
from fontTools.varLib import instancer

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SOURCE = sys.argv[1] if len(sys.argv) > 1 else r'C:\Windows\Fonts\NotoSansTC-VF.ttf'
OUTPUT = os.path.join(ROOT, 'Assets', 'Resources', 'Fonts', 'NotoSansTC-Regular-Subset.ttf')
ESCAPE = re.compile(r'\\u([0-9A-Fa-f]{4})')
SCAN_EXTENSIONS = ('.cs', '.unity', '.prefab', '.asset', '.json', '.txt', '.md', '.uxml', '.uss')


def big5_common():
    chars = set()
    for lead in range(0xA4, 0xC7):
        for trail in list(range(0x40, 0x7F)) + list(range(0xA1, 0xFF)):
            code = (lead << 8) | trail
            if code < 0xA440 or code > 0xC67E:
                continue
            try:
                chars.add(bytes([lead, trail]).decode('big5'))
            except UnicodeDecodeError:
                pass
    return chars


def project_chars():
    chars = set()
    for folder in ('Assets', 'Docs'):
        for base, _, files in os.walk(os.path.join(ROOT, folder)):
            for name in files:
                if not name.endswith(SCAN_EXTENSIONS):
                    continue
                try:
                    text = open(os.path.join(base, name), encoding='utf-8').read()
                except (UnicodeDecodeError, OSError):
                    continue
                chars.update(c for c in text if ord(c) >= 0x80)
                # Unity 的 YAML（場景、資產）把非 ASCII 字元存成 \uXXXX 跳脫碼。
                chars.update(chr(int(code, 16)) for code in ESCAPE.findall(text) if int(code, 16) >= 0x80)
    return chars


def main():
    ranges = [(0x20, 0x7E), (0xA0, 0xFF), (0x2000, 0x206F), (0x2190, 0x21FF), (0x25A0, 0x25FF),
              (0x3000, 0x303F), (0xFF01, 0xFF5E)]
    chars = {chr(c) for start, end in ranges for c in range(start, end + 1)}
    chars |= big5_common()
    chars |= project_chars()

    font = TTFont(SOURCE)
    if 'fvar' in font:
        font = instancer.instantiateVariableFont(font, {'wght': 400})

    options = subset.Options()
    options.layout_features = []          # Unity 的舊版文字不使用 OpenType 排版功能
    options.name_IDs = ['*']              # 保留版權與授權資訊（OFL 要求）
    options.name_languages = ['*']
    options.notdef_outline = True
    options.hinting = False
    options.drop_tables += ['BASE', 'STAT', 'vhea', 'vmtx']
    subsetter = subset.Subsetter(options)
    subsetter.populate(unicodes=[ord(c) for c in chars])
    subsetter.subset(font)

    os.makedirs(os.path.dirname(OUTPUT), exist_ok=True)
    font.save(OUTPUT)
    covered = sum(1 for c in chars if ord(c) in font.getBestCmap())
    print(f'{OUTPUT}: {os.path.getsize(OUTPUT) / 1024:.0f} KB, {covered}/{len(chars)} characters covered')


if __name__ == '__main__':
    main()
