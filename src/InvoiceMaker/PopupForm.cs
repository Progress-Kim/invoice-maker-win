using System;
using System.Drawing;
using System.Windows.Forms;
using InvoiceMaker.Infrastructure;
using InvoiceMaker.Logic;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace InvoiceMaker;

/// <summary>
/// Google·이메일 로그인처럼 페이지가 새 창을 열 때 쓰는 앱 안 팝업 창.
/// 페이지의 로그인 흐름(signInWithPopup)이 차단되지 않고 그대로 끝나도록 WebView2 창으로 띄운다.
/// </summary>
internal sealed class PopupForm : Form
{
    private readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    private readonly CoreWebView2Environment _environment;
    private readonly System.Windows.Forms.Timer _autoClose;
    private bool _configured;

    public PopupForm(CoreWebView2Environment environment, Form owner)
    {
        _environment = environment;

        Text = "로그인";
        AutoScaleMode = AutoScaleMode.Dpi;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(520, 700);
        MinimumSize = new Size(420, 480);
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;

        try
        {
            if (owner.Icon is not null)
            {
                Icon = owner.Icon;
            }
        }
        catch (Exception ex)
        {
            Log.Error("로그인 창 아이콘", ex);
        }

        Controls.Add(_web);

        _autoClose = new System.Windows.Forms.Timer { Interval = (int)TimeSpan.FromMinutes(10).TotalMilliseconds };
        _autoClose.Tick += (_, _) =>
        {
            _autoClose.Stop();
            CloseSafely();
        };
    }

    /// <summary>WebView2를 준비하고 CoreWebView2를 돌려준다. NewWindowRequested에서 e.NewWindow로 넘긴다.</summary>
    public async Task<CoreWebView2> EnsureCoreAsync()
    {
        if (_web.CoreWebView2 is null)
        {
            await _web.EnsureCoreWebView2Async(_environment);
        }

        CoreWebView2 core = _web.CoreWebView2
            ?? throw new InvalidOperationException("로그인 창의 WebView2를 만들지 못했습니다.");

        if (!_configured)
        {
            _configured = true;
            Configure(core);
            _autoClose.Start();
        }

        return core;
    }

    private void Configure(CoreWebView2 core)
    {
        CoreWebView2Settings settings = core.Settings;
        settings.AreDevToolsEnabled = false;
        settings.IsStatusBarEnabled = false;
        settings.AreDefaultContextMenusEnabled = true;
        settings.AreDefaultScriptDialogsEnabled = true;
        settings.IsBuiltInErrorPageEnabled = false;
        settings.IsZoomControlEnabled = true;
        settings.AreBrowserAcceleratorKeysEnabled = true;

        // 만약 Google이 "이 브라우저 또는 앱은 안전하지 않을 수 있습니다" 로 막으면,
        // 아래 한 줄의 주석을 풀어 Edge 표시를 지운 Chrome UA로 로그인 창만 띄울 수 있다.
        // settings.UserAgent = System.Text.RegularExpressions.Regex.Replace(settings.UserAgent, @"\s*Edg/[0-9.]+", string.Empty);

        core.WindowCloseRequested += (_, _) => CloseSafely();
        core.NewWindowRequested += OnNewWindowRequested;
        core.NavigationCompleted += OnNavigationCompleted;
        core.DocumentTitleChanged += OnDocumentTitleChanged;
        core.PermissionRequested += (_, args) => args.State = CoreWebView2PermissionState.Deny;
        core.ProcessFailed += (_, args) =>
        {
            Log.Write("로그인 창 프로세스 실패: " + args.ProcessFailedKind);
            CloseSafely();
        };
    }

    private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        // 로그인 창 안에서 창이 또 열리면 같은 창에서 이어간다 (팝업이 사라지지 않게).
        try
        {
            e.Handled = true;
            if (!string.IsNullOrWhiteSpace(e.Uri)
                && PopupPolicy.Classify(e.Uri) == PopupTarget.InAppWindow
                && _web.CoreWebView2 is not null)
            {
                _web.CoreWebView2.Navigate(e.Uri);
                return;
            }
        }
        catch (Exception ex)
        {
            Log.Error("로그인 창 안의 팝업", ex);
        }

        Shell.OpenUrl(e.Uri);
    }

    private void OnNavigationCompleted(object? sender, CoreWebView2NavigationCompletedEventArgs e)
    {
        CoreWebView2? core = _web.CoreWebView2;
        if (core is null)
        {
            return;
        }

        string source = core.Source ?? string.Empty;
        if (source.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || !e.IsSuccess)
        {
            return;
        }

        if (IsAppPage(source))
        {
            // 로그인 결과를 들고 앱 페이지로 돌아오면 창을 닫는다 (window.close()가 없을 때의 안전장치).
            var closer = new System.Windows.Forms.Timer { Interval = 400 };
            closer.Tick += (_, _) =>
            {
                closer.Stop();
                closer.Dispose();
                CloseSafely();
            };
            closer.Start();
        }
    }

    private void OnDocumentTitleChanged(object? sender, object e)
    {
        string title = _web.CoreWebView2?.DocumentTitle ?? string.Empty;
        if (string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        Text = title.Length > 70 ? title[..70] + "…" : title;
    }

    private static bool IsAppPage(string url)
    {
        return url.StartsWith(AppConfig.OnlineUrl, StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://progress-kim.github.io/invoice-maker-web", StringComparison.OrdinalIgnoreCase);
    }

    private void CloseSafely()
    {
        try
        {
            if (!IsDisposed)
            {
                Close();
            }
        }
        catch (Exception ex)
        {
            Log.Error("로그인 창 닫기", ex);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _autoClose.Stop();
        base.OnFormClosed(e);
    }
}
