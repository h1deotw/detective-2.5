using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Сборка Windows-версии игры из редактора: меню Build → Windows Build или вызов BuildWindows().
// Сцены берутся из EditorBuildSettings, результат кладётся в Builds/Windows/Detective.exe.
public static class BuildGame
{
    private const string OutputPath = "Builds/Windows/Detective.exe";

    [MenuItem("Build/Windows Build")]
    public static void BuildWindows()
    {
        string[] scenes = CollectEnabledScenes();
        if (scenes.Length == 0)
        {
            Debug.LogError("[BuildGame] В EditorBuildSettings нет включённых сцен — сборка отменена.");
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = OutputPath,
            target = BuildTarget.StandaloneWindows64,
            // LZ4HC даёт максимально плотное сжатие данных без потери визуала.
            options = BuildOptions.CompressWithLz4HC
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;
        if (summary.result == BuildResult.Succeeded)
        {
            Debug.Log("[BuildGame] Сборка завершена: " + OutputPath + ", размер " + (summary.totalSize / (1024 * 1024)) + " МБ");
        }
        else
        {
            Debug.LogError("[BuildGame] Сборка не удалась: " + summary.result + ", ошибок: " + summary.totalErrors);
        }
    }

    // Для билда нужны только отмеченные галочкой сцены в актуальном порядке.
    private static string[] CollectEnabledScenes()
    {
        EditorBuildSettingsScene[] all = EditorBuildSettings.scenes;
        int count = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].enabled) count++;
        }

        string[] result = new string[count];
        int index = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i].enabled) result[index++] = all[i].path;
        }

        return result;
    }
}
