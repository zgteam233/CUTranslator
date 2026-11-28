# CU Translator

CU Translator is a BepInEx 5 plugin for **Casualties Unknown**. It translates English text shown by Unity TextMeshPro UI into Simplified Chinese at runtime, using a local LM Studio server. It does not modify the game or mod files.

## What it supports

- Text assigned to Unity `TMP_Text` components through either the `text` property or `SetText(...)` while the game is running, including text added by enabled mods. Text seen before LM Studio finishes connecting is retried once the model is ready.
- Latin-script text intended to be English; existing Chinese, non-Latin letters, FPS counters, standalone common unit measurements (including SI, pressure, temperature, speed, energy, and data units), and standalone ECG lead labels (`I`, `II`, `III`, `aVL`, `aVR`, `aVF`, `V1`–`V6`) are not sent as translatable content. Unit measurements and ECG lead labels embedded in English sentences are protected and kept unchanged. Rich-text tags, placeholders, HTML entities, printf-style format tokens, and line breaks are also preserved. English text assigned by the game's `Assembly-CSharp` code is skipped; this source check uses the runtime call stack and cannot distinguish a mod that writes through a vanilla game method. Text is translated only after it stays unchanged briefly, avoiding requests for rapidly changing UI. The plugin does not run a language-identification model, so other ASCII-only languages can also be sent for translation.
- Translation caching in `BepInEx/plugins/CUTranslator/Data/translations.db`.
- The OpenAI-compatible LM Studio API: `GET /v1/models` and `POST /v1/chat/completions`.

This version is a runtime UI translator, not a batch mod-file editor. The repository does not define a supported localization-file format, so it does not import, rewrite, or export JSON/CSV/XML or other mod assets.

## Setup

1. Install BepInEx 5 for Casualties Unknown and load a model in LM Studio.
2. In LM Studio, start the local server and enable its OpenAI-compatible API. The default address is `http://127.0.0.1:1234/v1`.
3. Configure the game path by copying `Directory.Build.props.example` to `Directory.Build.props` and updating `GameDir`.
4. Build with `dotnet build`. The build and launch script deploy the plugin to the single canonical directory `Casualties Unknown/BepInEx/plugins/CUTranslator/`; avoid installing another copy under the mod display name.
5. Launch the game. At startup, the plugin checks LM Studio and uses the configured model.

The generated configuration is `BepInEx/config/com.github.zgteam233.cutranslator.cfg`. The `[LM Studio]` section contains editable `BaseUrl`, `Model` (defaults to `glm-edge-4b-chat`), `System Prompt`, `Temperature` (0–2), and `Request Timeout Seconds` (10–600). The model value must match an ID returned by LM Studio's `/v1/models` endpoint. Edit the system prompt to change the instructions given to the model. Restart the game after changing these settings. Existing config files retain their current `Model` value; change it to `glm-edge-4b-chat` if you want to switch an existing installation. Model, prompt, or temperature changes use separate translation-cache entries so old translations are not reused under new instructions.

## Behavior and troubleshooting

- Translation requests run off the Unity main thread; translated text is applied on the main thread only if the UI still contains the original text.
- Markup and format tokens are replaced with temporary markers before translation, then restored only if LM Studio returns every marker exactly once and in order. If validation fails, the original UI text remains and a warning is logged.
- If the connection fails, start LM Studio's local server, check `BaseUrl`, and restart the game. If no model is loaded, load the configured model and restart. If a configured model is not listed, set `Model` to an ID shown by LM Studio's `/v1/models` endpoint.
- The first display may briefly show the source text while the local model translates it. Cached text is reused on later displays.

## Build and tests

```powershell
dotnet test Tests\CUTranslator.Translation.Tests.csproj
dotnet build
```

The plugin targets .NET Framework 4.8 and references game/BepInEx assemblies, so building the plugin requires the game's managed assemblies and a valid `Directory.Build.props`.
