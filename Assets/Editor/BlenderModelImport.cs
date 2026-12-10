using UnityEditor;

/// <summary>
/// Models exported from Blender into Assets/Art/Models arrive Z-up. On first import,
/// bake the axis conversion so they sit in Unity with rotation (0,0,0) and scale 1.
/// </summary>
public class BlenderModelImport : AssetPostprocessor
{
    const string ModelsFolder = "Assets/Art/Models/";

    void OnPreprocessModel()
    {
        if (!assetPath.StartsWith(ModelsFolder) || !assetImporter.importSettingsMissing)
            return;

        var importer = (ModelImporter)assetImporter;
        importer.bakeAxisConversion = true;
    }
}
