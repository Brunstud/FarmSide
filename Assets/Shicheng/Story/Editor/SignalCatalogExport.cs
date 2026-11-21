using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>
    /// P0 wrap-up: FarmSide/Tools/Story/Export Signal Catalog. Scans every .story under Assets/Shicheng (tests excluded) and
    /// writes Assets/Shicheng/Docs/SignalCatalog.md: one table per suggested owner (Yunfan indoor / Zijian outdoor /
    /// Shicheng), with the signal, its parameter format, which .story / task / step waits for it and the outline beat;
    /// then the signals the story sends (to subscribe). The markdown is built by <see cref="SignalCatalogMarkdown"/>.
    /// </summary>
    public static class SignalCatalogExport
    {
        const string StoryRoot = "Assets/Shicheng";
        const string OutputPath = "Assets/Shicheng/Docs/SignalCatalog.md";

        [MenuItem("FarmSide/Tools/Story/Export Signal Catalog", false, 1020)]
        public static void Export()
        {
            var files = new List<KeyValuePair<string, string>>();
            foreach (var f in Directory.GetFiles(StoryRoot, "*.story", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
            {
                string path = f.Replace('\\', '/');
                if (path.StartsWith(StoryRoot + "/Story/Tests/", StringComparison.Ordinal)) continue;
                files.Add(new KeyValuePair<string, string>(Path.GetFileName(path), File.ReadAllText(path)));
            }
            var catalog = SignalCatalog.Scan(files);
            string md = SignalCatalogMarkdown.Build(catalog, DateTime.Now);
            File.WriteAllText(OutputPath, md.Replace("\n", "\r\n"), new UTF8Encoding(false));
            AssetDatabase.ImportAsset(OutputPath);
            int incoming = catalog.DistinctSignals(true).Count;
            Debug.Log($"[Story] Signal catalog: {incoming} incoming signal(s), {catalog.Uses.Count} use(s) in {catalog.Files.Count} file(s) -> {OutputPath}");
            EditorUtility.RevealInFinder(OutputPath);
        }
    }
}
