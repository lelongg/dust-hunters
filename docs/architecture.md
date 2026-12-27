# Architecture

## Trois couches

```
Core        C# pur, sans Unity : géométrie, suivi, couverture, mission, sauvegarde
Runtime     Unity : rendu, interface, sons, enchaînement des écrans
Meta        Quest : caméras, pièce, ancres, manettes, mains
Simulator   Bureau : pièce et aspirateur virtuels
```

`Core` ne référence ni Unity ni Meta. Ses tests s'exécutent avec `dotnet test`. `Meta` et `Simulator` héritent de `XrPlatform` et sont choisis au démarrage selon ce que l'appareil permet.

## Correspondance avec le cahier des charges

| Module | Emplacement |
|---|---|
| SpatialMapping, RoomPersistence | `Core/SpatialMapping`, `Core/RoomPersistence`, `Meta/SceneRoomReader.cs` |
| VacuumTracking, FiducialTracking, ControllerTracking | mêmes noms dans `Core`, plus `Core/MarkerlessTracking` |
| VacuumCalibration, CleaningCoverage | mêmes noms dans `Core` |
| ContaminationSystem, CreatureSystem, MissionSystem, ProgressionSystem | mêmes noms dans `Core` |
| SafetyManager, SaveSystem, Diagnostics | mêmes noms dans `Core` |
| AudioManager | `Runtime/Audio` |
| XRInterface | `Runtime/XRInterface` |

## Repères

Le sol est le plan y = 0 du repère de la pièce, lié à une ancre spatiale. La couverture, les zones et les créatures vivent dans ce repère : elles restent en place quand le casque se recentre. Un changement d'origine augmente un compteur d'époque et les mesures plus anciennes sont ignorées.

## Suivi de l'aspirateur

1. Le casque fournit une image, l'heure de prise de vue et la pose de la caméra à cet instant.
2. L'image est copiée puis traitée sur un fil séparé. Une nouvelle image remplace celle qui attend.
3. La méthode choisie rend une position au sol, un angle, une hauteur et une confiance.
4. L'estimateur fusionne ces mesures et annonce un état : suivi, incertain, soulevé ou perdu.
5. La couverture n'avance que si l'état est « suivi ».

**Sans marqueur.** La calibration mémorise l'aspect de la tête vue de dessus. Le sol étant un plan connu, seuls trois paramètres sont à retrouver : deux de position et un angle. La même étape note si la tête se distingue du sol ; sous 35 %, le jeu conseille le marqueur.

**Marqueur.** Un AprilTag de 8 cm, lu par un détecteur propre au projet.

**Manette.** Une manette fixée à la tête, avec sa pose fournie par le casque.

Pendant une perte de suivi, aucune trajectoire n'est inventée : le trait s'interrompt et reprend à la prochaine mesure fiable.

## Couverture

Une grille de cellules au sol, sans objet Unity par cellule. Le passage entre deux mesures fiables balaie le rectangle réel de la tête. La grille est affichée par une seule texture.

## Rendu

Créatures, contaminations et particules sont dessinées par lots instanciés. Les maillages sont générés au démarrage. Le passthrough est toujours visible.

## Sécurité

La pause est immédiate si le casque est retiré, si le système prend la main, si le suivi spatial est perdu, si le joueur approche à 35 cm d'un escalier ou quitte la zone. Les zones d'escalier sont exclues avec 40 cm de marge. La vitesse ne rapporte rien et déclenche un avertissement.

## Données

Pièces, calibration, progression et réglages sont écrits localement par remplacement atomique. Les images des caméras ne sont jamais écrites. L'application retire la permission Internet du manifeste, et la vérification de l'APK échoue si elle réapparaît.
