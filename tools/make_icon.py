#!/usr/bin/env python3
"""계산서 발행기 앱 아이콘(app.ico)을 그린다.

안드로이드 앱(invoice-maker-apk)의 런처 아이콘과 같은 도안이다:
남색 둥근 사각형 위에 종이(계산서) 한 장, 남색 제목 줄, 회색 본문 줄, 빨간 도장 테두리.

사용법:  python tools/make_icon.py            # src/InvoiceMaker/app.ico 생성
        python tools/make_icon.py --preview  # 미리보기 PNG(tools/icon-preview.png)도 생성
"""
import os
import sys

from PIL import Image, ImageDraw

NAVY = (37, 58, 88, 255)
NAVY_DEEP = (26, 41, 63, 255)
PAPER = (247, 244, 236, 255)
RULE_NAVY = (37, 58, 88, 255)
RULE = (201, 194, 178, 255)
STAMP = (200, 62, 55, 255)

SIZES = [(16, 16), (24, 24), (32, 32), (48, 48), (64, 64), (128, 128), (256, 256)]

SUPERSAMPLE = 8
BASE = 256


def draw_base() -> Image.Image:
    """256x256 기준 도안을 8배로 그린 뒤 줄여서 계단 현상을 없앤다."""
    s = BASE * SUPERSAMPLE
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)

    # 남색 둥근 사각형 (앱 아이콘 배경)
    d.rounded_rectangle([0, 0, s - 1, s - 1], radius=int(s * 0.22), fill=NAVY)

    # 위쪽에 살짝 밝은 결 (입체감)
    d.rounded_rectangle(
        [0, 0, s - 1, int(s * 0.46)], radius=int(s * 0.22), fill=(45, 70, 104, 255)
    )
    d.rounded_rectangle([0, int(s * 0.28), s - 1, s - 1], radius=0, fill=NAVY)

    # 종이 그림자
    shadow = [int(s * 0.235), int(s * 0.205), int(s * 0.795), int(s * 0.845)]
    d.rounded_rectangle(shadow, radius=int(s * 0.045), fill=(18, 29, 46, 90))

    # 종이
    paper = [int(s * 0.215), int(s * 0.185), int(s * 0.775), int(s * 0.825)]
    d.rounded_rectangle(paper, radius=int(s * 0.045), fill=PAPER)

    left = int(s * 0.285)
    right = int(s * 0.705)

    # 제목 줄 (남색, 굵게)
    d.rounded_rectangle(
        [left, int(s * 0.265), int(s * 0.585), int(s * 0.315)],
        radius=int(s * 0.014),
        fill=RULE_NAVY,
    )

    # 본문 줄 3개
    for i, width in enumerate((1.0, 0.86, 0.62)):
        top = int(s * (0.375 + i * 0.085))
        d.rounded_rectangle(
            [left, top, left + int((right - left) * width), top + int(s * 0.038)],
            radius=int(s * 0.012),
            fill=RULE,
        )

    # 금액 줄 (남색 짧은 줄, 오른쪽 정렬)
    amount_top = int(s * 0.565)
    d.rounded_rectangle(
        [int(s * 0.50), amount_top, right, amount_top + int(s * 0.042)],
        radius=int(s * 0.012),
        fill=RULE_NAVY,
    )

    # 빨간 도장 (테두리만)
    cx, cy, r = int(s * 0.595), int(s * 0.700), int(s * 0.088)
    width = max(2, int(s * 0.019))
    d.ellipse([cx - r, cy - r, cx + r, cy + r], outline=STAMP, width=width)
    d.line([cx - int(r * 0.42), cy + int(r * 0.05), cx - int(r * 0.05), cy + int(r * 0.42)],
           fill=STAMP, width=width)
    d.line([cx - int(r * 0.10), cy + int(r * 0.42), cx + int(r * 0.45), cy - int(r * 0.38)],
           fill=STAMP, width=width)

    return img.resize((BASE, BASE), Image.LANCZOS)


def main() -> int:
    here = os.path.dirname(os.path.abspath(__file__))
    root = os.path.dirname(here)
    target = os.path.join(root, "src", "InvoiceMaker", "app.ico")

    base = draw_base()
    base.save(target, format="ICO", sizes=SIZES)

    if "--preview" in sys.argv:
        preview = os.path.join(here, "icon-preview.png")
        sheet = Image.new("RGBA", (BASE + 32, BASE + 32), (245, 246, 248, 255))
        sheet.paste(base, (16, 16), base)
        sheet.save(preview)
        print("미리보기:", preview)

    size = os.path.getsize(target)
    print(f"생성: {target} ({size:,} bytes, {len(SIZES)}개 크기: "
          + ", ".join(f"{w}x{h}" for w, h in SIZES) + ")")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
