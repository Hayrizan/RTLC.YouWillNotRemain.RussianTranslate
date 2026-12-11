using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using HarmonyLib;
using Newtonsoft.Json;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RTLC.YouWillNotRemain.RussianTranslate
{
    [BepInPlugin(Id, "RTLC — You Will (Not) Remain Russian Translation", "1.2.4")]
    [BepInProcess("You Will (Not) Remain.exe")]
    public sealed class Plugin : BaseUnityPlugin
    {
        public const string Id = "rtlc.youwillnotremain.russiantranslate";
        private static Plugin instance;
        private Dictionary<string, string> translations;
        private LanaTypography typography;
        private Harmony harmony;
        private readonly PixelSigns pixelSigns = new PixelSigns();

        private void Awake()
        {
            try
            {
                var folder = Path.GetDirectoryName(Info.Location);
                translations = JsonConvert.DeserializeObject<Dictionary<string, string>>(
                    File.ReadAllText(Path.Combine(folder, "ru.json")));
                if (translations == null || translations.Count == 0)
                    throw new InvalidDataException("ru.json is empty.");

                typography = new LanaTypography(Path.Combine(folder, "lana-pixel-11px-square.ttf"), translations.Values);
                instance = this;
                harmony = new Harmony(Id);
                harmony.CreateClassProcessor(typeof(DialoguePatch)).Patch();
                SceneManager.sceneLoaded += LocalizeScene;
                var active = SceneManager.GetActiveScene();
                if (active.isLoaded)
                    LocalizeScene(active, LoadSceneMode.Single);
                Logger.LogInfo($"Loaded {translations.Count} Russian translations ({typography.Family}).");
            }
            catch (Exception error)
            {
                OnDestroy();
                Logger.LogError($"Russian translation not enabled: {error}");
            }
        }

        private void OnDestroy()
        {
            if (instance != this)
                return;
            SceneManager.sceneLoaded -= LocalizeScene;
            harmony?.UnpatchSelf();
            typography?.Dispose();
            pixelSigns.Dispose();
            instance = null;
        }

        private bool TryTranslate(string source, out string translated)
        {
            translated = source;
            if (string.IsNullOrWhiteSpace(source))
                return false;

            var normalized = source.Replace("\r\n", "\n").Replace('\r', '\n').Trim();
            return translations.TryGetValue(SourceHash(normalized), out translated);
        }

        private static string SourceHash(string value)
        {
            using (var sha = SHA256.Create())
            {
                var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(value));
                const string digits = "0123456789abcdef";
                var hex = new char[bytes.Length * 2];
                for (var i = 0; i < bytes.Length; i++)
                {
                    hex[i * 2] = digits[bytes[i] >> 4];
                    hex[i * 2 + 1] = digits[bytes[i] & 15];
                }
                return new string(hex);
            }
        }

        private void LocalizeScene(Scene scene, LoadSceneMode mode)
        {
            var roots = scene.GetRootGameObjects();
            pixelSigns.Apply(roots);
            foreach (var root in roots)
            {
                foreach (var label in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    typography.Apply(label);
                    if (!TryTranslate(label.text, out var translated))
                        continue;

                    label.text = translated;
                    if (scene.buildIndex == 0)
                        FitMenuColumn(label);
                }
            }
        }

        private static void FitMenuColumn(TMP_Text label)
        {
            var rect = label.rectTransform;
            var panel = rect.parent?.name;
            if (label.name != "Text (TMP)" || (panel != "Controls" && panel != "Credits"))
                return;

            const float width = 8f;
            var position = rect.anchoredPosition;
            position.x -= (width - rect.rect.width) * (1f - rect.pivot.x);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
            rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 9.5f);
            rect.anchoredPosition = position;
        }

        [HarmonyPatch(typeof(Manager), nameof(Manager.DisplayText), typeof(string), typeof(DialogueNode.DIALOGUETYPE), typeof(Transform))]
        private static class DialoguePatch
        {
            private static void Prefix(Manager __instance, ref string __0, DialogueNode.DIALOGUETYPE __1)
            {
                if (instance == null || !instance.TryTranslate(__0, out var translated))
                    return;

                switch (__1)
                {
                    case DialogueNode.DIALOGUETYPE.TextBox:
                        instance.typography.Apply(__instance.textBoxContents);
                        break;
                    case DialogueNode.DIALOGUETYPE.SpeechBubble:
                        instance.typography.Apply(__instance.speechBubbleContents);
                        break;
                    case DialogueNode.DIALOGUETYPE.RadioText:
                        instance.typography.Apply(__instance.radioTextContents);
                        break;
                }
                __0 = translated;
            }
        }
    }
}
