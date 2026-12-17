PRIVACY POLICY FOR STILO OFFICE by Passaro Francesco Paolo - DigitalSolutions.it
Last Updated: December 17, 2026

1. INTRODUCTION
Welcome to Stilo Office ("the Application"), a lightweight, free, and open-source office suite distributed under the MIT License. We respect your privacy and are committed to protecting your personal data. Because Stilo Office is designed as a local-first desktop application, it processes your files and data directly on your device.

This Privacy Policy explains how Stilo Office handles information when you install and use the Application on Windows, Linux, or macOS.

2. DATA COLLECTION AND TELEMETRY
Stilo Office does NOT collect, track, transmit, or sell any personal data, usage analytics, or telemetry to the developers or any third parties. 
- Your documents (Writer, Calc, Presentations, PDF, Diagrams, Images, Calendar, and Project `.sprj` files) remain strictly on your local machine unless you explicitly choose to export, print, or share them.
- The Application does not use tracking cookies, advertising identifiers, or background analytics services.

3. LOCAL STORAGE AND SAVED CONNECTIONS
To provide its features, Stilo Office stores certain configuration and operational data locally on your device:
- Application Preferences: Language settings, recent files list, UI preferences, and saved views.
- External Service Connections: If you configure external integrations under Settings -> Connections (such as Azure DevOps), the entire list—including connection names and authentication tokens—is stored locally in a single encrypted file tied specifically to your operating system user account (e.g., Windows account). The developers have no access to these credentials.

4. EXTERNAL INTEGRATIONS (AZURE DEVOPS)
If you choose to use the Azure DevOps synchronization or selective import features in the Project module:
- The Application connects directly from your device to the Azure DevOps endpoint you specify, using the credentials you provide.
- Data transfer occurs exclusively between your computer and your designated server (import is read-only on the server).
- Any data processed by Azure DevOps is governed by Microsoft's privacy policies and your organization's terms, not this Privacy Policy.

5. LOCAL HTTP SERVER AND EMBEDDED WEBVIEW
Stilo Office hosts its Blazor-based modules (Writer, Calc, Presentations, PDF, Diagrams) inside a native WebView (WebView2 on Windows, WebKitGTK on Linux, WKWebView on macOS) powered by a local HTTP server.
- This local server listens exclusively on your machine's loopback interface (`127.0.0.1`) and is not exposed to the internet or your local network.
- No document content is transmitted externally through this local server.

6. MCP SERVER FOR AI ASSISTANTS (OPTIONAL)
Stilo Office includes an optional Model Context Protocol (MCP) server allowing AI assistants (such as Claude or other MCP clients) to interact with the Application.
- Disabled by Default: The MCP server is turned off by default and must be explicitly enabled by the user in Settings -> MCP.
- Local Only: When enabled, it listens exclusively on `127.0.0.1` (default port 8765) and requires a Bearer token for authentication.
- Security & Logging: You control permissions per category (Read, Write, Delete, System) and restrict file access to specific allowed folders (Documents, Pictures, Downloads by default). Every call made to the MCP server is logged locally for your audit.
- Third-Party AI Notice: If you connect a cloud-based AI assistant to the local MCP server, any document content or image data requested by that client may be transmitted to the AI provider's servers. Please review the privacy policy of your chosen AI assistant before granting it access.

7. FILE ASSOCIATIONS AND OPERATING SYSTEM PERMISSIONS
During the first-run wizard or via system settings, you may choose to associate specific file extensions (e.g., `.docx`, `.xlsx`, `.pptx`, `.pdf`) with Stilo Office. The Application only accesses files that you explicitly open, save, or allow via the MCP folder restrictions.

8. UPDATES AND INSTALLERS
Installers and releases are built with Velopack and distributed via GitHub Releases. Checking for or downloading updates connects directly to GitHub's servers. No personal user data is sent to the developers during this process.

9. OPEN SOURCE AND SECURITY
Stilo Office is open-source software (MIT License). You are welcome to inspect the source code on GitHub to verify its privacy and security practices:
- Repository: https://github.com/francescopaolopassaro/Stilo.Office
- Security Reporting: Please refer to SECURITY.md in the repository to report vulnerabilities.

10. CHANGES TO THIS POLICY
Because Stilo Office is currently under active development (v0.1.6 beta), features and this Privacy Policy may be updated over time. Any changes will be reflected by updating the "Last Updated" date at the top of this file and included in future releases.

11. CONTACT INFORMATION
For questions, bug reports, or privacy inquiries regarding Stilo Office:
- Website: https://stilo.digitalsolutions.it
- GitHub Issues: https://github.com/francescopaolopassaro/Stilo.Office/issues
