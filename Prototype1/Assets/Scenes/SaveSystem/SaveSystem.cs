using System.IO;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class LevelData
{
    public string levelID;
    public bool isCompleted;
}

[System.Serializable]
public class SaveDataWrapper
{
    public List<LevelData> levels = new List<LevelData>();
}

public static class SaveSystem
{
    private static string GetSavePath() => Path.Combine(Application.persistentDataPath, "game_save.json");

    public static void SaveLevelCompletion(string levelID, bool completed)
    {
        SaveDataWrapper data = LoadAllData();
        LevelData level = data.levels.Find(l => l.levelID == levelID);

        if (level == null)
        {
            level = new LevelData { levelID = levelID };
            data.levels.Add(level);
        }

        level.isCompleted = completed;

        string json = JsonUtility.ToJson(data, true);
        File.WriteAllText(GetSavePath(), json);
    }

    public static bool IsLevelCompleted(string levelID)
    {
        SaveDataWrapper data = LoadAllData();
        LevelData level = data.levels.Find(l => l.levelID == levelID);
        return level != null && level.isCompleted;
    }

    private static SaveDataWrapper LoadAllData()
    {
        string path = GetSavePath();
        if (!File.Exists(path)) return new SaveDataWrapper();

        string json = File.ReadAllText(path);
        return JsonUtility.FromJson<SaveDataWrapper>(json) ?? new SaveDataWrapper();
    }
}