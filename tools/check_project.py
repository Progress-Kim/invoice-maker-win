#!/usr/bin/env python3
""".NET 없이 돌리는 프로젝트 정적 점검.

검사 항목
  1. InvoiceMaker.csproj 문법(XML)과 단일 파일 exe 설정
  2. app.manifest 문법과 DPI 설정
  3. app.ico 가 올바른 ICO 인지, 필요한 크기가 들어 있는지
  4. 오프라인 페이지(assets/index.html)가 온라인 페이지와 같은지 (같은 폴더에 웹 저장소가 있으면 비교)
  5. C# 소스의 괄호 짝·네임스페이스 (문자열·주석은 건너뛰고 검사)
  6. ci/build-exe.yml 문법과 필수 단계
  7. csproj 가 가리키는 파일들이 실제로 있는지

사용법:  python tools/check_project.py
결과:    통과/실패를 줄 단위로 출력하고, 실패가 있으면 종료 코드 1
"""
import os
import re
import struct
import sys
import xml.etree.ElementTree as ET

# Windows 콘솔(GitHub Actions 러너의 cp1252, 한글 Windows의 cp949)에서는
# 한글 출력이 UnicodeEncodeError 로 죽을 수 있다. 출력 스트림을 UTF-8로 바꾼다.
for _stream in (sys.stdout, sys.stderr):
    try:
        _stream.reconfigure(encoding="utf-8", errors="replace")
    except (AttributeError, ValueError):
        pass

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PROJECT = os.path.join(ROOT, "src", "InvoiceMaker", "InvoiceMaker.csproj")
MANIFEST = os.path.join(ROOT, "src", "InvoiceMaker", "app.manifest")
ICON = os.path.join(ROOT, "src", "InvoiceMaker", "app.ico")
OFFLINE_HTML = os.path.join(ROOT, "src", "InvoiceMaker", "assets", "index.html")
WORKFLOW = os.path.join(ROOT, "ci", "build-exe.yml")
SIBLING_WEB = os.path.join(os.path.dirname(ROOT), "invoice-maker-web", "index.html")
OFFLINE_HOST = "invoicemaker.local"
ONLINE_URL = "https://progress-kim.github.io/invoice-maker-web/"
TITLE = "계산서 발행기 · Invoice Maker"

results = []


def check(name):
    def register(func):
        try:
            detail = func()
            results.append((True, name, detail or ""))
        except AssertionError as error:
            results.append((False, name, str(error)))
        except Exception as error:  # noqa: BLE001 - 점검 도구는 어떤 오류든 실패로 보고한다
            results.append((False, name, f"{type(error).__name__}: {error}"))
        return func

    return register


def need(condition, message):
    if not condition:
        raise AssertionError(message)


# ── 1. csproj ────────────────────────────────────────────────────────────────

def load_csproj():
    need(os.path.exists(PROJECT), f"파일이 없습니다: {PROJECT}")
    tree = ET.parse(PROJECT)
    return tree.getroot()


def property_value(root, name):
    for prop in root.iter():
        if prop.tag.split("}")[-1] == name and prop.text:
            return prop.text.strip()
    return None


@check("csproj: XML 문법이 올바르다")
def _csproj_xml():
    root = load_csproj()
    need(root.tag.split("}")[-1] == "Project", "루트가 <Project> 가 아닙니다")
    return "src/InvoiceMaker/InvoiceMaker.csproj"


@check("csproj: WinForms · net8.0-windows · win-x64 단일 파일 설정")
def _csproj_settings():
    root = load_csproj()
    expected = {
        "OutputType": "WinExe",
        "TargetFramework": "net8.0-windows",
        "UseWindowsForms": "true",
        "RuntimeIdentifier": "win-x64",
        "SelfContained": "true",
        "PublishSingleFile": "true",
        "IncludeNativeLibrariesForSelfExtract": "true",
        "AssemblyName": "InvoiceMaker",
        "ApplicationIcon": "app.ico",
        "ApplicationManifest": "app.manifest",
    }
    for name, value in expected.items():
        actual = property_value(root, name)
        need(actual == value, f"{name} 이(가) {value!r} 이어야 하는데 {actual!r} 입니다")
    return ", ".join(f"{k}={v}" for k, v in expected.items())


