#!/usr/bin/env python3
"""웹 저장소의 index.html 을 이 앱의 오프라인 페이지로 복사한다.

앱은 인터넷이 없을 때 exe 안에 넣어 둔 assets/index.html 을 연다.
웹 페이지를 고친 뒤 이 스크립트를 한 번 돌려 두면 두 파일이 같아진다.

사용법:
  python tools/sync_offline_asset.py           # 복사
  python tools/sync_offline_asset.py --check   # 같지 않으면 종료 코드 1
"""
import hashlib
import os
import shutil
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(os.path.dirname(ROOT), "invoice-maker-web", "index.html")
TARGET = os.path.join(ROOT, "src", "InvoiceMaker", "assets", "index.html")


def digest(path):
    with open(path, "rb") as handle:
        return hashlib.sha256(handle.read()).hexdigest()


def main():
    if not os.path.exists(SOURCE):
        print(f"웹 페이지를 찾지 못했습니다: {SOURCE}")
        print("invoice-maker-web 저장소를 같은 폴더에 받아 두고 다시 실행해 주세요.")
        return 2

    if not os.path.exists(TARGET):
        os.makedirs(os.path.dirname(TARGET), exist_ok=True)

    same = os.path.exists(TARGET) and digest(SOURCE) == digest(TARGET)

    if "--check" in sys.argv:
        if same:
            print(f"같습니다: {digest(TARGET)}")
            return 0
        print("다릅니다. tools/sync_offline_asset.py 로 복사해 주세요.")
        return 1

    if same:
        print(f"이미 같습니다 ({os.path.getsize(TARGET):,} bytes)")
        return 0

    shutil.copyfile(SOURCE, TARGET)
    print(f"복사했습니다: {TARGET} ({os.path.getsize(TARGET):,} bytes, sha256 {digest(TARGET)[:16]}…)")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
