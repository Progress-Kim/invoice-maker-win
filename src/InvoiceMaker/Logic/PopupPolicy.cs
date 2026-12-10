using System;

namespace InvoiceMaker.Logic;

public enum PopupTarget
{
    /// <summary>앱 안의 새 창(WebView2)으로 띄운다. 로그인 팝업이 여기에 해당한다.</summary>
    InAppWindow,

    /// <summary>Windows 기본 브라우저로 넘긴다. 바깥 사이트 링크가 여기에 해당한다.</summary>
    SystemBrowser,
}

/// <summary>
/// 페이지가 window.open()/target=_blank 로 여는 창을 어디로 보낼지 정한다.
/// 로그인(Google·Firebase)은 앱 안 팝업에서 끝나야 로그인 상태가 앱에 남고,
/// 바깥 링크는 기본 브라우저에서 열려야 사용자가 쓰던 브라우저로 이어진다.
/// </summary>
public static class PopupPolicy
{
    /// <summary>이 도메인(과 하위 도메인)은 앱 안 팝업 창에서 연다.</summary>
    public static readonly string[] InAppPopupHosts =
    {
        "google.com",            // accounts.google.com 로그인
        "googleapis.com",        // apis.google.com (gapi)
        "gstatic.com",           // reCAPTCHA 등
        "googleusercontent.com", // 프로필 사진
        "firebaseapp.com",       // invoice-maker-web-8af43.firebaseapp.com (__/auth/handler)
        "web.app",
        "firebase.com",
        "progress-kim.github.io",
        "invoicemaker.local",    // 오프라인 폴백 페이지의 가상 호스트
    };

    public static PopupTarget Classify(string? uri) => Classify(uri, InAppPopupHosts);

    public static PopupTarget Classify(string? uri, string[] inAppHosts)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            // window.open() 처럼 주소 없이 열리는 창은 앱 안에서 띄운다.
            return PopupTarget.InAppWindow;
        }

        string value = uri.Trim();

        if (value.Equals("about:blank", StringComparison.OrdinalIgnoreCase))
        {
            return PopupTarget.InAppWindow;
        }

        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? parsed))
        {
            // data:, blob: 처럼 스킴만 있는 주소는 앱 안에서 처리한다.
            return value.StartsWith("data:", StringComparison.OrdinalIgnoreCase)
                || value.StartsWith("blob:", StringComparison.OrdinalIgnoreCase)
                ? PopupTarget.InAppWindow
                : PopupTarget.SystemBrowser;
        }

        if (parsed.Scheme != Uri.UriSchemeHttps && parsed.Scheme != Uri.UriSchemeHttp)
        {
            // mailto:, tel: 등은 Windows 기본 프로그램으로 넘긴다.
            return PopupTarget.SystemBrowser;
        }

        string host = parsed.Host;
        foreach (string suffix in inAppHosts)
        {
            if (HostMatches(host, suffix))
            {
                return PopupTarget.InAppWindow;
            }
        }

        return PopupTarget.SystemBrowser;
    }

    internal static bool HostMatches(string host, string suffix)
    {
        if (string.IsNullOrEmpty(host) || string.IsNullOrEmpty(suffix))
        {
            return false;
        }

        return host.Equals(suffix, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith("." + suffix, StringComparison.OrdinalIgnoreCase);
    }
}