@check("csproj: WebView2 패키지와 오프라인 페이지 리소스")
def _csproj_items():
    root = load_csproj()
    packages = [e for e in root.iter() if e.tag.split("}")[-1] == "PackageReference"]
    webview = [e for e in packages if e.get("Include") == "Microsoft.Web.WebView2"]
    need(webview, "Microsoft.Web.WebView2 패키지 참조가 없습니다")
    version = webview[0].get("Version") or ""
    need(re.match(r"^\d+\.\d+\.\d+(\.\d+)?$", version), f"WebView2 버전 형식이 이상합니다: {version!r}")

    resources = [e for e in root.iter() if e.tag.split("}")[-1] == "EmbeddedResource"]
    target = [e for e in resources if (e.get("Include") or "").replace("/", "\\").endswith("assets\\index.html")]
    need(target, "assets/index.html 이 EmbeddedResource 로 들어 있지 않습니다")
    need(target[0].get("LogicalName") == "InvoiceMaker.assets.index.html",
         f"LogicalName 이 다릅니다: {target[0].get('LogicalName')!r}")
    return f"WebView2 {version}"


@check("csproj: 가리키는 파일이 실제로 있다")
def _csproj_files():
    root = load_csproj()
    missing = []
    for name in ("ApplicationIcon", "ApplicationManifest"):
        value = property_value(root, name)
        if value:
            path = os.path.join(os.path.dirname(PROJECT), value)
            if not os.path.exists(path):
                missing.append(value)
    for element in root.iter():
        if element.tag.split("}")[-1] in ("EmbeddedResource", "None", "Content"):
            include = element.get("Include")
            if include and not include.startswith("$"):
                path = os.path.join(os.path.dirname(PROJECT), include.replace("\\", os.sep))
                if not os.path.exists(path):
                    missing.append(include)
    need(not missing, "없는 파일: " + ", ".join(missing))
    return "app.ico, app.manifest, assets/index.html"


# ── 2. app.manifest ──────────────────────────────────────────────────────────

@check("manifest: XML 문법과 PerMonitorV2 DPI 설정")
def _manifest():
    need(os.path.exists(MANIFEST), "app.manifest 가 없습니다")
    text = open(MANIFEST, encoding="utf-8").read()
    ET.parse(MANIFEST)
    need("PerMonitorV2" in text, "PerMonitorV2 DPI 설정이 없습니다")
    need("asInvoker" in text, "관리자 권한 없이 실행(asInvoker) 설정이 없습니다")
    need("supportedOS" in text, "Windows 10/11 supportedOS 표시가 없습니다")
    return "asInvoker, PerMonitorV2"


# ── 3. 아이콘 ────────────────────────────────────────────────────────────────

@check("아이콘: ICO 형식과 16~256px 크기")
def _icon():
    need(os.path.exists(ICON), "app.ico 가 없습니다")
    data = open(ICON, "rb").read()
    need(len(data) > 1024, "app.ico 가 너무 작습니다")
    reserved, kind, count = struct.unpack("<HHH", data[:6])
    need((reserved, kind) == (0, 1), "ICO 헤더가 아닙니다")
    need(count >= 4, f"아이콘 크기가 {count}개뿐입니다")
    sizes = []
    for index in range(count):
        entry = data[6 + index * 16: 6 + (index + 1) * 16]
        width = entry[0] or 256
        height = entry[1] or 256
        sizes.append((width, height))
    need((16, 16) in sizes, "16x16 이 없습니다 (작은 아이콘 표시에 필요)")
    need((256, 256) in sizes, "256x256 이 없습니다")
    return ", ".join(f"{w}x{h}" for w, h in sorted(sizes))


# ── 4. 오프라인 페이지 ───────────────────────────────────────────────────────

@check("오프라인 페이지: exe에 넣을 파일이 온라인 페이지와 같다")
def _offline_html():
    need(os.path.exists(OFFLINE_HTML), "assets/index.html 이 없습니다")
    data = open(OFFLINE_HTML, "rb").read()
    need(len(data) > 100_000, f"페이지가 너무 작습니다 ({len(data):,} bytes)")
    text = data.decode("utf-8", "ignore")
    need("<title>" in text, "title 태그가 없습니다")
    need("계산서" in text, "계산서 페이지가 아닙니다")

    if os.path.exists(SIBLING_WEB):
        online = open(SIBLING_WEB, "rb").read()
        need(data == online,
             "assets/index.html 이 ../invoice-maker-web/index.html 과 다릅니다. "
             "tools/sync_offline_asset.py 로 맞춰 주세요")
        return f"{len(data):,} bytes · 웹 페이지와 동일"
    return f"{len(data):,} bytes · 웹 저장소가 없어 내용 비교는 건너뜀"


