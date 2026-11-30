using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// Stores camera photos as PNG files under Application.persistentDataPath so
/// they survive the GameScene -> AlbumScene transition and later sessions.
/// </summary>
public static class PhotoStorage
{
    private const string FolderName = "Photos";

    public static string DirectoryPath
    {
        get { return Path.Combine(Application.persistentDataPath, FolderName); }
    }

    public static string Save(Texture2D photo)
    {
        if (photo == null)
        {
            return null;
        }

        try
        {
            Directory.CreateDirectory(DirectoryPath);
            string fileName = "photo_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + ".png";
            string path = Path.Combine(DirectoryPath, fileName);
            File.WriteAllBytes(path, photo.EncodeToPNG());
            return path;
        }
        catch (Exception exception)
        {
            Debug.LogError("PhotoStorage: failed to save photo. " + exception.Message);
            return null;
        }
    }

    public static List<string> GetPhotoPaths()
    {
        List<string> results = new List<string>();

        if (!Directory.Exists(DirectoryPath))
        {
            return results;
        }

        try
        {
            string[] files = Directory.GetFiles(DirectoryPath, "*.png");
            Array.Sort(files, StringComparer.Ordinal);
            results.AddRange(files);
        }
        catch (Exception exception)
        {
            Debug.LogError("PhotoStorage: failed to list photos. " + exception.Message);
        }

        return results;
    }

    public static bool Delete(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return false;
        }

        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError("PhotoStorage: failed to delete photo. " + exception.Message);
            return false;
        }
    }
}
