# Security and release status

**Unsigned beta.** Earlier development executables triggered a Huorong Trojan/Ursnifk detection. Those executables are excluded. The detection has not been adjudicated by the vendor. The current design keeps the third-party database separate and checks its size and SHA-256 before parsing. A successful build or a lack of further alerts cannot establish a false positive. The earlier alert remains unresolved. This build has not been validated on another computer or a clean Windows installation. Treat it as experimental. For wider distribution, first resolve the alert and validate on a clean Windows system.

Keep antivirus protection enabled. If a file is blocked, stop, retain the alert and quarantine, and report the release version, detection label and hash privately. Do not restore blocked binaries or add exclusions. Do not publish real paths, credentials or user data.

Use a trusted, non-shared installation directory. The UI and icon are embedded. No privileged helper is shipped. The main process refuses elevated operation. Hashes are integrity checks and do not authenticate a compromised download. Files are unsigned.

Deletion is irreversible. The scanner rejects protected or unverified targets. Final checks compare file identity, timestamps, size, resolved path and link count through an exclusive file handle. Directories are never recursively deleted. Only explicitly listed empty TEMP children are eligible. These checks cannot tell whether a file is personally valuable. There is no unattended deletion endpoint.

## Reporting

Use GitHub private vulnerability reporting when available. If it is unavailable, ask for a private contact without disclosing the issue publicly. Include a minimal reproduction with synthetic files only.
