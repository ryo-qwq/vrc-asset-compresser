// Minimal Unity 2022.3.22f1 API stubs used strictly inside Tests~ to verify C# 9.0 compilation
// of Editor/UnityIntegration/*.cs and Editor/UI/*.cs outside Unity Editor.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    public class Object
    {
        public string name { get; set; }
        public int GetInstanceID() { return GetHashCode(); }
        public static void DestroyImmediate(Object obj) { }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; }
        public Transform transform { get; }
    }

    public class Transform : Component
    {
        public int childCount { get { return 0; } }
        public Transform GetChild(int index) { return null; }
    }

    public class GameObject : Object
    {
        public Transform transform { get; }
        public T[] GetComponents<T>() where T : class { return Array.Empty<T>(); }
    }

    public class Material : Object { }

    public struct Color32
    {
        public byte r;
        public byte g;
        public byte b;
        public byte a;

        public Color32(byte r, byte g, byte b, byte a)
        {
            this.r = r;
            this.g = g;
            this.b = b;
            this.a = a;
        }
    }

    public enum TextureFormat
    {
        RGB24 = 3,
        RGBA32 = 4
    }

    public class Texture2D : Object
    {
        public int width { get; }
        public int height { get; }

        public Texture2D(int width, int height, TextureFormat textureFormat, bool mipChain)
        {
            this.width = width;
            this.height = height;
        }

        public Color32[] GetPixels32() { return Array.Empty<Color32>(); }
        public void SetPixels32(Color32[] colors) { }
        public void Apply(bool updateMipmaps, bool makeNoLongerReadable) { }
    }

    public static class ImageConversion
    {
        public static bool LoadImage(Texture2D tex, byte[] data, bool markNonReadable) { return false; }
        public static byte[] EncodeToPNG(Texture2D tex) { return Array.Empty<byte>(); }
        public static byte[] EncodeToJPG(Texture2D tex, int quality) { return Array.Empty<byte>(); }
    }

    public static class RenderSettings
    {
        public static Material skybox { get; set; }
    }

    public struct Vector2
    {
        public float x;
        public float y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Rect
    {
        public float x;
        public float y;
        public float width;
        public float height;
        public Rect(float x, float y, float width, float height)
        {
            this.x = x;
            this.y = y;
            this.width = width;
            this.height = height;
        }
    }

    public static class Mathf
    {
        public static float Clamp01(float value)
        {
            return value < 0f ? 0f : (value > 1f ? 1f : value);
        }
    }

    public class GUIContent
    {
        public GUIContent(string text) { }
        public GUIContent(string text, string tooltip) { }
    }

    public class GUIStyle { }

    public class GUILayoutOption { }

    public static class GUILayout
    {
        public static GUILayoutOption Width(float width) { return new GUILayoutOption(); }
        public static GUILayoutOption Height(float height) { return new GUILayoutOption(); }
        public static GUILayoutOption ExpandWidth(bool expand) { return new GUILayoutOption(); }
        public static void Space(float pixels) { }
        public static void FlexibleSpace() { }
        public static void Label(string text, params GUILayoutOption[] options) { }
        public static void Label(string text, GUIStyle style, params GUILayoutOption[] options) { }
        public static void Label(GUIContent content, params GUILayoutOption[] options) { }
        public static bool Button(string text, params GUILayoutOption[] options) { return false; }
        public static bool Button(string text, GUIStyle style, params GUILayoutOption[] options) { return false; }
        public static bool Toggle(bool value, string text, GUIStyle style, params GUILayoutOption[] options) { return value; }
        public static int Toolbar(int selected, string[] texts, params GUILayoutOption[] options) { return selected; }
    }

    public static class GUIUtility
    {
        public static void ExitGUI() { }
    }

    public static class Application
    {
        public static string dataPath { get { return string.Empty; } }
        public static string unityVersion { get { return "2022.3.22f1"; } }
        public static bool isBatchMode { get { return false; } }
    }

    public static class Debug
    {
        public static void Log(object message) { }
        public static void LogWarning(object message) { }
        public static void LogError(object message) { }
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene
    {
        public string name { get { return string.Empty; } }
        public string path { get { return string.Empty; } }
        public bool isLoaded { get { return false; } }
        public bool isDirty { get { return false; } }
        public bool IsValid() { return false; }
        public UnityEngine.GameObject[] GetRootGameObjects() { return Array.Empty<UnityEngine.GameObject>(); }
    }

    public static class SceneManager
    {
        public static int sceneCount { get { return 0; } }
        public static Scene GetSceneAt(int index) { return default(Scene); }
        public static Scene GetActiveScene() { return default(Scene); }
    }
}

namespace UnityEditor.SceneManagement
{
    public enum OpenSceneMode
    {
        Single = 0,
        Additive = 1
    }

    public static class EditorSceneManager
    {
        public static UnityEngine.SceneManagement.Scene OpenScene(string scenePath, OpenSceneMode mode)
        {
            return default(UnityEngine.SceneManagement.Scene);
        }
    }
}

namespace UnityEditor
{
    [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)]
    public sealed class MenuItem : Attribute
    {
        public MenuItem(string itemName) { }
    }

    public static class EditorApplication
    {
        public delegate void CallbackFunction();
        public static CallbackFunction update;
        public static string applicationPath { get { return string.Empty; } }
        public static void Exit(int returnValue) { }
    }

    public enum MessageType
    {
        None = 0,
        Info = 1,
        Warning = 2,
        Error = 3
    }

    public enum SerializedPropertyType
    {
        Generic = 0,
        ObjectReference = 1
    }

    public sealed class SerializedProperty
    {
        public SerializedPropertyType propertyType { get { return SerializedPropertyType.Generic; } }
        public UnityEngine.Object objectReferenceValue { get { return null; } }
        public bool Next(bool enterChildren) { return false; }
    }

    public sealed class SerializedObject : IDisposable
    {
        public SerializedObject(UnityEngine.Object obj) { }
        public SerializedProperty GetIterator() { return new SerializedProperty(); }
        public void Dispose() { }
    }

    public static class AssetDatabase
    {
        public static string[] GetAllAssetPaths() { return Array.Empty<string>(); }
        public static bool IsValidFolder(string path) { return false; }
        public static string[] FindAssets(string filter) { return Array.Empty<string>(); }
        public static string[] FindAssets(string filter, string[] searchInFolders) { return Array.Empty<string>(); }
        public static string GUIDToAssetPath(string guid) { return string.Empty; }
        public static string GetAssetPath(UnityEngine.Object assetObject) { return string.Empty; }
        public static string[] GetDependencies(string pathName, bool recursive) { return Array.Empty<string>(); }
        public static UnityEngine.Object[] LoadAllAssetsAtPath(string assetPath) { return Array.Empty<UnityEngine.Object>(); }
        public static UnityEngine.Object LoadMainAssetAtPath(string assetPath) { return null; }
        public static void SaveAssets() { }
        public static void Refresh() { }
    }

    public static class PrefabUtility
    {
        public static T GetCorrespondingObjectFromSource<T>(T componentOrGameObject) where T : UnityEngine.Object { return default(T); }
    }

    public static class Selection
    {
        public static UnityEngine.GameObject[] gameObjects { get { return Array.Empty<UnityEngine.GameObject>(); } }
        public static UnityEngine.Object activeObject { get; set; }
    }

    public static class EditorUtility
    {
        public static UnityEngine.Object[] CollectDependencies(UnityEngine.Object[] roots) { return Array.Empty<UnityEngine.Object>(); }
        public static void DisplayProgressBar(string title, string info, float progress) { }
        public static void ClearProgressBar() { }
        public static bool DisplayDialog(string title, string message, string ok) { return true; }
        public static bool DisplayDialog(string title, string message, string ok, string cancel) { return true; }
        public static int DisplayDialogComplex(string title, string message, string ok, string cancel, string alt) { return 0; }
        public static void RevealInFinder(string path) { }
        public static string OpenFolderPanel(string title, string folder, string defaultName) { return string.Empty; }
    }

    public static class EditorGUIUtility
    {
        public static string systemCopyBuffer { get; set; }
        public static void PingObject(UnityEngine.Object obj) { }
    }

    public static class EditorStyles
    {
        public static UnityEngine.GUIStyle toolbar { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle toolbarButton { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle boldLabel { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle miniLabel { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle miniBoldLabel { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle wordWrappedMiniLabel { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle helpBox { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle miniButton { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle miniButtonLeft { get { return new UnityEngine.GUIStyle(); } }
        public static UnityEngine.GUIStyle miniButtonRight { get { return new UnityEngine.GUIStyle(); } }
    }

    public static class EditorGUI
    {
        public static bool showMixedValue { get; set; }
        public static void BeginChangeCheck() { }
        public static bool EndChangeCheck() { return false; }
        public static void ProgressBar(UnityEngine.Rect position, float value, string text) { }

        public sealed class DisabledScope : IDisposable
        {
            public DisabledScope(bool disabled) { }
            public void Dispose() { }
        }
    }

    public static class EditorGUILayout
    {
        public static void Space(float width) { }
        public static void HelpBox(string message, MessageType type) { }
        public static void BeginHorizontal(params UnityEngine.GUILayoutOption[] options) { }
        public static void BeginHorizontal(UnityEngine.GUIStyle style, params UnityEngine.GUILayoutOption[] options) { }
        public static void EndHorizontal() { }
        public static void BeginVertical(UnityEngine.GUIStyle style, params UnityEngine.GUILayoutOption[] options) { }
        public static void EndVertical() { }
        public static UnityEngine.Vector2 BeginScrollView(UnityEngine.Vector2 scrollPosition, params UnityEngine.GUILayoutOption[] options) { return scrollPosition; }
        public static UnityEngine.Vector2 BeginScrollView(UnityEngine.Vector2 scrollPosition, UnityEngine.GUIStyle style, params UnityEngine.GUILayoutOption[] options) { return scrollPosition; }
        public static void EndScrollView() { }
        public static void LabelField(string label, params UnityEngine.GUILayoutOption[] options) { }
        public static void LabelField(string label, UnityEngine.GUIStyle style, params UnityEngine.GUILayoutOption[] options) { }
        public static string TextField(string value, params UnityEngine.GUILayoutOption[] options) { return value; }
        public static string TextField(string label, string text, params UnityEngine.GUILayoutOption[] options) { return text; }
        public static long LongField(string label, long value, params UnityEngine.GUILayoutOption[] options) { return value; }
        public static bool Toggle(bool value, params UnityEngine.GUILayoutOption[] options) { return value; }
        public static bool Toggle(string label, bool value, params UnityEngine.GUILayoutOption[] options) { return value; }
        public static bool Foldout(bool foldout, string content, bool toggleOnLabelClick) { return foldout; }
        public static int Popup(string label, int selectedIndex, string[] displayedOptions, params UnityEngine.GUILayoutOption[] options) { return selectedIndex; }
        public static Enum EnumPopup(string label, Enum selected, params UnityEngine.GUILayoutOption[] options) { return selected; }
        public static int IntSlider(string label, int value, int leftValue, int rightValue, params UnityEngine.GUILayoutOption[] options) { return value; }
        public static UnityEngine.Rect GetControlRect(bool hasLabel, float height, params UnityEngine.GUILayoutOption[] options) { return new UnityEngine.Rect(0f, 0f, 100f, height); }
    }

    public class EditorWindow : UnityEngine.Object
    {
        public UnityEngine.GUIContent titleContent { get; set; }
        public UnityEngine.Vector2 minSize { get; set; }
        public static T GetWindow<T>() where T : EditorWindow, new() { return new T(); }
        public void Show() { }
        public void Repaint() { }
    }
}
