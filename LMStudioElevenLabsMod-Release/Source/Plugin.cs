using System;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

namespace LMStudioElevenLabs
{
    [BepInPlugin("com.mod.lmstudio-elevenlabs", "LMStudio + ElevenLabs", "1.0.0")]
    public class Plugin : BaseUnityPlugin
    {
        internal static ManualLogSource Log;

        internal static ConfigEntry<string> LMStudioUrl;
        internal static ConfigEntry<string> LMStudioModel;
        internal static ConfigEntry<string> ElevenLabsApiKey;
        internal static ConfigEntry<string> ElevenLabsVoiceId;
        internal static ConfigEntry<string> ElevenLabsModelId;
        internal static ConfigEntry<string> SystemPrompt;

        void Awake()
        {
            Log = Logger;

            LMStudioUrl = Config.Bind("LMStudio", "URL",
                "http://localhost:1234/v1/chat/completions",
                "LM Studio API endpoint — change the port if you customised it");

            LMStudioModel = Config.Bind("LMStudio", "Model",
                "local-model",
                "Model name sent in requests. LM Studio usually ignores it, but set it to match your loaded model if needed");

            ElevenLabsApiKey = Config.Bind("ElevenLabs", "ApiKey",
                "",
                "Your ElevenLabs API key (xi-api-key)");

            ElevenLabsVoiceId = Config.Bind("ElevenLabs", "VoiceId",
                "",
                "ElevenLabs voice ID — find it on the ElevenLabs website under your voice");

            ElevenLabsModelId = Config.Bind("ElevenLabs", "ModelId",
                "eleven_monolingual_v1",
                "ElevenLabs model: eleven_monolingual_v1 (English only, faster) or eleven_multilingual_v2");

            SystemPrompt = Config.Bind("AI", "SystemPrompt",
                "",
                "Override the AI's system prompt. Leave empty to use the game's built-in prompt.");

            try
            {
                new Harmony("com.mod.lmstudio-elevenlabs").PatchAll();
                Log.LogInfo("LMStudio + ElevenLabs mod loaded.");
            }
            catch (Exception ex)
            {
                Log.LogError($"Harmony PatchAll failed: {ex}");
            }
        }
    }
}
