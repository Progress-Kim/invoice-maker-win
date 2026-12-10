using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using InvoiceMaker.Infrastructure;
using InvoiceMaker.Logic;

namespace InvoiceMaker;

/// <summary>
/// 창을 띄우지 않고 확인할 수 있는 것들을 점검한다.
/// 실행: InvoiceMaker.exe --self-check  (결과는 실행 폴더의 self-check.txt, 실패하면 종료 코드 1)
/// </summary>
internal static class SelfCheck
{
    public static bool IsRequested(string[] args)
    {
        foreach (string arg in args)
        {
            if (string.Equals(arg, "--self-check", StringComparison.OrdinalIgnoreCase)
                || string.Equals(arg, "/self-check", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    public static int Run()
    {
        var lines = new List<string>();
        int failures = 0;

        void Check(string name, Func<bool> test)
        {
            try
            {
                bool ok = test();
                lines.Add((ok ? "PASS  " : "FAIL  ") + name);
                if (!ok)
                {
                    failures++;
                }
            }
            catch (Exception ex)
            {
                lines.Add("FAIL  " + name + " — " + ex.GetType().Name + ": " + ex.Message);
                failures++;
            }
        }

        // 1) exe 안의 오프라인 페이지
        Check("오프라인 페이지가 exe 안에 들어 있다 (100KB 이상)", () =>
        {
            byte[] content = OfflineAssets.ReadResource();
            return content.Length > 100_000;
        });

        Check("오프라인 페이지가 계산서 발행기 페이지다 (<title>)", () =>
        {
            string html = Encoding.UTF8.GetString(OfflineAssets.ReadResource());
            return html.Contains("<title>", StringComparison.Ordinal)
                && html.Contains("계산서", StringComparison.Ordinal)
                && html.Contains("invoice-maker-web", StringComparison.Ordinal);
        });

        Check("오프라인 페이지를 %LOCALAPPDATA%에 풀 수 있다", () =>
        {
            string path = OfflineAssets.EnsureExtracted();
            return File.Exists(path) && new FileInfo(path).Length > 100_000;
        });

        // 2) 파일 이름 정리
        Check("파일 이름: 경로가 섞여 오면 이름만 남긴다", () =>
            Naming.SafeFileName(@"C:\Users\me\Downloads\계산서_2026-001.png") == "계산서_2026-001.png");

        Check("파일 이름: 금지 문자는 _ 로 바꾼다", () =>
            Naming.SafeFileName("계산서:1<2>.png") == "계산서_1_2_.png");

        Check("파일 이름: 빈 이름이면 기본 이름.png", () =>
            Naming.SafeFileName("") == "계산서.png");

        Check("파일 이름: 확장자가 없으면 .png 를 붙인다", () =>
            Naming.SafeFileName("download") == "download.png");

        Check("파일 이름: 끝의 점·공백은 지운다", () =>
            Naming.SafeFileName("계산서. ") == "계산서.png");

        Check("파일 이름: 예약어(CON)는 앞에 _ 를 붙인다", () =>
            Naming.SafeFileName("CON.png") == "_CON.png");

        // 3) 같은 이름 피하기
        Check("저장 경로: 겹치면 (2) 를 붙인다", () =>
        {
            var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"D:\Downloads\계산서.png" };
            string path = Naming.UniquePath(@"D:\Downloads", "계산서.png", taken.Contains);
            return path == @"D:\Downloads\계산서 (2).png";
        });

        Check("저장 경로: 겹치지 않으면 그대로", () =>
        {
            string path = Naming.UniquePath(@"D:\Downloads", "계산서.png", _ => false);
            return path == @"D:\Downloads\계산서.png";
        });

        // 4) 팝업을 어디로 보낼지
        Check("팝업: Google 로그인은 앱 안 창", () =>
            PopupPolicy.Classify("https://accounts.google.com/o/oauth2/auth?client_id=x") == PopupTarget.InAppWindow);

        Check("팝업: Firebase 인증 도메인은 앱 안 창", () =>
            PopupPolicy.Classify("https://invoice-maker-web-8af43.firebaseapp.com/__/auth/handler") == PopupTarget.InAppWindow);

        Check("팝업: 빈 주소(about:blank)는 앱 안 창", () =>
            PopupPolicy.Classify("about:blank") == PopupTarget.InAppWindow);

        Check("팝업: 바깥 사이트는 기본 브라우저", () =>
            PopupPolicy.Classify("https://buymeacoffee.com/SB74") == PopupTarget.SystemBrowser);

        Check("팝업: 비슷하게 생긴 다른 도메인은 기본 브라우저", () =>
            PopupPolicy.Classify("https://google.com.evil.example/login") == PopupTarget.SystemBrowser);

        Check("팝업: mailto 는 기본 프로그램", () =>
            PopupPolicy.Classify("mailto:help@example.com") == PopupTarget.SystemBrowser);

        // 5) 저장 폴더
        Check("다운로드 폴더를 찾을 수 있다", () =>
        {
            string folder = KnownFolders.Downloads();
            return Directory.Exists(folder);
        });

        Check("앱 데이터 폴더를 만들 수 있다", () =>
            Directory.Exists(AppPaths.Root) && Directory.Exists(AppPaths.WebViewUserData));

        int total = lines.Count;
        lines.Add(string.Empty);
        lines.Add($"{total - failures}/{total} 통과");

        string report = string.Join(Environment.NewLine, lines);
        try
        {
            File.WriteAllText(
                Path.Combine(Environment.CurrentDirectory, "self-check.txt"),
                report + Environment.NewLine,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        }
        catch
        {
            // 보고서를 못 써도 종료 코드로 결과를 알린다.
        }

        return failures == 0 ? 0 : 1;
    }
}
