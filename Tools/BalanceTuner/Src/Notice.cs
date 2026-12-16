using System;
using System.IO;

namespace BalanceTuner
{
    /// <summary>모든 출력(로그·표·보고서·콘솔)에 붙는 표기. 지금 결과는 파이프라인·재현성 시험이고 밸런스 판단 근거가 아니다.</summary>
    internal static class Notice
    {
        public const string Text = "파이프라인 시험 — 밸런스 결과 아님";

        /// <summary>옛 풀 행 입력(입력 파일 oldPool=true)에서 나온 출력에 붙는 표시.</summary>
        public const string OldPool = "시험용 옛 풀";

        public const string Detail =
            "[" + Text + "] 입력은 옛 풀 참고 검증 입력(채택 대상 아님, 게임 데이터 아님)이고 점수식·탈락 판정은 잠정이다. " +
            "여기 나오는 승률·점수·탈락은 밸런스 판단으로 쓰지 않는다. 본 순회는 새 풀 행이 나온 뒤.";

        /// <summary>대괄호 없는 표기 문자열: 옛 풀 입력이면 「… · 시험용 옛 풀」.</summary>
        public static string Banner(bool oldPool) => oldPool ? Text + " · " + OldPool : Text;
    }

    /// <summary>
    /// 툴은 출력을 Tools/BalanceTuner/output/ 아래에만 쓴다. 게임 데이터(Assets/3.Resources의 JSON)나 Assets 어디에도
    /// 결과를 쓰거나 복사·채택하는 경로·명령·옵션이 없다. --out도 이 폴더 안으로 제한한다.
    /// </summary>
    internal static class OutputGuard
    {
        public static string ToolOutputRoot(string projectRoot) =>
            Path.GetFullPath(Path.Combine(projectRoot, "Tools", "BalanceTuner", "output"));

        public static string Resolve(string projectRoot, string path)
        {
            string full = Path.GetFullPath(path);
            string root = ToolOutputRoot(projectRoot);
            string withSeparator = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
            if (!string.Equals(full, root, StringComparison.OrdinalIgnoreCase) &&
                !full.StartsWith(withSeparator, StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException($"출력 폴더는 Tools/BalanceTuner/output/ 안이어야 한다(게임 데이터·Assets에는 쓰지 않는다): '{path}'.");
            return full;
        }
    }
}
