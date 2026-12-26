# 清屿 · CleanDesk

A portable disk cleanup utility for Windows x64. CleanDesk groups files by application and risk, explains what each group contains, and lets you review individual paths before deleting anything. The interface is in Simplified Chinese.

[中文说明](README.zh-CN.md) · [Privacy](PRIVACY.md) · [Security](SECURITY.md) · [Third-party notices](THIRD_PARTY_NOTICES.md)

**1.8.3 beta 1 · Prerelease.** The executable is unsigned. Read the [security notes](SECURITY.md) before testing and keep antivirus protection enabled.

CleanDesk is a personal open-source project targeting Windows 10 and 11 x64. Testing has been limited to the development PC. Other machines and clean Windows installations have not been verified.

## Run

Target Windows 10 or 11 x64 with .NET Framework 4.8 and WPF. Extract the full portable archive to a trusted directory. Keep the license and notices with the executable. Winapp2 is compressed inside the application. A loose Winapp2.ini is ignored. Launch CleanDesk.exe as a standard user. No separate scanning utilities, Python, service or network connection are required.

1. Select 快速扫描 for routine checks or 深度扫描 to traverse accessible fixed drives. Click 开始扫描.
2. Open 扫描明细 for coverage and unreadable locations. No elevation is requested. Both scans include the current account’s %TEMP% folder.
3. Review the risk group and explanation. Double-click a row for individual files. Everything starts unchecked. Bulk selection skips cautious and protected entries.
4. **核对并永久删除 permanently deletes the confirmed items without using the Recycle Bin.** The confirmation window renders rows as you scroll. Review every path, including the retained copy where shown. Cancel if a file is unfamiliar, in use, or needed for troubleshooting.

File sizes are logical bytes. Protected items are informational. Missing installation records do not establish that an application was uninstalled. Steam and standard save locations have partial coverage. There is no comprehensive game manifest. No registry cleanup is performed.

## Boundaries

- Quick and deep scans group accessible files under the user's standard %TEMP% folder in one 建议清理 row, including nested files. There is no minimum file age or required extension. Expand the row to inspect protected files. Locked files, known recovery data and unverified items stay unchecked and are excluded from the selectable size. Finish installations, updates and active work before reviewing this group. A temporary file can still be important.
- Parent directories stay in place. An already empty temporary child with a recognized generated name and at least seven days since modification may appear separately for review. No recursive directory removal is used.
- Local game detection covers Steam profiles and libraries, known save folders, Unreal and Unity layouts, and selected publisher directories. Progress, settings, caches, diagnostic records and uncertain game data remain read-only. Folder patterns are evidence, not proof of ownership.
- Both modes review old web and code caches. Independent entries must pass age, format, index and file identity checks. A supported shared Chromium cache is offered only as a complete group, with every member unchanged for at least 90 days, or longer if configured. These entries require separate selection and a second confirmation. Close the application first. Offline content may be lost. An interrupted group deletion can leave a partial cache.
- Deep scan checks files of at least 1 MiB on the desktop (top level) and in Downloads (three levels below the root by default). Only full SHA-256 matches qualify. Recognized duplicate installers are recommended for review and included in bulk selection. Other duplicate programs and archives require individual review. Check which path will remain. Both copies are checked again before deletion.
- Scan details show shader age bands, apps that might be running, when to recheck mixed caches, unreadable locations, Delivery Optimization and launcher patch information where available. Shader age is measured from the last write. Shader data, system caches and updater patches shown here are read-only. Report totals can overlap.

## Optional local settings

No file is required. Windows known folders and local installation records are used by default. This public beta ignores the previous private profile. To customize your own copy, create a UTF-8 file named **CleanDesk.settings.txt** next to CleanDesk.exe in a trusted folder. Never share or commit it. Review any existing file before starting a scan.

~~~text
cacheDays|90
downloadDepth|3
shaderGiB|20
~~~

Use 30–365 days for independent cache entries, or 0 to disable cache selection. The shared-cache minimum remains 90 days. Download depth accepts 0–5. The shader warning threshold accepts 1–256 GiB and never changes driver settings. Optional path roles are apps, steam, workspace, temp and downloads. Use one role, a vertical bar and an absolute local folder per line. A downloads entry extends duplicate detection. Extra temp locations are read-only. Settings are data only. Limit the file to 100 lines and 32 KiB.

## Build offline

From a standard-user PowerShell 7 session on Windows in the source directory, run

~~~powershell
.\build.ps1 -Test
~~~

The build uses the in-box x64 .NET Framework C# compiler. It checks the rule hash, embeds the UI, application icon and compressed rule data, runs synthetic checks with -Test, and packages the runtime with its notices. The tests create unique folders under the user profile and temporary directory and permanently remove only their synthetic fixtures. It never starts a drive scan.

Find the unpacked application in `dist/CleanDesk/` and the portable and source ZIPs plus SHA-256 sidecars in `dist/`. Use `-OutputDir .\another-build` for a fresh output location. Existing output directories are refused. The release file list is in scripts/PublicFiles.txt. Run scripts/Check-Public.ps1 -IncludePackage to check the default output against that list and verify package contents and checksums. A rebuild can produce different hashes due to compiler metadata. The hash identifies that specific ZIP.

## License

The CleanDesk code is offered under GPL-3.0-or-later. See [LICENSE](LICENSE). Winapp2 is separately licensed under CC BY-SA 4.0. Distribute this source revision with any matching binary release, including build scripts, resources and third-party notices.
