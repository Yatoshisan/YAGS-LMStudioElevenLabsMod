using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using ChatGPTUtility;
using Crosstales.RTVoice.Azure;
using Crosstales.RTVoice.Model;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Audio;

namespace LMStudioElevenLabs
{
    // ── LM Studio ─────────────────────────────────────────────────────────────
    //
    // Prefix forces the ChatGPT branch in Init so _chat is initialised with
    // initialToken. Postfix then overwrites the URI, model, and auth headers.

    [HarmonyPatch(typeof(ChatGPTConversation), "Init")]
    static class PatchInit
    {
        static void Prefix(ref ChatGPTConversation.Model currentAIModel)
        {
            currentAIModel = ChatGPTConversation.Model.ChatGPT;
        }

        static void Postfix(ChatGPTConversation __instance)
        {
            const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;
            var t = typeof(ChatGPTConversation);

            t.GetField("_uri", F).SetValue(__instance, Plugin.LMStudioUrl.Value);
            t.GetField("_selectedModel", F).SetValue(__instance, Plugin.LMStudioModel.Value);
            t.GetField("_reqHeaders", F).SetValue(__instance,
                new List<(string, string)>
                {
                    ("Authorization", "Bearer lm-studio"),
                    ("Content-Type", "application/json")
                });

            Plugin.Log.LogInfo($"[AI] Game's built-in system prompt:\n{__instance._initialPrompt}");

            if (!string.IsNullOrWhiteSpace(Plugin.SystemPrompt.Value))
            {
                // Only replace the personality paragraph; keep the JSON format block the game
                // needs to parse responses. The JSON block always starts with "All reply should".
                const string jsonMarker = "All reply should";
                string original = __instance._initialPrompt;
                int jsonStart = original.IndexOf(jsonMarker, StringComparison.Ordinal);

                string merged = jsonStart >= 0
                    ? Plugin.SystemPrompt.Value.TrimEnd() + "\n" + original.Substring(jsonStart)
                    : Plugin.SystemPrompt.Value;

                __instance._initialPrompt = merged;
                __instance.ResetChat(merged);
                Plugin.Log.LogInfo($"[AI] Using custom personality + original JSON block.");
            }

            Plugin.Log.LogInfo($"[LMStudio] Redirected to {Plugin.LMStudioUrl.Value}");
        }
    }

    // ── ElevenLabs: replace VoiceProviderAzure.speak ─────────────────────────
    //
    // speak(Wrapper, bool) is the private coroutine called by both Speak() and
    // SpeakNative(). Replacing it here covers both paths and keeps RTVoice's
    // event system (and therefore SALSA lip-sync) intact because we still call
    // playAudioFile via reflection at the end.

    [HarmonyPatch]
    static class PatchSpeak
    {
        static MethodBase TargetMethod() =>
            AccessTools.Method(typeof(VoiceProviderAzure), "speak",
                new[] { typeof(Wrapper), typeof(bool) });

        static bool Prefix(VoiceProviderAzure __instance, Wrapper wrapper, bool isNative,
            ref IEnumerator __result)
        {
            __result = ElevenLabs.SpeakCoroutine(__instance, wrapper, isNative);
            return false;
        }
    }

    // ── ElevenLabs: replace VoiceProviderAzure.Generate ──────────────────────
    //
    // Generate() pre-bakes audio to a file without playing it.
    // It ends with processAudioFile() instead of playAudioFile().

    [HarmonyPatch(typeof(VoiceProviderAzure), "Generate")]
    static class PatchGenerate
    {
        static bool Prefix(VoiceProviderAzure __instance, Wrapper wrapper,
            ref IEnumerator __result)
        {
            __result = ElevenLabs.GenerateCoroutine(__instance, wrapper);
            return false;
        }
    }

    // ── ElevenLabs implementation ─────────────────────────────────────────────

    static class ElevenLabs
    {
        // Reflected once and cached
        static MethodInfo _onSpeakAudioGenerationStart;
        static MethodInfo _onSpeakStart;
        static MethodInfo _onSpeakComplete;
        static MethodInfo _processAudioFile;
        static FieldInfo  _silence;
        static PropertyInfo _wrapperSource;
        static bool       _ready;

        static void Init(object instance)
        {
            if (_ready) return;
            _ready = true;
            var flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            Type t = instance.GetType();
            _onSpeakAudioGenerationStart = AccessTools.Method(t, "onSpeakAudioGenerationStart");
            _onSpeakStart                = AccessTools.Method(t, "onSpeakStart");
            _onSpeakComplete             = AccessTools.Method(t, "onSpeakComplete");
            _processAudioFile            = AccessTools.Method(t, "processAudioFile");
            _silence                     = AccessTools.Field(t, "silence");
            _wrapperSource               = typeof(Wrapper).GetProperty("Source", flags);

            Plugin.Log.LogInfo($"[ElevenLabs] Reflection: onSpeakStart={_onSpeakStart != null}, " +
                $"onSpeakComplete={_onSpeakComplete != null}, wrapperSource={_wrapperSource != null}");
        }

