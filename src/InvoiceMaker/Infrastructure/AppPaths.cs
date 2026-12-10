using System;
using System.IO;

namespace InvoiceMaker.Infrastructure;

/// <summary>앱이 쓰는 폴더와 파일 위치. 모두 %LOCALAPPDATA%\InvoiceMaker 아래에 둔다.</summary>
public static class AppPaths
{
    public const string FolderName = "InvoiceMaker";

    public static string Root => EnsureDirectory(Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        FolderName));

    /// <summary>WebView2 프로필(로그인 쿠키·localStorage)이 남는 폴더. 지우면 로그인과 입력값이 초기화된다.</summary>
    public static string WebViewUserData => EnsureDirectory(Path.Combine(Root, "WebView2"));

    /// <summary>오프라인 폴백 페이지를 풀어 두는 폴더.</summary>
    public static string OfflineFolder => EnsureDirectory(Path.Combine(Root, "offline"));

    public static string OfflineIndexFile => Path.Combine(OfflineFolder, "index.html");

    public static string WindowStateFile => Path.Combine(Root, "window.txt");

    public static string LogFile => Path.Combine(Root, "app.log");

    public static string EnsureDirectory(string path)
    {
        Directory.CreateDirectory(path);
        return path;
    }
}
