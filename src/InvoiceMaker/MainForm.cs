using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using InvoiceMaker.Infrastructure;
using InvoiceMaker.Logic;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace InvoiceMaker;

/// <summary>
/// 앱의 유일한 창. 온라인 페이지를 먼저 열고, 연결이 안 되면 exe 안에 넣어 둔 같은 페이지로 넘어간다.
/// </summary>
internal sealed class MainForm : Form, IMessageFilter
{
    // F5(새로 고침)는 WebView2 컨트롤이 먼저 받아 가므로, 화면 메시지 단계에서 가로챈다.
    private const int WmKeyDown = 0x0100;
    private const int VirtualKeyF5 = 0x74;

    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly ToastBar _toast = new();
    private readonly System.Windows.Forms.Timer _onlineTimer =
        new() { Interval = AppConfig.OnlineTimeoutSeconds * 1000 };

    private CoreWebView2Environment? _environment;
    private CoreWebView2? _core;
    private DownloadService? _downloads;

    private bool _started;
    private bool _offlineMode;
    private bool _offlineReady;
    private bool _onlineAttemptInFlight;
    private bool _runtimeMissingShown;

    public MainForm()
    {
        Text = AppConfig.AppTitle;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1280, 860);
        MinimumSize = new Size(880, 620);

        try
        {
            Icon? icon = LoadAppIcon();
            if (icon is not null)
            {
                Icon = icon;
            }
        }
        catch (Exception ex)
        {
            Log.Error("창 아이콘", ex);
        }

        try
        {
            _web.DefaultBackgroundColor = Color.White;
            _web.AllowExternalDrop = false;
        }
        catch (Exception ex)
        {
            Log.Error("WebView2 기본 설정", ex);
        }

        Controls.Add(_web);
        Controls.Add(_toast);
        _toast.Visible = false;
        _toast.BringToFront();

        _onlineTimer.Tick += OnOnlineTimerTick;

