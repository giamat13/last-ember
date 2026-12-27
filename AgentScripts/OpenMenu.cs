using UnityEditor;
using UnityEditor.SceneManagement;

public static class OpenMenu
{
    public static string Scene()
    {
        if (EditorApplication.isPlaying) { EditorApplication.isPlaying = false; return "stopping"; }
        EditorSceneManager.OpenScene("Assets/_Game/Scenes/MainMenu.unity");
        EditorApplication.EnterPlaymode();
        return "playing";
    }
}
