# Legacy design system

Status: initial dashboard implementation; physical-device validation pending.

The interface favors legibility and low rendering cost on a 4:3 tablet. Dark is the default; the theme control switches to a light palette and stores only the non-sensitive theme preference locally. The client does not load fonts or images from the network.

## Tokens

| Role | Dark | Light |
| --- | --- | --- |
| Page | `#09101c` | `#f2f5fa` |
| Surface | `#111d2e` | `#ffffff` |
| Primary text | `#e9f0fc` | `#15243a` |
| Accent | `#6c9bff` | `#4d80ef` |
| Memory | `#54d8b4` | `#54d8b4` |
| Border | `#25364d` | `#d6e0ee` |

Use the system font stack, 16 px body text, 18 px card titles, 8/12/16/24/32 px spacing and modest 12–18 px corners. Unicode symbols are decorative and do not carry essential meaning. Cards have explicit titles and unavailable values use an em dash rather than invented data. Focus is visible and status changes use a live region.

The header contains connection state and theme; navigation exposes only implemented views. Overview, System and AI Agents use a fixed set of cards; Widgets changes local visibility. Unavailable future sections are not displayed. Flexbox uses margins rather than flex gap, with a single-column fallback on narrow screens. Histories use at most 24 CSS bars per metric and no animation. Layout and contrast require physical iOS 12 verification.
