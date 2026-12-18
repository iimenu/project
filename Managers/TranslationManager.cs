/*
 * ii Reborn
 * Portions Copyright (C) 2025–2026 Goldentrophy Software
 * Licensed under GNU GPL v3.0-or-later — see LICENSE and NOTICE.
 * This file is part of a derivative work; see NOTICE for attribution
 * and modification history. Do not remove this notice.
 */

using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using Valve.Newtonsoft.Json;
using Valve.Newtonsoft.Json.Linq;
using static iiMenu.Menu.Main;

namespace iiMenu.Managers
{
    public class TranslationManager
    {
        public static readonly Dictionary<string, float> waitingForTranslate = new Dictionary<string, float>();
        public static readonly Dictionary<string, string> translateCache = new Dictionary<string, string>();
        private static readonly Dictionary<string, float> nextRetryTime = new Dictionary<string, float>();
        private static readonly HashSet<string> loggedFailures = new HashSet<string>();
        private const float TranslationRetryDelay = 30f;
        private const float TranslationRequestInterval = .25f;
        private const int MaxCachedTranslations = 2048;
        private static float nextRequestTime;
        private static int revision;
        private static readonly Dictionary<string, Action<string>> listeners = new Dictionary<string, Action<string>>();

        /// <summary>
        /// Target language for translation. Format: "en", "fr", "de", "jp"
        /// </summary>
        public static string language;
        private static TMP_FontAsset japanese, european;

        public static TMP_FontAsset LabelFont(TMP_FontAsset preferred, string text)
        {
            if (string.IsNullOrEmpty(text)) return preferred;
            foreach (char c in text)
            {
                if (c < 128 || preferred.HasCharacter(c)) continue;
                if (c >= '\u3000' && c <= '\u9fff')
                {
                    if (!japanese) japanese = TMP_FontAsset.CreateFontAsset("Yu Gothic", "Regular", 72)
                        ?? TMP_FontAsset.CreateFontAsset("MS Gothic", "Regular", 72);
                    if (japanese) return japanese;
                }
                if (c <= '\u052f')
                {
                    if (!european) european = TMP_FontAsset.CreateFontAsset("Arial", "Regular", 72);
                    if (european) return european;
                }
            }
            return preferred;
        }

        public static void Release()
        {
            ResetLanguageState();
            foreach (var font in new[] { japanese, european })
            {
                if (!font) continue;
                foreach (var atlas in font.atlasTextures) if (atlas) UnityEngine.Object.Destroy(atlas);
                UnityEngine.Object.Destroy(font.material);
                UnityEngine.Object.Destroy(font);
            }
            japanese = european = null;
        }

