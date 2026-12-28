using UnityEditor;
using UnityEditor.SceneManagement;

// Keep the review level's menu entry stable while rebuilding from its matched original course.
public static class RRFirstShaftBuilder
{
    [MenuItem("Renegade Racing/Crystal Mine/Open The First Shaft")]
    public static void Open()
    {
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene("Assets/RR/Scenes/Custom/Level25_TheFirstShaft.unity");
    }

    [MenuItem("Renegade Racing/Crystal Mine/Build The First Shaft")]
    public static void Build() => RRFirstShaftOriginalCourse.Build();
}
