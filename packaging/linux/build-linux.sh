#!/usr/bin/env bash
# Erstellt für Linux: .tar.gz, .deb (Debian/Ubuntu/Mint) und .AppImage (alle Distributionen).
# Aufruf: ./packaging/linux/build-linux.sh
source "$(dirname "$0")/../common.sh"
RID=linux-x64
PKG=therapieplanner
WORK="$ROOT/build/linux"
rm -rf "$WORK"; mkdir -p "$WORK"

APPDIR_FILES="$WORK/files"
publish "$RID" "$APPDIR_FILES"
chmod +x "$APPDIR_FILES/$APP_NAME"
find "$APPDIR_FILES/.playwright" -type f -path "*/node/*/node" -exec chmod +x {} \; 2>/dev/null || true
ICON="$ROOT/src/TherapiePlanner.Desktop/Assets/icon-256.png"
DESKTOP="$ROOT/packaging/linux/therapieplanner.desktop"

# --- .tar.gz ---
TAR_DIR="$WORK/$APP_NAME-$VERSION"
cp -R "$APPDIR_FILES" "$TAR_DIR"
tar -C "$WORK" -czf "$DIST/$APP_NAME-$VERSION-Linux-x64.tar.gz" "$APP_NAME-$VERSION"

# --- .deb ---
DEB="$WORK/deb"
mkdir -p "$DEB/DEBIAN" "$DEB/opt/$PKG" "$DEB/usr/bin" "$DEB/usr/share/applications" "$DEB/usr/share/icons/hicolor/256x256/apps"
cp -R "$APPDIR_FILES/." "$DEB/opt/$PKG/"
ln -s "/opt/$PKG/$APP_NAME" "$DEB/usr/bin/$PKG"
sed "s#@EXEC@#/opt/$PKG/$APP_NAME#" "$DESKTOP" > "$DEB/usr/share/applications/$PKG.desktop"
cp "$ICON" "$DEB/usr/share/icons/hicolor/256x256/apps/$PKG.png"
SIZE=$(du -sk "$DEB/opt" | cut -f1)
cat > "$DEB/DEBIAN/control" <<CONTROL
Package: $PKG
Version: $VERSION
Section: utils
Priority: optional
Architecture: amd64
Installed-Size: $SIZE
Depends: libc6, libfontconfig1, libice6, libsm6, libx11-6, libxext6, libxrandr2, libxi6, libxcursor1
Recommends: libsecret-tools, xdg-utils
Replaces: therapieterminplaner
Conflicts: therapieterminplaner
Provides: therapieterminplaner
Maintainer: Therapie Planner <noreply@example.invalid>
Description: Therapieplätze finden und Termine planen
 Plattformunabhängige Desktop-App zur Organisation der Therapieplatzsuche:
 Online-Suche, Mailvorlagen, Aufgaben und Kalender.
CONTROL
dpkg-deb --build --root-owner-group "$DEB" "$DIST/${PKG}_${VERSION}_amd64.deb"

# --- AppImage ---
APPDIR="$WORK/$APP_NAME.AppDir"
mkdir -p "$APPDIR/usr/bin"
cp -R "$APPDIR_FILES/." "$APPDIR/usr/bin/"
sed "s#@EXEC@#$APP_NAME#" "$DESKTOP" > "$APPDIR/$PKG.desktop"
cp "$ICON" "$APPDIR/$PKG.png"
cat > "$APPDIR/AppRun" <<'APPRUN'
#!/bin/sh
HERE="$(dirname "$(readlink -f "$0")")"
exec "$HERE/usr/bin/TherapiePlanner" "$@"
APPRUN
chmod +x "$APPDIR/AppRun"
TOOL="${APPIMAGETOOL:-$WORK/appimagetool}"
if [ "${SKIP_APPIMAGE:-0}" = "1" ]; then
  TOOL=""
elif [ ! -x "$TOOL" ]; then
  curl -fsSL -o "$TOOL" https://github.com/AppImage/appimagetool/releases/download/continuous/appimagetool-x86_64.AppImage && chmod +x "$TOOL" || TOOL=""
fi
if [ -n "$TOOL" ]; then
  ARCH=x86_64 APPIMAGE_EXTRACT_AND_RUN=1 "$TOOL" "$APPDIR" "$DIST/$APP_NAME-$VERSION-x86_64.AppImage"
else
  echo "Hinweis: appimagetool konnte nicht geladen werden, AppImage wird übersprungen."
fi
echo "Fertig. Pakete in: $DIST"