        private static readonly Dictionary<string, string[]> labels = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Fortnite Emotes"] = "Gestos de Fortnite|Emotes Fortnite|Fortnite-Emotes|Fortnite エモート|Emote di Fortnite|Gestos do Fortnite|Fortnite-emotes|Эмоции Fortnite|Emotki Fortnite".Split('|'),
            ["Projectile Mods"] = "Proyectiles|Projectiles|Projektile|飛び道具|Proiettili|Projéteis|Projectielen|Снаряды|Pociski".Split('|'),
            ["Master Mods"] = "Mods del anfitrión|Mods de l’hôte|Host-Mods|ホストMOD|Mod dell’host|Mods do anfitrião|Hostmods|Моды хоста|Mody hosta".Split('|'),
            ["Overpowered Mods"] = "Mods potentes|Mods surpuissants|Übermächtige Mods|強力なMOD|Mod potenti|Mods poderosos|Krachtige mods|Мощные моды|Potężne mody".Split('|'),
            ["Experimental Mods"] = "Mods experimentales|Mods expérimentaux|Experimentelle Mods|実験的なMOD|Mod sperimentali|Mods experimentais|Experimentele mods|Экспериментальные моды|Mody eksperymentalne".Split('|'),
            ["Detected Mods"] = "Mods detectados|Mods détectés|Erkannte Mods|検出されたMOD|Mod rilevate|Mods detectados|Gedetecteerde mods|Обнаруженные моды|Wykryte mody".Split('|'),
            ["Join Discord"] = "Unirse a Discord|Rejoindre Discord|Discord beitreten|Discord に参加|Entra in Discord|Entrar no Discord|Lid worden van Discord|Вступить в Discord|Dołącz do Discorda".Split('|'),
            ["Settings"] = "Ajustes|Paramètres|Einstellungen|設定|Impostazioni|Configurações|Instellingen|Настройки|Ustawienia".Split('|'),
            ["Players"] = "Jugadores|Joueurs|Spieler|プレイヤー|Giocatori|Jogadores|Spelers|Игроки|Gracze".Split('|'),
            ["Favorite Mods"] = "Mods favoritos|Mods favoris|Favoriten|お気に入り|Mod preferite|Mods favoritos|Favoriete mods|Избранные моды|Ulubione mody".Split('|'),
            ["Enabled Mods"] = "Mods activos|Mods activés|Aktive Mods|有効なMOD|Mod attive|Mods ativos|Actieve mods|Активные моды|Aktywne mody".Split('|'),
            ["Room Mods"] = "Mods de sala|Mods de salon|Raum-Mods|ルームMOD|Mod della stanza|Mods da sala|Kamermods|Моды комнаты|Mody pokoju".Split('|'),
            ["Important Mods"] = "Mods importantes|Mods importants|Wichtige Mods|重要なMOD|Mod importanti|Mods importantes|Belangrijke mods|Важные моды|Ważne mody".Split('|'),
            ["Safety Mods"] = "Seguridad|Sécurité|Sicherheit|安全|Sicurezza|Segurança|Veiligheid|Безопасность|Bezpieczeństwo".Split('|'),
            ["Movement Mods"] = "Movimiento|Déplacement|Bewegung|移動|Movimento|Movimento|Beweging|Движение|Ruch".Split('|'),
            ["Competitive"] = "Competitivo|Compétition|Wettkampf|競技|Competitivo|Competitivo|Competitief|Соревнования|Rywalizacja".Split('|'),
            ["Advantage Mods"] = "Ventajas|Avantages|Vorteile|アドバンテージ|Vantaggi|Vantagens|Voordelen|Преимущества|Ułatwienia".Split('|'),
            ["Visual Mods"] = "Efectos visuales|Effets visuels|Grafik|視覚効果|Effetti visivi|Efeitos visuais|Beeld|Графика|Grafika".Split('|'),
            ["Fun Mods"] = "Diversión|Divertissement|Spaß|お楽しみ|Divertimento|Diversão|Plezier|Развлечения|Zabawa".Split('|'),
            ["Sound Mods"] = "Sonido|Son|Ton|サウンド|Audio|Som|Geluid|Звук|Dźwięk".Split('|'),
            ["Music Player"] = "Reproductor de música|Lecteur de musique|Musikplayer|音楽プレーヤー|Lettore musicale|Reprodutor de música|Muziekspeler|Музыка|Odtwarzacz muzyki".Split('|'),
            ["Achievements"] = "Logros|Succès|Erfolge|実績|Obiettivi|Conquistas|Prestaties|Достижения|Osiągnięcia".Split('|'),
            ["Credits"] = "Créditos|Crédits|Mitwirkende|クレジット|Crediti|Créditos|Auteurs|Авторы|Autorzy".Split('|'),
            ["Exit Settings"] = "Salir de ajustes|Quitter les paramètres|Einstellungen verlassen|設定を閉じる|Esci dalle impostazioni|Sair das configurações|Instellingen sluiten|Выйти из настроек|Zamknij ustawienia".Split('|'),
            ["Menu Settings"] = "Ajustes del menú|Paramètres du menu|Menüeinstellungen|メニュー設定|Impostazioni menu|Configurações do menu|Menu-instellingen|Настройки меню|Ustawienia menu".Split('|'),
            ["Keyboard Settings"] = "Ajustes del teclado|Paramètres du clavier|Tastatureinstellungen|キーボード設定|Impostazioni tastiera|Configurações do teclado|Toetsenbordinstellingen|Настройки клавиатуры|Ustawienia klawiatury".Split('|'),
            ["Category Settings"] = "Ajustes de categorías|Paramètres des catégories|Kategorieeinstellungen|カテゴリ設定|Impostazioni categorie|Configurações de categorias|Categorie-instellingen|Настройки категорий|Ustawienia kategorii".Split('|'),
            ["Keybind Settings"] = "Atajos de teclado|Raccourcis clavier|Tastenbelegung|キー割り当て|Scorciatoie|Atalhos|Sneltoetsen|Назначение клавиш|Skróty klawiszowe".Split('|'),
            ["Change Menu Language"] = "Idioma del menú|Langue du menu|Menüsprache|メニュー言語|Lingua del menu|Idioma do menu|Menutaal|Язык меню|Język menu".Split('|'),
            ["Return"] = "Volver|Retour|Zurück|戻る|Indietro|Voltar|Terug|Назад|Wróć".Split('|'),
            ["Disconnect"] = "Desconectar|Déconnexion|Trennen|切断|Disconnetti|Desconectar|Verbinding verbreken|Отключиться|Rozłącz".Split('|'),
        };

