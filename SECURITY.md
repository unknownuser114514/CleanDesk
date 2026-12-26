# Security and release status

**Unsigned beta.** Testing has been limited to the development PC. Other computers and clean Windows installations have not been verified. CleanDesk checks the uncompressed size and SHA-256 of the embedded Winapp2 rule data before parsing it.

Keep antivirus protection enabled. If a file is blocked, stop and keep it in quarantine. Share the release version and file hash privately when reporting a problem. Do not restore blocked binaries or add exclusions. Do not publish real paths, credentials or user data.

Use a trusted, non-shared installation directory. The UI and icon are embedded. No privileged helper is shipped. The main process refuses elevated operation. Hashes are integrity checks and do not authenticate a compromised download. Files are unsigned.

Deletion is irreversible. The scanner rejects protected or unverified targets. Final checks compare file identity, timestamps, size, resolved path and link count through an exclusive file handle. Directories are never recursively deleted. Only explicitly listed empty TEMP children are eligible. These checks cannot tell whether a file is personally valuable. There is no unattended deletion endpoint.

## Reviewing candidates

The public build accepts an optional CleanDesk.settings.txt file. Check its origin and contents before running. A custom download folder changes the scope of duplicate detection. Keep settings out of archives, version control and public reports.

The retained duplicate must still be present and both files must match their recorded content. Identical files can serve different purposes. Application names and cache timestamps are clues only. Close applications before reviewing cache groups. The program checks the whole shared group and opens all members before requesting deletion. Multiple file deletions are not a filesystem transaction. Interruption can leave a partial cache and offline resources may be lost.

## Reporting

Use GitHub private vulnerability reporting when available. If it is unavailable, ask for a private contact without disclosing the issue publicly. Include a minimal reproduction with synthetic files only.
