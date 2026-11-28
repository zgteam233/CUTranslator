# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added
- Runtime translation of Unity TextMeshPro UI text through LM Studio's OpenAI-compatible chat completions API.
- LM Studio model discovery, automatic selection of the first loaded model, and validation of protected text-format tokens.
- Configurable LM Studio model, system prompt, temperature, and request timeout; the default model is `glm-edge-4b-chat`.
- Focused tests for English filtering and preserving formatting, placeholders, and whitespace.

### Changed
- Replaced the startup sample translation with a real connection/model check.
- Updated project documentation to describe the BepInEx runtime plugin and its supported scope.
- Unified build, launch, and release deployment under `BepInEx/plugins/CUTranslator`.

### Fixed

### Removed
