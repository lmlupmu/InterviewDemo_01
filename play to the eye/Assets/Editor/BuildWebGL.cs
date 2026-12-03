using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// WebGL 命令行构建入口。
/// 用法：
///   Unity.exe -batchmode -quit -projectPath "&lt;项目路径&gt;" -buildTarget WebGL
///             -executeMethod BuildWebGL.Build -logFile "&lt;日志路径&gt;"
/// 输出目录可用环境变量 WEBGL_OUTPUT 指定，默认 &lt;项目&gt;/Builds/WebGL。
/// </summary>
public static class BuildWebGL
{
    public static void Build()
    {
        string output = Environment.GetEnvironmentVariable("WEBGL_OUTPUT");
        if (string.IsNullOrEmpty(output))
            output = Path.GetFullPath(Path.Combine(Application.dataPath, "../Builds/WebGL"));

        string[] scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        if (scenes.Length == 0)
        {
            Debug.LogError("[BuildWebGL] Build Settings 里没有启用的场景，已中止");
            EditorApplication.Exit(1);
            return;
        }

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = BuildTarget.WebGL,
            options = BuildOptions.None
        };

        Debug.Log($"[BuildWebGL] 开始构建 WebGL → {output}，场景数={scenes.Length}");
        BuildReport report = BuildPipeline.BuildPlayer(options);
        BuildSummary summary = report.summary;

        Debug.Log($"[BuildWebGL] 结果={summary.result} " +
                  $"大小={summary.totalSize / (1024f * 1024f):F2}MB " +
                  $"用时={summary.totalTime} 输出={output}");

        EditorApplication.Exit(summary.result == BuildResult.Succeeded ? 0 : 1);
    }
}
