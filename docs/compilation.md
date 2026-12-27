# Compiler et installer

## Versions

| Outil | Version |
|---|---|
| Unity | 6000.3.31f1, modules Android, SDK, NDK et OpenJDK |
| Meta XR Core SDK et MR Utility Kit | 210.0.0 |
| OpenXR Plugin | 1.16.1 |
| XR Hands | 1.7.3 |
| .NET SDK, pour les tests | 10.0 |

Android : minimum 32, cible 34, ARM64, IL2CPP, Vulkan. Le SDK, le NDK et le JDK sont ceux de l'image `unityci/editor:ubuntu-6000.3.31f1-android-4.0.0`, ou ceux installés par Unity Hub sur un poste.

## Ouvrir le projet

1. Installez Unity 6000.3.31f1 avec Unity Hub et ses modules Android.
2. Ouvrez le dossier du dépôt. Le premier import télécharge les paquets Meta, dont l'usage vaut acceptation de leur licence.
3. Le projet se configure seul. Pour recommencer : menu **Dust Hunters > Configure project**.

Les fichiers de `Assets/Generated`, `Assets/Oculus` et `Assets/XR` sont produits par cette configuration et ne sont pas suivis par Git.

## Jouer sans casque

Ouvrez `Assets/DustHunters/Scenes/Main.unity` et lancez la lecture.

| Commande | Effet |
|---|---|
| ZQSD (WASD) et clic droit | Se déplacer et regarder |
| Clic gauche | Pointer et valider |
| Flèches | Conduire l'aspirateur |
| Tab | Conduite automatique |
| Maj | Aller trop vite |
| Espace | Soulever la tête |
| H | Couper le suivi |
| P | Simuler le retrait du casque |

## Compiler l'APK

Menu **Dust Hunters > Build Android APK**. L'APK est écrit dans `Builds/DustHunters.apk`, avec une signature de développement. En ligne de commande :

```sh
unity-editor -batchmode -quit -projectPath . -buildTarget Android \
  -executeMethod DustHunters.Editor.Builder.BuildAndroid \
  -customBuildPath "$PWD/Builds/DustHunters.apk" -buildVersion 0.1.0 -androidVersionCode 1
```

## Installer par ADB

1. Activez le mode développeur du casque dans l'application Meta Horizon du téléphone.
2. Branchez le casque en USB et acceptez le débogage dans le casque.
3. Installez :

```sh
adb devices
adb install -r Builds/DustHunters.apk
adb shell monkey -p com.lelongg.dusthunters 1
```

Le jeu apparaît dans la bibliothèque, sous **Sources inconnues**. Un APK signé avec une autre clé refuse la mise à jour : désinstallez d'abord avec `adb uninstall com.lelongg.dusthunters`, ce qui efface la progression.

Journal en direct :

```sh
adb logcat -s Unity
```

Journal du diagnostic de suivi, après **Exporter le journal** dans le jeu :

```sh
adb pull /sdcard/Android/data/com.lelongg.dusthunters/files/save/diagnostics/
```

## Régénérer les ressources

```sh
python3 tools/audio/generate_sounds.py
python3 tools/art/build_store_art.py
dotnet run --project dotnet/Marker -- docs/marker
python3 tools/ci/unity_meta.py --write
```
