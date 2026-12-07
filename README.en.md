[PT](README.md) | [EN](README.en.md) | [ES](README.es.md)

<p align="center">
  <img src="src/TraduSaga/Resources/Icons/logo_full.png" alt="TraduSaga logo" width="240">
</p>

# TraduSaga

**Because no great story should be lost in translation.**

TraduSaga is a tool that translates text recognized on screen in RPGs and displays the result in an overlay window. The project aims to help players follow dialogue, quests, and stories even when they do not know the original language. It is designed to work without requiring changes to original game files; available features depend on the application's capabilities and configuration.

It all began while I was playing *Final Fantasy XIV*: even with advanced English, I found it difficult to fully understand the story. After looking for a tool that met this need and finding none, I decided to create a solution initially for personal use. [Read the full story of TraduSaga](docs/HISTORIA-DO-PROJETO.en.md).

TraduSaga is a Windows application in C#/.NET. It includes screen capture, optical character recognition (OCR), translation through selectable external providers, and optional read-aloud.

## In-game example

This image compares the original English dialogue with the Portuguese version during a game of *Final Fantasy XIV*.

<p align="center">
  <img src="docs/images/exemplo-traducao-final-fantasy-xiv.jpg" alt="Original English dialogue on the left; Brazilian Portuguese translation on the right in Final Fantasy XIV" width="960">
</p>

**Signing:** the project is being submitted to the SignPath Foundation. There is no SignPath signing workflow in this checkout; we will update this information when the submission progresses and a configuration or approval is confirmed.

## Features

- Continuous capture of the screen or a selected area.
- Text recognition with OCR engines, including Windows OCR and OpenCV components.
- Local auxiliary processing to evaluate and filter recognized text.
- Translation using Google Translate, DeepL, or Yandex, subject to configuration and consent.
- Translation overlay, shortcuts, and controller input support.
- Read-aloud using Windows TTS resources.

## Requirements

- Windows 10 version 2004 (build 19041) or later, as required by the project target.
- Windows x64 architecture.
- The published package must include the prediction models and required native libraries.
- Windows OCR/TTS language resources may be needed depending on the selected languages.

## Installation and use

The official Windows x64 package is available in [Downloads](#downloads). Check the release and published SHA-256 before using the file.

The intended use is to select source and target languages, choose a translation provider, allow or deny sending text to that provider, configure OCR/TTS, and start capture and translation. The interface may ask for Windows authorization to install OCR/TTS language packs; this installs official Windows capabilities and requires elevation.

## Prediction models

The build uses the five models `chi`, `eng`, `jap`, `kor`, and `rus` versioned in `models/prediction` at the repository root and publishes them alongside the application. Their internal versions and SHA-256 hashes are listed in [models/prediction/README.md](models/prediction/README.md). To use another directory, pass `-p:TraduSagaPredictionModelsPath="CAMINHO\PARA\prediction"` when running `dotnet build` or `dotnet publish`.

## Privacy

See [PRIVACY.md](PRIVACY.en.md). In short, OCR and capture run locally; when the user allows a translation provider, recognized text is sent to that service. The reviewed code contains per-provider consent and allows the user to change or withdraw that permission in settings.

## Security

See [SECURITY.md](SECURITY.en.md) to report vulnerabilities responsibly.

## License

The repository contains Apache License 2.0. The source code license does not replace the licenses for fonts, icons, models, native libraries, and third-party dependencies. See the [docs/SIGNPATH-READINESS.md](docs/SIGNPATH-READINESS.md) report.

Parts of TraduSaga were adapted from `ramjke`'s [Translumo](https://github.com/ramjke/Translumo), distributed under Apache License 2.0.

## Code signing

There is no SignPath signing workflow in this checkout's repository. The project is being submitted; do not describe executables as signed by SignPath without evidence of the signature.

After formal approval and effective configuration, update this section with the applicable statement and the actual people responsible for authorship, review, and approval, following the Foundation's guidance. See [docs/CODE-SIGNING-POLICY.md](docs/CODE-SIGNING-POLICY.en.md).

## Development

See [CONTRIBUTING.md](CONTRIBUTING.en.md). The build uses .NET 8 and `packages.lock.json` files must be restored in locked mode (`--locked-mode`).

## Downloads

Download **TraduSaga 1.2.0 for Windows x64** from the [GitHub release](https://github.com/maiconwiss/TraduSaga/releases/tag/v1.2.0) or directly from the [ZIP file](https://github.com/maiconwiss/TraduSaga/releases/download/v1.2.0/TraduSaga-1.2.0-win-x64.zip).

ZIP SHA-256: `4E2696A58D4F5980F5E8D21A6E6775D2DFEC4F45DA11E24598BDAE8C8D981097`.