        RestoreWindowState();
    }

    private static Icon? LoadAppIcon()
    {
        string executable = Application.ExecutablePath;
        return !string.IsNullOrEmpty(executable) && File.Exists(executable)
            ? Icon.ExtractAssociatedIcon(executable)
            : null;
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        LayoutOverlay();

        if (_started)
        {
            return;
        }

        _started = true;
        Application.AddMessageFilter(this);
        await StartAsync();
    }

    // ───────────────────────── 시작과 연결 ─────────────────────────

    private async Task StartAsync()
    {
        try
        {
            _environment ??= await CoreWebView2Environment.CreateAsync(
                browserExecutableFolder: null,
                userDataFolder: AppPaths.WebViewUserData,
                options: new CoreWebView2EnvironmentOptions());
        }
        catch (WebView2RuntimeNotFoundException ex)
        {
            Log.Error("WebView2 런타임 없음", ex);
            ShowRuntimeMissing();
            return;
        }
        catch (Exception ex)
        {
            Log.Error("WebView2 환경 만들기", ex);
            ShowStartupFailure(ex);
            return;
        }

        try
        {
            await _web.EnsureCoreWebView2Async(_environment);
        }
        catch (Exception ex)
        {
            Log.Error("WebView2 시작", ex);
            ShowStartupFailure(ex);
            return;
        }

        CoreWebView2? core = _web.CoreWebView2;
        if (core is null)
        {
            ShowStartupFailure(new InvalidOperationException("WebView2 컨트롤을 만들지 못했습니다."));
            return;
        }

        _core = core;
        ConfigureCore(core);

        _downloads = new DownloadService(this, OnToast);
        core.DownloadStarting += OnDownloadStarting;
        core.NewWindowRequested += OnNewWindowRequested;
        core.NavigationStarting += OnNavigationStarting;
        core.NavigationCompleted += OnNavigationCompleted;
        core.ProcessFailed += OnProcessFailed;
        core.PermissionRequested += OnPermissionRequested;

        PrepareOfflinePage(core);
        NavigateOnline(userInitiated: false);
    }

    private static void ConfigureCore(CoreWebView2 core)
    {
        CoreWebView2Settings settings = core.Settings;
        settings.IsScriptEnabled = true;
        settings.IsWebMessageEnabled = true;
        settings.AreDefaultScriptDialogsEnabled = true;
        settings.AreDefaultContextMenusEnabled = true;
        settings.AreBrowserAcceleratorKeysEnabled = true;
        settings.IsZoomControlEnabled = true;
        settings.IsPinchZoomEnabled = true;
        settings.IsStatusBarEnabled = false;
        settings.IsSwipeNavigationEnabled = false;
        // 실패 화면은 WebView2 기본 오류 페이지 대신 앱이 직접 안내한다.
        settings.IsBuiltInErrorPageEnabled = false;
        // 비밀번호·주소 자동 저장은 쓰지 않는다 (입력값은 페이지의 localStorage에만 남긴다).
        settings.IsGeneralAutofillEnabled = false;
        settings.IsPasswordAutosaveEnabled = false;
        settings.AreDevToolsEnabled = false;
    }

    /// <summary>오프라인 페이지를 풀고 https://invoicemaker.local 로 열 수 있게 연결한다.</summary>
    private void PrepareOfflinePage(CoreWebView2 core)
    {
        try
        {
            OfflineAssets.EnsureExtracted();
            core.SetVirtualHostNameToFolderMapping(
                AppConfig.OfflineHostName,
                AppPaths.OfflineFolder,
                CoreWebView2HostResourceAccessKind.Allow);
            _offlineReady = true;
        }
        catch (Exception ex)
        {
            _offlineReady = false;
            Log.Error("오프라인 페이지 준비", ex);
        }
    }

    private void NavigateOnline(bool userInitiated)
    {
        if (_core is null)
        {
            return;
        }

        _offlineMode = false;
        _onlineAttemptInFlight = true;
        _onlineTimer.Stop();
        _onlineTimer.Start();

        if (userInitiated)
        {
            _toast.ShowMessage("인터넷에 다시 연결하는 중…", 4);
        }

        try
        {
            _core.Navigate(AppConfig.OnlineUrl);
        }
        catch (Exception ex)
        {
            Log.Error("온라인 접속", ex);
            _onlineAttemptInFlight = false;
            _onlineTimer.Stop();
            FallBackToOffline("접속을 시작하지 못했어요");
        }
    }

    private void FallBackToOffline(string reason)
    {
        if (_core is null)
        {
            return;
        }

        if (!_offlineReady)
        {
            _toast.ShowMessage(
                "인터넷에 연결되지 않고 오프라인 페이지도 준비되지 않았어요. (" + reason + ")",
                0,
                new ToastAction("다시 시도", () => NavigateOnline(true)),
                new ToastAction("닫기", HideToast));
            return;
        }

        _offlineMode = true;
        Log.Write("오프라인 모드로 전환: " + reason);

        try
        {
            _core.Navigate(AppConfig.OfflineUrl);
        }
        catch (Exception ex)
        {
            Log.Error("오프라인 전환", ex);
        }
    }

    private void ShowOfflineNotice()
    {
        _toast.ShowMessage(
            "인터넷에 연결되지 않아 오프라인 모드로 열었어요. 입력한 내용은 이 PC에만 저장돼요.",
            0,
            new ToastAction("다시 시도", () => NavigateOnline(true)),
            new ToastAction("닫기", HideToast));
    }

    private void OnOnlineTimerTick(object? sender, EventArgs e)
    {
        _onlineTimer.Stop();

        if (!_onlineAttemptInFlight || _offlineMode)
        {
            _onlineAttemptInFlight = false;
            return;
        }

        _onlineAttemptInFlight = false;
        FallBackToOffline("응답이 없어요");
    }

    // ───────────────────────── 탐색 결과 ─────────────────────────

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (string.IsNullOrEmpty(e.Uri) || e.IsRedirected)
        {
            return;
        }

        if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out Uri? target))
        {
            return;
        }

        // http(s)·앱 내부 주소는 그대로 두고, mailto:·tel: 처럼 외부 프로그램이 필요한 주소만 넘긴다.
        switch (target.Scheme.ToLowerInvariant())
        {
            case "http":
            case "https":
            case "about":
            case "data":
            case "blob":
            case "file":
            case "edge":
                return;
        }

        e.Cancel = true;
        Shell.OpenUrl(e.Uri);
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        _onlineTimer.Stop();

        bool wasOnlineAttempt = _onlineAttemptInFlight;
        _onlineAttemptInFlight = false;

        string source = _core?.Source ?? string.Empty;
        if (source.StartsWith("about:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (e.IsSuccess)
        {
            if (wasOnlineAttempt && !_offlineMode)
            {
                Log.Write("온라인 페이지 열림: " + source);
            }

            if (_offlineMode)
            {
                ShowOfflineNotice();
            }

            return;
        }

        if (e.WebErrorStatus == CoreWebView2WebErrorStatus.OperationCanceled)
        {
            // 앱이 다른 주소로 돌려서 취소된 경우 — 사용자에게 오류로 보여 주지 않는다.
            return;
        }

        string reason = DescribeError(e.WebErrorStatus);
        Log.Write($"페이지 열기 실패: {reason} ({e.WebErrorStatus}) / {source}");

        if (wasOnlineAttempt && !_offlineMode)
        {
            FallBackToOffline(reason);
            return;
        }

        _toast.ShowMessage(
            "페이지를 열지 못했어요. (" + reason + ")",
            0,
            new ToastAction("다시 시도", () => NavigateOnline(true)),
            new ToastAction("닫기", HideToast));
    }

    private static string DescribeError(CoreWebView2WebErrorStatus status)
    {
        return status switch
        {
            CoreWebView2WebErrorStatus.HostNameNotResolved => "주소를 찾을 수 없어요",
            CoreWebView2WebErrorStatus.CannotConnect => "서버에 연결할 수 없어요",
            CoreWebView2WebErrorStatus.Timeout => "응답이 없어요",
            CoreWebView2WebErrorStatus.Disconnected => "인터넷 연결이 끊겼어요",
            CoreWebView2WebErrorStatus.ServerUnreachable => "서버가 응답하지 않아요",
            CoreWebView2WebErrorStatus.OperationCanceled => "연결이 취소됐어요",
            _ => "인터넷에 연결되지 않았어요",
        };
    }

    // ───────────────────────── 다운로드 ─────────────────────────

    private void OnDownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        _downloads?.Handle(e);
    }

    // ───────────────────────── 팝업(로그인) ─────────────────────────

    private async void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        CoreWebView2Deferral? deferral = null;
        PopupForm? popup = null;

        try
        {
            deferral = e.GetDeferral();
            string uri = e.Uri ?? string.Empty;

            if (PopupPolicy.Classify(uri) == PopupTarget.SystemBrowser)
            {
                e.Handled = true;
                Shell.OpenUrl(uri);
                return;
            }

            if (_environment is null)
            {
                e.Handled = true;
                return;
            }

            popup = new PopupForm(_environment, this);
            popup.Show(this);
            CoreWebView2 popupCore = await popup.EnsureCoreAsync();

            e.NewWindow = popupCore;
            e.Handled = true;
        }
        catch (Exception ex)
        {
            Log.Error("로그인 창 열기", ex);
            e.Handled = true;

            if (popup is { IsDisposed: false })
            {
                popup.Close();
            }

            _toast.ShowMessage("새 창을 열지 못했어요. 기본 브라우저에서 이어갈게요.", 8);
            Shell.OpenUrl(e.Uri);
        }
        finally
        {
            deferral?.Complete();
        }
    }

    // ───────────────────────── 오류·중단 ─────────────────────────

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        Log.Write($"WebView2 프로세스 실패: {e.ProcessFailedKind} / {e.Reason}");

        if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited)
        {
            _toast.ShowMessage(
                "화면 엔진이 예기치 않게 종료됐어요. 앱을 다시 시작하면 이어서 쓸 수 있어요.",
                0,
                new ToastAction("앱 다시 시작", RestartApplication),
                new ToastAction("닫기", HideToast));
            return;
        }

        if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited)
        {
            _toast.ShowMessage(
                "화면이 잠시 멈췄어요. 새로 고침하면 이어서 쓸 수 있어요.",
                12,
                new ToastAction("새로 고침", Reload));
        }
    }

    private void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        // 계산서 발행기는 카메라·마이크·알림·위치를 쓰지 않는다.
        e.State = CoreWebView2PermissionState.Deny;
    }

    private void RestartApplication()
    {
        try
        {
            string executable = Application.ExecutablePath;
            if (!string.IsNullOrEmpty(executable) && File.Exists(executable))
            {
                Process.Start(new ProcessStartInfo(executable) { UseShellExecute = true });
            }
        }
        catch (Exception ex)
        {
            Log.Error("앱 다시 시작", ex);
        }

        Close();
    }

    // ───────────────────────── 키보드 ─────────────────────────

    /// <summary>F5를 누르면 지금 화면을 새로 고친다 (입력 중이던 값은 웹 페이지 규칙대로 초기화된다).</summary>
    public bool PreFilterMessage(ref Message message)
    {
        if (message.Msg != WmKeyDown || message.WParam.ToInt64() != VirtualKeyF5)
        {
            return false;
        }

        Reload();
        return true;
    }

    private void Reload()
    {
        _toast.HideToast();

        if (_core is null)
        {
            return;
        }

        if (_offlineMode)
        {
            try
            {
                _core.Navigate(AppConfig.OfflineUrl);
            }
            catch (Exception ex)
            {
                Log.Error("오프라인 새로 고침", ex);
            }

            return;
        }

        try
        {
            _core.Reload();
        }
        catch (Exception ex)
        {
            Log.Error("새로 고침", ex);
            NavigateOnline(true);
        }
    }

    // ───────────────────────── 알림·배치 ─────────────────────────

    private void OnToast(string message, int seconds, ToastAction[] actions)
    {
        if (IsDisposed)
        {
            return;
        }

        _toast.ShowMessage(message, seconds, actions);
        LayoutOverlay();
    }

    private void HideToast() => _toast.HideToast();

    private void ShowRuntimeMissing()
    {
        if (_runtimeMissingShown)
        {
            return;
        }

        _runtimeMissingShown = true;
        Log.Write("WebView2 런타임이 없어 안내 표시");
        _toast.ShowMessage(
            "Windows에 'Microsoft Edge WebView2' 구성 요소가 없어 화면을 열 수 없어요. 설치 후 '다시 시도'를 눌러 주세요. (Windows 11과 최신 Windows 10에는 보통 이미 들어 있어요)",
            0,
            new ToastAction("설치 페이지 열기", () => Shell.OpenUrl(AppConfig.WebView2DownloadUrl)),
            new ToastAction("다시 시도", RetryStart));
    }

    private void ShowStartupFailure(Exception exception)
    {
        _toast.ShowMessage(
            "화면을 준비하지 못했어요. " + exception.Message,
            0,
            new ToastAction("다시 시도", RetryStart),
            new ToastAction("기록 폴더 열기", () => Shell.OpenFolder(AppPaths.Root)));
    }

    private void RetryStart()
    {
        _runtimeMissingShown = false;
        _started = true;
        _ = StartAsync();
    }

    private void LayoutOverlay()
    {
        const int margin = 18;
        int width = Math.Max(320, ClientSize.Width - (margin * 2));
        int top = Math.Max(0, ClientSize.Height - _toast.Height - margin);

        _toast.Bounds = new Rectangle(margin, top, width, _toast.Height);
        _toast.BringToFront();
    }

    protected override void OnClientSizeChanged(EventArgs e)
    {
        base.OnClientSizeChanged(e);
        LayoutOverlay();
    }

    // ───────────────────────── 창 크기 기억 ─────────────────────────

    private void RestoreWindowState()
    {
        try
        {
            if (!File.Exists(AppPaths.WindowStateFile))
            {
                return;
            }

            string[] parts = File.ReadAllText(AppPaths.WindowStateFile).Trim().Split(',');
            if (parts.Length != 5)
            {
                return;
            }

            if (!int.TryParse(parts[0], out int x)
                || !int.TryParse(parts[1], out int y)
                || !int.TryParse(parts[2], out int width)
                || !int.TryParse(parts[3], out int height)
                || !int.TryParse(parts[4], out int maximized))
            {
                return;
            }

            if (width >= MinimumSize.Width && height >= MinimumSize.Height)
            {
                var target = new Rectangle(x, y, width, height);
                foreach (Screen screen in Screen.AllScreens)
                {
                    if (Rectangle.Intersect(screen.WorkingArea, target).Width >= 160)
                    {
                        Bounds = target;
                        break;
                    }
                }
            }

            if (maximized == 1)
            {
                WindowState = FormWindowState.Maximized;
            }
        }
        catch (Exception ex)
        {
            Log.Error("창 크기 복원", ex);
        }
    }

    private void SaveWindowState()
    {
        try
        {
            Rectangle bounds = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            string text = string.Join(
                ",",
                bounds.X,
                bounds.Y,
                bounds.Width,
                bounds.Height,
                WindowState == FormWindowState.Maximized ? 1 : 0);
            File.WriteAllText(AppPaths.WindowStateFile, text);
        }
        catch (Exception ex)
        {
            Log.Error("창 크기 저장", ex);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        SaveWindowState();
        _onlineTimer.Stop();
        Application.RemoveMessageFilter(this);
        base.OnFormClosing(e);
    }
}