# ── 5. C# 소스 ───────────────────────────────────────────────────────────────

def strip_code(text):
    """주석과 문자열 리터럴을 지운다 (괄호 짝 검사용)."""
    out = []
    i = 0
    length = len(text)
    while i < length:
        char = text[i]
        if char == "/" and i + 1 < length and text[i + 1] == "/":
            while i < length and text[i] != "\n":
                i += 1
        elif char == "/" and i + 1 < length and text[i + 1] == "*":
            i += 2
            while i + 1 < length and not (text[i] == "*" and text[i + 1] == "/"):
                i += 1
            i += 2
        elif char == '"':
            if i > 0 and text[i - 1] == "@":
                i += 1
                while i < length:
                    if text[i] == '"':
                        if i + 1 < length and text[i + 1] == '"':
                            i += 2
                            continue
                        i += 1
                        break
                    i += 1
            else:
                i += 1
                while i < length:
                    if text[i] == "\\":
                        i += 2
                        continue
                    if text[i] == '"' or text[i] == "\n":
                        i += 1
                        break
                    i += 1
        elif char == "'":
            i += 1
            while i < length:
                if text[i] == "\\":
                    i += 2
                    continue
                if text[i] == "'" or text[i] == "\n":
                    i += 1
                    break
                i += 1
        else:
            out.append(char)
            i += 1
    return "".join(out)


def csharp_files():
    files = []
    for folder, _dirs, names in os.walk(os.path.join(ROOT, "src", "InvoiceMaker")):
        for name in names:
            if name.endswith(".cs"):
                files.append(os.path.join(folder, name))
    return sorted(files)


@check("C#: 괄호 짝이 맞고 namespace 가 있다")
def _csharp_balance():
    files = csharp_files()
    need(len(files) >= 8, f"C# 파일이 {len(files)}개뿐입니다")
    pairs = {"{": "}", "(": ")", "[": "]"}
    problems = []
    for path in files:
        raw = open(path, encoding="utf-8").read()
        code = strip_code(raw)
        stack = []
        for index, char in enumerate(code):
            if char in pairs:
                stack.append(char)
            elif char in pairs.values():
                if not stack or pairs[stack.pop()] != char:
                    problems.append(f"{os.path.relpath(path, ROOT)}: {char} 위치 {index} 짝이 안 맞습니다")
                    break
        else:
            if stack:
                problems.append(f"{os.path.relpath(path, ROOT)}: 닫히지 않은 {''.join(stack)}")
        if "namespace " not in raw:
            problems.append(f"{os.path.relpath(path, ROOT)}: namespace 선언이 없습니다")
        if "TODO" in raw or "FIXME" in raw:
            problems.append(f"{os.path.relpath(path, ROOT)}: TODO/FIXME 가 남아 있습니다")
    need(not problems, " / ".join(problems))
    return f"{len(files)}개 파일"


@check("C#: 앱 이름·주소·저장 위치가 코드에 있다")
def _constants():
    def read(name):
        return open(os.path.join(ROOT, "src", "InvoiceMaker", name), encoding="utf-8").read()

    config = read("AppConfig.cs")
    need(f'"{TITLE}"' in config or TITLE in config, "창 제목 상수가 없습니다")
    need(ONLINE_URL in config, "온라인 주소 상수가 없습니다")
    need(OFFLINE_HOST in config, "오프라인 가상 호스트가 없습니다")

    main = read("MainForm.cs")
    for token in ("DownloadStarting", "NewWindowRequested", "SetVirtualHostNameToFolderMapping",
                  "NavigationCompleted", "Application.AddMessageFilter"):
        need(token in main, f"MainForm.cs 에 {token} 처리가 없습니다")

    download = read("DownloadService.cs")
    need("StateChanged" in download, "다운로드 완료 알림 처리가 없습니다")
    return "AppConfig/MainForm/DownloadService"


