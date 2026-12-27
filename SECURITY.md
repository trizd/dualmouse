# Security Policy

## Scope and threat model

DualMouse is a local, offline Windows desktop utility. It does not send telemetry, perform background network requests, or check for updates. The only network action is opening `https://dualmouse.com/` in your default browser when you explicitly click the website link.

Local settings are stored in `%LOCALAPPDATA%\DualMouse\` (`config.json` and `language.txt`). Windows device paths inside `config.json` may contain hardware instance identifiers—redact them before sharing publicly.

If the main file is missing or invalid, DualMouse tries the previous valid version in `config.json.bak`. An explicit empty device list stays empty. Up to five damaged copies are kept locally as `config.json.corrupt-*.bak`. Backups may also contain hardware identifiers. Redact them before sharing.

## Supported versions

| Version | Supported |
| --- | --- |
| 0.2.x | Yes |
| < 0.2 | No |

## Reporting a vulnerability

Please **do not** open a public issue for security vulnerabilities. Report them privately through [GitHub Security Advisories](https://github.com/trizd/dualmouse/security/advisories/new) with:

- A description of the issue and potential impact
- Steps to reproduce
- Your DualMouse and Windows versions

We will acknowledge reports and coordinate a fix before public disclosure.
