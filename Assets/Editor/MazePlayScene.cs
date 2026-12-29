using UnityEditor;
using UnityEditor.SceneManagement;

[InitializeOnLoad]
internal static class MazePlayScene
{
    static MazePlayScene()
    {
        EditorSceneManager.playModeStartScene =
            AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/MazeRunner.unity");
    }
}
