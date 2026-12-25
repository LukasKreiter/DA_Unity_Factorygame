using UnityEditor;
using UnityEngine;

// editor-only inspector
[CustomEditor(typeof(NoiseSystem))]
public class NoiseSystemEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        NoiseSystem system = (NoiseSystem)target;

        GUILayout.Space(6);
        if (GUILayout.Button("Generate and Export Textures"))
        {
            system.ExportTexturesNow();
        }
    }
}
