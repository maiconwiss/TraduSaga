[PT](CODE-SIGNING-POLICY.md) | [EN](CODE-SIGNING-POLICY.en.md) | [ES](CODE-SIGNING-POLICY.es.md)

# Code signing policy

**Status:** the project is being submitted to the SignPath Foundation. There is not yet a SignPath signing workflow in the files in this checkout.

## Current status

Do not use the statement “Free code signing provided by SignPath.io, certificate by SignPath Foundation” without confirmation of formal approval and evidence that the service is actually configured for the project.

## Future scope

Only TraduSaga's own binaries, built from the source code and versioned scripts in the repository, may be submitted for signing. Third-party libraries may be included in the package, but must not be signed as if they were TraduSaga's own code.

Each release must have:
- an identifiable source tag and commit;
- an associated GitHub Actions workflow;
- the unsigned artifact stored as a workflow artifact;
- the artifact's SHA-256 hash;
- source/branch verification according to the configured SignPath policy;
- consistent product and version metadata across all first-party binaries;
- manual approval before release signing.

## Known roles

| Role | Documented status |
|---|---|
| Authors | Maicon Wissmann, project owner. |
| Reviewers | No independent reviewer is confirmed; the project owner follows the changes. |
| Approvers | Maicon Wissmann, project owner; confirm with SignPath whether this role may be combined during submission. |

Do not invent members or teams. Update this section only after confirming actual people and permissions.

## Account security

All members who join the team must use MFA on GitHub and SignPath. Secrets and tokens must exist only in GitHub Secrets/protected environments, never in code or artifacts.

## Pending configuration

After approval and creation of the organization/project in SignPath, fill in only the actual identifiers and parameters provided by the platform: organization ID, project slug, signing policy slug, artifact configuration, and API token. Restrict trusted builds to authorized branches and require manual approval for every release signing request.

## Post-approval statement

Only after formal approval, insert exactly:

> Free code signing provided by SignPath.io, certificate by SignPath Foundation

## Privacy

See [../PRIVACY.md](../PRIVACY.en.md). The final policy must also mention the policies of the external translation providers used by the application.
