# CleanDesk 1.7.1 beta 2 · 清屿

Portable Windows 10/11 x64 utility with a Simplified Chinese interface. Requires .NET Framework 4.8 and WPF. This beta is unsigned. Read [SECURITY.md](SECURITY.md) for the unresolved antivirus alert on earlier development builds. Keep protection enabled and stop if a file is blocked.

## Downloads

- **CleanDesk-1.7.1-beta.2-win-x64.zip** contains the portable app, rules, license and documentation. Check its SHA-256 against the accompanying .sha256 file. Extract the entire archive and run CleanDesk.exe as a standard user.
- **CleanDesk-1.7.1-beta.2-source.zip** contains the corresponding source, offline build script, test fixtures and resources. See [README.md](README.md) for build instructions.

## Changes

Quick and deep scans now show only their central heading before scanning. Scan scope, cleanup rules and confirmation steps are unchanged.

快速和深度扫描的待机界面仅保留中央主标题。扫描范围、清理规则和确认流程均未改变。

Both scan modes include one %TEMP% row under 建议清理. Double-click it to inspect individual files and protected entries. The displayed size covers selectable files. Close applications and finish updates before selecting recent files. Scanning alone makes no changes. Confirmed deletion bypasses the Recycle Bin.

快速扫描和深度扫描都将 %TEMP% 文件合并到“建议清理”的一行。双击查看文件、受保护项目和判断依据。请先完成更新并保存工作，勾选后确认即永久删除。临时根目录始终保留。

## Known limits

Game detection uses local folder patterns and cannot identify every title. Unreadable directories and protected files are skipped. No elevated scan is available. Only the development PC has been tested. Other PCs and clean Windows installations remain unverified.