# ── 6. 워크플로 ──────────────────────────────────────────────────────────────

@check("워크플로: YAML 문법이 올바르다")
def _workflow_yaml():
    need(os.path.exists(WORKFLOW), "ci/build-exe.yml 이 없습니다")
    text = open(WORKFLOW, encoding="utf-8").read()
    try:
        import yaml  # type: ignore
    except ImportError:
        # PyYAML 이 없으면 최소한의 구조만 본다 (CI에서는 pip 로 설치하고 확인한다)
        need("runs-on: windows-latest" in text, "windows-latest 러너가 없습니다")
        return "PyYAML 없음 · 텍스트 점검만 수행"

    data = yaml.safe_load(text)
    need(isinstance(data, dict), "최상위가 매핑이 아닙니다")
    need("jobs" in data and isinstance(data["jobs"], dict), "jobs 가 없습니다")
    need("on" in data or True in data, "on 트리거가 없습니다")
    for name, job in data["jobs"].items():
        need(job.get("runs-on") == "windows-latest", f"{name}: 러너가 windows-latest 가 아닙니다")
        need(job.get("steps"), f"{name}: steps 가 없습니다")
    return f"job: {', '.join(data['jobs'])}"


@check("워크플로: 빌드·아티팩트·릴리스 단계가 있다")
def _workflow_steps():
    text = open(WORKFLOW, encoding="utf-8").read()
    required = [
        "actions/checkout",
        "actions/setup-dotnet",
        "src/InvoiceMaker/InvoiceMaker.csproj",
        "PublishSingleFile=true",
        "--self-check",
        "actions/upload-artifact",
        "gh release",
    ]
    missing = [token for token in required if token not in text]
    need(not missing, "빠진 단계: " + ", ".join(missing))
    need("InvoiceMaker.exe" in text, "만들어질 exe 이름이 없습니다")
    need("InvoiceMaker-win-x64.zip" in text, "아티팩트 이름이 없습니다")
    return ", ".join(required)


# ── 7. 저장소 구성 ───────────────────────────────────────────────────────────

@check("저장소: 필수 파일이 모두 있다")
def _layout():
    expected = [
        "README.md",
        "global.json",
        ".gitignore",
        "ci/build-exe.yml",
        "src/InvoiceMaker/InvoiceMaker.csproj",
        "src/InvoiceMaker/Program.cs",
        "src/InvoiceMaker/MainForm.cs",
        "src/InvoiceMaker/PopupForm.cs",
        "src/InvoiceMaker/DownloadService.cs",
        "src/InvoiceMaker/ToastBar.cs",
        "src/InvoiceMaker/SelfCheck.cs",
        "src/InvoiceMaker/AppConfig.cs",
        "src/InvoiceMaker/app.manifest",
        "src/InvoiceMaker/app.ico",
        "src/InvoiceMaker/assets/index.html",
        "src/InvoiceMaker/Logic/Naming.cs",
        "src/InvoiceMaker/Logic/PopupPolicy.cs",
        "src/InvoiceMaker/Infrastructure/AppPaths.cs",
        "src/InvoiceMaker/Infrastructure/KnownFolders.cs",
        "src/InvoiceMaker/Infrastructure/Log.cs",
        "src/InvoiceMaker/Infrastructure/OfflineAssets.cs",
        "src/InvoiceMaker/Infrastructure/Shell.cs",
        "tests/LogicTests/LogicTests.csproj",
        "tests/LogicTests/Program.cs",
        "tools/make_icon.py",
        "tools/check_project.py",
        "tools/sync_offline_asset.py",
    ]
    missing = [path for path in expected if not os.path.exists(os.path.join(ROOT, path))]
    need(not missing, "없는 파일: " + ", ".join(missing))
    return f"{len(expected)}개"


def main():
    print(f"프로젝트: {ROOT}")
    print("-" * 72)
    failures = 0
    for ok, name, detail in results:
        print(("PASS  " if ok else "FAIL  ") + name + (f"  ({detail})" if detail else ""))
        if not ok:
            failures += 1
    print("-" * 72)
    print(f"{len(results) - failures}/{len(results)} 통과")
    return 0 if failures == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
