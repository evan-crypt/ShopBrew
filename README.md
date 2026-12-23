# Gilla for PC and the web

A Unity 6000.3.21f1 project. Fan restoration by Tdiz: see [CREDITS.md](CREDITS.md), and keep it with the project.

## Build

Open the project in Unity 6000.3.21f1 with Web Build Support installed, then use the **Gilla** menu.

- **Build Web** writes `Build/gilla`. Put that folder on any static host. Files are split into 40 MB pieces so GitHub accepts them.
- **Build Web for phones** writes `Build/phone/gilla`, a lighter build. Copy its `Build` folder into the site's `gilla` folder and name it `Phone`. The page picks the right one.
- **Build Windows** writes `Build/pc/Gilla.exe`.

From a command line: `-executeMethod GillaBuild.Web` with `-buildTarget WebGL`.

## Keys

| Key | Does |
| --- | --- |
| WASD, mouse | Move, look |
| Shift, Space, C | Sprint, jump, crouch |
| Click, Q, E | Press or grab, left hand, right hand |
| Right click | Monster attack or throw |
| X | Shapeshift |
| V | Talk, when push to talk is on |
| L, R | Headlamp, light dynamite |
| `[` `]` | Look speed |
| M, H, Esc | Menu, key help, free the mouse |

On a phone, the left stick moves, dragging looks, tapping uses things, and buttons cover the rest.
