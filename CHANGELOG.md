# 1.8.3-beta.1

- Embed the verified Winapp2 rules and reuse the existing icon for a smaller portable build.
- Reuse directory buffers and fall back to the framework reader for unsupported paths or listing errors. Release discovery indexes before reviewing results.
- Render large confirmation lists on demand. Preserve full paths, the retained copy, cancellation by default, and separate confirmation for cautious entries.

# 1.8.2-beta.1

- Review independent and shared caches with age, format, process and file identity checks. Mixed-age groups remain protected.
- Extend duplicate detection below Downloads and revalidate the retained copy at deletion. Recommend only recognized duplicate installers.
- Add report navigation, shader age bands, Delivery Optimization status, launcher patch comparisons, application hints and read error categories.
- Keep local customization separate from the public defaults. Ignore the legacy private profile.
- Build audited source and portable archives with individual SHA-256 files.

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
