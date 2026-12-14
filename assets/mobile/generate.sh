#!/bin/bash
# Makes the mobile app's icons, splash images, and logos, and the store images, from assets/brand. Needs ffmpeg.
# The glyph is drawn in the exact palette colors, on the surface that the brand guide pairs with each one.
set -euo pipefail
cd "$(dirname "$0")"
BRAND=../brand
APP=../../src/Wink.Mobile/assets/images
CHALK=F4F6F2 INK=1D2722 FOREST=2D6048 SAGE=87AC94 WHITE=FFFFFF BLACK=000000
mkdir -p "$APP"

# fill HEX: a filter that paints every pixel in exactly that color.
fill() { echo "lutrgb=r=0x${1:0:2}:g=0x${1:2:2}:b=0x${1:4:2}"; }

# glyph OUTPUT CANVAS GLYPH_WIDTH COLOR [BACKGROUND]: the glyph, centered on a square. Without a background it is transparent.
glyph() {
  local out=$1 size=$2 width=$3 color=$4 background=${5:-}
  local shape="[0:v]format=rgba,crop=1000:648:128:313,alphaextract,lut=y='if(lt(val,24),0,val)',scale=$width:-1:flags=lanczos,format=gray[a];color=c=black:s=16x16,format=gbrp,$(fill $color)[c0];[c0][a]scale2ref[c][a2];[c]format=gbrp[c1];[c1][a2]alphamerge,format=gbrap[g]"
  if [ -n "$background" ]; then
    ffmpeg -y -loglevel error -i "$BRAND/glyphs/wink-glyph-forest.png" -filter_complex \
      "$shape;color=c=black:s=${size}x${size},format=gbrp,$(fill $background)[b];[b][g]overlay=(W-w)/2:(H-h)/2:format=gbrp,format=rgb24[o]" -map '[o]' -frames:v 1 "$out"
  else
    ffmpeg -y -loglevel error -i "$BRAND/glyphs/wink-glyph-forest.png" -filter_complex \
      "$shape;[g]pad=$size:$size:(ow-iw)/2:(oh-ih)/2:color=black@0,format=rgba[o]" -map '[o]' -frames:v 1 "$out"
  fi
}

glyph "$APP/icon.png" 1024 660 $FOREST $CHALK
glyph "$APP/icon-dark.png" 1024 660 $SAGE $INK
glyph "$APP/icon-tinted.png" 1024 660 $WHITE $BLACK
glyph "$APP/adaptive-foreground.png" 1024 510 $FOREST
glyph "$APP/adaptive-monochrome.png" 1024 510 $WHITE
glyph "$APP/splash-light.png" 768 480 $FOREST
glyph "$APP/splash-dark.png" 768 480 $SAGE
glyph "$APP/glyph-light.png" 192 180 $FOREST
glyph "$APP/glyph-dark.png" 192 180 $SAGE
# Android draws the notification icon from its shape alone, so it is white on transparent, with room around it.
glyph "$APP/notification-icon.png" 96 80 $WHITE
glyph play-icon-512.png 512 330 $FOREST $CHALK

# Logos, cropped to the artwork.
for theme in light dark; do
  ffmpeg -y -loglevel error -i "$BRAND/logos/wink-logo-for-$theme-background.png" -vf "format=rgba,crop=2100:464:36:140,lutrgb=a='if(lt(val,24),0,val)',scale=900:-1:flags=lanczos" -frames:v 1 "$APP/logo-$theme.png"
done
ffmpeg -y -loglevel error -i "$BRAND/logos/wink-logo-for-light-background.png" -filter_complex \
  "[0:v]format=rgba,crop=2100:464:36:140,lutrgb=a='if(lt(val,24),0,val)',scale=640:-1:flags=lanczos,format=gbrap[l];color=c=black:s=1024x500,format=gbrp,$(fill $CHALK)[b];[b][l]overlay=(W-w)/2:(H-h)/2:format=gbrp,format=rgb24[o]" -map '[o]' -frames:v 1 play-feature-1024x500.png