        public static IEnumerator SpeakCoroutine(VoiceProviderAzure instance, Wrapper wrapper, bool isNative)
        {
            if (wrapper == null || string.IsNullOrEmpty(wrapper.Text)) yield break;
            Init(instance);

            _silence?.SetValue(instance, false);
            if (!isNative)
                _onSpeakAudioGenerationStart?.Invoke(instance, new object[] { wrapper });

            string outputFile = Path.Combine(Application.temporaryCachePath, wrapper.Uid + ".mp3");
            yield return FetchAudio(wrapper.Text, outputFile);
            if (!File.Exists(outputFile)) yield break;

            // Load the MP3 into an AudioClip via Unity's web request
            string fileUrl = "file:///" + outputFile.Replace('\\', '/');
            UnityWebRequest audioReq = UnityWebRequestMultimedia.GetAudioClip(fileUrl, AudioType.MPEG);
            yield return audioReq.SendWebRequest();

            if (audioReq.result != UnityWebRequest.Result.Success)
            {
                Plugin.Log.LogError($"[ElevenLabs] Failed to load AudioClip: {audioReq.error}");
                audioReq.Dispose();
                yield break;
            }

            AudioClip clip = DownloadHandlerAudioClip.GetContent(audioReq);
            audioReq.Dispose();

            AudioSource source = _wrapperSource?.GetValue(wrapper) as AudioSource;
            if (source == null)
            {
                Plugin.Log.LogError("[ElevenLabs] Could not get AudioSource from Wrapper — check Wrapper.Source property name.");
                yield break;
            }

            source.clip = clip;
            _onSpeakStart?.Invoke(instance, new object[] { wrapper });
            source.Play();

            while (source.isPlaying)
                yield return null;

            _onSpeakComplete?.Invoke(instance, new object[] { wrapper });
            Plugin.Log.LogInfo("[ElevenLabs] Playback complete.");
        }

        public static IEnumerator GenerateCoroutine(VoiceProviderAzure instance, Wrapper wrapper)
        {
            if (wrapper == null || string.IsNullOrEmpty(wrapper.Text)) yield break;
            Init(instance);

            _silence?.SetValue(instance, false);
            _onSpeakAudioGenerationStart?.Invoke(instance, new object[] { wrapper });

            string outputFile = Path.Combine(Application.temporaryCachePath, wrapper.Uid + ".mp3");
            yield return FetchAudio(wrapper.Text, outputFile);
            if (!File.Exists(outputFile)) yield break;

            _processAudioFile?.Invoke(instance, new object[] { wrapper, outputFile });
        }

        static IEnumerator FetchAudio(string text, string outputFile)
        {
            string apiKey  = Plugin.ElevenLabsApiKey.Value;
            string voiceId = Plugin.ElevenLabsVoiceId.Value;
            string modelId = Plugin.ElevenLabsModelId.Value;

            if (string.IsNullOrEmpty(apiKey) || string.IsNullOrEmpty(voiceId))
            {
                Plugin.Log.LogError("[ElevenLabs] ApiKey or VoiceId not set — " +
                    "edit BepInEx/config/com.mod.lmstudio-elevenlabs.cfg");
                yield break;
            }

            string body = $"{{\"text\":{Esc(text)},\"model_id\":\"{modelId}\"}}";
            string url  = $"https://api.elevenlabs.io/v1/text-to-speech/{voiceId}";

            UnityWebRequest req = new UnityWebRequest(url, "POST");
            req.uploadHandler   = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("xi-api-key",    apiKey);
            req.SetRequestHeader("Content-Type",  "application/json");
            req.SetRequestHeader("Accept",        "audio/mpeg");

            yield return req.SendWebRequest();

            if (req.result == UnityWebRequest.Result.Success)
            {
                File.WriteAllBytes(outputFile, req.downloadHandler.data);
                Plugin.Log.LogInfo($"[ElevenLabs] Audio received ({req.downloadHandler.data.Length} bytes)");
            }
            else
            {
                Plugin.Log.LogError($"[ElevenLabs] {req.error} — {req.downloadHandler.text}");
            }

            req.Dispose();
        }

        static string Esc(string s) =>
            "\"" + s.Replace("\\", "\\\\")
                    .Replace("\"",  "\\\"")
                    .Replace("\n",  "\\n")
                    .Replace("\r",  "\\r")
                    .Replace("\t",  "\\t") + "\"";
    }
}
