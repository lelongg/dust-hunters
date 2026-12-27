# Fonctions et limites

## Comment c'est vérifié

| Niveau | Ce que cela prouve |
|---|---|
| **Testé** | Des tests automatiques passent sur la logique, sans Unity |
| **Compilé** | Le code compile contre les bibliothèques de Unity 6000.3.31f1 et les sources du SDK Meta 210. Il n'a pas été exécuté |
| **À essayer** | Seul un casque peut répondre |

Le projet n'a encore été ni ouvert dans l'éditeur Unity, ni compilé en APK, ni lancé sur un casque.

## MVP

| Fonction | État |
|---|---|
| Passthrough couleur | Compilé, à essayer |
| Détection du sol, pièce du casque ou tracé manuel | Géométrie testée, lecture de la pièce compilée |
| Zones à éviter, tapis et escaliers | Testé, interface compilée |
| Suivi sans marqueur | Testé sur images de synthèse, à essayer |
| Suivi par marqueur imprimé | Testé sur images de synthèse, à essayer |
| Suivi par manette | Calcul testé, à essayer |
| Calibration de l'empreinte | Testé, interface compilée |
| Carte de couverture persistante | Testé |
| Contaminations et effets d'aspiration | Règles testées, rendu compilé |
| Trois espèces de créatures | Comportement testé, rendu compilé |
| Mission, mode zen, résultats | Testé, interface compilée |
| Progression, bestiaire, succès | Testé, interface compilée |
| Diagnostic du suivi | Compilé, à essayer |
| Français et anglais | Testé |
| Simulateur sans casque | Compilé |

## Mesures sur images de synthèse

Trente images par scénario, en 1280 × 960. Les vraies caméras ajoutent du flou, du bruit et de la distorsion : ces chiffres sont un plafond, pas une promesse.

| Scénario | Sans marqueur | Marqueur |
|---|---|---|
| Parquet clair, carrelage, sol brillant, pénombre | suivi 93 %, erreur médiane 0,5 cm | suivi 93 %, 0,5 cm |
| Mouvement rapide | 93 % | 30 % |
| Parquet sombre ou tapis à motifs | 57 % | 93 % |
| Tête noire unie sur sol sombre | 7 %, marqueur conseillé | 93 % |
| Quart de la tête caché | 0 % | 0 % |

Aucune erreur de plus de 5 cm n'a été relevée : quand le suivi doute, il s'arrête.

## Limites connues

- Le soulèvement de la tête n'est détecté sans marqueur qu'à partir de 10 à 12 cm environ.
- Une main, un câble ou un meuble qui cache une partie de la tête interrompt le suivi.
- La tête doit être dans le champ des caméras : regarder ailleurs suspend la couverture.
- Un escalier doit être déclaré par le joueur. Le casque ne le reconnaît pas.
- Les shaders n'ont pas été compilés. La commande de build s'arrête si l'un d'eux échoue.
- La cadence de 72 à 90 images par seconde n'a pas été mesurée.
- Sur le Store, la promotion en production par ligne de commande est signalée comme défaillante par un développeur (2023, sans réponse de Meta). Le tableau de bord reste la solution de repli.
