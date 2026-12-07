[PT](PRIVACY.md) | [EN](PRIVACY.en.md) | [ES](PRIVACY.es.md)

# Privacy Policy — TraduSaga

**Status:** draft based on static code inspection of the `main` checkout on 2026-11-21 (commit `9b794fd0298cf330495fce65a3bd8d4859b376f4`). It must be reviewed by the maintainer before being treated as a definitive statement.

## Data processed locally

- The application captures the screen or a selected area to recognize text.
- OCR recognition and auxiliary processing take place on the device using local/Windows components.
- The application maintains local settings, preferences, and a translation cache.
- The application writes logs to `%LOCALAPPDATA%\TraduSaga\Logs`. In Release builds, `log.txt` receives Warning-level events and above, with daily rotation and retention of up to 10 files. In Debug builds, `trace.txt` is also created; it receives Verbose events and has no configured retention limit. An audit of all logging points is still pending to determine whether any text data may be recorded. Logs remain after the application is closed; to remove them, close the application and delete that folder.

## Data sent to external services

Text recognized through capture/OCR may be sent to the selected translation provider. The reviewed code contains the following destinations:

| Provider | Identified host(s) | Data sent |
|---|---|---|
| Google | `translate.googleapis.com`, `clients5.google.com` | Text to translate and language codes |
| DeepL | `api-free.deepl.com` or `api.deepl.com` | Text, languages, and API key in the authorization header |
| Yandex | `translate.api.cloud.yandex.net` | Text, languages, and API key in the authorization header |

The application presents a provider-specific consent window. The default option is `Unknown`; without authorization, sending should not proceed. The user can allow, deny, or cancel and can change/clear the state in settings. The consent window displays a link to the provider's privacy policy.

Provider policies:
- [Google Privacy Policy](https://policies.google.com/privacy)
- [DeepL Privacy Policy](https://www.deepl.com/privacy)
- [Yandex Privacy Policy](https://yandex.com/legal/confidential/)

Transmission depends on the selected provider and the user's decision. The provider's policy and account/API terms also apply to submitted content.

## API keys

DeepL and Yandex keys are stored in local files under `%LOCALAPPDATA%\TraduSaga\Secrets` and protected by Windows DPAPI with `CurrentUser` scope. They are sent to the corresponding service only as request authorization credentials. Do not include API keys in issues, logs, commits, or shared configuration files.

## Windows changes

The application may offer to install official Windows language capabilities for OCR and TTS. The code uses `Get-WindowsCapability` and `Add-WindowsCapability` through PowerShell and requests elevation via UAC (`runas`). The interface displays a prompt before installation. Installation is optional and may require components obtained through Windows' own servicing mechanism. The application must not install these capabilities silently.

## Telemetry

Static inspection of the application code in this checkout did not identify a TraduSaga-owned telemetry endpoint. This is not a guarantee that all components, dependencies, or versions lack telemetry; analysis of dependencies and distributed binaries is still pending.

## Update checks

At each startup, the application queries GitHub's public API `https://api.github.com/repos/maiconwiss/TraduSaga/releases/latest` to check for a newer stable version. The request transmits normal HTTP connection metadata to GitHub, such as the IP address; it does not include recognized/captured text, settings, or API keys. The application does not download or install updates automatically. If a new version is available, the user can open the official Releases page to download it manually.

## Retention and deletion

- Text sent to external providers is subject to those providers' policies and terms.
- The user can remove local logs after closing the application and deleting `%LOCALAPPDATA%\TraduSaga\Logs`.
- Stored keys can be removed using the deletion options in the application settings or by removing their respective local records.
- Removal of local settings must be documented in the distributed version.

## Contact and review

This policy must be updated whenever new providers, endpoints, telemetry, downloads, services, or integrations are added. The final version must include its effective date and identify Maicon Wissmann as the contact through GitHub.
