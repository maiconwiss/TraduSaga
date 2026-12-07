[PT](CONTRIBUTING.md) | [EN](CONTRIBUTING.en.md) | [ES](CONTRIBUTING.es.md)

# How to Contribute

## Contribution process

1. Open an issue to discuss significant changes before implementing large features.
2. Create a working branch.
3. Keep changes small and clearly scoped.
4. Run restore in locked mode, build, and security tests.
5. Open a pull request with its motivation, summary, risks, tests run, and privacy/security impact.
6. Do not include binaries, models, or external tools without documenting their origin, version, hash, and license.

## Review

The current workflow runs validations on pull requests without exposing secrets. Changes to `.github/workflows`, build scripts, MSBuild projects, dependency manifests, and download/execution code require extra attention.

The project owner is Maicon Wissmann and follows contributions on GitHub. Do not claim that an independent review took place if it did not. Third-party contributions must await review by someone authorized by the project before they are incorporated. The Authors, Reviewers, and Approvers roles for signing still need to be confirmed with the SignPath Foundation.

## Dependencies and models

- Pin versions and preserve `packages.lock.json` files.
- Do not add unapproved NuGet feeds.
- Do not download or execute external binaries without a trusted origin and integrity verification.
- Record the license and attributions for every distributed resource.
- Prediction models must have identifiable origin, version, SHA-256 hash, and license.

## Security and privacy

Every change that sends data outside the device, captures the screen, modifies Windows, requests elevation, or installs components must explain the behavior and preserve explicit consent.
