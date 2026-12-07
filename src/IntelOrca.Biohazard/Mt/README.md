# IntelOrca.Biohazard.Mt

Formats used by Capcom's MT Framework engine, as shipped with Resident Evil 0 HD (PC).

| Folder         | Namespace                            | Contents                                                                     |
|----------------|--------------------------------------|------------------------------------------------------------------------------|
| `.`            | `IntelOrca.Biohazard.Mt`             | `MtHash` (type hashes)                                                       |
| `Arc/`         | `IntelOrca.Biohazard.Mt.Arc`         | ARC v7 archive reader/writer, resource type table                            |
| `Arrange/`     | `IntelOrca.Biohazard.Mt.Arrange`     | `rArrange` (`.loc2`) placement table reader/writer, enemy metadata and swaps |
| `Collision/`   | `IntelOrca.Biohazard.Mt.Collision`   | `rCollision` (`.sbc`) collision mesh reader, floor/wall export, walk grid    |
| `EventScript/` | `IntelOrca.Biohazard.Mt.EventScript` | `rEventScript` (`.bes2`) room script reader/writer/disasm                    |

Tests live in `test/IntelOrca.Biohazard.Tests/Mt`.
