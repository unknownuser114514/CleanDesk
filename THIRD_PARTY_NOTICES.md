# Third-party notices

## Winapp2 project

CleanDesk ships the original Winapp2.ini version 261121 by the [Winapp2 contributors](https://github.com/MoscaDotTo/Winapp2). The executable embeds a compressed copy. The source archive includes the original file. The decompressed data is unchanged. Its SHA-256 is BF106CA3B4205E6B1B18F802CBAAE430B67A5CD6591CF64DC293757EC78F60E9.

[Creative Commons Attribution-ShareAlike 4.0 International](https://creativecommons.org/licenses/by-sa/4.0/) · [Full license](licenses/Winapp2-License.md) · [Upstream](https://github.com/MoscaDotTo/Winapp2/blob/master/Winapp2.ini)

CleanDesk reads a restricted subset of FileKey patterns. It ignores registry deletion directives and does not interpret commands. Adaptations of the database must preserve attribution, identify modifications and meet the applicable share-alike terms. No endorsement is implied.

## Development acknowledgements

Earlier prototypes evaluated [BleachBit](https://github.com/bleachbit/bleachbit), [Czkawka](https://github.com/qarmin/czkawka), [Ludusavi](https://github.com/mtkennerly/ludusavi) and [Ludusavi Manifest](https://github.com/mtkennerly/ludusavi-manifest). This edition distributes none of those engines or their game databases. The current scanner uses its own local discovery and duplicate checks.

The interface design drew on UI UX Pro Max and Anthropic's Frontend Design guidance. The CleanDesk icon was generated for this project. Windows and application names are used for identification.

## Format references

Cache recognition uses [Chromium's disk cache design](https://www.chromium.org/developers/design-documents/network-stack/disk-cache/) and [blockfile format definitions](https://github.com/chromium/chromium/blob/main/net/disk_cache/blockfile/disk_format.h) as references. No Chromium binary or source file is shipped.
