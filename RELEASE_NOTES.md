# CleanDesk 1.8.2 beta 1 · 清屿

Portable Windows 10/11 x64 utility with a Simplified Chinese interface. Requires .NET Framework 4.8 and WPF. This beta is unsigned. Read the [security notes](SECURITY.md) before running it. Keep protection enabled and stop if a file is blocked.

## Downloads

- **CleanDesk-1.8.2-beta.1-win-x64.zip** contains the portable app, rules, license and documentation. Check its SHA-256 against the accompanying .sha256 file. Extract the entire archive and run CleanDesk.exe as a standard user.
- **CleanDesk-1.8.2-beta.1-source.zip** contains the corresponding source, offline build script, test fixtures and resources. See [README.md](README.md) for build instructions.

## Changes since 1.7.1 beta 2

- Review eligible old web and code caches, including complete shared-cache groups. Cautious entries require manual selection and confirmation. Close related applications first. Offline content may be lost.
- Deep scan checks nested download folders. Confirmed duplicate installers can be included in bulk selection. Other duplicate programs and archives require separate review. Check the retained path.
- Scan details now show graphics cache age, running application clues, mixed-cache review dates, system storage, patch versions and unreadable locations. Cleanup reports include the observed disk space change.
- The public build works without a profile and ignores the old private file. For custom settings, see the README. Extract to a fresh, trusted folder.

快速和深度扫描都能核对旧网页、代码缓存和完整共享缓存组。深扫扩展了下载查重，确认的重复安装包进入建议清理。显卡缓存、系统占用与补丁仅供查看。公开版默认使用通用规则，独立设置见中文说明。

**All items start unchecked. Confirmed deletion bypasses the Recycle Bin.** Review every path, including %TEMP%. Shared groups cannot be split. An interruption may leave partial changes.

所有项目默认不勾选。请核对包括 %TEMP% 在内的每条路径，永久删除无法撤销。共享缓存只能按整组选择，操作中断可能只完成一部分。

## Known limits

Game detection uses local folder patterns and cannot identify every title. Unreadable directories and protected files are skipped. No elevated scan is available. Only the development PC has been tested. Other PCs and clean Windows installations remain unverified.
