<div align="center">

<img src="assets/icon.png" width="160" alt="corevel-SmartSort icon">

# corevel-SmartSort

**Smart stash sorting for SPT 5 with a flexible, easy-to-understand menu.** Press the stock **Sort** button, choose direction and what to fill, and your stash is reorganized: matching items move into their containers, and everything else is packed from small to large with minimal gaps.

![Version](https://img.shields.io/badge/version-1.3.0-blue)
![SPT](https://img.shields.io/badge/SPT-5.0.0-2f7bea)
![License](https://img.shields.io/badge/license-MIT-3fb950)
![Client-side](https://img.shields.io/badge/client--side-BepInEx-orange)

</div>

---

## ✨ What's new in 1.3.0

- **English by default**, with a **language toggle** button right in the menu (English / Русский). The choice is saved; the `Language` option in the config is `English` by default.
- **Category-based sorting:** inside the chosen direction, items are grouped by category (keys, money, meds, food, ammo, gear, weapons, containers, other) and packed from smaller to larger within each category, keeping gaps minimal.

- **Context menu is back** — the Sort button opens a clean settings menu. Your choices are remembered (BepInEx config).
- **Direction:** sort **top → bottom** (small items on top, free space at the bottom) or **bottom → top** (small items at the bottom, free space at the top).
- **Choose which containers to fill:** cases/boxes, **backpacks** and **tactical rigs** can each be turned on or off independently — early-game rigs no longer get stuffed with meds and food unless you want them to.
- **Pinned containers now work:** cases pinned at the top of the stash stay exactly where they are, but still get filled with matching items (and their contents can be compacted).
- **Compact-container toggle:** repack the contents of containers in place even if you do not want new items moved into them.

## 🎛 The menu

Click the stock **Sort** button (or press **F9** for the last shown stash/container panel):

| Option | What it does |
|---|---|
| **Top to bottom / Bottom to top** | Packing direction. Top → bottom: small items at the top, larger below. Bottom → top: small items at the bottom, larger above, free space stays on top. |
| **Cases and boxes** | Allow moving matching items into junk box, ammo cases, key tools, med cases, weapon cases, THICC cases and other non-backpack/non-rig containers. |
| **Backpacks** | Allow moving matching items into backpacks. |
| **Tactical rigs** | Allow moving matching items into tactical / chest rigs. |
| **Compact container contents** | Repack the contents of containers in place (even containers that are not being filled). Turn off to leave container internals untouched. |

Buttons: **Sort** (or **Enter**) runs the sort with the selected options; **Cancel** (or **Esc**) closes. Keys **1 / 2** switch direction while the menu is open. The same options exist in `BepInEx/config/com.corevel.smartsort.cfg`.

## ✨ What the sort does

- **Fills the right containers first.** Junk goes into the junk box, ammo into ammo cases, keys into key tools, weapons into weapon cases, meds into med cases, and so on.
- **Smart container priority.** Containers are ranked by how specialized they are: the fewer different item categories a container accepts through its own grid filters, the earlier it gets filled. Universal containers (THICC cases, backpacks, rigs) receive only what specialized containers could not take. Pinned containers take part too.
- **Category grouping, then small → large.** Items are grouped by category and arranged from smaller items at the starting edge to larger ones within each category. Several packing heuristics with rotation and wall/edge contact are tried, and the tightest layout wins.
- **Containers are sorted too.** Existing contents are compacted, matching items are placed into free cells, then the whole container is repacked. The main grid is packed last.
- **Safe and native.** Only standard inventory transactions are used — nothing is deleted, split or merged. Grid filters, item rotation and pinned/locked items are respected.

## 📦 Installation

1. Download `corevel-SmartSort-1.3.0.zip`.
2. Extract it into your **SPT root folder** (the one with `EscapeFromTarkov.exe`), merging folders.
3. Launch SPT.

```
BepInEx/
└── plugins/
    └── corevel-SmartSort/
        └── SmartSort.dll
```

After launch, `BepInEx/LogOutput.log` should contain:

```
[Info   :corevel-SmartSort] [SmartSort] Loaded 1.3.0: smart sorting by categories, English/Russian menu, direction and container options
```

## ⚙️ Compatibility

| | |
|---|---|
| SPT version | 5.0.0 (tested with EFT 1.3.5.1.48982) |
| Side | Client-only (BepInEx plugin) |
| Dependencies | None |
| Configuration | `BepInEx/config/com.corevel.smartsort.cfg` (also editable in the menu; `Language` option defaults to `English`) |
| Network | No network access |
| Fika | Not tested |
| License | MIT |

## ⚠️ Notes and limitations

- Separate stacks of the same item are not merged automatically.
- Inside a multi-grid container, items are not moved between its grids; each grid is packed separately.
- Cases, backpacks, rigs and other containers are never placed inside other containers.
- If some movable items cannot be packed around pinned/locked items, that grid is left unchanged and a warning is written to the log.
- Only direct contents of the panel you clicked are processed; mods attached inside weapons and gear are not modified.
- No sorting by value or weight: items are grouped by category and packed smaller → larger within each category from the chosen starting edge.

## 🛠 Building from source

Requirements: Windows, .NET SDK 10, SPT 5.0.0 (default path `C:\SPT`, override with `-p:SPTPath=...`).

```powershell
dotnet build .\Client\SmartSort.Client.csproj -c Release
```

Offline packer tests (no game needed):

```powershell
dotnet run --project .\tools\PackerTest\PackerTest.csproj -c Release
```

## 👤 Author

**corevel**

## 📄 License

MIT — free to use, modify and share. See [LICENSE](LICENSE). See [CHANGELOG.md](CHANGELOG.md) for release notes.
