# CleanDesk 1.8.3 beta 1 · 清屿

Portable Windows 10/11 x64 utility with a Simplified Chinese interface. Requires .NET Framework 4.8 and WPF. This beta is unsigned. Read the [security notes](SECURITY.md) before running it. Keep protection enabled and stop if a file is blocked.

## Downloads

- **CleanDesk-1.8.3-beta.1-win-x64.zip** contains the portable app, rules, license and documentation. Check its SHA-256 against the accompanying .sha256 file. Extract the entire archive and run CleanDesk.exe as a standard user.
- **CleanDesk-1.8.3-beta.1-source.zip** contains the corresponding source, offline build script, test fixtures and resources. See [README.md](README.md) for build instructions.

## Changes since 1.8.2 beta 1

- Embed the verified Winapp2 rules and reuse the existing icon for a smaller portable build.
- Reuse directory buffers and fall back to the framework reader for unsupported paths or listing errors. Release discovery indexes before reviewing results.
- Render large confirmation lists on demand. Preserve full paths, the retained copy, cancellation by default, and separate confirmation for cautious entries.

Extract the archive into a fresh folder. No external Winapp2.ini is needed. The optional public settings file is CleanDesk.settings.txt. It is never included in a release.

规则压缩内置，目录扫描复用缓冲区，扫描结束后释放临时索引。大批量删除确认窗口按需显示完整路径。建议解压到新目录，保留授权说明。可选设置见 [中文说明](README.zh-CN.md)。

**All items start unchecked. Confirmed deletion bypasses the Recycle Bin.** Review every path, including %TEMP%. Shared groups cannot be split. An interruption may leave partial changes.

所有项目默认不勾选。请核对包括 %TEMP% 在内的每条路径，永久删除无法撤销。共享缓存只能按整组选择，操作中断可能只完成一部分。

## Known limits

Game detection uses local folder patterns and cannot identify every title. Unreadable directories and protected files are skipped. No elevated scan is available. Only the development PC has been tested. Other PCs and clean Windows installations remain unverified.
