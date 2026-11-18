using System.IO;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace FarmSide.Story.EditorTools
{
    /// <summary>Imports *.story files as TextAsset so StoryRunner can reference them.</summary>
    [ScriptedImporter(1, "story")]
    public class StoryImporter : ScriptedImporter
    {
        public override void OnImportAsset(AssetImportContext ctx)
        {
            var text = new TextAsset(File.ReadAllText(ctx.assetPath));
            ctx.AddObjectToAsset("text", text);
            ctx.SetMainObject(text);
        }
    }
}
