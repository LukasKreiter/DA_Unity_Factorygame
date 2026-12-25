using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Generate Tiles inspector button
[UnityEditor.CustomEditor(typeof(TiledWorldGenerator))]
public class TiledWorldGeneratorEditor : UnityEditor.Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        TiledWorldGenerator generator = (TiledWorldGenerator)target;

        GUILayout.Space(6);
        if (GUILayout.Button("Generate Tiles"))
        {
            generator.Regenerate();

            if (!Application.isPlaying)
            {
                UnityEditor.EditorUtility.SetDirty(generator);
                UnityEditor.SceneManagement.EditorSceneManager
                    .MarkSceneDirty(generator.gameObject.scene);
            }
        }
    }
}
