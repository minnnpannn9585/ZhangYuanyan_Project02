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
    private const string AlbumKey = "Progress.PhotoAlbum";

    public static string DirectoryPath
    {
        get
        {
            string root = Path.Combine(Application.persistentDataPath, FolderName);
            return Guid.TryParseExact(PlayerPrefs.GetString(AlbumKey), "N", out Guid album)
                ? Path.Combine(root, album.ToString("N"))
                : root;
        }
    }

    internal static void BeginNewAlbum() => PlayerPrefs.SetString(AlbumKey, Guid.NewGuid().ToString("N"));

    public static string Save(Texture2D photo) => Save(photo, new PhotoEvidence());

    internal static string Save(Texture2D photo, PhotoEvidence evidence)
    {
        if (photo == null)
        {
            return null;
        }

        string fileName = "photo_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fff") + "_" +
            Guid.NewGuid().ToString("N") + ".png";
        string path = Path.Combine(DirectoryPath, fileName);
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            File.WriteAllText(path + ".json", JsonUtility.ToJson(evidence));
            File.WriteAllBytes(path, photo.EncodeToPNG());
            return path;
        }
        catch (Exception exception)
        {
            Debug.LogError("PhotoStorage: failed to save photo. " + exception.Message);
            if (Directory.Exists(DirectoryPath))
                Delete(path);
            return null;
        }
    }

    internal static PhotoEvidence ReadEvidence(string path)
    {
        if (string.IsNullOrEmpty(path))
            return null;

        try
        {
            string metadata = path + ".json";
            if (!File.Exists(metadata))
                return null;

            var evidence = JsonUtility.FromJson<PhotoEvidence>(File.ReadAllText(metadata));
            evidence?.UpdateSavedObjectNames();
            return evidence;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("PhotoStorage: failed to read photo evidence. " + exception.Message);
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
            File.Delete(path + ".json");

            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError("PhotoStorage: failed to delete photo. " + exception.Message);
            return false;
        }
    }
}
