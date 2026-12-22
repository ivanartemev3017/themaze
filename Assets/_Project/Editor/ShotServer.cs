using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace MazeRunner.EditorTools
{
    /// <summary>
    /// Keeps one batch-mode editor alive between checks (starting Unity costs minutes on a small machine).
    /// Start: Unity -batchmode -projectPath . -mrserver
    /// Then write commands to Temp/mr_server_in.txt: optional "exec Class.Method" lines, then ShotDirector commands; "exit" stops it.
    /// Scripts are refreshed first. The outcome appears in Temp/mr_server_out.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class ShotServer
    {
        const string In = "Temp/mr_server_in.txt", Out = "Temp/mr_server_out.txt";
        const string Abort = "Temp/mr_server_abort";
        const string Stage = "mr.stage", Cmds = "mr.cmds";
        static double _next;

        static ShotServer()
        {
            if (System.Environment.GetCommandLineArgs().Contains("-mrserver")) EditorApplication.update += Tick;
        }

        static void Done(string result)
        {
            SessionState.SetString(Stage, "");
            File.WriteAllText(Out, result);
            Debug.Log("[MR] server: " + result);
        }

        static void Tick()
        {
            if (EditorApplication.timeSinceStartup < _next) return;
            _next = EditorApplication.timeSinceStartup + 0.3;
            if (File.Exists(Abort)) { File.Delete(Abort); EditorApplication.isPlaying = false; return; }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;

            switch (SessionState.GetString(Stage, ""))
            {
                case "":
                    if (!File.Exists(In)) return;
                    SessionState.SetString(Cmds, File.ReadAllText(In));
                    File.Delete(In);
                    if (File.Exists(Out)) File.Delete(Out);
                    SessionState.SetString(Stage, "run");
                    AssetDatabase.Refresh();
                    break;
                case "run":
                    if (EditorUtility.scriptCompilationFailed) { Done("COMPILE FAILED"); return; }
                    var lines = SessionState.GetString(Cmds, "").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
                    if (lines.Contains("exit")) { Done("exit"); EditorApplication.Exit(0); return; }
                    SessionState.SetString(Stage, "playing");
                    try
                    {
                        foreach (var l in lines.Where(l => l.StartsWith("exec ")))
                        {
                            var name = l.Substring(5); int dot = name.LastIndexOf('.');
                            typeof(ShotServer).Assembly.GetType("MazeRunner.EditorTools." + name.Substring(0, dot)).GetMethod(name.Substring(dot + 1)).Invoke(null, null);
                        }
                    }
                    catch (System.Exception e) { Done("EXEC FAILED " + (e.InnerException ?? e)); return; }
                    var shots = lines.Where(l => !l.StartsWith("exec ")).ToArray();
                    if (shots.Length == 0) { Done("ok"); return; }
                    File.WriteAllLines(Dev.ShotDirector.CommandFile, shots);
                    EditorSceneManager.OpenScene("Assets/_Project/Scenes/Main.unity");
                    EditorApplication.isPlaying = true;
                    break;
                case "playing":
                    Done("ok");
                    break;
            }
        }
    }
}
