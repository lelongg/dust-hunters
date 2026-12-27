# Intégration continue et publication

## Parcours d'un build

| Événement | Workflow | Résultat |
|---|---|---|
| Pull request | `pull-request.yml` | Tests, contrôles du dépôt et, si elle vient de ce dépôt, compilation de l'APK |
| Commit sur `main` | `alpha.yml` | APK signé, envoyé sur le canal Alpha |
| Tag `vX.Y.Z-rc.N` | `release-candidate.yml` | APK signé de version `X.Y.Z`, envoyé sur le canal RC |
| Lancement manuel | `promote.yml` | Un build existant passe en Beta, RC ou production, sans recompilation |

Sans les variables `UNITY_READY` et `META_READY`, seuls les tests s'exécutent.

Chaque build publié crée une release GitHub `build-<code>` avec l'identifiant Meta, l'empreinte SHA-256, le commit et les symboles de débogage. L'APK signé est un artefact conservé 30 jours. **Le dépôt étant public, les artefacts et les releases sont téléchargeables par d'autres.** Passez-le en privé si l'APK ne doit pas circuler.

## Configuration, une seule fois

### 1. Clé de signature

```sh
keytool -genkeypair -v -keystore dust-hunters.keystore -alias dust-hunters \
  -keyalg RSA -keysize 4096 -validity 10000
base64 -w0 dust-hunters.keystore > keystore.base64
keytool -list -v -keystore dust-hunters.keystore -alias dust-hunters | grep SHA256
```

**Sans cette clé, aucune mise à jour n'est possible.** Gardez deux copies chiffrées du fichier et de ses mots de passe dans deux lieux distincts, par exemple un gestionnaire de mots de passe et un disque hors ligne. Essayez la restauration avant la première publication. Supprimez ensuite `keystore.base64`.

### 2. Environnements GitHub

Dans **Settings > Environments** :

- `release` : limitez les branches et tags à `main` et `v*-rc.*`.
- `production` : limitez à `main` et ajoutez-vous comme relecteur obligatoire. C'est la validation manuelle.

### 3. Secrets

| Secret | Emplacement | Contenu |
|---|---|---|
| `UNITY_EMAIL`, `UNITY_PASSWORD` | dépôt | Compte Unity |
| `UNITY_LICENSE` | dépôt | Contenu du fichier `.ulf`, licence Personal |
| `UNITY_SERIAL` | dépôt | Numéro de série, licence Pro. Remplace `UNITY_LICENSE` |
| `ANDROID_KEYSTORE_BASE64` | `release` | Fichier de clé en base64 |
| `ANDROID_KEYSTORE_PASSWORD`, `ANDROID_KEY_ALIAS`, `ANDROID_KEY_PASSWORD` | `release` | Accès à la clé |
| `META_APP_ID`, `META_APP_TOKEN` | `release` et `production` | Identifiant et jeton de l'application |

Le fichier `.ulf` s'obtient en activant la licence dans Unity Hub. Il se trouve dans `~/.local/share/unity3d/Unity/Unity_lic.ulf` sous Linux, `/Library/Application Support/Unity/` sous macOS et `C:\ProgramData\Unity\` sous Windows. Le jeton Meta s'obtient dans l'onglet **API** du tableau de bord.

Placez les secrets de signature et de publication dans les environnements, jamais au niveau du dépôt.

### 4. Variables

| Variable | Valeur |
|---|---|
| `UNITY_READY` | `true` quand les secrets Unity sont en place |
| `META_READY` | `true` quand les environnements sont prêts |
| `META_AGE_GROUP` | `TEENS_AND_ADULTS`, `MIXED_AGES` ou `CHILDREN`, comme dans votre auto-certification |
| `ANDROID_CERTIFICATE_SHA256` | Empreinte de la clé. Un APK signé autrement est refusé |
| `OVR_PLATFORM_UTIL_SHA256` | Empreinte de l'outil Meta, affichée au premier envoi. Elle fixe sa version |
| `RUNNER` | Facultatif, en JSON : `["self-hosted", "linux", "x64"]` |

Une machine Linux auto-hébergée a besoin de Docker, de Git, de Python 3 et de 60 Go libres. Ne l'utilisez pas pour les pull requests externes d'un dépôt public : dans **Settings > Actions**, exigez une approbation pour tous les contributeurs externes.

## Versions

Le nom de version vient du tag. Le code de version est le nombre de minutes depuis le 1er janvier 2026 UTC : il augmente toujours, et les publications se suivent une par une.

```sh
git tag v0.1.0-rc.1
git push origin v0.1.0-rc.1
```

## Mettre en production

1. Essayez le build du canal RC sur un casque.
2. Relevez son identifiant Meta dans sa release.
3. Lancez **Promote or roll back** avec `production` et cet identifiant.
4. Approuvez l'exécution.

Seul un build issu d'un tag RC est accepté. Si l'outil Meta refuse le canal, faites la promotion dans le tableau de bord, avec le même build.

## Revenir en arrière

Lancez **Promote or roll back** avec l'identifiant d'un ancien build. Les nouvelles installations le reçoivent. Android refuse un code de version plus petit : un joueur déjà à jour garde la version récente. Pour corriger aussi ces casques, posez un nouveau tag RC sur l'ancien commit, avec un numéro de version supérieur.

## Contrôles avant envoi

Tests, signature et certificat attendu, identifiant, version, SDK, permissions, architecture ARM64, bibliothèques, données du jeu, alignement 16 Ko, absence de mode débogage, casques déclarés. Un seul échec arrête la publication.

## Sécurité

- Aucun workflow n'utilise `pull_request_target`.
- Les workflows de pull request ne référencent aucun secret de signature ou de publication, ce que `check_repository.py` vérifie.
- La compilation Unity ne reçoit jamais la clé : la signature a lieu dans un travail séparé.
- Les actions sont fixées par commit.
