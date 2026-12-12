using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using InvoiceMaker.Logic;

namespace InvoiceMaker.Tests;

/// <summary>
/// 앱의 순수 로직(파일 이름 정리·중복 회피·팝업 분류)을 확인한다.
/// 실행: dotnet run --project tests/LogicTests/LogicTests.csproj
/// </summary>
internal static class Program
{
    private static int _passed;
    private static readonly List<string> Failures = new();

    private static int Main()
    {
        // Windows 콘솔 코드페이지(cp1252/cp949)에서도 한글 결과가 깨지지 않게 한다.
        try
        {
            Console.OutputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
        }
        catch (IOException)
        {
            // 출력이 리다이렉트된 환경에서는 바꿀 수 없다. 그대로 진행한다.
        }

        // ── 파일 이름 정리 ──
        AreEqual("경로가 섞여 오면 파일 이름만 남긴다",
            "계산서_2026-001.png",
            Naming.SafeFileName(@"C:\Users\me\Downloads\계산서_2026-001.png"));

        AreEqual("앞뒤 공백을 지운다",
            "계산서.png",
            Naming.SafeFileName("  계산서.png  "));

        AreEqual("금지 문자는 _ 로 바꾼다",
            "계산서_1_2_.png",
            Naming.SafeFileName("계산서:1<2>.png"));

        AreEqual("물음표·별표도 _ 로 바꾼다",
            "a_b_c.png",
            Naming.SafeFileName("a?b*c.png"));

        AreEqual("빈 이름은 기본 이름.png",
            "계산서.png",
            Naming.SafeFileName(""));

        AreEqual("null 도 기본 이름.png",
            "계산서.png",
            Naming.SafeFileName(null));

        AreEqual("공백만 있으면 기본 이름.png",
            "계산서.png",
            Naming.SafeFileName("   "));

        AreEqual("확장자가 없으면 .png 를 붙인다",
            "download.png",
            Naming.SafeFileName("download"));

        AreEqual("끝의 점·공백을 지운다",
            "계산서.png",
            Naming.SafeFileName("계산서. "));

        AreEqual("예약어 CON 은 앞에 _ 를 붙인다",
            "_CON.png",
            Naming.SafeFileName("CON.png"));

        AreEqual("예약어는 대소문자 구분 없이 처리한다",
            "_nul.png",
            Naming.SafeFileName("nul.png"));

        AreEqual("너무 긴 이름은 줄인다",
            true,
            Naming.SafeFileName(new string('가', 400) + ".png").Length <= 105);

        AreEqual("이상한 확장자는 .png 로 바꾼다",
            "계산서.png",
            Naming.SafeFileName("계산서.thisisaverylongextension"));

        AreEqual("정상 이름은 그대로 둔다",
            "invoice-2026-12-10.png",
            Naming.SafeFileName("invoice-2026-12-10.png"));

        AreEqual("유니코드 이름을 유지한다",
            "거래명세서(주)식당.png",
            Naming.SafeFileName("거래명세서(주)식당.png"));

        // ── 같은 이름 피하기 ──
        AreEqual("겹치지 않으면 그대로",
            @"D:\Downloads\계산서.png",
            Naming.UniquePath(@"D:\Downloads", "계산서.png", _ => false));

        AreEqual("한 번 겹치면 (2)",
            @"D:\Downloads\계산서 (2).png",
            Naming.UniquePath(@"D:\Downloads", "계산서.png", p => p == @"D:\Downloads\계산서.png"));

        AreEqual("두 번 겹치면 (3)",
            @"D:\Downloads\계산서 (3).png",
            Naming.UniquePath(
                @"D:\Downloads",
                "계산서.png",
                p => p == @"D:\Downloads\계산서.png" || p == @"D:\Downloads\계산서 (2).png"));

        AreEqual("이름을 정리한 뒤 겹침을 본다",
            @"D:\Downloads\계산서_1 (2).png",
            Naming.UniquePath(@"D:\Downloads", "계산서:1.png", p => p == @"D:\Downloads\계산서_1.png"));

        AreEqual("겹침 판정은 파일 이름만 본다",
            true,
            Naming.UniquePath(@"C:\Users\me\Downloads", "a.png", _ => true)
                .StartsWith(@"C:\Users\me\Downloads\a", StringComparison.Ordinal));

        // ── 팝업 분류 ──
        AreEqual("Google 로그인은 앱 안 창",
            PopupTarget.InAppWindow,
            PopupPolicy.Classify("https://accounts.google.com/o/oauth2/v2/auth?client_id=1"));

        AreEqual("Firebase 인증 도메인은 앱 안 창",
            PopupTarget.InAppWindow,
            PopupPolicy.Classify("https://invoice-maker-web-8af43.firebaseapp.com/__/auth/handler?apiKey=x"));

        AreEqual("gstatic(reCAPTCHA)은 앱 안 창",
            PopupTarget.InAppWindow,
            PopupPolicy.Classify("https://www.gstatic.com/recaptcha/releases/x/recaptcha__ko.js"));

        AreEqual("앱 자신의 도메인은 앱 안 창",
            PopupTarget.InAppWindow,
            PopupPolicy.Classify("https://progress-kim.github.io/invoice-maker-web/"));

        AreEqual("빈 주소(about:blank)는 앱 안 창",
            PopupTarget.InAppWindow,
            PopupPolicy.Classify("about:blank"));

        AreEqual("주소가 null 이면 앱 안 창",
            PopupTarget.InAppWindow,
            PopupPolicy.Classify(null));

        AreEqual("바깥 사이트는 기본 브라우저",
            PopupTarget.SystemBrowser,
            PopupPolicy.Classify("https://buymeacoffee.com/SB74"));

        AreEqual("ko-fi 도 기본 브라우저",
            PopupTarget.SystemBrowser,
            PopupPolicy.Classify("https://ko-fi.com/sb74"));

        AreEqual("비슷하게 생긴 다른 도메인은 기본 브라우저",
            PopupTarget.SystemBrowser,
            PopupPolicy.Classify("https://google.com.evil.example/login"));

        AreEqual("접미사만 같은 도메인은 기본 브라우저",
            PopupTarget.SystemBrowser,
            PopupPolicy.Classify("https://notgoogle.com/login"));

        AreEqual("mailto 는 기본 프로그램",
            PopupTarget.SystemBrowser,
            PopupPolicy.Classify("mailto:help@example.com"));

        AreEqual("tel 은 기본 프로그램",
            PopupTarget.SystemBrowser,
            PopupPolicy.Classify("tel:+821012345678"));

        AreEqual("대소문자가 섞여도 호스트를 알아본다",
            PopupTarget.InAppWindow,
            PopupPolicy.Classify("https://Accounts.Google.COM/o/oauth2/auth"));

        AreEqual("http 도 알아본다",
            PopupTarget.InAppWindow,
            PopupPolicy.Classify("http://accounts.google.com/o/oauth2/auth"));

        AreEqual("목록을 직접 넘길 수 있다",
            PopupTarget.SystemBrowser,
            PopupPolicy.Classify("https://accounts.google.com/", new[] { "example.com" }));

        int total = _passed + Failures.Count;
        Console.WriteLine();
        Console.WriteLine($"{_passed}/{total} 통과");

        if (Failures.Count > 0)
        {
            Console.WriteLine();
            foreach (string failure in Failures)
            {
                Console.WriteLine("FAIL  " + failure);
            }

            return 1;
        }

        return 0;
    }

    private static void AreEqual(string name, string expected, string actual)
    {
        Report(name, expected == actual, $"기대: {expected} / 실제: {actual}");
    }

    private static void AreEqual(string name, bool expected, bool actual)
    {
        Report(name, expected == actual, $"기대: {expected} / 실제: {actual}");
    }

    private static void AreEqual(string name, int expected, int actual)
    {
        Report(name, expected == actual, $"기대: {expected} / 실제: {actual}");
    }

    private static void AreEqual(string name, PopupTarget expected, PopupTarget actual)
    {
        Report(name, expected == actual, $"기대: {expected} / 실제: {actual}");
    }

    private static void Report(string name, bool passed, string detail)
    {
        if (passed)
        {
            _passed++;
            Console.WriteLine("PASS  " + name);
            return;
        }

        Failures.Add(name + " — " + detail);
        Console.WriteLine("FAIL  " + name + " — " + detail);
    }
}
