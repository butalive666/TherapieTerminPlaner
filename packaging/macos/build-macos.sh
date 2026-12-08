#!/usr/bin/env bash
# Erstellt „Therapie Planner.app“ und eine .dmg je Architektur (Intel und Apple Silicon).
# Muss auf einem Mac laufen (nutzt hdiutil). Aufruf: ./packaging/macos/build-macos.sh [osx-arm64|osx-x64]
source "$(dirname "$0")/../common.sh"
command -v hdiutil >/dev/null || { echo "hdiutil fehlt: .dmg-Dateien lassen sich nur auf macOS erstellen."; exit 1; }

for RID in ${@:-osx-arm64 osx-x64}; do
  ARCH=$([ "$RID" = "osx-arm64" ] && echo "AppleSilicon" || echo "Intel")
  WORK="$ROOT/build/macos-$RID"
  APP="$WORK/$DISPLAY_NAME.app"
  rm -rf "$WORK"; mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"

  publish "$RID" "$APP/Contents/MacOS"
  cp "$ROOT/src/TherapieTerminPlaner.Desktop/Assets/app.icns" "$APP/Contents/Resources/$APP_NAME.icns"
  sed -e "s/@VERSION@/$VERSION/g" -e "s/@APP_ID@/$APP_ID/g" -e "s/@APP_NAME@/$APP_NAME/g" -e "s/@DISPLAY_NAME@/$DISPLAY_NAME/g" \
    "$ROOT/packaging/macos/Info.plist" > "$APP/Contents/Info.plist"
  chmod +x "$APP/Contents/MacOS/$APP_NAME"
  find "$APP/Contents/MacOS/.playwright" -type f -path "*/node/*/node" -exec chmod +x {} \; 2>/dev/null || true

  # Ad-hoc-Signatur: nötig, damit Apple Silicon die App überhaupt startet.
  codesign --force --deep --sign - "$APP" || echo "Hinweis: codesign nicht verfügbar, App bleibt unsigniert."

  # .dmg mit App und Verknüpfung zum Programme-Ordner.
  STAGE="$WORK/dmg"; mkdir -p "$STAGE"
  cp -R "$APP" "$STAGE/"
  ln -s /Applications "$STAGE/Programme"
  DMG="$DIST/$APP_NAME-$VERSION-macOS-$ARCH.dmg"
  rm -f "$DMG"
  hdiutil create -volname "$DISPLAY_NAME" -srcfolder "$STAGE" -ov -format UDZO "$DMG"
  echo "Fertig: $DMG"
done
