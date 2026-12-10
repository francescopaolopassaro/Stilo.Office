# Security Policy

## Supported versions

Stilo Office is in **beta** (0.1.x): security fixes are released for the latest version only.

| Version | Supported |
|---------|-----------|
| 0.1.x (beta) | ✅ |
| older | ❌ |

## Reporting a vulnerability

**Please do not open a public issue** for security problems.

Use GitHub's private reporting: [Report a vulnerability](https://github.com/francescopaolopassaro/Stilo.Office/security/advisories/new) (the **Security** tab of this repository). If it is not available, contact the maintainer through the contact details published on <https://stilo.digitalsolutions.it>.

Please include, if possible:
- the Stilo Office version and your operating system;
- steps to reproduce the problem and, if needed, a sample file;
- the impact you believe it could have.

You can expect a first reply within **7 days**. We will keep you informed about the fix timeline and, if you wish, credit you in the release notes.

## Good to know

- The internal HTTP server that feeds the WebView listens on **`127.0.0.1` only**: no port is exposed to the network.
- The app opens local files chosen by the user (DOCX, XLSX, PPTX, PDF, Markdown, HTML…): issues related to parsing crafted files are within the scope of this policy.
- File associations only write to the user's profile (`HKCU` on Windows, `~/.local/share` on Linux), never with administrator privileges.
- The Stilo components are separate NuGet packages: vulnerabilities that affect a single component should also be reported to the corresponding project.
