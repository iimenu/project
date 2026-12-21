/*
 * ii Reborn
 * Copyright (C) 2026 @corgisolutions
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * Do not remove this notice.
 */
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using BepInEx.Bootstrap;
using iiMenu.Managers;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json.Linq;

namespace iiMenu.Loader
{
    [BepInPlugin("corgi.ii.reborn", "ii Reborn", "0.1.0")]
    public sealed class Loader : BaseUnityPlugin
    {
        const string PrimaryHost = "api-prod-iidk-de.corgi.st";
        const string FallbackUrl = "https://github.com/iimenu/manifest/raw/refs/heads/main/api.json";
        const string MenuFallbackUrl = "https://github.com/iimenu/manifest/raw/refs/heads/main/rawmenu.json";
        const string PublicKey = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAEohKBpx0zIokiQbQ9MvN5as5rYSXUS/Lp7tqDpwbondDFYWVLGz31J47YQno/hgtF/gXyZDvdkmmB15X86H4nrw==";
        const int MaxDllBytes = 64 * 1024 * 1024;

        static readonly byte[] CacheKey = SHA256.Create().ComputeHash(Encoding.UTF8.GetBytes("meow meow meow"));
        string CachePath => Path.Combine("iiReborn", "menu.cache");
        string MetadataPath => Path.Combine("iiReborn", "menu.json");
        ManagedEcdsa verifier;
        bool loaded;
        string errorMessage;
        bool downloading;
        float downloadProgress;
        ulong downloadBytes;
        bool downloadSizeKnown;
        readonly List<Conflict> conflicts = new List<Conflict>();
        Vector2 conflictScroll;
        bool ignoreConflicts;
        bool cursorCaptured;
        bool cursorWasVisible;
        CursorLockMode previousCursorLock;

        sealed class Conflict
        {
            public string Path;
        }

        void ReportError(string message)
        {
            errorMessage = message;
            Logger.LogError(message);
        }

        void OnGUI()
        {
            if (conflicts.Count > 0)
            {
                DrawConflicts();
                return;
            }
            if (downloading)
            {
                DrawDownload();
                return;
            }
            if (string.IsNullOrEmpty(errorMessage)) return;
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0.35f, 0.35f, 1f);
            GUIStyle style = new GUIStyle(GUI.skin.box) { wordWrap = true, fontSize = 16, alignment = TextAnchor.MiddleLeft };
            GUI.Box(new Rect(20, 20, Mathf.Max(200, Mathf.Min(700, Screen.width - 40)), 110), "ii Reborn couldn't start.\n" + errorMessage, style);
            GUI.color = previous;
        }

