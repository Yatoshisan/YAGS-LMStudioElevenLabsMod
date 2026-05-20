# LMStudio + ElevenLabs Mod
### Yandere AI Girlfriend Simulator

Replaces the OpenAI API and Azure TTS with a local LM Studio model and ElevenLabs TTS.

---

## Requirements

- [BepInEx 5.x (win-x64)](https://github.com/BepInEx/BepInEx/releases)
- [LM Studio](https://lmstudio.ai) running locally with a model loaded and the server started
- An [ElevenLabs](https://elevenlabs.io) account and API key

---

## Installation

1. **Install BepInEx** into the game folder so it looks like this:
   ```
   BepInEx\
   winhttp.dll
   Yandere AI Girlfriend Simulator.exe
   ```

2. **Run the game once** and close it — BepInEx bootstraps itself.

3. **Copy mod files** from this folder into the game folder (merge, don't replace everything):
   ```
   BepInEx\plugins\LMStudioElevenLabsMod.dll
   BepInEx\config\com.mod.lmstudio-elevenlabs.cfg
   ```

4. **Edit the config** at `BepInEx\config\com.mod.lmstudio-elevenlabs.cfg`:
   - Set your ElevenLabs `ApiKey` and `VoiceId`
   - Set `URL` to your LM Studio server address (default `http://localhost:1234/v1/chat/completions`)
   - Optionally customise `SystemPrompt` to change her personality

5. **Start LM Studio**, load a model, and start the local server.

6. **Launch the game** — check `BepInEx\LogOutput.log` to confirm the mod loaded.

---

## Config reference

| Key | Description |
|-----|-------------|
| `[AI] SystemPrompt` | Her personality prompt. Keep it on **one line**. The game's JSON format block is appended automatically — do not include it yourself. Leave blank to use the game's default. |
| `[ElevenLabs] ApiKey` | Your ElevenLabs API key (`xi-api-key`) |
| `[ElevenLabs] VoiceId` | Voice ID from elevenlabs.io |
| `[ElevenLabs] ModelId` | `eleven_monolingual_v1`, `eleven_multilingual_v2`, or `eleven_v3` |
| `[LMStudio] URL` | Full URL to LM Studio's chat completions endpoint |
| `[LMStudio] Model` | Model name sent in requests (LM Studio usually ignores this) |

---

## Source

Source code is in the `Source\` folder. Built against .NET Framework 4.7.2 and BepInEx 5.x.
