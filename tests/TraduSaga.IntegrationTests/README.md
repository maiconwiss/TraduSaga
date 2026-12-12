# TraduSaga integration tests

The headless pipeline suite runs with deterministic OCR lines, capture frames, consent prompts, translators, and TTS. It requires no API key, network access, game, desktop session, or Windows OCR language pack.

Run the headless suite:

```powershell
dotnet test tests\TraduSaga.IntegrationTests\TraduSaga.IntegrationTests.csproj --configuration Release --no-restore -p:SkipPredictionModelCopy=true --filter "Category!=WindowsNative"
```

The `WindowsNative` category exercises the real Windows OCR adapter. It generates a bitmap at runtime from the project-authored phrase `The lantern keeper waits beside the ancient gate.` using an installed system font. No image file, third-party text, personal data, downloaded model, or OCR resource is added to the repository. The test skips when the Windows `en-US` OCR recognizer is unavailable.

Run that category separately on a Windows machine with the `en-US` OCR recognizer installed:

```powershell
dotnet test tests\TraduSaga.IntegrationTests\TraduSaga.IntegrationTests.csproj --configuration Release --no-restore -p:SkipPredictionModelCopy=true --filter "Category=WindowsNative"
```