        void DrawDownload()
        {
            float width = Mathf.Max(200, Mathf.Min(480, Screen.width - 40));
            GUI.Box(new Rect(20, 20, width, 80), "");
            GUI.Label(new Rect(32, 30, width - 24, 24), "Downloading ii Reborn");
            string downloaded = (downloadBytes / 1048576f).ToString("F1", CultureInfo.InvariantCulture) + " MB";
            if (downloadSizeKnown)
            {
                Rect bar = new Rect(32, 60, width - 24, 20);
                GUI.Box(bar, "");
                Color previous = GUI.color;
                GUI.color = new Color(0.35f, 0.75f, 1f, 1f);
                GUI.DrawTexture(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * Mathf.Clamp01(downloadProgress), bar.height - 4), Texture2D.whiteTexture);
                GUI.color = previous;
                GUI.Label(new Rect(32, 60, width - 24, 20), Mathf.RoundToInt(Mathf.Clamp01(downloadProgress) * 100f) + "%  " + downloaded);
            }
            else
                GUI.Label(new Rect(32, 60, width - 24, 20), downloadBytes == 0 ? "Connecting..." : downloaded + " downloaded");
        }

        void DrawConflicts()
        {
            if (!cursorCaptured)
            {
                cursorWasVisible = Cursor.visible;
                previousCursorLock = Cursor.lockState;
                cursorCaptured = true;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            float width = Mathf.Max(200, Mathf.Min(900, Screen.width - 40));
            float height = Mathf.Max(160, Mathf.Min(480, Screen.height - 40));
            Rect panel = new Rect(20, 20, width, height);
            Color previous = GUI.color;
            GUI.color = new Color(1f, 0.35f, 0.35f, 1f);
            GUI.Box(panel, "");
            GUI.color = previous;

            GUIStyle heading = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true };
            GUIStyle body = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            GUI.Label(new Rect(35, 30, width - 30, 30), "Conflicting mods found", heading);
            GUI.Label(new Rect(35, 65, width - 30, 80),
                "These files may conflict with ii Reborn. Close the game and remove them, or choose to load anyway at your own risk.", body);

            float contentWidth = Mathf.Max(100, width - 65);
            float contentHeight = 0;
            foreach (Conflict conflict in conflicts)
                contentHeight += body.CalcHeight(new GUIContent(conflict.Path), contentWidth) + 10;

            Rect viewport = new Rect(35, 150, width - 30, Mathf.Max(1, height - 205));
            Rect content = new Rect(0, 0, contentWidth, contentHeight);
            conflictScroll = GUI.BeginScrollView(viewport, conflictScroll, content);
            float y = 0;
            foreach (Conflict conflict in conflicts)
            {
                float pathHeight = body.CalcHeight(new GUIContent(conflict.Path), contentWidth);
                GUI.Label(new Rect(0, y, contentWidth, pathHeight), conflict.Path, body);
                y += pathHeight + 10;
            }
            GUI.EndScrollView();

            if (GUI.Button(new Rect(35, height - 35, width - 30, 35), "Load anyway at your own risk"))
            {
                ignoreConflicts = true;
                conflicts.Clear();
                RestoreCursor();
                StartCoroutine(Run());
            }
        }

        void OnDisable()
        {
            RestoreCursor();
        }

        void RestoreCursor()
        {
            if (!cursorCaptured) return;
            Cursor.lockState = previousCursorLock;
            Cursor.visible = cursorWasVisible;
            cursorCaptured = false;
        }

        [Serializable] sealed class Attestation { public string domain, timestamp, signature; }
        [Serializable] sealed class UpdateInfo { public string version, sha256, downloadUrl, releaseUrl, timestamp, signature; }
        [Serializable] sealed class Config { public Attestation attest; public UpdateInfo menu; }
        [Serializable] sealed class ApiList { public string[] domains; public string timestamp, signature; }

        void Awake()
        {
            try
            {
                verifier = new ManagedEcdsa();
                byte[] key = Convert.FromBase64String(PublicKey);
                verifier.ImportSubjectPublicKeyInfo(key, out int consumed);
                if (consumed != key.Length) throw new InvalidDataException("Invalid signing key");
                Logger.LogInfo("Signing key loaded. Current UTC time: " + DateTime.UtcNow.ToString("o"));
                StartCoroutine(Run());
            }
            catch (Exception e) { ReportError("Please try again later."); Logger.LogError(e); }
        }

        IEnumerator Run()
        {
            if (!ignoreConflicts && MenuInstalled())
                yield break;

            Logger.LogInfo("Checking primary server " + PrimaryHost);
            UpdateInfo update = null;
            bool untrustedResponse = false;
            yield return FetchConfig(PrimaryHost, value => update = value, () => untrustedResponse = true);
            if (update == null)
            {
                Logger.LogInfo("Checking backup server list.");
                byte[] listBytes = null;
                yield return Get(FallbackUrl, bytes => listBytes = bytes);
                ApiList list = Parse<ApiList>(listBytes);
                if (ValidApi(list))
                {
                    Logger.LogInfo("Backup server list accepted. Server count: " + list.domains.Length);
                    foreach (string domain in list.domains)
                    {
                        if (string.Equals(domain, PrimaryHost, StringComparison.OrdinalIgnoreCase))
                        {
                            Logger.LogInfo("Backup list contains the primary server, skipping it.");
                            continue;
                        }
                        Logger.LogInfo("Checking backup server " + domain);
                        yield return FetchConfig(domain, value => update = value, () => untrustedResponse = true);
                        if (update != null) break;
                    }
                }
                else
                {
                    if (listBytes != null) untrustedResponse = true;
                    Logger.LogWarning("Could not check the backup server list.");
                }
            }
            if (update == null)
            {
                byte[] menuBytes = null;
                yield return Get(MenuFallbackUrl, bytes => menuBytes = bytes);
                if (menuBytes != null)
                {
                    UpdateInfo fallback = Parse<UpdateInfo>(menuBytes);
                    if (ValidUpdate(fallback)) update = fallback;
                    else
                    {
                        untrustedResponse = true;
                        Logger.LogWarning("Couldn't check the backup menu information.");
                    }
                }
            }
            byte[] dll;
            if (update == null)
            {
                if (untrustedResponse)
                    Logger.LogWarning("Couldn't check the server information. Checking the saved menu.");
                Logger.LogInfo("Checking saved menu and signed menu information.");
                if (!TryReadOffline(out update, out dll))
                {
                    ReportError("Couldn't connect to the server. Please try again later.");
                    yield break;
                }
                Logger.LogWarning("Couldn't connect. Loading the saved menu.");
            }
            else
            {
                dll = ReadCache();
                bool cacheReady = MatchesHash(dll, update.sha256);
                Logger.LogInfo(cacheReady ? "Saved menu matches the current release." : "Saved menu missing or does not match the current release.");
                if (!cacheReady)
                {
                    dll = null;
                    yield return Get(update.downloadUrl, bytes => dll = bytes, true);
                    if (!MatchesHash(dll, update.sha256))
                    {
                        if (dll != null)
                        {
                            ReportError("Couldn't check the downloaded menu. Please try again later.");
                            yield break;
                        }
                        Logger.LogWarning("Couldn't download the menu. Checking the saved menu.");
                        if (!TryReadOffline(out update, out dll))
                        {
                            ReportError("Couldn't download the menu. Please try again later.");
                            yield break;
                        }
                        Logger.LogWarning("Couldn't download the menu. Loading the saved menu.");
                    }
                    else
                    {
                        try { WriteCache(dll); cacheReady = true; }
                        catch (Exception e) { Logger.LogWarning("Couldn't save menu cache." + e.ToString()); }
                    }
                }
                if (cacheReady)
                {
                    try { WriteMetadata(update); }
                    catch (Exception e) { Logger.LogWarning("Couldn't save menu information. " + e.ToString()); }
                }
            }
            try
            {
                if (loaded || (!ignoreConflicts && MenuInstalled())) yield break;
                Assembly assembly = Assembly.Load(dll);
                StartMenu(assembly);
                loaded = true;
                Logger.LogInfo("Loaded ii Reborn " + update.version);
            }
            catch (Exception e) { ReportError("Please try again later."); Logger.LogError(e); }
        }

        bool MenuInstalled()
        {
            HashSet<string> found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var info in Chainloader.PluginInfos.Values)
                if (info.Instance != null &&
                    string.Equals(info.Instance.GetType().FullName, PluginIdentity.PluginTypeName, StringComparison.Ordinal))
                    AddConflict(found, info.Location);

            if (Directory.Exists(Paths.PluginPath))
            {
                try
                {
                    foreach (string path in Directory.EnumerateFiles(Paths.PluginPath, "*.dll", SearchOption.AllDirectories))
                    {
                        try
                        {
                            if (PluginIdentity.ContainsPlugin(path)) AddConflict(found, path);
                        }
                        catch (BadImageFormatException) { }
                        catch (Exception e) { Logger.LogWarning("Could not inspect " + path + ": " + e.Message); }
                    }
                }
                catch (Exception e)
                {
                    Logger.LogWarning("Could not inspect the plugins folder: " + e.Message);
                }
            }

            conflicts.Clear();
            conflicts.AddRange(found.OrderBy(path => path).Select(path => new Conflict { Path = path }));
            if (conflicts.Count > 0) Logger.LogWarning("Conflicting DLLs found");
            return conflicts.Count > 0;
        }

        static void AddConflict(HashSet<string> found, string path)
        {
            found.Add(string.IsNullOrEmpty(path) ? "File location unavailable. Check your BepInEx plugins folder." : path);
        }

        void StartMenu(Assembly assembly)
        {
            Type plugin = assembly.GetType(PluginIdentity.PluginTypeName, true);
            if (!typeof(BaseUnityPlugin).IsAssignableFrom(plugin))
                throw new InvalidOperationException("iiMenu.Plugin is not a BepInEx plugin.");

            PropertyInfo marker = plugin.GetProperty("LoadedByLoader", BindingFlags.Public | BindingFlags.Static);
            GameObject menu = new GameObject("iiMenu");
            try
            {
                DontDestroyOnLoad(menu);
                if (marker != null && marker.PropertyType == typeof(bool) && marker.CanWrite)
                    marker.SetValue(null, true, null);
                if (menu.AddComponent(plugin) == null)
                    throw new InvalidOperationException("Could not start iiMenu.Plugin.");
            }
            catch
            {
                if (menu != null) Destroy(menu);
                if (marker != null && marker.PropertyType == typeof(bool) && marker.CanWrite)
                    marker.SetValue(null, false, null);
                throw;
            }
        }

        IEnumerator FetchConfig(string host, Action<UpdateInfo> done, Action untrusted)
        {
            byte[] bytes = null;
            yield return Get("https://" + host + "/v2/cfg?rev=0", value => bytes = value);
            Config config = Parse<Config>(bytes);
            if (config == null)
            {
                if (bytes != null) untrusted();
                Logger.LogWarning("Couldn't read the server settings from " + host);
            }
            else if (!ValidAttestation(config.attest, host))
            {
                untrusted();
                Logger.LogWarning("Couldn't attest server " + host);
            }
            else if (!ValidUpdate(config.menu))
            {
                untrusted();
                Logger.LogWarning("Couldn't check the menu update from " + host);
            }
            else
            {
                Logger.LogInfo("Server " + host + " accepted. Menu version: " + config.menu.version + ", timestamp: " + config.menu.timestamp);
                done(config.menu);
            }
        }

        IEnumerator Get(string url, Action<byte[]> done, bool showProgress = false)
        {
            Logger.LogInfo("Requesting " + url);
            using (UnityWebRequest req = UnityWebRequest.Get(url))
            {
                req.timeout = showProgress ? 0 : 10;
                if (showProgress)
                {
                    downloadProgress = 0f;
                    downloadBytes = 0;
                    downloadSizeKnown = false;
                    downloading = true;
                }
                try
                {
                    UnityWebRequestAsyncOperation operation = req.SendWebRequest();
                    if (!showProgress)
                        yield return operation;
                    else
                    {
                        while (!operation.isDone)
                        {
                            downloadBytes = req.downloadedBytes;
                            string length = req.GetResponseHeader("Content-Length");
                            downloadSizeKnown = ulong.TryParse(length, out ulong size) && size > 0 && downloadBytes <= size;
                            if (downloadSizeKnown)
                                downloadProgress = req.downloadProgress;
                            yield return null;
                        }
                    }
                    if (req.result == UnityWebRequest.Result.Success && req.responseCode == 200)
                    {
                        byte[] data = req.downloadHandler.data;
                        Logger.LogInfo("Response from " + url + ": HTTP " + req.responseCode + ", bytes: " + (data == null ? 0 : data.Length));
                        if (data != null && data.Length <= MaxDllBytes) done(data);
                        else Logger.LogWarning("Download was empty or too large: " + url);
                    }
                    else Logger.LogWarning("Couldn't download from " + url + ". Result " + req.result + ", HTTP " + req.responseCode + ", bytes " + req.downloadedBytes + ", error " + req.error);
                }
                finally
                {
                    if (showProgress)
                        downloading = false;
                }
            }
        }

        T Parse<T>(byte[] bytes) where T : class
        {
            if (bytes == null || bytes.Length > 1024 * 1024) return null;
            try
            {
                JObject data = JObject.Parse(Encoding.UTF8.GetString(bytes));
                if (typeof(T) == typeof(Config))
                {
                    JObject attest = data["attest"] as JObject;
                    return new Config
                    {
                        attest = attest == null ? null : new Attestation
                        {
                            domain = attest["domain"]?.Value<string>(),
                            timestamp = attest["timestamp"]?.Value<string>(),
                            signature = attest["signature"]?.Value<string>()
                        },
                        menu = ReadUpdate(data["menu"] as JObject)
                    } as T;
                }
                if (typeof(T) == typeof(UpdateInfo)) return ReadUpdate(data) as T;
                if (typeof(T) == typeof(ApiList))
                {
                    JArray domains = data["domains"] as JArray;
                    return new ApiList
                    {
                        domains = domains?.Select(d => d?.Value<string>()).ToArray(),
                        timestamp = data["timestamp"]?.Value<string>(),
                        signature = data["signature"]?.Value<string>()
                    } as T;
                }
            }
            catch (Exception e) { Logger.LogWarning("Could not read server information. " + e); }
            return null;
        }
        static UpdateInfo ReadUpdate(JObject data)
        {
            if (data == null) return null;
            return new UpdateInfo
            {
                version = data["version"]?.Value<string>(),
                sha256 = data["sha256"]?.Value<string>(),
                downloadUrl = data["downloadUrl"]?.Value<string>(),
                releaseUrl = data["releaseUrl"]?.Value<string>(),
                timestamp = data["timestamp"]?.Value<string>(),
                signature = data["signature"]?.Value<string>()
            };
        }

        bool Verify(string canonical, string signature)
        {
            if (!AsciiLine(canonical, true) || string.IsNullOrEmpty(signature)) return false;
            try
            {
                byte[] decoded = Convert.FromBase64String(signature);
                return verifier.VerifyData(Encoding.ASCII.GetBytes(canonical), decoded);
            }
            catch (Exception e)
            {
                Logger.LogWarning("Signature check failed: " + e.GetType().Name + ": " + e.Message);
                return false;
            }
        }
        static bool AsciiLine(string s, bool newline = false)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (c > 126 || c < 32 && !(newline && c == '\n')) return false;
            return true;
        }
        static bool Hour(string s, out DateTime time) => DateTime.TryParseExact(s, "yyyy-MM-dd'T'HH'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out time);
        static bool ValidHost(string host)
        {
            if (string.IsNullOrEmpty(host) || host.Length > 253 || host.EndsWith(".") || Uri.CheckHostName(host) != UriHostNameType.Dns) return false;
            foreach (char c in host) if (!(c >= 'a' && c <= 'z' || c >= 'A' && c <= 'Z' || c >= '0' && c <= '9' || c == '.' || c == '-')) return false;
            return true;
        }
        bool ValidAttestation(Attestation a, string host)
        {
            if (a == null)
            {
                Logger.LogWarning("Attestation missing from server response.");
                return false;
            }
            if (!ValidHost(a.domain))
            {
                Logger.LogWarning("Attestation has an invalid or missing domain: " + (a.domain ?? "<missing>"));
                return false;
            }
            if (!string.Equals(a.domain, host, StringComparison.Ordinal))
            {
                Logger.LogWarning("Attestation domain mismatch. Expected: " + host + ", received: " + a.domain);
                return false;
            }
            if (!Hour(a.timestamp, out DateTime time))
            {
                Logger.LogWarning("Attestation has an invalid or missing timestamp: " + (a.timestamp ?? "<missing>"));
                return false;
            }
            DateTime now = DateTime.UtcNow;
            double age = (now - time).TotalSeconds;
            Logger.LogInfo("Attestation timestamp: " + a.timestamp + ", current UTC: " + now.ToString("o") + ", age: " + age.ToString("F0", CultureInfo.InvariantCulture) + " seconds.");
            if (age > 21600 || age < -7200)
            {
                Logger.LogWarning("Attestation timestamp is outside the allowed window. Check the computer's date and time.");
                return false;
            }
            if (string.IsNullOrEmpty(a.signature))
            {
                Logger.LogWarning("Attestation signature is missing.");
                return false;
            }
            if (!Verify("host\n" + a.domain + "\n" + a.timestamp, a.signature))
            {
                Logger.LogWarning("Attestation signature is invalid or could not be checked.");
                return false;
            }
            Logger.LogInfo("Attestation accepted for " + host);
            return true;
        }
        bool ValidApi(ApiList a)
        {
            if (a == null || a.domains == null || a.domains.Length == 0 || a.domains.Length > 8 || !Hour(a.timestamp, out _)) return false;
            foreach (string domain in a.domains) if (!ValidHost(domain)) return false;
            return Verify("api\n" + string.Join("\n", a.domains) + "\n" + a.timestamp, a.signature);
        }
        bool ValidUpdate(UpdateInfo u)
        {
            if (u == null || !AsciiLine(u.version) || !AsciiLine(u.sha256) || !AsciiLine(u.downloadUrl) || !AsciiLine(u.releaseUrl) || !Hour(u.timestamp, out _)) return false;
            if (u.sha256.Length != 64) return false;
            foreach (char c in u.sha256) if (!Uri.IsHexDigit(c)) return false;
            if (!Uri.TryCreate(u.downloadUrl, UriKind.Absolute, out Uri url) || url.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(url.UserInfo)) return false;
            return Verify("menu\n" + u.version + "\n" + u.sha256 + "\n" + u.downloadUrl + "\n" + u.releaseUrl + "\n" + u.timestamp, u.signature);
        }
        static bool MatchesHash(byte[] bytes, string expected)
        {
            if (bytes == null || bytes.Length == 0 || bytes.Length > MaxDllBytes) return false;
            using (SHA256 hash = SHA256.Create())
                return string.Equals(BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-", ""), expected, StringComparison.OrdinalIgnoreCase);
        }
        bool TryReadOffline(out UpdateInfo update, out byte[] dll)
        {
            update = null;
            dll = null;
            try
            {
                if (!File.Exists(MetadataPath))
                {
                    Logger.LogWarning("Saved menu information is missing: " + MetadataPath);
                    return false;
                }
                if (new FileInfo(MetadataPath).Length > 1024 * 1024)
                {
                    Logger.LogWarning("Saved menu information is too large: " + MetadataPath);
                    return false;
                }
                UpdateInfo saved = Parse<UpdateInfo>(File.ReadAllBytes(MetadataPath));
                if (!ValidUpdate(saved))
                {
                    Logger.LogWarning("Saved menu information is invalid or its signature could not be checked.");
                    return false;
                }
                byte[] bytes = ReadCache();
                if (!MatchesHash(bytes, saved.sha256))
                {
                    Logger.LogWarning("Saved menu is missing or does not match its signed hash: " + CachePath);
                    return false;
                }
                Logger.LogInfo("Saved menu accepted. Version: " + saved.version + ", timestamp: " + saved.timestamp);
                update = saved;
                dll = bytes;
                return true;
            }
            catch (Exception e) { Logger.LogWarning("Couldn't read the saved menu information. " + e.ToString()); return false; }
        }
        void WriteMetadata(UpdateInfo update)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(MetadataPath));
            string temp = MetadataPath + ".tmp";
            try
            {
                JObject data = new JObject
                {
                    ["version"] = update.version,
                    ["sha256"] = update.sha256,
                    ["downloadUrl"] = update.downloadUrl,
                    ["releaseUrl"] = update.releaseUrl,
                    ["timestamp"] = update.timestamp,
                    ["signature"] = update.signature
                };
                File.WriteAllText(temp, data.ToString());
                if (File.Exists(MetadataPath)) File.Replace(temp, MetadataPath, null);
                else File.Move(temp, MetadataPath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        byte[] ReadCache()
        {
            try
            {
                if (!File.Exists(CachePath) || new FileInfo(CachePath).Length > MaxDllBytes + 1024) return null;
                byte[] data = File.ReadAllBytes(CachePath);
                if (data.Length <= 16) return null;
                using (Aes aes = Aes.Create())
                {
                    aes.Key = CacheKey;
                    byte[] iv = new byte[16]; Buffer.BlockCopy(data, 0, iv, 0, 16); aes.IV = iv;
                    using (ICryptoTransform decryptor = aes.CreateDecryptor()) return decryptor.TransformFinalBlock(data, 16, data.Length - 16);
                }
            }
            catch (Exception e) { Logger.LogWarning("Couldn't read the saved menu, downloading it again. " + e.ToString()); return null; }
        }
        void WriteCache(byte[] data)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CachePath));
            string temp = CachePath + ".tmp";
            try
            {
                using (Aes aes = Aes.Create())
                {
                    aes.Key = CacheKey; aes.GenerateIV();
                    using (ICryptoTransform encryptor = aes.CreateEncryptor())
                    using (FileStream file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        file.Write(aes.IV, 0, aes.IV.Length);
                        byte[] cipher = encryptor.TransformFinalBlock(data, 0, data.Length);
                        file.Write(cipher, 0, cipher.Length);
                    }
                }
                if (File.Exists(CachePath)) File.Replace(temp, CachePath, null);
                else File.Move(temp, CachePath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }
}
