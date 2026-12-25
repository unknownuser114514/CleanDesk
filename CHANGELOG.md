# 1.7.1-beta.2

- Removed the idle subtitles and their spacing from the quick and deep scan views. The progress message remains visible during scans.
- Added tests for both headings and switching modes. Scan and deletion rules are unchanged.

# 1.7.1-beta.1

- Quick and deep scans now include one %TEMP% row in the recommended group. Removed the separate scan mode.
- Ordinary temporary files have no minimum age or required extension. Inspect the row for busy and protected files. The size excludes them.
- Empty child folders still require separate review. The root remains in place.

# 1.7.0-beta.1

- One executable for both editions. Personal discovery locations stay in a separate local text file.
- Added a dedicated TEMP view, conservative recommendations and separate nonrecursive empty-directory review.
- Restored offline game detection across local game layouts. Classify game saves, settings, runtime caches and logs independently.
- Removed the privileged statistics helper and the elevation flow.

# 1.6.0-beta.1

- Portable offline build with embedded UI resources and separately verified rules.
- Windows known folders, registry discovery and Steam library checks.
- Native diagnostics and SHA-256 duplicate detection. No launcher shortcuts for third-party utilities.
- Permanent deletion with path review, additional confirmation for cautious items and protected game data.
- Removed machine-specific snapshots, stored user configurations and game databases.
- Standard-user fixture tests and separate read-only administrative helper.
