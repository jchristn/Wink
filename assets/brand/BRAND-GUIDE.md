# Wink brand guide

The Wink identity pairs the selected **Wing glyph** with the original bold, rounded **Wink wordmark**. Use the supplied artwork consistently across the application, project documentation, and website.

## Palette

Use these exact values in code and design tools. They define the brand palette; the rendered PNG artwork can contain small color variations.

| Color | Hex | Role |
|---|---|---|
| Forest | `#2D6048` | Primary glyph and accent on light surfaces |
| Sage | `#87AC94` | Glyph and accent on dark surfaces |
| Ink | `#1D2722` | Dark wordmark, primary text on light, dark surface |
| Chalk | `#F4F6F2` | Light surface |
| Mist | `#E2E8E1` | Light wordmark and primary text on dark |
| Stone | `#7D8A80` | Supporting graphics and borders |

## Light and dark backgrounds

| Background | Glyph | Wordmark | Combined artwork |
|---|---|---|---|
| Chalk or a comparable light surface | Forest | Ink | `logos/wink-logo-for-light-background.png` |
| Ink or a comparable dark surface | Sage | Mist | `logos/wink-logo-for-dark-background.png` |

Logo, glyph, and wordmark PNGs use transparent backgrounds. The background described by a filename is the surface on which that asset should be placed.

The specified pairings have these calculated contrast ratios: Forest on Chalk **6.71:1**; Sage on Ink **6.12:1**; Ink on Chalk **14.14:1**; Mist on Ink **12.35:1**. Use Ink or Mist for body text. Reserve Stone for supporting graphics and borders.

## Artwork and spacing

- Preserve the Wing silhouette, internal cut, orientation, and proportions.
- Scale proportionally. Keep the supplied glyph-to-wordmark size and spacing in combined logos.
- Leave clear space of at least one-quarter of the glyph width around a standalone glyph or combined logo.
- At small sizes, use the standalone glyph and check it at its final displayed size.
- Use flat colors. Keep the mark free of gradients, glow, shadows, outlines, and added background tiles.

## Wordmark

The rounded Wink wordmark is supplied as custom artwork. **No specific font has been assigned.** Use the wordmark assets rather than retyping the name in a guessed font. Preserve the capitalization **Wink**.

## CSS tokens

`tokens/wink-colors.css` defines the six palette colors and semantic mappings for surfaces, text, glyphs, wordmarks, accents, borders, and decoration. Light is the default. Set `data-theme="light"` or `data-theme="dark"` on the page or relevant container to select a theme.

## File inventory

| File | Purpose |
|---|---|
| `logos/wink-logo-for-light-background.png` | Forest glyph with Ink wordmark |
| `logos/wink-logo-for-dark-background.png` | Sage glyph with Mist wordmark |
| `glyphs/wink-glyph-forest.png` | Standalone glyph for light surfaces |
| `glyphs/wink-glyph-sage.png` | Standalone glyph for dark surfaces |
| `wordmarks/wink-wordmark-ink.png` | Standalone wordmark for light surfaces |
| `wordmarks/wink-wordmark-mist.png` | Standalone wordmark for dark surfaces |
| `palette/wink-palette.svg` | Editable vector swatch sheet |
| `palette/wink-palette.png` | Rendered swatch sheet |
| `tokens/wink-colors.css` | Palette and theme variables |
| `BRAND-GUIDE.md` | Usage rules and file inventory |
