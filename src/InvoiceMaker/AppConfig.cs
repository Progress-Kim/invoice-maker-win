namespace InvoiceMaker;

/// <summary>앱이 쓰는 고정 값들. 주소나 이름을 바꿀 때는 이 파일만 고치면 된다.</summary>
internal static class AppConfig
{
    /// <summary>창 제목. 페이지 제목이 아니라 이 값을 계속 쓴다.</summary>
    public const string AppTitle = "계산서 발행기 · Invoice Maker";

    /// <summary>온라인일 때 여는 주소.</summary>
    public const string OnlineUrl = "https://progress-kim.github.io/invoice-maker-web/";

    /// <summary>오프라인 폴백 페이지를 여는 가상 호스트 (실제 인터넷 주소가 아니다).</summary>
    public const string OfflineHostName = "invoicemaker.local";

    public const string OfflineUrl = "https://invoicemaker.local/index.html";

    /// <summary>첫 화면이 이 시간 안에 열리지 않으면 오프라인 페이지로 넘어간다.</summary>
    public const int OnlineTimeoutSeconds = 18;

    public const string WebView2DownloadUrl = "https://developer.microsoft.com/microsoft-edge/webview2/";

    public const string RepositoryUrl = "https://github.com/Progress-Kim/invoice-maker-win";

    public const string ProjectPageUrl = "https://progress-kim.github.io/invoice-maker-web/";
}
