# IntelOrca.Biohazard.Mt

Formats used by Capcom's MT Framework engine, as shipped with Resident Evil 0 HD (PC).

| Folder         | Namespace                            | Contents                                                                     |
|----------------|--------------------------------------|------------------------------------------------------------------------------|
| `.`            | `IntelOrca.Biohazard.Mt`             | `MtHash` (type hashes)                                                       |
| `Arc/`         | `IntelOrca.Biohazard.Mt.Arc`         | ARC v7 archive reader/writer, resource type table                            |
| `Arrange/`     | `IntelOrca.Biohazard.Mt.Arrange`     | `rArrange` (`.loc2`) placement table reader/writer, enemy metadata and swaps |
| `Collision/`   | `IntelOrca.Biohazard.Mt.Collision`   | `rCollision` (`.sbc`) collision mesh reader, floor/wall export, walk grid    |
| `EventCollision/` | `IntelOrca.Biohazard.Mt.EventCollision` | `rEventCollision` (`.evc2`) event, camera, footstep, and no-drop zone volumes |
| `EventScript/` | `IntelOrca.Biohazard.Mt.EventScript` | `rEventScript` (`.bes2`) room script reader/writer/disasm, CFG & zone join   |
| `Scene/`       | `IntelOrca.Biohazard.Mt.Scene`       | `rSceneInfo` (`.bscn`) entry points, cameras, shadows, pass/neck points      |
| `Xfs/`         | `IntelOrca.Biohazard.Mt.Xfs`         | MT Framework binary XFS v15 schema and object tree reader                    |

Tests live in `test/IntelOrca.Biohazard.Tests/Mt`.
