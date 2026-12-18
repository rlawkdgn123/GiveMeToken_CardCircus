using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace Game.Editor
{
    // Windows 64 빌드. 메뉴: Tools/Build/Windows 64.
    // 명령줄: Unity -batchmode -quit -projectPath <프로젝트> -executeMethod Game.Editor.WindowsBuild.BuildFromCommandLine
    // 출력: Builds/Windows/<yyyyMMdd-HHmm-해시7[-dirty]>/CardiceCircus.exe (같은 폴더가 있으면 실패).
    public static class WindowsBuild
    {
        private const string ExeName = "CardiceCircus.exe";
        private const string AddressableSettingsPath = "Assets/AddressableAssetsData/AddressableAssetSettings.asset";
        private const string BuildWithPlayerProperty = "m_BuildAddressablesWithPlayerBuild";
        private const int BuildWithPlayer = 1;

        [MenuItem("Tools/Build/Windows 64")]
        public static void BuildFromMenu()
        {
            Build(out _);
        }

        public static void BuildFromCommandLine()
        {
            bool ok;
            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64
                    && !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64))
                {
                    Debug.LogError("WindowsBuild 실패: 활성 빌드 대상을 Windows 64로 바꾸지 못했다.");
                    EditorApplication.Exit(1);
                    return;
                }
                ok = Build(out _);
            }
            catch (Exception exception)
            {
                Debug.LogError($"WindowsBuild 실패: {exception}");
                ok = false;
            }
            EditorApplication.Exit(ok ? 0 : 1);
        }

        // 성공 여부를 돌려준다. 빌드까지 못 가고 실패하면 report는 null.
        private static bool Build(out BuildReport report)
        {
            report = null;
            var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
            if (scenes.Length == 0)
                return Fail("빌드 목록에 켜진 씬이 없다.");

            if (!EnsureAddressablesBuildWithPlayer(out string settingsError))
                return Fail(settingsError);

            string project = Path.GetDirectoryName(Application.dataPath);
            string versionName = $"{DateTime.Now:yyyyMMdd-HHmm}-{GitShortHash(project)}{(HasUncommittedBuildChanges(project) ? "-dirty" : "")}";
            string outputDirectory = Path.Combine(project, "Builds", "Windows", versionName);
            if (Directory.Exists(outputDirectory))
                return Fail($"출력 폴더가 이미 있다: {outputDirectory}");
            Directory.CreateDirectory(outputDirectory);
            string exePath = Path.Combine(outputDirectory, ExeName);

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None,
            };
            report = BuildPipeline.BuildPlayer(options);
            var summary = report.summary;
            if (summary.result != BuildResult.Succeeded || summary.totalErrors > 0)
                return Fail($"빌드 결과 {summary.result}, 오류 {summary.totalErrors}개.");

            string aa = Path.Combine(outputDirectory, Path.GetFileNameWithoutExtension(ExeName) + "_Data", "StreamingAssets", "aa");
            bool hasCatalog = Directory.Exists(aa)
                && Directory.GetFiles(aa).Any(file => Path.GetFileName(file).StartsWith("catalog", StringComparison.Ordinal));
            if (!hasCatalog || !File.Exists(Path.Combine(aa, "settings.json")))
                return Fail($"Addressables 콘텐츠 없음: {aa}");

            Debug.Log($"WindowsBuild OK {exePath} {new FileInfo(exePath).Length}");
            return true;
        }

        // Addressables 패키지 참조 없이 설정 자산의 「플레이어 빌드와 함께 빌드」 값만 켠다.
        private static bool EnsureAddressablesBuildWithPlayer(out string error)
        {
            error = null;
            var settings = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AddressableSettingsPath);
            if (settings == null)
            {
                error = $"Addressables 설정 자산이 없다: {AddressableSettingsPath}";
                return false;
            }
            var serialized = new SerializedObject(settings);
            var property = serialized.FindProperty(BuildWithPlayerProperty);
            if (property == null)
            {
                error = $"Addressables 설정에 {BuildWithPlayerProperty} 속성이 없다.";
                return false;
            }
            if (property.intValue != BuildWithPlayer)
            {
                property.intValue = BuildWithPlayer;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(settings);
                AssetDatabase.SaveAssets();
                Debug.Log("Addressables: BuildWithPlayer 로 설정");
            }
            return true;
        }

        private static string GitShortHash(string project)
        {
            string hash = RunGit(project, "rev-parse --short=7 HEAD", out int exitCode)?.Trim();
            return exitCode == 0 && !string.IsNullOrEmpty(hash) ? hash : "nogit";
        }

        // 빌드에 들어가는 경로(Assets·ProjectSettings·Packages)만 본다. 문서 변경은 무시.
        private static bool HasUncommittedBuildChanges(string project)
        {
            string status = RunGit(project, "status --porcelain -- Assets ProjectSettings Packages", out int exitCode);
            return exitCode == 0 && !string.IsNullOrWhiteSpace(status);
        }

        private static string RunGit(string workingDirectory, string arguments, out int exitCode)
        {
            exitCode = -1;
            try
            {
                var start = new ProcessStartInfo("git", arguments)
                {
                    WorkingDirectory = workingDirectory,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                };
                using (var process = Process.Start(start))
                {
                    string output = process.StandardOutput.ReadToEnd();
                    process.StandardError.ReadToEnd();
                    process.WaitForExit();
                    exitCode = process.ExitCode;
                    return output;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static bool Fail(string message)
        {
            Debug.LogError($"WindowsBuild 실패: {message}");
            return false;
        }
    }
}
