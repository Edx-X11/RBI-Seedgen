#!/usr/bin/env sh
# Builds and tests RBI Seedgen with nothing but a Java 21 JDK: ./build.sh [version]
# Makes build/seedgen.jar (the library and the seedgen command in one jar).
set -eu
cd "$(dirname "$0")"
VERSION="${1:-dev}"
rm -rf build && mkdir -p build/classes/xyz/etworks/seedgen build/test
javac --release 21 -encoding UTF-8 -Xlint:all -Werror -d build/classes $(find src/main/java -name '*.java')
cp spec/words.txt build/classes/xyz/etworks/seedgen/words.txt
printf 'Main-Class: xyz.etworks.seedgen.Main\nImplementation-Title: RBI Seedgen\nImplementation-Version: %s\nAutomatic-Module-Name: xyz.etworks.seedgen\n' "$VERSION" > build/MANIFEST.MF
jar --create --file build/seedgen.jar --manifest build/MANIFEST.MF -C build/classes .
javac --release 21 -encoding UTF-8 -Xlint:all -Werror -cp build/classes -d build/test $(find src/test/java -name '*.java')
java -Dfile.encoding=UTF-8 -cp build/classes:build/test xyz.etworks.seedgen.SeedgenTest spec
java -jar build/seedgen.jar --version
