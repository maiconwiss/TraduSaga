[PT](SECURITY.md) | [EN](SECURITY.en.md) | [ES](SECURITY.es.md)

# Security Policy

## Reporting a vulnerability

Do not publish exploitable details of a vulnerability in a public issue.

Use GitHub's **Private vulnerability reporting** feature for this repository, which is enabled. If it is unavailable, contact the project owner, Maicon Wissmann, through GitHub and request a secure way to share the details. Do not publish exploitable details in a public issue.

When possible, include:
- affected version/commit;
- operating system and required conditions;
- minimal reproduction steps;
- observed impact;
- logs or proof of concept without personal data, credentials, or real secrets.

## Timing and coordination

The maintainer will acknowledge receipt as soon as possible, investigate the report, and coordinate a fix and responsible disclosure. There is no formal SLA published at this time.

## Scope

The scope includes the TraduSaga application, its code, build scripts, workflows, and official artifacts. Vulnerabilities in external services or third-party libraries should be reported to their respective maintainers, while also informing them of the impact on TraduSaga.

## Best practices

- Never send passwords, tokens, API keys, or certificates in issues/PRs.
- Do not disable antivirus, Smart App Control, SmartScreen, UAC, or other Windows controls to run the application.
- Download releases only from a verifiable official channel.
