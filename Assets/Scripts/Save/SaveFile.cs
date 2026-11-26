using System;
using System.IO;
using System.Text;
using UnityEngine;

// Reads and writes one save file. Never throws: a broken file means defaults (GDD §10.1).
// Writes are atomic: the new file is written next to the old one and then swapped in,
// and the previous good file is kept as <name>.bak.
public static class SaveFile
{
  public static string BackupPath(string path) => path + ".bak";
  static string TempPath(string path) => path + ".tmp";

  // The file, else its backup, else defaults. `source` says which one was used.
  public static SaveData Read(string path, out string source)
  {
    if (TryRead(path, out SaveData data)) { source = "file"; return data; }
    if (TryRead(BackupPath(path), out data)) { source = "backup"; return data; }
    source = "defaults";
    return new SaveData();
  }

  public static SaveData Read(string path) => Read(path, out _);

  public static bool TryRead(string path, out SaveData data)
  {
    data = null;
    try
    {
      if (!File.Exists(path)) return false;
      string json = File.ReadAllText(path, Encoding.UTF8);
      if (string.IsNullOrWhiteSpace(json)) return false;
      data = JsonUtility.FromJson<SaveData>(json);
      if (data == null) return false;
      if (data.version > SaveData.CurrentVersion)
        Debug.LogWarning($"SaveFile: '{path}' comes from a newer build (v{data.version}); fields this build doesn't know are dropped on the next save.");
      data.Sanitize();
      return true;
    }
    catch (Exception e)
    {
      // Truncated or hand-edited JSON ends up here.
      Debug.LogWarning($"SaveFile: can't read '{path}': {e.Message}");
      data = null;
      return false;
    }
  }

  public static bool Write(string path, SaveData data)
  {
    if (data == null) return false;
    string temp = TempPath(path);
    try
    {
      string dir = Path.GetDirectoryName(path);
      if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

      byte[] bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
      using (var stream = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
      {
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush(true); // on disk before the swap, so a crash can't leave a half file
      }

      if (!File.Exists(path))
      {
        File.Move(temp, path);
        return true;
      }
      try
      {
        // One step on every desktop OS: the old file becomes the backup, the temp file the save.
        File.Replace(temp, path, BackupPath(path));
      }
      catch (Exception e) when (e is PlatformNotSupportedException || e is IOException)
      {
        // Fallback: if we stop between Delete and Move, Read still finds the backup.
        File.Copy(path, BackupPath(path), true);
        File.Delete(path);
        File.Move(temp, path);
      }
      return true;
    }
    catch (Exception e)
    {
      Debug.LogWarning($"SaveFile: can't write '{path}': {e.Message}");
      try { if (File.Exists(temp)) File.Delete(temp); } catch (Exception) { }
      return false;
    }
  }
}
