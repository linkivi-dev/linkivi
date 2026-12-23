#!/bin/bash
# Essai provisoire du lecteur vidéo natif dans un Android simulé.
set -x
D=$RUNNER_TEMP/essai; mkdir -p $D
sudo apt-get install -y -qq ffmpeg imagemagick >/dev/null
X="-c:v libx264 -profile:v high -pix_fmt yuv420p -c:a aac -movflags +faststart"
ffmpeg -loglevel error -f lavfi -i testsrc2=s=1920x1080:r=30:d=40 -f lavfi -i sine=440:d=40 $X $D/a.mp4
ffmpeg -loglevel error -f lavfi -i smptebars=s=1280x720:r=30:d=20 -f lavfi -i testsrc=s=400x300:r=30:d=20 -f lavfi -i sine=880:d=20 -filter_complex "[0][1]overlay=440:210[v]" -map "[v]" -map 2:a $X $D/b.mp4
ffmpeg -loglevel error -f lavfi -i testsrc2=s=800x800:r=30:d=20 -f lavfi -i sine=660:d=20 $X $D/c.mp4
head -c 5000 /dev/urandom > $D/faux.mp4
(cd src/Linkivi.Player && npm ci --silent && npx openapi-typescript ../../contracts/player-v1.json --output src/contract.ts >/dev/null && npx esbuild ../../essai/page.ts --bundle --target=es2017 --outfile=$D/page.js)
cp src/Linkivi.Host/wwwroot/player/player.css $D/player.css || cp src/Linkivi.Player/src/player.css $D/player.css
echo '<!doctype html><meta name="viewport" content="width=device-width, initial-scale=1"><link rel="stylesheet" href="/player.css"><body><div id="app"></div><script src="/page.js"></script>' > $D/page.html
(cd src/Linkivi.AndroidTv && ./gradlew --no-daemon -q assembleDebug -PserverUrl=http://10.0.2.2:8080)
echo 'KERNEL=="kvm", GROUP="kvm", MODE="0666", OPTIONS+="static_node=kvm"' | sudo tee /etc/udev/rules.d/99-kvm4all.rules
sudo udevadm control --reload-rules; sudo udevadm trigger --name-match=kvm
S=$ANDROID_HOME/cmdline-tools/latest/bin
I="system-images;android-34;google_apis;x86_64"
yes | $S/sdkmanager --install emulator platform-tools "$I" >/dev/null
export PATH=$ANDROID_HOME/platform-tools:$PATH
export ANDROID_AVD_HOME=$HOME/.android/avd; mkdir -p $ANDROID_AVD_HOME; sudo chmod 666 /dev/kvm; df -h / $HOME
echo no | $S/avdmanager create avd -n essai -k "$I" --force
$ANDROID_HOME/emulator/emulator -avd essai -no-window -no-audio -no-boot-anim -no-snapshot -gpu swiftshader_indirect -memory 4096 -cores 3 >$D/emulateur.txt 2>&1 &
EMU=$!
sleep 25; cat $D/emulateur.txt; kill -0 $EMU || exit 1
timeout 240 adb wait-for-device shell 'while [ -z "$(getprop sys.boot_completed)" ]; do sleep 2; done' || { tail -30 $D/emulateur.txt; kill $EMU; exit 1; }
sleep 15
adb shell wm size 1080x1920; adb shell wm density 240
node essai/serveur.mjs $D >$D/serveur.txt 2>&1 &
NODE=$!
adb install -r src/Linkivi.AndroidTv/app/build/outputs/apk/debug/*.apk
adb shell appops set com.linkivi.player SYSTEM_ALERT_WINDOW allow
adb shell settings put secure immersive_mode_confirmations confirmed
adb logcat -c
adb shell monkey -p com.linkivi.player 1
for i in $(seq 100); do grep -q FIN $D/log.txt 2>/dev/null && break; sleep 2; done
adb exec-out screencap -p > $D/9-fin.png
set +x
echo "=== JOURNAL"; cat $D/log.txt
echo "=== LOGCAT"; adb logcat -d | grep -iE "linkivi|chromium|MediaPlayer|AndroidRuntime|FATAL" | grep -vE "AppsFilter|PACKAGE_CHANGED" | tail -80
for f in $D/*.png; do
  convert "$f" -resize 480x -quality 60 "${f%.png}.jpg"
  echo "IMG $(basename $f .png)"; base64 -w 4000 "${f%.png}.jpg" | sed 's/^/B64 /'
done
kill $NODE $EMU; adb kill-server; exit 0