        public static string MenuLabel(string input, int index, Action<string> ready)
        {
            if (index < 1 || index > 9 || string.IsNullOrWhiteSpace(input)) return input;
            int start = 0;
            while (start < input.Length && input[start] == '<')
            {
                int end = input.IndexOf('>', start);
                if (end < 0) return input;
                start = end + 1;
            }
            int stop = input.IndexOf('<', start);
            string key = (stop < 0 ? input[start..] : input[start..stop]).Trim();
            if (key.Length == 0 || !Regex.IsMatch(key, "[a-zA-Z]")) return input;
            int offset = input.IndexOf(key, start, StringComparison.Ordinal);
            string Format(string value) => input[..offset] + value + input[(offset + key.Length)..];
            if (labels.TryGetValue(key, out var row)) return Format(row[index - 1]);
            string translated = TranslateText(key, value => ready?.Invoke(Format(value)));
            return Format(translateCache.TryGetValue(key, out var cached) ? cached : translated);
        }

        public static void ResetLanguageState()
        {
            revision++;
            nextRequestTime = 0;
            listeners.Clear();
            waitingForTranslate.Clear();
            translateCache.Clear();
            nextRetryTime.Clear();
            loggedFailures.Clear();
        }

        public static string TranslateText(string input, Action<string> onTranslated = null)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(language) || language == "en")
                return input;

            if (translateCache.TryGetValue(input, out var text))
                return text;

            if (waitingForTranslate.ContainsKey(input))
            {
                if (onTranslated != null) listeners[input] += onTranslated;
                return input;
            }

            if (nextRetryTime.TryGetValue(input, out float nextRetry) && Time.unscaledTime < nextRetry)
                return input;

            if (CoroutineManager.instance == null) return input;
            listeners[input] = onTranslated;
            waitingForTranslate[input] = Time.unscaledTime;
            CoroutineManager.instance.StartCoroutine(GetTranslation(input));
            return input;
        }

        private static IEnumerator GetTranslation(string text)
        {
            int requestRevision = revision;
            string fileName = GetSHA256(text) + ".txt";
            string directoryPath = $"{PluginInfo.BaseDirectory}/TranslationData{language.ToUpper()}";

            string filePath = Path.Combine(directoryPath, fileName);
            string translation = null;
            try
            {
                if (File.Exists(filePath)) translation = File.ReadAllText(filePath);
            }
            catch (Exception e) { LogManager.LogError(e.Message); }

            if (string.IsNullOrWhiteSpace(translation))
            {
                float scheduled = Mathf.Max(nextRequestTime, Time.unscaledTime);
                nextRequestTime = scheduled + TranslationRequestInterval;
                if (scheduled > Time.unscaledTime) yield return new WaitForSecondsRealtime(scheduled - Time.unscaledTime);
                if (requestRevision != revision) yield break;
                string cleanText = text[..Mathf.Min(text.Length, 4096)];

                string cleanLang = Regex.Replace(language, @"[^a-zA-Z0-9]", "");
                cleanLang = cleanLang[..Mathf.Min(cleanLang.Length, 6)];

                string url =
                    "https://translate.googleapis.com/translate_a/single" +
                    "?client=gtx" +
                    "&sl=en" +
                    $"&tl={cleanLang}" +
                    "&dt=t" +
                    $"&q={UnityWebRequest.EscapeURL(cleanText)}";

                using UnityWebRequest request = UnityWebRequest.Get(url);
                request.timeout = 8;

                yield return request.SendWebRequest();
                if (requestRevision != revision) yield break;

                if (request.result == UnityWebRequest.Result.Success)
                {
                    try
                    {
                        var parsed = JsonConvert.DeserializeObject<List<object>>(request.downloadHandler.text);
                        var sentences = parsed[0] as JArray;

                        StringBuilder sb = new StringBuilder();

                        foreach (var sentence in sentences)
                            sb.Append(sentence[0]);

                        translation = sb.ToString();

                        Directory.CreateDirectory(directoryPath);
                        File.WriteAllText(filePath, translation);
                    }
                    catch (Exception e)
                    {
                        LogTranslationFailure(text, $"parse error: {e.Message}");
                    }
                }
                else
                    LogTranslationFailure(text, request.error);
            }
            waitingForTranslate.Remove(text);
            listeners.TryGetValue(text, out var onTranslated);
            listeners.Remove(text);

            if (string.IsNullOrEmpty(translation))
                yield break;

            nextRetryTime.Remove(text);

            if (translateCache.Count >= MaxCachedTranslations)
            {
                string evicted = null;
                foreach (string evictKey in translateCache.Keys)
                {
                    evicted = evictKey;
                    break;
                }
                translateCache.Remove(evicted);
            }

            translateCache[text] = translation;
            onTranslated?.Invoke(translation);
        }

        private static void LogTranslationFailure(string text, string error)
        {
            waitingForTranslate.Remove(text);
            nextRetryTime[text] = Time.unscaledTime + TranslationRetryDelay;

            string key = $"{language}:{GetSHA256(text)}";
            if (loggedFailures.Add(key))
                LogManager.LogError($"Translation request failed: {error}");
        }
    }
}
