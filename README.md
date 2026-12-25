# 清屿 · CleanDesk

A portable disk cleanup utility for Windows x64. CleanDesk groups files by application and risk, explains what each group contains, and lets you review individual paths before deleting anything. The interface is in Simplified Chinese.

[中文说明](README.zh-CN.md) · [Privacy](PRIVACY.md) · [Security](SECURITY.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)

**1.7.1 beta 2 · Prerelease.** An earlier development build triggered an antivirus alert. See the security notes before testing. Keep antivirus protection enabled. The executables are unsigned.

CleanDesk is a personal open-source project targeting Windows 10 and 11 x64. Testing has been limited to the development PC. Other machines and clean Windows installations have not been verified.

## Run

Target Windows 10 or 11 x64 with .NET Framework 4.8 and WPF. Extract the full portable archive to a trusted directory. Keep CleanDesk.exe and Winapp2.ini together. Launch CleanDesk.exe as a standard user. No separate scanning utilities, Python, service or network connection are required.

1. Select 快速扫描 for routine checks or 深度扫描 to traverse accessible fixed drives. Click 开始扫描.
2. Open 扫描明细 for coverage and unreadable locations. No elevation is requested. Both scans include the current account’s %TEMP% folder.
3. Review the risk group and explanation. Double-click a row for individual files. Everything starts unchecked. Bulk selection skips cautious and protected entries.
4. **核对并永久删除 permanently deletes the confirmed items without using the Recycle Bin.** Review every path. Cancel if a file is unfamiliar, in use, or needed for troubleshooting.

File sizes are logical bytes. Protected items are informational. Missing installation records do not establish that an application was uninstalled. Steam and standard save locations have partial coverage. There is no comprehensive game manifest. No registry cleanup is performed.

## Boundaries

- Quick and deep scans group accessible files under the user's standard %TEMP% folder in one 建议清理 row, including nested files. There is no minimum file age or required extension. Expand the row to inspect protected files. Locked files, known recovery data and unverified items stay unchecked and are excluded from the selectable size. Finish installations, updates and active work before reviewing this group. A temporary file can still be important.
- Parent directories stay in place. An already empty temporary child with a recognized generated name and at least seven days since modification may appear separately for review. No recursive directory removal is used.
- Local game detection covers Steam profiles and libraries, known save folders, Unreal and Unity layouts, and selected publisher directories. Progress, settings, caches, diagnostic records and uncertain game data remain read-only. Folder patterns are evidence, not proof of ownership.
- The same executable supports a private installation with an optional sibling file named CleanDesk.local.txt. Records use the format role|absolute-path. Valid roles are apps, steam, workspace, temp and downloads. The file controls discovery only and contains no executable commands. Never commit or ship it. A personal download root enables the same duplicate checks as Downloads. Extra temporary roots are read-only.

## Build offline

From a standard-user PowerShell 7 session on Windows in the source directory, run

~~~powershell
.\build.ps1 -Test
~~~

The build uses the in-box x64 .NET Framework C# compiler. It checks the rule hash, embeds the UI and icon, runs synthetic checks with -Test, and packages the runtime with its notices. The test creates a unique temporary directory and permanently removes only its fixtures. It never starts a drive scan.

Find the unpacked application in `dist/CleanDesk/` and the ZIP plus SHA-256 sidecar in `dist/`. Use `-OutputDir .\another-build` for a fresh output location. Existing directories are refused. A rebuild can produce different hashes due to compiler metadata. The hash identifies that specific ZIP.

## License

The CleanDesk code is offered under GPL-3.0-or-later. See [LICENSE](LICENSE). Winapp2 is separately licensed under CC BY-SA 4.0. Distribute this source revision with any matching binary release, including build scripts, resources and third-party notices.
