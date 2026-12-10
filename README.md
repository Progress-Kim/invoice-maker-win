# 🖥️ 계산서 발행기 · Windows 앱 (`.exe`)

[계산서 발행기](https://progress-kim.github.io/invoice-maker-web/)를 Windows 바탕화면에서 바로 여는 앱입니다.
브라우저 주소창·탭 없이 독립된 창으로 뜨고, Windows에 기본으로 들어 있는 **Edge WebView2** 엔진을 씁니다.

- **온라인**: 앱을 열면 최신 웹 페이지(`https://progress-kim.github.io/invoice-maker-web/`)를 그대로 불러옵니다.
  웹을 고치면 앱도 다음 실행부터 최신 화면이 됩니다. 웹의 **Google·이메일 로그인**, Firestore 동기화도 그대로 동작합니다.
- **오프라인**: 인터넷이 없으면 exe 안에 넣어 둔 같은 페이지(`assets/index.html`)로 자동 전환되어 계산서를 계속 만들 수 있습니다.
- **PNG 저장**: 페이지의 PNG 내보내기는 사용자의 **다운로드** 폴더에 저장되고, 화면 아래 알림에서 바로 열 수 있습니다.
- 설치 과정이 없습니다. exe 하나를 받아 실행하면 끝입니다(.NET 따로 설치 불필요).

| 항목 | 값 |
| --- | --- |
| 실행 파일 | `InvoiceMaker.exe` |
| 대상 | Windows 10 (1809 이상) / Windows 11, **x64** |
| 방식 | .NET 8 WinForms + Microsoft.Web.WebView2, `SelfContained` + `PublishSingleFile` |
| 크기 | 대략 60~90MB (단일 파일, 압축 포함) — 빌드 로그에 정확한 값이 찍힙니다 |
| 창 제목 | `계산서 발행기 · Invoice Maker` |
| 준비물 | Microsoft Edge WebView2 런타임 (Windows 11, 최신 Windows 10에는 기본 포함) |

---

## 1. exe 받기 (GitHub Actions)

빌드는 Windows 서버에서 합니다. 리눅스·맥에서는 `.exe`를 만들 수 없어서, GitHub Actions(`windows-latest`)가
단일 파일 exe를 만들고 아티팩트로 올립니다.

### 한 번만: 워크플로 파일 올리기

GitHub는 `.github/workflows/` 아래 파일만 실행합니다. Pickle에는 `workflows` 권한이 없어서
이 저장소에는 같은 내용을 `ci/build-exe.yml` 로 두었습니다.

1. <https://github.com/Progress-Kim/invoice-maker-win> 접속
2. **Add file → Create new file**
3. 파일 이름: `.github/workflows/build-exe.yml`
4. [`ci/build-exe.yml`](ci/build-exe.yml) 내용 전체를 그대로 붙여넣고 **Commit**

### 빌드하고 내려받기

1. **Actions** 탭 → 왼쪽 **Build Windows EXE** → **Run workflow** (또는 `main` 에 커밋하면 자동 실행)
2. 3~5분 뒤 실행 결과 페이지 아래 **Artifacts** 에서 `InvoiceMaker-win-x64` 다운로드
3. zip 안의 `InvoiceMaker.exe` 를 원하는 폴더(예: `C:\Program Files\InvoiceMaker` 또는 바탕화면)에 두고 실행
4. 첫 실행 때 **"Windows의 PC 보호"** 창이 뜨면 **추가 정보 → 실행** 을 누릅니다
   (아래 [문제 해결](#6-문제-해결) 참고 — 코드 서명이 없어서 나오는 안내입니다)

`v1.0.0` 같은 태그를 달면 같은 exe가 **Releases** 에도 첨부됩니다.

---

## 2. 프로젝트 구조

```
invoice-maker-win/
├─ ci/build-exe.yml                       # GitHub Actions 워크플로 사본 (저장소에서는 .github/workflows/ 로)
├─ global.json                            # .NET 8 SDK 고정
├─ src/InvoiceMaker/
│  ├─ InvoiceMaker.csproj                 # net8.0-windows, WinForms, 단일 파일 exe 설정
│  ├─ Program.cs                          # 진입점 (--self-check 모드 포함)
│  ├─ AppConfig.cs                        # 창 제목·주소·가상 호스트 같은 고정 값
│  ├─ MainForm.cs                         # 창, 온라인→오프라인 전환, 팝업·다운로드 연결
│  ├─ PopupForm.cs                        # 로그인 팝업 창 (Google OAuth)
│  ├─ DownloadService.cs                  # PNG 저장 + 완료 알림
│  ├─ ToastBar.cs                          # 화면 아래 알림 막대
│  ├─ SelfCheck.cs                        # 창 없이 도는 자체 점검 (--self-check)
│  ├─ Logic/Naming.cs                     # 파일 이름 정리·중복 회피 (순수 로직)
│  ├─ Logic/PopupPolicy.cs                # 새 창을 앱 안/기본 브라우저로 보낼지 판단
│  ├─ Infrastructure/AppPaths.cs          # %LOCALAPPDATA%\InvoiceMaker 경로
│  ├─ Infrastructure/KnownFolders.cs      # 실제 "다운로드" 폴더 찾기
│  ├─ Infrastructure/OfflineAssets.cs     # exe 안의 오프라인 페이지 꺼내기
│  ├─ Infrastructure/Shell.cs             # 기본 브라우저·탐색기로 열기
│  ├─ Infrastructure/Log.cs               # 문제 기록 (app.log)
│  ├─ app.manifest                        # PerMonitorV2 DPI, asInvoker
│  ├─ app.ico                             # 아이콘 (16~256px, 7개 크기)
│  └─ assets/index.html                   # 오프라인 폴백 페이지 (웹 페이지와 같은 파일)
├─ tests/LogicTests/                      # 순수 로직 테스트 (Windows 없이 실행)
└─ tools/
   ├─ check_project.py                    # 정적 점검 (.NET 없이 실행)
   ├─ sync_offline_asset.py               # 웹 index.html → assets/index.html
   └─ make_icon.py                        # app.ico 다시 그리기
```

---

## 3. 동작 방식

### 3.1 시작과 오프라인 전환

1. 앱을 열면 `https://progress-kim.github.io/invoice-maker-web/` 를 불러옵니다.
2. 아래 경우에 **한 번** 오프라인 페이지로 넘어갑니다.
   - 탐색이 실패했을 때 (DNS 실패, 서버 연결 실패, 시간 초과 등)
   - 18초 안에 첫 화면이 열리지 않았을 때
3. 오프라인 페이지는 exe 안에 리소스로 들어 있어 `%LOCALAPPDATA%\InvoiceMaker\offline\index.html` 로 풀린 뒤
   `https://invoicemaker.local/index.html` 이라는 **가상 주소**로 열립니다.
   - 실제 인터넷 주소가 아니고, 폴더를 https 주소처럼 써 주는 WebView2 기능입니다.
   - 덕분에 `localStorage`(입력값 저장)와 IndexedDB가 정상 동작합니다.
4. 화면 아래 알림의 **다시 시도** 를 누르면 곧바로 온라인을 다시 시도합니다. (F5는 지금 화면을 새로 고칩니다.)

> 오프라인에서 넣은 내용은 `invoicemaker.local` 주소의 저장소에, 온라인에서 넣은 내용은
> `progress-kim.github.io` 주소의 저장소에 남습니다(브라우저와 같은 출처 분리 규칙).
> 두 쪽을 하나로 묶으려면 웹에서 Google·이메일로 로그인해 클라우드 동기화를 쓰면 됩니다.

### 3.2 로그인 (Google · 이메일)

- 페이지의 `signInWithPopup` 이 여는 창은 `NewWindowRequested` 로 받아 **앱 안의 팝업 창**(WebView2)으로 띄웁니다.
  팝업이 차단되거나 사라지지 않고, 로그인 결과가 원래 창으로 그대로 돌아갑니다.
- 팝업이 `window.close()` 를 부르거나 앱 주소로 돌아오면 창이 자동으로 닫힙니다.
- 팝업이 차단된 환경에서는 페이지가 스스로 `signInWithRedirect` 로 넘어가고, 그 이동도 앱 안에서 끝납니다.
- Google·Firebase 인증 도메인만 앱 안에서 열고, 그 밖의 링크(후원·문의 등)는 **Windows 기본 브라우저**로 넘깁니다.
- 로그인 정보(쿠키)는 `%LOCALAPPDATA%\InvoiceMaker\WebView2` 에 남아 다음 실행에도 유지됩니다.

### 3.3 PNG 저장

- 페이지의 **2x PNG 저장** 은 `blob:` 주소로 다운로드를 시작합니다(파일 이름은 페이지가 정한 `계산서_번호.png`).
- 앱이 다운로드를 가로채 **다운로드 폴더**에 저장하고, 화면 아래 알림으로 알려 줍니다.
  - 같은 이름이 있으면 `계산서_1 (2).png` 처럼 번호를 붙입니다.
  - 알림의 **파일 열기 / 폴더 열기** 로 바로 확인할 수 있습니다.
- 다운로드 폴더는 OneDrive 등으로 옮겨 두어도 Windows 설정값을 따라갑니다.
- WebView2 기본 다운로드 막대는 숨기고 앱 알림만 씁니다.

### 3.4 창과 화면

- 제목은 항상 `계산서 발행기 · Invoice Maker` 로 고정합니다(페이지 제목이 바뀌어도 흔들리지 않음).
- 크기·위치·최대화 상태를 기억해 다음에 그대로 엽니다.
- HiDPI(PerMonitorV2) 지원 — 125%·150% 배율 모니터에서도 흐릿하지 않습니다.
- F5: 새로 고침, `Ctrl + +`/`Ctrl + -`: 확대·축소, `Ctrl + 0`: 원래 크기.
- 창을 닫으면 앱이 끝납니다.

### 3.5 저장 위치

| 내용 | 위치 |
| --- | --- |
| 로그인·입력값(웹 저장소) | `%LOCALAPPDATA%\InvoiceMaker\WebView2` |
| 오프라인 페이지 사본 | `%LOCALAPPDATA%\InvoiceMaker\offline\index.html` |
| 창 크기 기억 | `%LOCALAPPDATA%\InvoiceMaker\window.txt` |
| 문제 기록 | `%LOCALAPPDATA%\InvoiceMaker\app.log` |
| 내보낸 PNG | 내 **다운로드** 폴더 |

전부 지우면 첫 실행 상태로 돌아갑니다(로그인·입력값 초기화).

---

## 4. 개발자용

### 4.1 빌드

Windows에서:

```powershell
dotnet publish src/InvoiceMaker/InvoiceMaker.csproj -c Release -r win-x64 --self-contained true `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publish
```

결과: `publish\InvoiceMaker.exe` **한 개**. (WebView2 로더는 exe 안에 들어가고, 실행할 때 임시 폴더로 풀립니다.
드물게 로더가 exe 옆에 함께 나오는 경우가 있는데, zip 에 함께 담기니 같이 두고 실행하면 됩니다.)

리눅스·macOS에서도 문법·컴파일 검증은 됩니다(`EnableWindowsTargeting`):

```bash
dotnet build src/InvoiceMaker/InvoiceMaker.csproj -c Release
```

`IncludeNativeLibrariesForSelfExtract=true` 는 WebView2의 네이티브 로더(`WebView2Loader.dll`)를
exe 안에 넣고 실행할 때 임시 폴더로 푸는 설정입니다. 이게 없으면 exe 옆에 dll이 하나 더 생깁니다.
CI는 exe 옆에 다른 파일이 남으면 로그에 경고로 남깁니다.

### 4.2 검증

```bash
python tools/check_project.py                                   # csproj·manifest·아이콘·오프라인 페이지·워크플로 점검
dotnet run --project tests/LogicTests/LogicTests.csproj         # 파일 이름·팝업 분류 테스트 (35개)
publish\InvoiceMaker.exe --self-check                           # exe 자체 점검 → self-check.txt, 실패 시 종료 코드 1
```

`--self-check` 는 창을 띄우지 않고 다음을 확인합니다: exe 안의 오프라인 페이지, `%LOCALAPPDATA%` 로 풀기,
파일 이름 정리·중복 회피, 팝업 분류, 다운로드 폴더 찾기. CI에서 실제 Windows에서 실행됩니다.

### 4.3 오프라인 페이지 맞추기

웹 페이지를 고쳤다면:

```bash
python tools/sync_offline_asset.py           # invoice-maker-web/index.html → assets/index.html
python tools/sync_offline_asset.py --check   # 같은지 확인 (다르면 종료 코드 1)
```

`invoice-maker-web` 저장소를 이 폴더와 같은 위치에 두고 실행합니다.
`tools/check_project.py` 도 두 파일이 다르면 실패합니다.

### 4.4 아이콘·이름·주소 바꾸기

| 바꿀 것 | 파일 |
| --- | --- |
| 창 제목, 온라인 주소, 오프라인 가상 호스트 | `src/InvoiceMaker/AppConfig.cs` |
| exe 이름, 버전, 회사 | `src/InvoiceMaker/InvoiceMaker.csproj` (`AssemblyName`, `Version`, `Company`) |
| 아이콘 | `python tools/make_icon.py` (도안은 `make_icon.py` 안에서 수정) |

> 기본 exe 이름은 `InvoiceMaker.exe` 입니다. 다른 이름(예: `CueLingo-InvoiceMaker`)을 쓰려면
> csproj의 `<AssemblyName>` 과 `ci/build-exe.yml` 의 `InvoiceMaker.exe` 표기를 함께 바꾸면 됩니다.

---

## 5. 코드 서명(선택)

지금 exe는 서명이 없어 처음 실행할 때 SmartScreen 경고가 뜹니다. 없애려면 코드 서명 인증서가 필요합니다.
인증서(`.pfx`)를 준비했다면 워크플로 끝에 한 단계를 더하면 됩니다.

```yaml
      - name: 코드 서명 (인증서가 있을 때만)
        if: ${{ secrets.SIGN_PFX_BASE64 != '' }}
        shell: pwsh
        run: |
          $pfx = [IO.File]::WriteAllBytes("cert.pfx", [Convert]::FromBase64String("${{ secrets.SIGN_PFX_BASE64 }}"))
          & "$env:ProgramFiles(x86)\Windows Kits\10\bin\10.0.22621.0\x64\signtool.exe" sign /fd SHA256 /f cert.pfx /p "${{ secrets.SIGN_PFX_PASSWORD }}" /tr http://timestamp.digicert.com /td SHA256 publish\InvoiceMaker.exe
          Remove-Item cert.pfx
```

인증서가 없어도 앱은 정상 동작합니다.

---

## 6. 문제 해결

| 증상 | 원인 / 해결 |
| --- | --- |
| "Windows의 PC 보호" 창이 뜬다 | 서명이 없어서 나오는 안내입니다. **추가 정보 → 실행** 을 누르면 됩니다. |
| "Microsoft Edge WebView2 구성 요소가 없어요" | [WebView2 런타임](https://developer.microsoft.com/microsoft-edge/webview2/) 의 **Evergreen Bootstrapper** 를 설치한 뒤 앱의 **다시 시도** 를 누릅니다. Windows 11에는 기본 포함입니다. |
| 화면이 하얗고 아무것도 안 뜬다 | 인터넷이 없으면 자동으로 오프라인 페이지로 넘어갑니다. 알림이 안 보이면 F5를 눌러 보세요. 그래도 안 되면 `%LOCALAPPDATA%\InvoiceMaker\app.log` 를 확인합니다. |
| Google 로그인 창이 안 뜬다 | 팝업 창이 화면 뒤에 있을 수 있습니다. 창을 닫고 다시 **로그인** 을 누르면 새로 뜹니다. 계속 안 되면 웹에서 `signInWithRedirect` 로 넘어가 앱 창 안에서 로그인이 진행됩니다. |
| PNG가 저장되지 않는다 | 다운로드 폴더 권한을 확인합니다. 실패하면 알림에 이유가 나오고, 기록은 `app.log` 에 남습니다. |
| 오프라인에서 넣은 계산서가 온라인에서 안 보인다 | 저장소가 주소별로 나뉘기 때문입니다. 웹에서 로그인해 클라우드 동기화를 쓰면 두 기기·두 모드가 이어집니다. |
| 앱이 갑자기 닫힌다 | `%LOCALAPPDATA%\InvoiceMaker\app.log` 의 마지막 줄을 확인해 주세요. |

---

## 7. 라이선스·만든 사람

- 만든 사람: SB74 (김승빈) · <https://progress-kim.github.io/invoice-maker-web/>
- 웹 버전 저장소: <https://github.com/Progress-Kim/invoice-maker-web>
- Android 앱 저장소: <https://github.com/Progress-Kim/invoice-maker-apk>
- 사용 라이브러리: [Microsoft.Web.WebView2](https://www.nuget.org/packages/Microsoft.Web.WebView2) (Microsoft, BSD-3-Clause 계열)
