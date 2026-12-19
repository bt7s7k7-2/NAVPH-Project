using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using DialogueMachine;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Saves and loads the game in numbered slots. A save holds the scene, where the player stands and
/// every story value of the dialogue script, which is everything the game remembers. A small picture
/// of the game is kept next to it for the save screen.
/// </summary>
public static partial class SaveSystem
{
    public const int SlotCount = 10;

    [Serializable]
    private class SaveData
    {
        public string Scene;
        public Vector3 Position;
        public string SavedAt;
        public List<string> Names = new List<string>();
        public List<string> Values = new List<string>();
    }

    private static string Folder => Path.Combine(Application.persistentDataPath, "Saves");

    [AutoStaticsCleanup] private static Vector3 _loadedPosition;

    // Only while walking around, not in puzzles, menus or in the middle of a conversation
    public static bool CanSave()
    {
        if (UnityEngine.Object.FindAnyObjectByType<PlayerController>() == null) return false;

        var dialogue = DialogueGui.Instance;
        return dialogue == null || !dialogue.gameObject.activeInHierarchy;
    }

    public static bool HasSave(int slot) => File.Exists(SlotPath(slot));

    /// <summary>
    /// Where and when the slot was saved, like "House, 10 Dec 14:32", or null for an empty slot or a
    /// save that can't be loaded anymore.
    /// </summary>
    public static string Describe(int slot)
    {
        var data = Read(slot);
        return data == null ? null : $"{data.Scene}, {data.SavedAt}";
    }

    public static void Save(int slot)
    {
        var data = new SaveData
        {
            Scene = SceneManager.GetActiveScene().name,
            Position = UnityEngine.Object.FindAnyObjectByType<PlayerController>().transform.position,
            SavedAt = DateTime.Now.ToString("d MMM HH:mm", CultureInfo.InvariantCulture),
        };

        var machine = DialogueState.GetInstance().Machine;
        foreach (var field in StoryFields())
        {
            data.Names.Add(field.Name);
            data.Values.Add(Convert.ToString(field.GetValue(machine), CultureInfo.InvariantCulture));
        }

        Directory.CreateDirectory(Folder);
        File.WriteAllText(SlotPath(slot), JsonUtility.ToJson(data, true));
        File.WriteAllBytes(PicturePath(slot), TakePicture());
    }

    public static void Load(int slot)
    {
        var data = Read(slot);
        var state = DialogueState.GetInstance();
        state.Reset();

        // Values the script no longer has or can't read anymore are skipped, the rest keep their defaults
        var fields = StoryFields().ToDictionary(v => v.Name);
        for (var i = 0; i < data.Names.Count; i++)
        {
            if (fields.TryGetValue(data.Names[i], out var field) && TryParse(data.Values[i], field.FieldType, out var value))
            {
                field.SetValue(state.Machine, value);
            }
        }

        _loadedPosition = data.Position;
        SceneManager.sceneLoaded -= PlacePlayer;
        SceneManager.sceneLoaded += PlacePlayer;
        SceneTransition.TransferTo(data.Scene);
    }

    public static void Delete(int slot)
    {
        File.Delete(SlotPath(slot));
        File.Delete(PicturePath(slot));
    }

    /// <summary>
    /// The picture taken when the slot was saved, or null if there is none.
    /// </summary>
    public static Texture2D LoadPicture(int slot)
    {
        if (!File.Exists(PicturePath(slot))) return null;

        var picture = new Texture2D(2, 2);
        picture.LoadImage(File.ReadAllBytes(PicturePath(slot)));
        return picture;
    }

    private static void PlacePlayer(Scene scene, LoadSceneMode mode)
    {
        SceneManager.sceneLoaded -= PlacePlayer;
        var player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
        if (player != null) player.transform.position = _loadedPosition;
        var cameraFollow = UnityEngine.Object.FindAnyObjectByType<PlayerCameraFollow>();
        if (cameraFollow != null) cameraFollow.SnapToTarget();
    }

    // The game as the camera sees it, the menus on top are not part of it.
    // It is drawn at the screen's height first, the pixel perfect camera zooms by the size it draws into.
    private static byte[] TakePicture()
    {
        var camera = Camera.main;
        var full = RenderTexture.GetTemporary(Screen.height * 16 / 9, Screen.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        var small = RenderTexture.GetTemporary(480, 270, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        camera.targetTexture = full;
        camera.Render();
        camera.targetTexture = null;
        Graphics.Blit(full, small);

        RenderTexture.active = small;
        var picture = new Texture2D(small.width, small.height, TextureFormat.RGB24, false);
        picture.ReadPixels(new Rect(0, 0, small.width, small.height), 0, 0);
        RenderTexture.active = null;
        RenderTexture.ReleaseTemporary(full);
        RenderTexture.ReleaseTemporary(small);

        var bytes = picture.EncodeToJPG();
        UnityEngine.Object.Destroy(picture);
        return bytes;
    }

    // The STATE values of the dialogue script, the machine's other fields are not story
    private static IEnumerable<FieldInfo> StoryFields()
    {
        return typeof(DialogueImpl).GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Where(v => v.Name.StartsWith("s_"));
    }

    // False when the value doesn't fit anymore, e.g. the script keeps it as another type now
    private static bool TryParse(string text, Type type, out object value)
    {
        try
        {
            value = type.IsEnum ? Enum.Parse(type, text) : Convert.ChangeType(text, type, CultureInfo.InvariantCulture);
            return true;
        }
        catch (Exception e) when (e is FormatException or ArgumentException or OverflowException)
        {
            value = null;
            return false;
        }
    }

    // Null for an empty slot, a broken file or a save from a scene the game no longer has
    private static SaveData Read(int slot)
    {
        if (!HasSave(slot)) return null;

        try
        {
            var data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SlotPath(slot)));
            return data != null && Application.CanStreamedLevelBeLoaded(data.Scene) ? data : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static string SlotPath(int slot) => Path.Combine(Folder, $"slot_{slot + 1}.json");

    private static string PicturePath(int slot) => Path.Combine(Folder, $"slot_{slot + 1}.jpg");
}
