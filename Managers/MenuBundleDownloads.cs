using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using UnityEngine.Networking;

namespace iiMenu.Managers
{
    internal static class MenuBundleDownloads
    {
        const string BaseUrl = "https://raw.githubusercontent.com/poopoovr/iiMenu-Resources/main/";
        static readonly Dictionary<string, string> Hashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "iireborn_gun", "7d27e90d523b7a042f73be7e8ce0f6dbcfbfc2f85db6a36e032c16c3632ed850" },
            { "hamburbur.bundle", "e3f5e53e419010394fbbdbdaee8958873333e3a0b69f12f12b069a36bc4211b9" },
            { "iimenu", "dc0b79cdbd00a7fb0e2dba8bb04c705e55ea21c17dd95443d297b7d0881c33b5" },
            { "rebornmenu.bundle", "4789112004e76bbcc24e5649b6f5b62629c204baa5262ad5822f83e3efba1a4c" },
            { "sakura.bundle", "358ac7436b2dc5df992f5a67c4a8e7b11cc56c09fae0ebc77bc04ea05533f172" },
            { "untitled.bundle", "3dbf5ce9988dd74b9b9e3088588a6b5099fa36c882b3efae7603c489340857d1" }
        };
        static readonly Dictionary<string, List<Action<bool>>> Callbacks = new Dictionary<string, List<Action<bool>>>(StringComparer.OrdinalIgnoreCase);

        internal static bool IsRemote(string name) => Hashes.ContainsKey(name);
        internal static string PathFor(string name) => Path.GetFullPath(name == "iireborn_gun"
            ? Path.Combine(PluginInfo.BaseDirectory, name)
            : Path.Combine(PluginInfo.BaseDirectory, "Resources", "Bundles", name));
        internal static string ThemeBundle(int index) => index switch
        {
            1 => "untitled.bundle",
            2 => "hamburbur.bundle",
            3 => "sakura.bundle",
            _ => null
        };

        internal static bool IsValid(string name, string path = null)
        {
            if (!Hashes.TryGetValue(name, out string expected)) return false;
            try
            {
                if (!File.Exists(path ?? PathFor(name))) return false;
                using (SHA256 sha = SHA256.Create())
                using (FileStream stream = File.OpenRead(path ?? PathFor(name)))
                    return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").Equals(expected, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        internal static void Request(string name, Action<bool> callback = null)
        {
            if (CoroutineManager.instance == null)
            {
                callback?.Invoke(false);
                return;
            }
            CoroutineManager.instance.StartCoroutine(Ensure(name, callback));
        }

        static IEnumerator Ensure(string name, Action<bool> callback)
        {
            if (!Hashes.ContainsKey(name))
            {
                callback?.Invoke(false);
                yield break;
            }
            if (IsValid(name))
            {
                callback?.Invoke(true);
                yield break;
            }
            if (Callbacks.TryGetValue(name, out var waiting))
            {
                if (callback != null) waiting.Add(callback);
                yield break;
            }

            waiting = new List<Action<bool>>();
            if (callback != null) waiting.Add(callback);
            Callbacks.Add(name, waiting);
            bool success = false;
            try
            {
                using var request = UnityWebRequest.Get(BaseUrl + name);
                request.timeout = 90;
                yield return request.SendWebRequest();
                if (request.result == UnityWebRequest.Result.Success)
                    success = SaveVerified(name, request.downloadHandler.data);
                else
                    LogManager.LogError("Download failed for " + name + ": " + request.error);
            }
            finally
            {
                Callbacks.Remove(name);
                foreach (var action in waiting)
                {
                    try { action(success); }
                    catch (Exception ex) { LogManager.LogError("Menu bundle callback failed for " + name + ": " + ex.Message); }
                }
            }
        }

        static bool SaveVerified(string name, byte[] bytes)
        {
            string tempPath = null;
            try
            {
                if (bytes == null || !IsHashValid(name, bytes))
                    throw new InvalidDataException("Bundle checksum mismatch.");
                string path = PathFor(name);
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                tempPath = path + ".download";
                File.WriteAllBytes(tempPath, bytes);
                if (File.Exists(path)) File.Replace(tempPath, path, null);
                else File.Move(tempPath, path);
                return true;
            }
            catch (Exception ex)
            {
                LogManager.LogError("Cannot save " + name + ": " + ex.Message);
                return false;
            }
            finally
            {
                try { if (tempPath != null && File.Exists(tempPath)) File.Delete(tempPath); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }

        static bool IsHashValid(string name, byte[] bytes)
        {
            using (SHA256 sha = SHA256.Create())
                return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").Equals(Hashes[name], StringComparison.OrdinalIgnoreCase);
        }
    }
}
